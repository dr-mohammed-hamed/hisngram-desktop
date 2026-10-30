//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Telegram.PureGram.Cloud;
using Telegram.PureGram.Config;
using Telegram.PureGram.Guard;
using Telegram.PureGram.Models;
using Telegram.Services;

namespace Telegram.PureGram.AI
{
    /// <summary>
    /// Tier 3: Multimodal AI Inspection Engine (~2 - 4 s).
    /// Submits harvested channel or bot context to the Cloudflare AI Gateway (/inspect),
    /// executes strict JSON validation and Anti-Poisoning checks, and publishes the verdict.
    /// Strictly aligned with AIChannelAnalyzer in Puregram Android Blueprint.
    /// </summary>
    public static class AIChannelAnalyzer
    {
        private static readonly Regex _thinkTagRegex = new(@"(?s)<think>.*?</think>", RegexOptions.Compiled);
        private static readonly Regex _codeFenceRegex = new(@"```(json)?|```", RegexOptions.Compiled);

        /// <summary>
        /// Executes an end-to-end AI inspection for a channel or bot.
        /// </summary>
        public static async Task<ChannelScanResult> InspectAsync(IClientService clientService, long canonicalId, string? username = null, CancellationToken ct = default)
        {
            if (canonicalId == 0)
            {
                return ChannelScanResult.CreateError("معرف الكيان غير صالح");
            }

            // 1. Set operational state to SYNCING
            ContentGuardManager.Instance.ApplyVerdict(
                canonicalId,
                ChannelStatus.SYNCING,
                "جاري فحص المحتوى بالذكاء الاصطناعي...",
                0,
                username,
                persist: false);

            try
            {
                // 2. Harvest context (Bot vs Channel)
                AIHarvestContext context;
                if (canonicalId > 0)
                {
                    context = await AIBotFetcher.FetchContextAsync(clientService, canonicalId, ct).ConfigureAwait(false);
                }
                else
                {
                    context = await AIChannelFetcher.FetchContextAsync(clientService, canonicalId, ct).ConfigureAwait(false);
                }

                if (!string.IsNullOrWhiteSpace(username))
                {
                    context.Username = username.TrimStart('@');
                }

                // 3. Dispatch to Cloudflare Guard Gateway /inspect
                var baseUrl = PuregramConfig.Instance.CloudflareUrl;
                var url = $"{baseUrl}/inspect";

                var jsonPayload = JsonSerializer.Serialize(context);
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                };

                var cloudKey = PuregramConfig.Instance.CloudKey;
                if (!string.IsNullOrWhiteSpace(cloudKey))
                {
                    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {cloudKey}");
                }

                using var response = await SharedCloudHttp.Client.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    var failResult = ChannelScanResult.CreateError($"خطأ من خادم الفحص: {response.StatusCode}");
                    ContentGuardManager.Instance.ApplyVerdict(canonicalId, ChannelStatus.REVIEW, failResult.Reason, 0, username, persist: false);
                    return failResult;
                }

                var responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                // 4. Parse response with anti-poisoning & thinking-tag elimination
                var result = ParseInspectionResponse(responseBody);
                result.ReviewedBy = PuregramConfig.Instance.PreferredProvider;
                result.ScannedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                var finalStatus = result.ResolveStatus();

                // 5. Publish to Cloudflare D1
                await CloudflareDriver.Instance.PublishScanResultAsync(result, canonicalId, username, ct).ConfigureAwait(false);

                // 6. Update local memory cache and persistent storage
                ContentGuardManager.Instance.ApplyVerdict(canonicalId, finalStatus, result.Reason, result.Confidence, username, persist: true);

                return result;
            }
            catch (OperationCanceledException)
            {
                var cancelReason = ct.IsCancellationRequested
                    ? "تم إلغاء عملية الفحص من قبل المستخدم."
                    : "انتهت مهلة الاتصال بخادم الفحص (Timeout).";
                ContentGuardManager.Instance.ApplyVerdict(canonicalId, ChannelStatus.REVIEW, cancelReason, 0, username, persist: false);
                if (ct.IsCancellationRequested)
                {
                    throw;
                }
                return ChannelScanResult.CreateError(cancelReason);
            }
            catch (Exception ex)
            {
                var errorResult = ChannelScanResult.CreateError(ex.Message);
                ContentGuardManager.Instance.ApplyVerdict(canonicalId, ChannelStatus.REVIEW, errorResult.Reason, 0, username, persist: false);
                return errorResult;
            }
        }

        private static ChannelScanResult ParseInspectionResponse(string rawResponse)
        {
            if (string.IsNullOrWhiteSpace(rawResponse))
            {
                return ChannelScanResult.CreateError("استجابة الفحص فارغة");
            }

            // Check Google Gemini safety block overrides
            if (rawResponse.IndexOf("SAFETY", StringComparison.OrdinalIgnoreCase) >= 0 &&
                rawResponse.IndexOf("blockReason", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new ChannelScanResult
                {
                    ShouldBan = true,
                    Confidence = 100,
                    Reason = "حجب صلب: فلتر المحتوى الحساس لمنصة الذكاء الاصطناعي أوقف التحليل.",
                    ReviewedBy = "Safety-Filter",
                    Details = "تم تأكيد الحظر بناءً على اعتراض فلاتر الأمان المركزية للمحتوى غير اللائق."
                };
            }

            // Strip thinking tags (<think>...</think>)
            var cleaned = _thinkTagRegex.Replace(rawResponse, string.Empty).Trim();

            // Strip markdown code fences
            cleaned = _codeFenceRegex.Replace(cleaned, string.Empty).Trim();

            // Extract substring between first '{' and last '}'
            var firstBrace = cleaned.IndexOf('{');
            var lastBrace = cleaned.LastIndexOf('}');
            if (firstBrace >= 0 && lastBrace > firstBrace)
            {
                cleaned = cleaned.Substring(firstBrace, lastBrace - firstBrace + 1);
            }

            try
            {
                using var doc = JsonDocument.Parse(cleaned);
                var root = doc.RootElement;

                var shouldBan = root.TryGetProperty("shouldBan", out var sb) && sb.GetBoolean();
                var reason = root.TryGetProperty("reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                var confidence = root.TryGetProperty("confidence", out var c) && c.TryGetInt32(out var ci) ? ci : 0;
                var details = root.TryGetProperty("details", out var d) ? d.GetString() ?? string.Empty : string.Empty;

                var detectedContent = new List<string>();
                if (root.TryGetProperty("detectedContent", out var dc) && dc.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in dc.EnumerateArray())
                    {
                        var str = item.GetString();
                        if (!string.IsNullOrWhiteSpace(str))
                        {
                            detectedContent.Add(str);
                        }
                    }
                }

                return new ChannelScanResult
                {
                    ShouldBan = shouldBan,
                    Reason = reason,
                    Confidence = confidence,
                    Details = details,
                    DetectedContent = detectedContent
                };
            }
            catch (Exception ex)
            {
                return ChannelScanResult.CreateError($"تعذر تحليل استجابة JSON: {ex.Message}");
            }
        }
    }
}
