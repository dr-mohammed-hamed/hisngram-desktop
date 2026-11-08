//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Concurrent;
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
    /// Incorporates direct failover to Google Gemini 2.5 Flash if Cloudflare Gateway is unavailable.
    /// Strictly aligned with AIChannelAnalyzer in Puregram Android Blueprint.
    /// </summary>
    public static class AIChannelAnalyzer
    {
        private static readonly Regex _thinkTagRegex = new(@"(?s)<think>.*?</think>", RegexOptions.Compiled);
        private static readonly Regex _codeFenceRegex = new(@"```(json)?|```", RegexOptions.Compiled);
        private static readonly ConcurrentDictionary<long, Task<ChannelScanResult>> _inFlightScans = new();

        /// <summary>
        /// Executes an end-to-end AI inspection for a channel or bot.
        /// Deduplicates concurrent in-flight requests for the same canonical ID.
        /// </summary>
        public static Task<ChannelScanResult> InspectAsync(IClientService clientService, long canonicalId, string? username = null, CancellationToken ct = default)
        {
            if (canonicalId == 0)
            {
                return Task.FromResult(ChannelScanResult.CreateError("معرف الكيان غير صالح"));
            }

            return _inFlightScans.GetOrAdd(canonicalId, id => InspectInternalAsync(clientService, id, username, ct));
        }

        private static async Task<ChannelScanResult> InspectInternalAsync(IClientService clientService, long canonicalId, string? username, CancellationToken ct)
        {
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

                ChannelScanResult? result = null;
                string? lastCloudflareError = null;
                string? lastGeminiError = null;

                // 3. Dispatch to Cloudflare Guard Gateway /inspect
                try
                {
                    var baseUrl = PuregramConfig.Instance.CloudflareUrl;
                    var url = $"{baseUrl}/inspect";

                    var jsonPayload = JsonSerializer.Serialize(context, PureGramJsonContext.Default.AIHarvestContext);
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
                    if (response.IsSuccessStatusCode)
                    {
                        var responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        result = ParseInspectionResponse(responseBody);
                        if (result.HasError)
                        {
                            lastCloudflareError = result.ErrorMessage;
                            result = null; // Trigger fallback
                        }
                        else
                        {
                            result.ReviewedBy = PuregramConfig.Instance.PreferredProvider;
                        }
                    }
                    else
                    {
                        lastCloudflareError = $"HTTP {(int)response.StatusCode}";
                        Telegram.Logger.Warning($"[AIChannelAnalyzer] Cloudflare /inspect returned HTTP {response.StatusCode} for {canonicalId}. Invoking Gemini direct fallback...");
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastCloudflareError = ex.Message;
                    Telegram.Logger.Error($"[AIChannelAnalyzer] Cloudflare inspection failed for {canonicalId}: {ex.Message}. Invoking Gemini direct fallback...", ex);
                }

                // 4. Secondary Inference Fallback: Google Gemini 2.5 Flash direct API
                if (result == null && !ct.IsCancellationRequested && !string.IsNullOrWhiteSpace(Constants.GeminiApiKey))
                {
                    var (geminiResult, geminiError) = await InspectViaGeminiDirectAsync(context, ct).ConfigureAwait(false);
                    result = geminiResult;
                    lastGeminiError = geminiError;
                }

                if (result == null || result.HasError)
                {
                    var detailsBuilder = new StringBuilder();
                    if (!string.IsNullOrWhiteSpace(lastCloudflareError))
                    {
                        detailsBuilder.Append($"خادم الحماية ({lastCloudflareError})");
                    }
                    if (!string.IsNullOrWhiteSpace(lastGeminiError))
                    {
                        if (detailsBuilder.Length > 0)
                        {
                            detailsBuilder.Append(" | ");
                        }
                        detailsBuilder.Append($"فحص الطوارئ ({lastGeminiError})");
                    }

                    var technicalDetails = detailsBuilder.ToString();
                    var failReason = !string.IsNullOrWhiteSpace(technicalDetails)
                        ? $"تعذر إكمال الفحص ({technicalDetails})"
                        : (result?.ErrorMessage ?? "تعذر استلام نتيجة فحص صالحة من محركات الذكاء الاصطناعي.");

                    var failResult = ChannelScanResult.CreateError(failReason);
                    failResult.Details = technicalDetails;
                    ContentGuardManager.Instance.ApplyVerdict(canonicalId, ChannelStatus.REVIEW, failResult.Reason, 0, username, persist: false);
                    return failResult;
                }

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
            finally
            {
                _inFlightScans.TryRemove(canonicalId, out _);
            }
        }

        private static async Task<(ChannelScanResult? Result, string? Error)> InspectViaGeminiDirectAsync(AIHarvestContext context, CancellationToken ct)
        {
            try
            {
                var apiKey = Constants.GeminiApiKey;
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    return (null, "مفتاح Gemini غير متوفر");
                }

                var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={apiKey}";

                var promptBuilder = new StringBuilder();
                promptBuilder.AppendLine(PuregramConstants.DEFAULT_SYSTEM_INSTRUCTION);
                promptBuilder.AppendLine();
                promptBuilder.AppendLine("معلومات الكيان المطلوب تحليله بدقة:");
                if (!string.IsNullOrWhiteSpace(context.Title))
                {
                    promptBuilder.AppendLine($"العنوان: {context.Title}");
                }
                if (!string.IsNullOrWhiteSpace(context.Username))
                {
                    promptBuilder.AppendLine($"المعرف: @{context.Username}");
                }
                if (!string.IsNullOrWhiteSpace(context.Description))
                {
                    promptBuilder.AppendLine("الوصف والبيانات:");
                    promptBuilder.AppendLine(context.Description);
                }
                if (context.Messages != null && context.Messages.Count > 0)
                {
                    promptBuilder.AppendLine("عينات من آخر الرسائل المنشورة:");
                    for (int i = 0; i < context.Messages.Count; i++)
                    {
                        promptBuilder.AppendLine($"{i + 1}. {context.Messages[i]}");
                    }
                }

                var partsList = new List<GeminiPart>
                {
                    new GeminiPart { Text = promptBuilder.ToString() }
                };

                if (!string.IsNullOrWhiteSpace(context.ImageBase64))
                {
                    partsList.Add(new GeminiPart
                    {
                        InlineData = new GeminiInlineData
                        {
                            MimeType = !string.IsNullOrWhiteSpace(context.ImageMimeType) ? context.ImageMimeType : "image/jpeg",
                            Data = context.ImageBase64
                        }
                    });
                }

                var requestPayload = new GeminiGenerateRequest
                {
                    Contents = new List<GeminiContent>
                    {
                        new GeminiContent { Parts = partsList }
                    },
                    GenerationConfig = new GeminiGenerationConfig
                    {
                        ResponseMimeType = "application/json"
                    }
                };

                var json = JsonSerializer.Serialize(requestPayload, PureGramJsonContext.Default.GeminiGenerateRequest);
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };

                using var response = await SharedCloudHttp.Client.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    var statusCode = (int)response.StatusCode;
                    Telegram.Logger.Error($"[AIChannelAnalyzer] Gemini direct inference returned HTTP {statusCode}");
                    return (null, $"HTTP {statusCode}");
                }

                var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(responseString);
                if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                    candidates.ValueKind == JsonValueKind.Array &&
                    candidates.GetArrayLength() > 0)
                {
                    var firstCandidate = candidates[0];
                    if (firstCandidate.TryGetProperty("content", out var contentElem) &&
                        contentElem.TryGetProperty("parts", out var partsElem) &&
                        partsElem.ValueKind == JsonValueKind.Array &&
                        partsElem.GetArrayLength() > 0)
                    {
                        var text = partsElem[0].TryGetProperty("text", out var textProp) ? textProp.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            var parsed = ParseInspectionResponse(text);
                            if (!parsed.HasError)
                            {
                                parsed.ReviewedBy = "Gemini-2.5-Flash";
                                return (parsed, null);
                            }
                            return (null, parsed.ErrorMessage);
                        }
                    }
                }

                return (null, "استجابة فحص غير صالحة");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Telegram.Logger.Error($"[AIChannelAnalyzer] Gemini direct fallback failed: {ex.Message}", ex);
                return (null, ex.Message);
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

                // Handle Cloudflare Worker response wrapping inside "verdict": { ... }
                if (root.TryGetProperty("verdict", out var verdictObj) && verdictObj.ValueKind == JsonValueKind.Object)
                {
                    root = verdictObj;
                }

                var shouldBan = root.TryGetProperty("shouldBan", out var sb) && sb.GetBoolean();
                var reason = root.TryGetProperty("reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                var confidence = 0;
                if (root.TryGetProperty("confidence", out var c))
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
