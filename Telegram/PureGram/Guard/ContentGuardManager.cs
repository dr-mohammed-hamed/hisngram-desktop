//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Common;
using Telegram.PureGram.Cloud;
using Telegram.PureGram.Config;
using Telegram.PureGram.Models;
using Telegram.Services;
using Telegram.Td.Api;
using Windows.Storage;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// Central In-Memory Cache and Policy Engine for PureGram Content Guard.
    /// Manages O(1) concurrent RAM state, In-Flight coalescing, permanent local persistence,
    /// temporary AI scan bypass scoping, and live event broadcasting.
    /// Strictly aligned with ContentGuardManager in Puregram Android Blueprint.
    /// </summary>
    public sealed class ContentGuardManager
    {
        private static readonly Lazy<ContentGuardManager> _lazyInstance = new(() => new ContentGuardManager());
        public static ContentGuardManager Instance => _lazyInstance.Value;

        // Magic headers for disk persistence format differentiation
        private static readonly byte[] MagicDpapi = new byte[] { 0x50, 0x47, 0x44, 0x50 }; // 'PGDP'
        private static readonly byte[] MagicHmac  = new byte[] { 0x50, 0x47, 0x48, 0x4D }; // 'PGHM'

        // Primary In-Memory O(1) RAM Caches
        private readonly ConcurrentDictionary<long, ChannelStatus> _accessCache = new();
        private readonly ConcurrentDictionary<string, ChannelStatus> _usernameAccessCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<long, string> _idToUsername = new();
        private readonly ConcurrentDictionary<long, string> _banReasons = new();
        private readonly ConcurrentDictionary<long, int> _confidences = new();
        private readonly ConcurrentDictionary<long, long> _verdictTimestamps = new();

        // In-Flight Coalescing: ensures only 1 live network query runs per canonical ID
        private readonly ConcurrentDictionary<long, Task<GateVerdict>> _inFlightQueries = new();

        // Scoped temporary bypass windows for channels being actively inspected (60 seconds)
        private readonly ConcurrentDictionary<long, long> _bypassExpiration = new();

        private readonly object _diskLock = new();
        private int _isSaveScheduled = 0;
        private IEventAggregator? _eventAggregator;

        public event Action<long, ChannelStatus>? OnVerdictChanged;

        private ContentGuardManager()
        {
            LoadOfflineCache();
        }

        /// <summary>
        /// Injects the application EventAggregator for broadcasting live verdict changes.
        /// </summary>
        public void SetEventAggregator(IEventAggregator aggregator)
        {
            _eventAggregator = aggregator;
        }

        #region O(1) Synchronous Decision Engine

        /// <summary>
        /// Performs an O(1) synchronous RAM cache lookup for the entity's access state.
        /// Never blocks the UI thread with disk or network I/O.
        /// </summary>
        public ChannelStatus Decide(long canonicalId, string? username = null)
        {
            if (canonicalId != 0 && _accessCache.TryGetValue(canonicalId, out var status))
            {
                return status;
            }

            if (!string.IsNullOrWhiteSpace(username) && _usernameAccessCache.TryGetValue(username, out var userStatus))
            {
                return userStatus;
            }

            return ChannelStatus.UNKNOWN;
        }

        /// <summary>
        /// Retrieves the full GateVerdict record from the local memory cache.
        /// </summary>
        public GateVerdict GetVerdict(long canonicalId, string? username = null)
        {
            var status = Decide(canonicalId, username);
            _banReasons.TryGetValue(canonicalId, out var reason);
            _confidences.TryGetValue(canonicalId, out var confidence);
            _verdictTimestamps.TryGetValue(canonicalId, out var ts);

            return new GateVerdict
            {
                CanonicalId = canonicalId,
                Status = status,
                Reason = reason ?? string.Empty,
                Confidence = confidence,
                Timestamp = ts
            };
        }

        #endregion

        #region In-Flight Coalescing & Live Query

        /// <summary>
        /// Queries the Cloudflare D1 rule gateway asynchronously.
        /// Multiple concurrent calls for the same canonicalId coalesce into a single HTTP request.
        /// </summary>
        public Task<GateVerdict> QueryLiveAsync(long canonicalId, string? username = null, CancellationToken ct = default)
        {
            if (canonicalId == 0)
            {
                return Task.FromResult(GateVerdict.Unknown(0));
            }

            return _inFlightQueries.GetOrAdd(canonicalId, id => ExecuteLiveQueryAsync(id, username));
        }

        private async Task<GateVerdict> ExecuteLiveQueryAsync(long canonicalId, string? username)
        {
            try
            {
                var result = await CloudflareDriver.Instance.QueryChannelAsync(canonicalId, username).ConfigureAwait(false);
                if (result != null && result.Status != ChannelStatus.UNKNOWN)
                {
                    ApplyVerdict(result.CanonicalId, result.Status, result.Reason, result.Confidence, username, persist: true);
                    return result;
                }

                // If entity is not found in cloud DB (404), return UNKNOWN
                return GateVerdict.Unknown(canonicalId);
            }
            finally
            {
                _inFlightQueries.TryRemove(canonicalId, out _);
            }
        }

        #endregion

        #region Verdict Application & Live Broadcasting

        /// <summary>
        /// Updates memory caches with a new verdict, optionally persisting to disk and notifying subscribers.
        /// </summary>
        public void ApplyVerdict(long canonicalId, ChannelStatus status, string? reason, int confidence, string? username = null, bool persist = true)
        {
            if (canonicalId == 0)
            {
                return;
            }

            _accessCache[canonicalId] = status;
            _banReasons[canonicalId] = reason ?? string.Empty;
            _confidences[canonicalId] = confidence;
            _verdictTimestamps[canonicalId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            if (!string.IsNullOrWhiteSpace(username))
            {
                var cleanUsername = username.TrimStart('@');
                _idToUsername[canonicalId] = cleanUsername;
                _usernameAccessCache[cleanUsername] = status;
            }

            if (persist)
            {
                ScheduleSaveOfflineCache();
            }

            // Broadcast on UI thread
            OnVerdictChanged?.Invoke(canonicalId, status);
            _eventAggregator?.Publish(new PuregramVerdictChangedEvent(canonicalId, status));
        }

        /// <summary>
        /// Ingests and applies a batch of channel rules synchronized from PureCloudClient.
        /// Unifies the offline cache and memory lookup structures for both standard and -100-prefixed IDs.
        /// </summary>
        public void ApplyCloudRules(IEnumerable<ChannelRule> rules)
        {
            if (rules == null) return;
            foreach (var rule in rules)
            {
                if (rule == null || rule.ChannelId == 0) continue;
                var status = ChannelStatusExtensions.FromApiString(rule.Status);
                _accessCache[rule.ChannelId] = status;
                _banReasons[rule.ChannelId] = rule.BanReason ?? string.Empty;
                _confidences[rule.ChannelId] = 100;
                _verdictTimestamps[rule.ChannelId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                if (!string.IsNullOrWhiteSpace(rule.Username))
                {
                    var clean = rule.Username.TrimStart('@');
                    _idToUsername[rule.ChannelId] = clean;
                    _usernameAccessCache[clean] = status;
                }

                var idStr = rule.ChannelId.ToString();
                if (rule.ChannelId != long.MinValue && idStr.StartsWith("-100", StringComparison.Ordinal))
                {
                    var stripped = Math.Abs(rule.ChannelId) - 1000000000000L;
                    if (stripped > 0)
                    {
                        _accessCache[stripped] = status;
                    }
                }
            }
            ScheduleSaveOfflineCache();
        }

        #endregion

        #region Scoped Bypass Safe Guard

        /// <summary>
        /// Registers a temporary bypass window for the specific channel being inspected by AI.
        /// Media downloads for this specific channel ID are permitted for up to 60 seconds.
        /// </summary>
        public void RegisterBypass(long canonicalId, int durationMs = PuregramConstants.BYPASS_DURATION_MS)
        {
            if (canonicalId != 0)
            {
                var expiresAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + durationMs;
                _bypassExpiration[canonicalId] = expiresAt;
            }
        }

        /// <summary>
        /// Checks if an active temporary bypass window is currently open for this canonical channel ID.
        /// </summary>
        public bool IsBypassModeForChannel(long canonicalId)
        {
            if (PureInspectionScope.IsActive(canonicalId))
            {
                return true;
            }

            if (canonicalId != 0 && _bypassExpiration.TryGetValue(canonicalId, out var expiresAt))
            {
                if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < expiresAt)
                {
                    return true;
                }

                _bypassExpiration.TryRemove(canonicalId, out _);
            }

            return false;
        }

        #endregion

        #region Inbound Stream Sanitization

        /// <summary>
        /// Sanitizes forwarded messages originating from blocked or unverified sources.
        /// Replaces offensive content with the standard admonition notice and clears all media.
        /// </summary>
        public bool SanitizeForwardedFromBlocked(Message message)
        {
            if (message?.ForwardInfo?.Origin is MessageOriginChannel originChannel)
            {
                var originChatId = originChannel.ChatId;
                var status = Decide(originChatId);

                if (status == ChannelStatus.BLOCKED || status == ChannelStatus.REVIEW)
                {
                    message.Content = new MessageText(
                        new FormattedText(PuregramConstants.BLOCKED_FORWARD_NOTICE, Array.Empty<TextEntity>()),
                        null,
                        null);
                    message.ReplyMarkup = null;
                    return true;
                }
            }
            else if (message?.ForwardInfo?.Origin is MessageOriginChat originChat)
            {
                var originChatId = originChat.SenderChatId;
                var status = Decide(originChatId);

                if (status == ChannelStatus.BLOCKED || status == ChannelStatus.REVIEW)
                {
                    message.Content = new MessageText(
                        new FormattedText(PuregramConstants.BLOCKED_FORWARD_NOTICE, Array.Empty<TextEntity>()),
                        null,
                        null);
                    message.ReplyMarkup = null;
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Permanent DPAPI Local Persistence (Zero-TTL)

        private sealed class CachedPeerEntry
        {
            public long Id { get; set; }
            public int Status { get; set; }
            public string Reason { get; set; } = string.Empty;
            public int Confidence { get; set; }
            public long Timestamp { get; set; }
            public string Username { get; set; } = string.Empty;
        }

        private string GetCacheFilePath()
        {
            try
            {
                var localFolder = ApplicationData.Current.LocalFolder.Path;
                return Path.Combine(localFolder, PuregramConstants.CACHE_FILE_NAME);
            }
            catch
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PuregramConstants.CACHE_FILE_NAME);
            }
        }

        /// <summary>
        /// Synchronously loads the local cache at startup into memory.
        /// High performance (< 15 ms). Permanent retention without 7-Day TTL expiry.
        /// </summary>
        public void LoadOfflineCache()
        {
            try
            {
                var filePath = GetCacheFilePath();
                if (!System.IO.File.Exists(filePath))
                {
                    return;
                }

                byte[] fileBytes;
                lock (_diskLock)
                {
                    fileBytes = System.IO.File.ReadAllBytes(filePath);
                }

                if (fileBytes.Length < 4)
                {
                    return;
                }

                var payloadBytes = UnprotectPayload(fileBytes);
                if (payloadBytes == null || payloadBytes.Length == 0)
                {
                    return;
                }

                var list = JsonSerializer.Deserialize<List<CachedPeerEntry>>(payloadBytes);
                if (list == null)
                {
                    return;
                }

                foreach (var item in list)
                {
                    if (item.Id != 0)
                    {
                        var status = (ChannelStatus)item.Status;
                        _accessCache[item.Id] = status;
                        _banReasons[item.Id] = item.Reason ?? string.Empty;
                        _confidences[item.Id] = item.Confidence;
                        _verdictTimestamps[item.Id] = item.Timestamp;

                        if (!string.IsNullOrWhiteSpace(item.Username))
                        {
                            var clean = item.Username.TrimStart('@');
                            _idToUsername[item.Id] = clean;
                            _usernameAccessCache[clean] = status;
                        }
                    }
                }
            }
            catch
            {
                // Fail-closed on corrupted cache file
            }
        }

        private void ScheduleSaveOfflineCache()
        {
            if (Interlocked.CompareExchange(ref _isSaveScheduled, 1, 0) == 0)
            {
                Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(500).ConfigureAwait(false);
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _isSaveScheduled, 0);
                        SaveOfflineCache();
                    }
                });
            }
        }

        /// <summary>
        /// Persists the current RAM cache to local disk protected by DPAPI.
        /// </summary>
        public void SaveOfflineCache()
        {
            try
            {
                var list = new List<CachedPeerEntry>(_accessCache.Count);
                foreach (var kvp in _accessCache)
                {
                    _banReasons.TryGetValue(kvp.Key, out var reason);
                    _confidences.TryGetValue(kvp.Key, out var confidence);
                    _verdictTimestamps.TryGetValue(kvp.Key, out var ts);
                    _idToUsername.TryGetValue(kvp.Key, out var username);

                    list.Add(new CachedPeerEntry
                    {
                        Id = kvp.Key,
                        Status = (int)kvp.Value,
                        Reason = reason ?? string.Empty,
                        Confidence = confidence,
                        Timestamp = ts,
                        Username = username ?? string.Empty
                    });
                }

                var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(list);
                var protectedBytes = ProtectPayload(jsonBytes);

                var filePath = GetCacheFilePath();
                var tempFilePath = filePath + ".tmp";
                lock (_diskLock)
                {
                    System.IO.File.WriteAllBytes(tempFilePath, protectedBytes);
                    System.IO.File.Copy(tempFilePath, filePath, overwrite: true);
                    try
                    {
                        System.IO.File.Delete(tempFilePath);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
                // Non-fatal disk write error
            }
        }

        private static byte[] ProtectPayload(byte[] plainBytes)
        {
            var dpapiEncrypted = TryDpapiProtect(plainBytes);
            if (dpapiEncrypted != null && dpapiEncrypted.Length > 0)
            {
                var result = new byte[MagicDpapi.Length + dpapiEncrypted.Length];
                Buffer.BlockCopy(MagicDpapi, 0, result, 0, MagicDpapi.Length);
                Buffer.BlockCopy(dpapiEncrypted, 0, result, MagicDpapi.Length, dpapiEncrypted.Length);
                return result;
            }

            var key = GetHmacKey();
            using var hmac = new HMACSHA256(key);
            var hash = hmac.ComputeHash(plainBytes);

            var hmacResult = new byte[MagicHmac.Length + hash.Length + plainBytes.Length];
            Buffer.BlockCopy(MagicHmac, 0, hmacResult, 0, MagicHmac.Length);
            Buffer.BlockCopy(hash, 0, hmacResult, MagicHmac.Length, hash.Length);
            Buffer.BlockCopy(plainBytes, 0, hmacResult, MagicHmac.Length + hash.Length, plainBytes.Length);
            return hmacResult;
        }

        private static byte[]? UnprotectPayload(byte[] fileBytes)
        {
            if (fileBytes.Length < 4)
            {
                return null;
            }

            if (StartsWithMagic(fileBytes, MagicDpapi))
            {
                var cipherLength = fileBytes.Length - MagicDpapi.Length;
                var cipherBytes = new byte[cipherLength];
                Buffer.BlockCopy(fileBytes, MagicDpapi.Length, cipherBytes, 0, cipherLength);
                return TryDpapiUnprotect(cipherBytes);
            }

            if (StartsWithMagic(fileBytes, MagicHmac))
            {
                const int hmacSize = 32;
                const int minLength = 4 + hmacSize;
                if (fileBytes.Length < minLength)
                {
                    return null;
                }

                var storedHash = new byte[hmacSize];
                Buffer.BlockCopy(fileBytes, MagicHmac.Length, storedHash, 0, hmacSize);

                var payloadLength = fileBytes.Length - minLength;
                var payloadBytes = new byte[payloadLength];
                Buffer.BlockCopy(fileBytes, minLength, payloadBytes, 0, payloadLength);

                var key = GetHmacKey();
                using var hmac = new HMACSHA256(key);
                var computedHash = hmac.ComputeHash(payloadBytes);

                if (!FixedTimeEquals(storedHash, computedHash))
                {
                    return null;
                }

                return payloadBytes;
            }

            return null;
        }

        private static bool StartsWithMagic(byte[] data, byte[] magic)
        {
            if (data.Length < magic.Length)
            {
                return false;
            }

            for (var i = 0; i < magic.Length; i++)
            {
                if (data[i] != magic[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            var diff = 0;
            for (var i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }

            return diff == 0;
        }

        private static byte[] GetHmacKey()
        {
            var seed = "PureGram_Guard_D1_Cache_Entropy_" + (Environment.UserName ?? "DesktopUser");
            using var sha = SHA256.Create();
            return sha.ComputeHash(Encoding.UTF8.GetBytes(seed));
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DATA_BLOB
        {
            public int cbData;
            public IntPtr pbData;
        }

        private const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool CryptProtectData(
            ref DATA_BLOB pDataIn,
            string szDataDescr,
            ref DATA_BLOB pOptionalEntropy,
            IntPtr pvReserved,
            IntPtr pPromptStruct,
            int dwFlags,
            ref DATA_BLOB pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool CryptUnprotectData(
            ref DATA_BLOB pDataIn,
            string? szDataDescr,
            ref DATA_BLOB pOptionalEntropy,
            IntPtr pvReserved,
            IntPtr pPromptStruct,
            int dwFlags,
            ref DATA_BLOB pDataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr hMem);

        private static byte[]? TryDpapiProtect(byte[] data)
        {
            var inBlob = new DATA_BLOB();
            var outBlob = new DATA_BLOB();
            var entropyBlob = new DATA_BLOB();

            var inPtr = Marshal.AllocHGlobal(data.Length);
            try
            {
                Marshal.Copy(data, 0, inPtr, data.Length);
                inBlob.cbData = data.Length;
                inBlob.pbData = inPtr;

                if (CryptProtectData(ref inBlob, "PureGram_Guard_Cache", ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outBlob))
                {
                    try
                    {
                        var cipher = new byte[outBlob.cbData];
                        Marshal.Copy(outBlob.pbData, cipher, 0, outBlob.cbData);
                        return cipher;
                    }
                    finally
                    {
                        if (outBlob.pbData != IntPtr.Zero)
                        {
                            LocalFree(outBlob.pbData);
                        }
                    }
                }
            }
            catch
            {
                // Fall back to HMAC
            }
            finally
            {
                Marshal.FreeHGlobal(inPtr);
            }

            return null;
        }

        private static byte[]? TryDpapiUnprotect(byte[] cipher)
        {
            var inBlob = new DATA_BLOB();
            var outBlob = new DATA_BLOB();
            var entropyBlob = new DATA_BLOB();

            var inPtr = Marshal.AllocHGlobal(cipher.Length);
            try
            {
                Marshal.Copy(cipher, 0, inPtr, cipher.Length);
                inBlob.cbData = cipher.Length;
                inBlob.pbData = inPtr;

                if (CryptUnprotectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outBlob))
                {
                    try
                    {
                        var plain = new byte[outBlob.cbData];
                        Marshal.Copy(outBlob.pbData, plain, 0, outBlob.cbData);
                        return plain;
                    }
                    finally
                    {
                        if (outBlob.pbData != IntPtr.Zero)
                        {
                            LocalFree(outBlob.pbData);
                        }
                    }
                }
            }
            catch
            {
                // Decryption error
            }
            finally
            {
                Marshal.FreeHGlobal(inPtr);
            }

            return null;
        }

        #endregion
    }
}
