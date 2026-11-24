//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using Telegram.PureGram.Models;
using Telegram.Td.Api;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// Tier 1: Instant Local Fast-Path inspection engine (0 ms).
    /// Detects native Telegram scam/fake flags and native adult restriction reasons
    /// without network latency.
    /// </summary>
    public static class TelegramNativeGuardHelper
    {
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

        private static ChannelScanResult BuildNativeViolationResult(string reason) => new()
        {
            ShouldBan = true,
            Confidence = 100,
            Reason = reason,
            ReviewedBy = "Telegram-Native",
            ScannedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Details = "تم الحظر فورياً بناءً على القيود والتقييمات الرسمية لمنصة تيليجرام."
        };
    }
}
