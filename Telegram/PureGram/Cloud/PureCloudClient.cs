using Telegram.PureGram.Config;
//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Telegram;
using Telegram.Common;
using Telegram.PureGram.Guard;

namespace Telegram.PureGram.Cloud
{
    /// <summary>
    /// High-performance client for Cloudflare D1 rule synchronization,
    /// synchronous O(1) in-memory resolution, and DPAPI/HMAC protected local disk caching.
    /// </summary>
    public sealed class PureCloudClient
    {
        /// <summary>
        /// Active Cloudflare Worker gateway endpoint from PuregramConfig / Constants.Secret.cs.
        /// </summary>
        public static string DefaultWorkerUrl => Config.PuregramConfig.Instance.CloudflareUrl;

        private const string CacheFileName = "puregram_guard_cache.bin";

        // Magic headers for disk persistence format differentiation
        private static readonly byte[] MagicDpapi = new byte[] { 0x50, 0x47, 0x44, 0x50 }; // 'PGDP'
        private static readonly byte[] MagicHmac  = new byte[] { 0x50, 0x47, 0x48, 0x4D }; // 'PGHM'

        private static readonly object _diskLock = new object();

        private static readonly HttpClient _httpClient = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PureGram-Desktop/1.0");
            return client;
        }

        private ConcurrentDictionary<long, ChannelRule> _rulesById = new();
        private ConcurrentDictionary<string, ChannelRule> _rulesByUsername = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Global shared singleton instance of PureCloudClient.
        /// </summary>
        public static PureCloudClient Instance { get; } = new PureCloudClient();

        /// <summary>
        /// Fires when rules are successfully updated from Cloudflare D1 or cache load.
        /// </summary>
        public event Action? OnRulesUpdated;

        private PureCloudClient()
        {
            LoadCacheSync();
        }

        #region In-Memory Lookups

        /// <summary>
        /// Performs an O(1) synchronous lookup in memory to resolve a channel rule.
        /// Inspects both canonical/stripped IDs and normalized username variants.
        /// </summary>
        /// <param name="chatId">Telegram chat ID.</param>
        /// <param name="username">Public username (optional).</param>
        /// <param name="rule">Resolved ChannelRule or null.</param>
        /// <returns>True if a rule was found in cache; otherwise false.</returns>
        public bool TryGetRule(long chatId, string? username, out ChannelRule rule)
        {
            // Direct ID lookup
            if (chatId != 0 && _rulesById.TryGetValue(chatId, out rule!))
            {
                return true;
            }

            // Expanded lookup keys (stripped ID, usernames)
            foreach (var key in PureIdNormalizer.GetLookupKeys(chatId, username))
            {
                if (long.TryParse(key, out var numId) && _rulesById.TryGetValue(numId, out rule!))
                {
                    return true;
                }

                if (_rulesByUsername.TryGetValue(key, out rule!))
                {
                    return true;
                }
            }

            rule = null!;
            return false;
        }

        #endregion

        #region Cache Synchronization & Persistence

        /// <summary>
        /// Synchronously loads rules from the DPAPI-encrypted or HMAC-validated local cache file.
        /// Executes in less than 15ms. If the file is missing, tampered, or corrupted,
        /// all memory caches are cleared immediately (fail-closed contract).
        /// </summary>
        public void LoadCacheSync()
        {
            try
            {
                var filePath = GetCacheFilePath();
                if (!File.Exists(filePath))
                {
                    _rulesById.Clear();
                    _rulesByUsername.Clear();
                    return;
                }

                byte[] fileBytes;
                lock (_diskLock)
                {
                    fileBytes = File.ReadAllBytes(filePath);
                }
                if (fileBytes.Length < 4)
                {
                    _rulesById.Clear();
                    _rulesByUsername.Clear();
                    return;
                }

                var payloadBytes = UnprotectPayload(fileBytes);
                if (payloadBytes == null || payloadBytes.Length == 0)
                {
                    // Tampered or corrupted — fail closed
                    _rulesById.Clear();
                    _rulesByUsername.Clear();
                    return;
                }

                var rules = JsonSerializer.Deserialize(payloadBytes, PureGramJsonContext.Default.ListChannelRule);
                if (rules == null || rules.Count == 0)
                {
                    _rulesById.Clear();
                    _rulesByUsername.Clear();
                    return;
                }

                PopulateRules(rules);
                ContentGuardManager.Instance.ApplyCloudRules(rules);
                OnRulesUpdated?.Invoke();
            }
            catch
            {
                // Strict fail closed on any parsing or I/O failure
                _rulesById.Clear();
                _rulesByUsername.Clear();
            }
        }

