//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Encapsulates the harvested metadata, text history, and visual sample of a Channel or Bot
    /// prepared for submission to the AI inspection endpoint (/inspect).
    /// </summary>
    public sealed class AIHarvestContext
    {
        [JsonPropertyName("channelId")]
        public string ChannelId { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("username")]
        public string Username { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("preferredProvider")]
        public string PreferredProvider { get; set; } = "Auto-Gateway";

        [JsonPropertyName("preferredModel")]
        public string PreferredModel { get; set; } = "qwen/qwen3.8-27b";

        [JsonPropertyName("messages")]
        public List<string> Messages { get; set; } = new();

        [JsonPropertyName("imageBase64")]
        public string? ImageBase64 { get; set; }

        [JsonPropertyName("imageMimeType")]
        public string? ImageMimeType { get; set; }
    }
}
