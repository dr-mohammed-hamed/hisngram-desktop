//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Telegram.PureGram.Config;
using Telegram.PureGram.Models;

namespace Telegram.PureGram.Cloud
{
    /// <summary>
    /// Tier 2: Cloudflare D1 & Worker Gateway Driver (~150 ms).
    /// Interfaces with the primary distributed Cloudflare D1 rule database and Worker Gateway.
    /// Incorporates automatic failover to SupabaseDriver when Cloudflare is unreachable.
    /// Strictly aligned with CloudflareDriver in Puregram Android Blueprint.
    /// </summary>
    public sealed class CloudflareDriver
    {
        private static readonly Lazy<CloudflareDriver> _instance = new(() => new CloudflareDriver());
        public static CloudflareDriver Instance => _instance.Value;

        private readonly HttpClient _httpClient;

        private CloudflareDriver()
        {
            _httpClient = SharedCloudHttp.Client;
        }

        /// <summary>
        /// Queries Cloudflare D1 for a single peer's cached verdict (GET /channels/{canonicalId}).
        /// Automatically falls back to SupabaseDriver if Cloudflare returns an error or times out.
        /// </summary>
        public async Task<GateVerdict?> QueryChannelAsync(long canonicalId, string? username = null, CancellationToken ct = default)
        {
            try
            {
                var baseUrl = PuregramConfig.Instance.CloudflareUrl;
                var url = $"{baseUrl}/channels/{canonicalId}";
                if (!string.IsNullOrWhiteSpace(username))
                {
                    url = $"{url}?username={Uri.EscapeDataString(username.TrimStart('@'))}";
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                AddAuthHeaders(request);

                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return GateVerdict.Unknown(canonicalId);
                }

                if (!response.IsSuccessStatusCode)
                {
                    // Fallback to Supabase on non-success status codes (5xx, 429)
                    return await SupabaseDriver.Instance.QueryChannelFallbackAsync(canonicalId, ct).ConfigureAwait(false);
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var statusStr = root.TryGetProperty("status", out var s) ? s.GetString() : "unknown";
                var reason = root.TryGetProperty("ban_reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                var confidence = root.TryGetProperty("confidence_score", out var c) && c.TryGetInt32(out var ci) ? ci : 100;
                var reviewedBy = root.TryGetProperty("reviewed_by", out var rev) ? rev.GetString() ?? "Cloudflare-D1" : "Cloudflare-D1";
                var updatedAt = root.TryGetProperty("updated_at", out var u) && u.TryGetInt64(out var ui) ? ui : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                var status = ChannelStatusExtensions.FromApiString(statusStr);
                return new GateVerdict
                {
                    CanonicalId = canonicalId,
                    Status = status,
                    Reason = reason,
                    Confidence = confidence,
                    ReviewedBy = reviewedBy,
                    Timestamp = updatedAt
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Network error / timeout: invoke Supabase fallback
                try
                {
                    return await SupabaseDriver.Instance.QueryChannelFallbackAsync(canonicalId, ct).ConfigureAwait(false);
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Publishes an AI or manual scan result to Cloudflare D1 (POST /channels).
        /// </summary>
        public async Task<bool> PublishScanResultAsync(ChannelScanResult result, long canonicalId, string? username = null, CancellationToken ct = default)
        {
            try
            {
                var baseUrl = PuregramConfig.Instance.CloudflareUrl;
                var url = $"{baseUrl}/channels";

                var payload = new CloudflarePublishPayload
                {
                    ChannelId = canonicalId,
                    Username = username ?? string.Empty,
                    Status = result.ResolveStatus().ToApiString(),
                    BanReason = result.Reason ?? string.Empty,
                    ConfidenceScore = result.Confidence,
                    EvidenceSummary = result.Details ?? string.Empty,
                    ReviewedBy = result.ReviewedBy ?? "PureGram-Desktop",
                    UpdatedAt = result.ScannedAt != 0 ? result.ScannedAt : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };

                var json = JsonSerializer.Serialize(payload, PureGramJsonContext.Default.CloudflarePublishPayload);
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
                AddAuthHeaders(request);

                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    Telegram.Logger.Warning($"[CloudflareDriver] Failed to publish scan result for {canonicalId}: HTTP {response.StatusCode}");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Telegram.Logger.Warning($"[CloudflareDriver] Exception publishing scan result for {canonicalId}: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Synchronizes the full rules list from Cloudflare D1 (GET /channels).
        /// </summary>
        public async Task<List<GateVerdict>> SyncAllRulesAsync(CancellationToken ct = default)
        {
            var list = new List<GateVerdict>();
            try
            {
                var baseUrl = PuregramConfig.Instance.CloudflareUrl;
                var url = $"{baseUrl}/channels";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                AddAuthHeaders(request);

                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    return list;
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return list;
                }

                foreach (var elem in doc.RootElement.EnumerateArray())
                {
                    if (elem.TryGetProperty("channel_id", out var idProp) && idProp.TryGetInt64(out var canonicalId))
                    {
                        var statusStr = elem.TryGetProperty("status", out var s) ? s.GetString() : "unknown";
                        var reason = elem.TryGetProperty("ban_reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                        var confidence = elem.TryGetProperty("confidence_score", out var c) && c.TryGetInt32(out var ci) ? ci : 100;
                        var reviewedBy = elem.TryGetProperty("reviewed_by", out var rev) ? rev.GetString() ?? "Cloudflare-D1" : "Cloudflare-D1";
                        var updatedAt = elem.TryGetProperty("updated_at", out var u) && u.TryGetInt64(out var ui) ? ui : 0L;

                        list.Add(new GateVerdict
                        {
                            CanonicalId = canonicalId,
                            Status = ChannelStatusExtensions.FromApiString(statusStr),
                            Reason = reason,
                            Confidence = confidence,
                            ReviewedBy = reviewedBy,
                            Timestamp = updatedAt
                        });
                    }
                }
            }
            catch
            {
                // Fail closed gracefully
            }

            return list;
        }

        private static void AddAuthHeaders(HttpRequestMessage request)
        {
            var key = PuregramConfig.Instance.CloudKey;
            if (!string.IsNullOrWhiteSpace(key))
            {
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {key}");
            }
        }
    }
}
