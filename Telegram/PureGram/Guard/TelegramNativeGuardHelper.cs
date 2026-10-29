//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Text.RegularExpressions;
using Telegram.PureGram.Config;
using Telegram.PureGram.Models;
using Telegram.Td.Api;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// Tier 1: Instant Local Fast-Path inspection engine (0 ms).
    /// Detects native Telegram scam/fake flags, native adult restriction reasons,
    /// and curated Arabic/Latin suspicious keywords without network latency.
    /// Strictly aligned with TelegramNativeGuardHelper in Puregram Android Blueprint.
    /// </summary>
    public static class TelegramNativeGuardHelper
    {
        // Word-boundary regex preventing false positives on tokens like "xxxxl"
        private static readonly Regex _latinRegex = new(
            @"\b(porn|porno|pornhub|xxx|nsfw|hentai)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly string[] _arabicTokens = new[]
        {
            "اباحي",
            "إباحي",
            "أباحي",
            "سكس"
        };

        /// <summary>
        /// Evaluates native Telegram verification flags and platform restriction reasons.
        /// Returns a high-confidence (100%) ban result if confirmed adult/scam/fake.
        /// </summary>
        public static bool IsNativeViolation(Chat? chat, User? user, Supergroup? supergroup, string? restrictionReason, out ChannelScanResult result)
        {
            result = null!;

            // 1. Check native Scam / Fake flags
            if (user?.VerificationStatus?.IsScam == true || user?.VerificationStatus?.IsFake == true)
            {
                result = BuildNativeViolationResult("حساب مصنف كاحتيال أو تزييف رسمي لدى تيليجرام");
                return true;
            }

            if (supergroup?.VerificationStatus?.IsScam == true || supergroup?.VerificationStatus?.IsFake == true)
            {
                result = BuildNativeViolationResult("قناة أو مجموعة مصنفة كاحتيال أو تزييف رسمي لدى تيليجرام");
                return true;
            }

            // 2. Check native restriction reasons (explicitly excluding copyright / local-laws)
            if (!string.IsNullOrWhiteSpace(restrictionReason))
            {
                var lower = restrictionReason.ToLowerInvariant();
                if (!lower.Contains("copyright") && !lower.Contains("local-laws"))
                {
                    if (lower.Contains("sensitive") || lower.Contains("porn") ||
                        lower.Contains("porno") || lower.Contains("nsfw") ||
                        lower.Contains("adult"))
                    {
                        result = BuildNativeViolationResult($"تقييد رسمي من تيليجرام لمحتوى حساس: {restrictionReason}");
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Evaluates channel title and public username against curated heuristic keyword patterns.
        /// Returns a fail-closed REVIEW result (60% confidence) enabling user to trigger AI rescan.
        /// </summary>
        public static bool IsKeywordSuspicious(string? title, string? username, out ChannelScanResult result)
        {
            result = null!;
            var text = $"{title} {username}";

            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            // Check Latin regex with word boundaries
            var latinMatch = _latinRegex.Match(text);
            if (latinMatch.Success)
            {
                result = BuildKeywordReviewResult($"تم رصد كلمة مشبوهة في العنوان أو المعرف: {latinMatch.Value}");
                return true;
            }

            // Check Arabic tokens
            foreach (var token in _arabicTokens)
            {
                if (text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result = BuildKeywordReviewResult($"تم رصد كلمة مشبوهة باللغة العربية: {token}");
                    return true;
                }
            }

            return false;
        }

        private static ChannelScanResult BuildNativeViolationResult(string reason) => new()
        {
            ShouldBan = true,
            Confidence = 100,
            Reason = reason,
            ReviewedBy = "Telegram-Native",
            ScannedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Details = "تم الحظر فورياً بناءً على القيود والتقييمات الرسمية لمنصة تيليجرام."
        };

        private static ChannelScanResult BuildKeywordReviewResult(string reason) => new()
        {
            ShouldBan = true,
            Confidence = PuregramConstants.KEYWORD_REVIEW_CONFIDENCE, // 60% -> Routes to REVIEW
            Reason = reason,
            ReviewedBy = "Puregram-Heuristic",
            ScannedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Details = "تم قفل القناة كمنطقة رمادية للاستيثاق نظراً لاشتباه الكلمات في الاسم أو المعرف."
        };
    }
}
