//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Text.Json.Serialization;

namespace Telegram.PureGram.Cloud
{
    /// <summary>
    /// Represents an access control rule for a Telegram channel or group,
    /// synchronized from Cloudflare D1 or resolved via live inspection.
    /// </summary>
    public sealed class ChannelRule
    {
        /// <summary>
        /// Telegram canonical channel or chat ID (e.g. -1004499058360).
        /// </summary>
        [JsonPropertyName("channel_id")]
        public long ChannelId { get; set; }

        /// <summary>
        /// Public username of the channel without '@' prefix.
        /// </summary>
        [JsonPropertyName("username")]
        public string Username { get; set; } = string.Empty;

        /// <summary>
        /// Access status: "allowed", "blocked", "review", or "unknown".
        /// </summary>
        [JsonPropertyName("status")]
        public string Status { get; set; } = "unknown";

        /// <summary>
        /// Human-readable explanation for blocking or flagging.
        /// </summary>
        [JsonPropertyName("ban_reason")]
        public string BanReason { get; set; } = string.Empty;

        /// <summary>
        /// Unix epoch timestamp in seconds of when the rule was last updated in D1.
        /// </summary>
        [JsonPropertyName("updated_at")]
        public long UpdatedAt { get; set; }

        /// <summary>
        /// Indicates whether this channel is explicitly verified and permitted.
        /// </summary>
        [JsonIgnore]
        public bool IsAllowed => string.Equals(Status, "allowed", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Indicates whether this channel is explicitly blocked.
        /// </summary>
        [JsonIgnore]
        public bool IsBlocked => string.Equals(Status, "blocked", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Indicates whether this channel is currently held in quarantine for review.
        /// </summary>
        [JsonIgnore]
        public bool IsReview => string.Equals(Status, "review", StringComparison.OrdinalIgnoreCase);
    }
}
