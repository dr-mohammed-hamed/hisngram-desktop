//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System.Text.Json.Serialization;

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Strongly-typed payload for publishing scan verdicts to Cloudflare D1 (POST /channels).
    /// Fully compliant with NativeAOT / trimming source generators.
    /// </summary>
    public sealed class CloudflarePublishPayload
    {
        [JsonPropertyName("channel_id")]
        public long ChannelId { get; set; }

        [JsonPropertyName("username")]
        public string Username { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;

        [JsonPropertyName("ban_reason")]
        public string BanReason { get; set; } = string.Empty;

        [JsonPropertyName("confidence_score")]
        public int ConfidenceScore { get; set; }

        [JsonPropertyName("evidence_summary")]
        public string EvidenceSummary { get; set; } = string.Empty;

        [JsonPropertyName("reviewed_by")]
        public string ReviewedBy { get; set; } = "PureGram-Desktop";

        [JsonPropertyName("updated_at")]
        public long UpdatedAt { get; set; }
    }
}
