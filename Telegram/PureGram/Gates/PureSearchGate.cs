//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

using System;
using Telegram.PureGram.Core;
using Telegram.Td.Api;

namespace Telegram.PureGram.Gates
{
    /// <summary>
    /// PureSearchGate intercepts and blocks server-side and global search requests,
    /// enforcing that all searches remain restricted strictly to the user's personal data.
    /// Operates at the protocol choke point in ClientService.
    /// </summary>
    public static class PureSearchGate
    {
        /// <summary>
        /// Checks if the given TDLib function represents a global, server-side, or public search
        /// that must be blocked according to PureGram policy.
        /// </summary>
        public static bool ShouldBlock(Function function)
        {
            if (!PurePolicy.IsGlobalSearchBlocked || function == null)
            {
                return false;
            }

            return function is SearchPublicChats
                or SearchChatsOnServer
                or SearchPublicPosts
                or GetPublicPostSearchLimits
                or SearchHashtags
                or GetRecommendedChats;
        }

        /// <summary>
        /// Synthesizes a valid, empty, type-safe TDLib response to gracefully satisfy callers
        /// without network calls, UI freezes, or stuck loading skeletons.
        /// </summary>
        public static Object GetEmptyResult(Function function)
        {
            return function switch
            {
                SearchPublicChats => new Chats(0, Array.Empty<long>()),
                SearchChatsOnServer => new Chats(0, Array.Empty<long>()),
                GetRecommendedChats => new Chats(0, Array.Empty<long>()),
                SearchPublicPosts => new FoundPublicPosts(Array.Empty<Message>(), string.Empty, new PublicPostSearchLimits(0, 0, 0, 0L, false), false),
                GetPublicPostSearchLimits => new PublicPostSearchLimits(0, 0, 0, 0L, false),
                SearchHashtags => new Hashtags(Array.Empty<string>()),
                _ => new Chats(0, Array.Empty<long>())
            };
        }
    }
}
