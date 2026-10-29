//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System;

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Decision outcome returned by ChannelAccessGate and ContentGuardManager.
    /// Provides strongly-typed status and helper properties for UI gating and live-ejection.
    /// </summary>
    public sealed class GateVerdict
    {
        public long CanonicalId { get; set; }
        public ChannelStatus Status { get; set; }
        public string Reason { get; set; } = string.Empty;
        public int Confidence { get; set; }
        public string ReviewedBy { get; set; } = string.Empty;
        public long Timestamp { get; set; }

        public bool IsOpen => Status == ChannelStatus.ALLOWED;
        public bool IsLocked => !IsOpen;
        public bool IsBlocked => Status == ChannelStatus.BLOCKED;
        public bool IsReview => Status == ChannelStatus.REVIEW;
        public bool IsSyncing => Status == ChannelStatus.SYNCING;
        public bool IsUnknown => Status == ChannelStatus.UNKNOWN;

        public static GateVerdict Allow(long canonicalId, string reason = "مفحوص ومصرح به") => new()
        {
            CanonicalId = canonicalId,
            Status = ChannelStatus.ALLOWED,
            Reason = reason,
            Confidence = 100,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        public static GateVerdict Block(long canonicalId, string reason, int confidence = 100, string reviewedBy = "PureGram") => new()
        {
            CanonicalId = canonicalId,
            Status = ChannelStatus.BLOCKED,
            Reason = reason,
            Confidence = confidence,
            ReviewedBy = reviewedBy,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        public static GateVerdict Review(long canonicalId, string reason, int confidence = 60, string reviewedBy = "PureGram") => new()
        {
            CanonicalId = canonicalId,
            Status = ChannelStatus.REVIEW,
            Reason = reason,
            Confidence = confidence,
            ReviewedBy = reviewedBy,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        public static GateVerdict Syncing(long canonicalId) => new()
        {
            CanonicalId = canonicalId,
            Status = ChannelStatus.SYNCING,
            Reason = "جاري التحقق من السحابة...",
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        public static GateVerdict Unknown(long canonicalId) => new()
        {
            CanonicalId = canonicalId,
            Status = ChannelStatus.UNKNOWN,
            Reason = "قناة غير مفحوصة",
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
    }
}
