//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Local offline cache entry for persisted peer verdicts under DPAPI/HMAC protection.
    /// </summary>
    public sealed class CachedPeerEntry
    {
        public long Id { get; set; }
        public int Status { get; set; }
        public string Reason { get; set; } = string.Empty;
        public int Confidence { get; set; }
        public long Timestamp { get; set; }
        public string Username { get; set; } = string.Empty;
    }
}
