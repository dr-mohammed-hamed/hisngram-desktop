//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;

namespace Telegram.PureGram.Models
{
    /// <summary>
    /// Represents the 5 operational states of a Telegram entity (Channel, Group, Bot)
    /// within the PureGram Content Guard state machine.
    /// Strictly aligned with Puregram Android Blueprint.
    /// </summary>
    public enum ChannelStatus
    {
        /// <summary>
        /// Entity has never been inspected or its record is unavailable.
        /// Fail-Closed: Access is strictly locked.
        /// </summary>
        UNKNOWN = 0,

        /// <summary>
        /// A live query or AI scan is currently in-flight.
        /// Fail-Closed: Access is locked while coalescing concurrent requests.
        /// </summary>
        SYNCING = 1,

        /// <summary>
        /// Entity is verified clean and safe by AI or Cloudflare D1.
        /// Open: Chat, media, and messages are permitted.
        /// </summary>
        ALLOWED = 2,

        /// <summary>
        /// Entity is explicitly prohibited due to confirmed violations or AI ban verdict (>= 80% confidence).
        /// Fail-Closed: Access is completely locked; media downloads abort immediately.
        /// </summary>
        BLOCKED = 3,

        /// <summary>
        /// Grey-zone state (suspicious keywords, low AI confidence, or unverified clean claim).
        /// Fail-Closed: Access is locked with golden review UI enabling manual AI rescan.
        /// </summary>
        REVIEW = 4
    }

    /// <summary>
    /// Utility methods for ChannelStatus serialization and parsing.
    /// </summary>
    public static class ChannelStatusExtensions
    {
        public static string ToApiString(this ChannelStatus status) => status switch
        {
            ChannelStatus.ALLOWED => "allowed",
            ChannelStatus.BLOCKED => "blocked",
            ChannelStatus.REVIEW => "review",
            ChannelStatus.SYNCING => "syncing",
            _ => "unknown"
        };

        public static ChannelStatus FromApiString(string? statusStr)
        {
            if (string.IsNullOrWhiteSpace(statusStr))
            {
                return ChannelStatus.UNKNOWN;
            }

            return statusStr.Trim().ToLowerInvariant() switch
            {
                "allowed" => ChannelStatus.ALLOWED,
                "blocked" => ChannelStatus.BLOCKED,
                "review" => ChannelStatus.REVIEW,
                "syncing" => ChannelStatus.SYNCING,
                _ => ChannelStatus.UNKNOWN
            };
        }

        public static bool IsOpen(this ChannelStatus status) => status == ChannelStatus.ALLOWED;

        public static bool IsLocked(this ChannelStatus status) => !status.IsOpen();
    }
}
