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
    /// Strongly-typed Google Gemini 2.5 Flash request payload for direct inference.
    /// Eliminates reflection and anonymous types to ensure 100% NativeAOT / trimming safety.
    /// </summary>
    public sealed class GeminiGenerateRequest
    {
        [JsonPropertyName("contents")]
        public List<GeminiContent> Contents { get; set; } = new();

        [JsonPropertyName("generationConfig")]
        public GeminiGenerationConfig? GenerationConfig { get; set; }
    }

    public sealed class GeminiContent
    {
        [JsonPropertyName("parts")]
        public List<GeminiPart> Parts { get; set; } = new();
    }

    public sealed class GeminiPart
    {
        [JsonPropertyName("text")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Text { get; set; }

        [JsonPropertyName("inline_data")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GeminiInlineData? InlineData { get; set; }
    }

    public sealed class GeminiInlineData
    {
        [JsonPropertyName("mime_type")]
        public string MimeType { get; set; } = "image/jpeg";

        [JsonPropertyName("data")]
        public string Data { get; set; } = string.Empty;
    }

    public sealed class GeminiGenerationConfig
    {
        [JsonPropertyName("responseMimeType")]
        public string ResponseMimeType { get; set; } = "application/json";
    }
}