        /// <summary>
        /// Synchronizes all channel rules from the Cloudflare D1 worker API asynchronously.
        /// Updates memory caches, persists protected cache to disk, and raises OnRulesUpdated.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Number of synchronized rules.</returns>
        public async Task<int> SyncCloudAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var baseUrl = DefaultWorkerUrl;
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    Logger.Warning("[PureCloudClient] CloudflareUrl is not configured. Skipping remote sync (fail-closed cache active).");
                    return _rulesById.Count;
                }

                var url = $"{baseUrl.TrimEnd('/')}/channels";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    return _rulesById.Count;
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var rules = JsonSerializer.Deserialize(json, PureGramJsonContext.Default.ListChannelRule);
                if (rules == null || rules.Count == 0)
                {
                    return _rulesById.Count;
                }

                PopulateRules(rules);
                SaveCacheToDisk(rules);

                OnRulesUpdated?.Invoke();
                return rules.Count;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warning($"[PureCloudClient] Sync failed or timed out: {ex.Message}. Falling back to cache.");
                return _rulesById.Count;
            }
        }

        private int _isSyncRunning = 0;
        private Timer? _periodicTimer;
        private bool _isNetworkHookRegistered = false;

        public void StartResilientSync()
        {
            if (Interlocked.CompareExchange(ref _isSyncRunning, 1, 0) != 0)
            {
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(1200).ConfigureAwait(false);

                    int attempts = 0;
                    const int maxAttempts = 3;
                    int delayMs = 2000;

                    while (attempts < maxAttempts)
                    {
                        attempts++;
                        try
                        {
                            var count = await SyncCloudAsync().ConfigureAwait(false);
                            if (count > 0)
                            {
                                Logger.Info($"[PureCloudClient] Resilient sync succeeded on attempt {attempts}: synchronized {count} rules.");
                                break;
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Warning($"[PureCloudClient] Resilient sync attempt {attempts} failed: {ex.Message}");
                        }

                        if (attempts < maxAttempts)
                        {
                            await Task.Delay(delayMs).ConfigureAwait(false);
                            delayMs *= 2;
                        }
                    }

                    if (!_isNetworkHookRegistered)
                    {
                        _isNetworkHookRegistered = true;
                        try
                        {
                            Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
                        }
                        catch { }
                    }

                    _periodicTimer ??= new Timer(_ =>
                    {
                        _ = SyncCloudAsync();
                    }, null, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(20));
                }
                finally
                {
                    Interlocked.Exchange(ref _isSyncRunning, 0);
                }
            });
        }

        private void OnNetworkStatusChanged(object sender)
        {
            try
            {
                var profile = Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
                if (profile != null && profile.GetNetworkConnectivityLevel() == Windows.Networking.Connectivity.NetworkConnectivityLevel.InternetAccess)
                {
                    _ = SyncCloudAsync();
                }
            }
            catch { }
        }

        /// <summary>
        /// Queries the Cloudflare Worker API for a single live channel inspection.
        /// </summary>
        /// <param name="canonicalId">Telegram canonical channel ID (e.g. -1004499058360).</param>
        /// <param name="username">Public username (optional).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>ChannelRule with resolved status or null on error.</returns>
        public async Task<ChannelRule?> QueryLiveChannelAsync(long canonicalId, string? username = null, CancellationToken cancellationToken = default)
        {
            try
            {
                var baseUrl = DefaultWorkerUrl;
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    Logger.Warning($"[PureCloudClient] CloudflareUrl is not configured. Cannot query live channel {canonicalId} (fail-closed).");
                    return null;
                }

                var url = $"{baseUrl.TrimEnd('/')}/channels/{canonicalId}";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    var notFoundRule = new ChannelRule
                    {
                        ChannelId = canonicalId,
                        Username = username ?? string.Empty,
                        Status = "unknown"
                    };
                    return notFoundRule;
                }

                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var status = root.TryGetProperty("status", out var statusProp) ? statusProp.GetString() ?? "unknown" : "unknown";
                var banReason = root.TryGetProperty("ban_reason", out var reasonProp) ? reasonProp.GetString() ?? string.Empty : string.Empty;
                var updatedAt = root.TryGetProperty("updated_at", out var updatedProp) && updatedProp.TryGetInt64(out var u) ? u : 0L;

                var rule = new ChannelRule
                {
                    ChannelId = canonicalId,
                    Username = username ?? string.Empty,
                    Status = status,
                    BanReason = banReason,
                    UpdatedAt = updatedAt
                };

                // Index in local memory caches
                _rulesById[canonicalId] = rule;
                var idStr = canonicalId.ToString();
                if (canonicalId != long.MinValue && idStr.StartsWith("-100", StringComparison.Ordinal))
                {
                    var stripped = Math.Abs(canonicalId) - 1000000000000L;
                    if (stripped > 0)
                    {
                        _rulesById[stripped] = rule;
                    }
                }

                if (!string.IsNullOrWhiteSpace(username))
                {
                    var norm = PureIdNormalizer.NormalizeUsername(username);
                    if (!string.IsNullOrEmpty(norm))
                    {
                        _rulesByUsername[norm] = rule;
                    }
                }

                return rule;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        private void PopulateRules(IEnumerable<ChannelRule> rules)
        {
            var newRulesById = new ConcurrentDictionary<long, ChannelRule>();
            var newRulesByUsername = new ConcurrentDictionary<string, ChannelRule>(StringComparer.OrdinalIgnoreCase);

            foreach (var rule in rules)
            {
                if (rule == null)
                {
                    continue;
                }

                if (rule.ChannelId != 0)
                {
                    newRulesById[rule.ChannelId] = rule;

                    // Also index stripped positive ID if canonical channel ID (-100...)
                    var idStr = rule.ChannelId.ToString();
                    if (rule.ChannelId != long.MinValue && idStr.StartsWith("-100", StringComparison.Ordinal))
                    {
                        var stripped = Math.Abs(rule.ChannelId) - 1000000000000L;
                        if (stripped > 0)
                        {
                            newRulesById[stripped] = rule;
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(rule.Username))
                {
                    var norm = PureIdNormalizer.NormalizeUsername(rule.Username);
                    if (!string.IsNullOrEmpty(norm))
                    {
                        newRulesByUsername[norm] = rule;
                    }
                }
            }

            Interlocked.Exchange(ref _rulesById, newRulesById);
            Interlocked.Exchange(ref _rulesByUsername, newRulesByUsername);
            ContentGuardManager.Instance.ApplyCloudRules(rules);
        }

        private void SaveCacheToDisk(List<ChannelRule> rules)
        {
            try
            {
                var plainBytes = JsonSerializer.SerializeToUtf8Bytes(rules, PureGramJsonContext.Default.ListChannelRule);
                var protectedBytes = ProtectPayload(plainBytes);

                var filePath = GetCacheFilePath();
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var tempPath = filePath + ".tmp";
                lock (_diskLock)
                {
                    try
                    {
                        File.WriteAllBytes(tempPath, protectedBytes);
                        if (File.Exists(filePath))
                        {
                            File.Replace(tempPath, filePath, null);
                        }
                        else
                        {
                            File.Move(tempPath, filePath);
                        }
                    }
                    finally
                    {
                        if (File.Exists(tempPath))
                        {
                            try { File.Delete(tempPath); } catch { }
                        }
                    }
                }
            }
            catch
            {
                // Silently swallow write failures to prevent breaking live app
            }
        }

        private static string GetCacheFilePath()
        {
            try
            {
                var localFolder = AppPaths.LocalPath;
                if (!string.IsNullOrEmpty(localFolder))
                {
                    return Path.Combine(localFolder, CacheFileName);
                }
            }
            catch
            {
                // ApplicationData.Current may throw if executing outside UWP package context
            }

            try
            {
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(localAppData))
                {
                    return Path.Combine(localAppData, CacheFileName);
                }
            }
            catch
            {
            }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? Path.GetTempPath(), CacheFileName);
        }

        #endregion

        #region DPAPI & HMAC Cryptography

        private static byte[] ProtectPayload(byte[] plainBytes)
        {
            // 1. Primary: Windows DPAPI (DataProtectionScope.CurrentUser) via CryptProtectData
            var dpapiEncrypted = TryDpapiProtect(plainBytes);
            if (dpapiEncrypted != null && dpapiEncrypted.Length > 0)
            {
                var result = new byte[MagicDpapi.Length + dpapiEncrypted.Length];
                Buffer.BlockCopy(MagicDpapi, 0, result, 0, MagicDpapi.Length);
                Buffer.BlockCopy(dpapiEncrypted, 0, result, MagicDpapi.Length, dpapiEncrypted.Length);
                return result;
            }

            // 2. Fallback: HMAC-SHA256 authenticated envelope against tampering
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

            // Check if protected with DPAPI
            if (StartsWithMagic(fileBytes, MagicDpapi))
            {
                var cipherLength = fileBytes.Length - MagicDpapi.Length;
                var cipherBytes = new byte[cipherLength];
                Buffer.BlockCopy(fileBytes, MagicDpapi.Length, cipherBytes, 0, cipherLength);

                return TryDpapiUnprotect(cipherBytes);
            }

            // Check if protected with HMAC-SHA256
            if (StartsWithMagic(fileBytes, MagicHmac))
            {
                const int hmacSize = 32; // SHA-256 output length
                var minLength = MagicHmac.Length + hmacSize;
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
                    // Tampered in Notepad or modified by an attacker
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

        #endregion

        #region Native DPAPI (crypt32.dll) Interop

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

                if (CryptProtectData(ref inBlob, "PureGramCache", ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outBlob))
                {
                    try
                    {
                        var result = new byte[outBlob.cbData];
                        Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                        return result;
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
                // Fall through to HMAC fallback
            }
            finally
            {
                if (inPtr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(inPtr);
                }
            }

            return null;
        }

        private static byte[]? TryDpapiUnprotect(byte[] cipherData)
        {
            var inBlob = new DATA_BLOB();
            var outBlob = new DATA_BLOB();
            var entropyBlob = new DATA_BLOB();

            var inPtr = Marshal.AllocHGlobal(cipherData.Length);
            try
            {
                Marshal.Copy(cipherData, 0, inPtr, cipherData.Length);
                inBlob.cbData = cipherData.Length;
                inBlob.pbData = inPtr;

                if (CryptUnprotectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outBlob))
                {
                    try
                    {
                        var result = new byte[outBlob.cbData];
                        Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                        return result;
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
                // Fail closed on unprotect failure
            }
            finally
            {
                if (inPtr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(inPtr);
                }
            }

            return null;
        }

        #endregion
    }
}
