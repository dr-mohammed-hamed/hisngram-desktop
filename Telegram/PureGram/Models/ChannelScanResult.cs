//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Telegram.PureGram.Config;

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Encapsulates the complete result of an AI inspection or heuristic analysis.
    /// Implements strict Anti-Poisoning validation logic matching Puregram Android Blueprint.
    /// </summary>
    public sealed class ChannelScanResult
    {
        [JsonPropertyName("shouldBan")]
        public bool ShouldBan { get; set; }

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;

        [JsonPropertyName("confidence")]
        public int Confidence { get; set; }

        [JsonPropertyName("details")]
        public string Details { get; set; } = string.Empty;

        [JsonPropertyName("detectedContent")]
        public List<string> DetectedContent { get; set; } = new();

        [JsonPropertyName("reviewedBy")]
        public string ReviewedBy { get; set; } = "PureGram-AI";

        [JsonPropertyName("scannedAt")]
        public long ScannedAt { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        [JsonIgnore]
        public bool HasError { get; set; }

        [JsonIgnore]
        public string ErrorMessage { get; set; } = string.Empty;

        /// <summary>
        /// Anti-Poisoning Clean-Side Floor Rule:
        /// Any scan claiming clean (!shouldBan) but having confidence below 50%
        /// or an empty justification string is considered unverified.
        /// </summary>
        [JsonIgnore]
        public bool IsUnverified => !HasError && !ShouldBan
            && (Confidence < PuregramConstants.MIN_CLEAN_CONFIDENCE || string.IsNullOrWhiteSpace(Reason));

        /// <summary>
        /// Checks if a ban recommendation falls in the low-confidence grey zone (< 80%).
        /// </summary>
        [JsonIgnore]
        public bool IsReview => ShouldBan && Confidence < PuregramConstants.BAN_CONFIDENCE_THRESHOLD;

        /// <summary>
        /// Identifies any result that must fail-closed into REVIEW state rather than ALLOWED.
        /// </summary>
        [JsonIgnore]
        public bool IsFailClosedReview => IsReview || IsUnverified;

        /// <summary>
        /// Resolves the concrete ChannelStatus according to Puregram security policy.
        /// </summary>
        public ChannelStatus ResolveStatus()
        {
            if (HasError)
            {
                return ChannelStatus.REVIEW;
            }

            if (ShouldBan && Confidence >= PuregramConstants.BAN_CONFIDENCE_THRESHOLD)
            {
                return ChannelStatus.BLOCKED;
            }

            if (IsFailClosedReview)
            {
                return ChannelStatus.REVIEW;
            }

            if (!ShouldBan && Confidence >= PuregramConstants.MIN_CLEAN_CONFIDENCE)
            {
                return ChannelStatus.ALLOWED;
            }

            return ChannelStatus.REVIEW;
        }

        public static ChannelScanResult CreateError(string error) => new()
        {
            HasError = true,
            ErrorMessage = error,
            ShouldBan = true,
            Confidence = 0,
            Reason = $"خطأ أثناء الفحص: {error}",
            ReviewedBy = "System-Error"
        };
    }
}
