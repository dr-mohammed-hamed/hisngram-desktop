//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Telegram.PureGram.Cloud;
using Telegram.PureGram.Models;

namespace Telegram.PureGram.Config
{
    /// <summary>
    /// Compile-time source generated JSON serializer context for PureGram Desktop.
    /// Eliminates reflection at runtime and guarantees 100% NativeAOT / trimming compatibility.
    /// Strictly aligned with Supreme Constitution Principle III (AOT & Reflection Safety).
    /// </summary>
    [JsonSourceGenerationOptions(WriteIndented = false)]
    [JsonSerializable(typeof(AIHarvestContext))]
    [JsonSerializable(typeof(GeminiGenerateRequest))]
    [JsonSerializable(typeof(CloudflarePublishPayload))]
    [JsonSerializable(typeof(ChannelRule))]
    [JsonSerializable(typeof(List<ChannelRule>))]
    [JsonSerializable(typeof(CachedPeerEntry))]
    [JsonSerializable(typeof(List<CachedPeerEntry>))]
    [JsonSerializable(typeof(ChannelScanResult))]
    [JsonSerializable(typeof(GateVerdict))]
    public partial class PureGramJsonContext : JsonSerializerContext
    {
    }
}
