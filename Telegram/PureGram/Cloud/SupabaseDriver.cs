//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Telegram.PureGram.Config;
using Telegram.PureGram.Models;

namespace Telegram.PureGram.Cloud
{
    /// <summary>
    /// Automatic failover cloud driver for Supabase REST API.
    /// Invoked when Cloudflare Worker Gateway is unreachable or returns 5xx errors.
    /// </summary>
    public sealed class SupabaseDriver
    {
        private static readonly Lazy<SupabaseDriver> _instance = new(() => new SupabaseDriver());
        public static SupabaseDriver Instance => _instance.Value;

        private readonly HttpClient _httpClient;

        private SupabaseDriver()
        {
            _httpClient = SharedCloudHttp.Client;
        }

        /// <summary>
        /// Queries Supabase for a single channel record as fallback.
        /// </summary>
        public async Task<GateVerdict?> QueryChannelFallbackAsync(long canonicalId, CancellationToken ct = default)
        {
            try
            {
                var baseUrl = PuregramConfig.Instance.SupabaseUrl;
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    return null;
                }

                var url = $"{baseUrl}/channels/{canonicalId}";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                AddAuthHeaders(request);

                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return GateVerdict.Unknown(canonicalId);
                }

                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var statusStr = root.TryGetProperty("status", out var s) ? s.GetString() : "unknown";
                var reason = root.TryGetProperty("ban_reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                var confidence = root.TryGetProperty("confidence_score", out var c) && c.TryGetInt32(out var ci) ? ci : 100;
                var reviewedBy = root.TryGetProperty("reviewed_by", out var rev) ? rev.GetString() ?? "Supabase" : "Supabase";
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
                return null;
            }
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
