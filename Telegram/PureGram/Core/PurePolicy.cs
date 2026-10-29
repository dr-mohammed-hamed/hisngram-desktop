//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

namespace Telegram.PureGram.Core
{
    /// <summary>
    /// Central policy engine and configuration flags for PureGram Desktop.
    /// Governs content safety, search restriction, and channel quarantine.
    /// </summary>
    public static class PurePolicy
    {
        /// <summary>
        /// When true, all global, public, and server-side searches across Telegram servers
        /// are completely intercepted and blocked. Search operates strictly over local user data.
        /// </summary>
        public static bool IsGlobalSearchBlocked { get; set; } = true;

        /// <summary>
        /// When true, channel quarantine and pre-inspection gate is active.
        /// </summary>
        public static bool IsChannelQuarantineActive { get; set; } = true;

        /// <summary>
        /// When true, all inline bots, inline query results, and inline switch requests
        /// are completely intercepted and blocked across the entire application.
        /// </summary>
        public static bool IsInlineBotsBlocked { get; set; } = true;

        /// <summary>
        /// When true, the entire Stories feature is permanently disabled across the
        /// application: no viewing, posting, interacting, linking or statistics.
        /// Stories bypass all content review, so they are blocked at the protocol
        /// gate and every user interface entry point.
        /// </summary>
        public static bool IsStoriesBlocked { get; set; } = true;

        /// <summary>
        /// When true, all Telegram Mini Apps (WebApps) and games are completely intercepted
        /// and suppressed to prevent unmonitored browser surfaces, games, and gambling vectors.
        /// </summary>
        public static bool IsMiniAppsBlocked { get; set; } = true;
    }
}
