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
    /// Automatic failover cloud driver for Supabase PostgREST API.
    /// Invoked when Cloudflare Worker Gateway is unreachable or returns 5xx errors.
    /// Directly connects to the verified production database holding 1,194+ channel rules.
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
        /// Queries Supabase PostgREST for a single channel record as fallback.
        /// </summary>
        public async Task<GateVerdict?> QueryChannelFallbackAsync(long canonicalId, CancellationToken ct = default)
        {
            try
            {
                var baseUrl = PuregramConfig.Instance.SupabaseUrl;
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    baseUrl = Constants.SupabaseUrl;
                }

                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    return null;
                }

                var url = $"{baseUrl.TrimEnd('/')}/rest/v1/channels?channel_id=eq.{canonicalId}&select=*";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                AddAuthHeaders(request);

                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return GateVerdict.Unknown(canonicalId);
                }

                if (!response.IsSuccessStatusCode)
                {
                    Telegram.Logger.Warning($"[SupabaseDriver] Fallback query returned HTTP {response.StatusCode} for {canonicalId}");
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                JsonElement record;
                if (root.ValueKind == JsonValueKind.Array)
                {
                    if (root.GetArrayLength() == 0)
                    {
                        return GateVerdict.Unknown(canonicalId);
                    }
                    record = root[0];
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    record = root;
                }
                else
                {
                    return null;
                }

                var statusStr = record.TryGetProperty("status", out var s) ? s.GetString() : "unknown";
                var reason = record.TryGetProperty("ban_reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                var confidence = 100;
                if (record.TryGetProperty("confidence_score", out var c))
                {
                    if (c.TryGetInt32(out var ci))
                    {
                        confidence = ci;
                    }
                    else if (c.TryGetDouble(out var cd))
                    {
                        confidence = (int)Math.Round(cd);
                    }
                }

                var reviewedBy = record.TryGetProperty("reviewed_by", out var rev) ? rev.GetString() ?? "Supabase" : "Supabase";

                long updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (record.TryGetProperty("last_checked_at", out var lca) && lca.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(lca.GetString(), out var dtLca))
                {
                    updatedAt = dtLca.ToUnixTimeMilliseconds();
                }
                else if (record.TryGetProperty("updated_at", out var u) && u.TryGetInt64(out var ui))
                {
                    updatedAt = ui;
                }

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
            catch (Exception ex)
            {
                Telegram.Logger.Warning($"[SupabaseDriver] Fallback query failed for {canonicalId}: {ex.Message}");
                return null;
            }
        }

        private static void AddAuthHeaders(HttpRequestMessage request)
        {
            var key = Constants.SupabaseKey;
            if (!string.IsNullOrWhiteSpace(key))
            {
                request.Headers.TryAddWithoutValidation("apikey", key);
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {key}");
            }
        }
    }
}