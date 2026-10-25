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
            if (function == null)
            {
                return false;
            }

            // PureGram: stories disabled by policy — delegated to the dedicated stories gate
            if (PureStoriesGate.ShouldBlock(function))
            {
                return true;
            }

            if (PurePolicy.IsGlobalSearchBlocked)
            {
                if (function is SearchPublicChats
                    or SearchChatsOnServer
                    or SearchPublicPosts
                    or GetPublicPostSearchLimits
                    or SearchHashtags
                    or GetRecommendedChats)
                {
                    return true;
                }
            }

            if (PurePolicy.IsInlineBotsBlocked)
            {
                if (function is GetInlineQueryResults
                    or SendInlineQueryResultMessage
                    or AddQuickReplyShortcutInlineQueryResultMessage)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Synthesizes a valid, empty, type-safe TDLib response to gracefully satisfy callers
        /// without network calls, UI freezes, or stuck loading skeletons.
        /// </summary>
        public static Object GetEmptyResult(Function function)
        {
            // PureGram: stories disabled by policy — stories functions resolve through the stories gate
            if (PureStoriesGate.ShouldBlock(function))
            {
                return PureStoriesGate.GetEmptyResult(function);
            }

            return function switch
            {
                SearchPublicChats => new Chats(0, Array.Empty<long>()),
                SearchChatsOnServer => new Chats(0, Array.Empty<long>()),
                GetRecommendedChats => new Chats(0, Array.Empty<long>()),
                SearchPublicPosts => new FoundPublicPosts(Array.Empty<Message>(), string.Empty, new PublicPostSearchLimits(0, 0, 0, 0L, false), false),
                GetPublicPostSearchLimits => new PublicPostSearchLimits(0, 0, 0, 0L, false),
                SearchHashtags => new Hashtags(Array.Empty<string>()),
                GetInlineQueryResults => new InlineQueryResults(0L, null, Array.Empty<InlineQueryResult>(), string.Empty),
                SendInlineQueryResultMessage => new Message(),
                AddQuickReplyShortcutInlineQueryResultMessage => new QuickReplyMessage(),
                _ => new Error(400, "Blocked by PureGram policy")
            };
        }
    }
}
