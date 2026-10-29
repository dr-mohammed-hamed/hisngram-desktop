//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Event broadcast through IEventAggregator when an entity's gate verdict changes.
    /// Handled by DialogViewModel to trigger in-screen Live-Eject or auto-unlock.
    /// </summary>
    public sealed class PuregramVerdictChangedEvent
    {
        public long CanonicalId { get; }
        public ChannelStatus Status { get; }

        public PuregramVerdictChangedEvent(long canonicalId, ChannelStatus status)
        {
            CanonicalId = canonicalId;
            Status = status;
        }
    }
}
