//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using Telegram.PureGram.Core;
using Telegram.PureGram.Gates;
using Telegram.Td.Api;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// PuregramSearchGate suppresses global server searches, public post discovery,
    /// inline bot result generation, and Mini App (WebApp) RPCs.
    /// Operates at the protocol choke-point in ClientService.Send/SendAsync.
    /// Strictly aligned with PuregramSearchGate in Puregram Android Blueprint.
    /// </summary>
    public static class PuregramSearchGate
    {
        /// <summary>
        /// Checks if a TDLib function must be blocked according to PureGram security policy.
        /// Whitelists local in-chat searches (SearchChatMessages, SearchChats).
        /// </summary>
        public static bool ShouldBlock(Function? function)
        {
            if (function == null)
            {
                return false;
            }

            // Stories gate delegation
            if (PureStoriesGate.ShouldBlock(function))
            {
                return true;
            }

            // Global search suppression
            if (PurePolicy.IsGlobalSearchBlocked)
            {
                if (function is SearchPublicChats
                    or SearchChatsOnServer
                    or SearchPublicPosts
                    or GetPublicPostSearchLimits
                    or SearchHashtags
                    or GetRecommendedChats
                    or GetTopChats)
                {
                    return true;
                }
            }

            // Inline bots suppression
            if (PurePolicy.IsInlineBotsBlocked)
            {
                if (function is GetInlineQueryResults
                    or SendInlineQueryResultMessage
                    or AddQuickReplyShortcutInlineQueryResultMessage)
                {
                    return true;
                }
            }

            // Mini Apps (WebApps) suppression
            if (PurePolicy.IsMiniAppsBlocked)
            {
                if (function is OpenWebApp
                    or GetWebAppUrl
                    or GetMainWebApp
                    or GetGrossingWebAppBots)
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
            if (PureStoriesGate.ShouldBlock(function))
            {
                return PureStoriesGate.GetEmptyResult(function);
            }

            return function switch
            {
                SearchPublicChats => new Chats(0, Array.Empty<long>()),
                SearchChatsOnServer => new Chats(0, Array.Empty<long>()),
                GetRecommendedChats => new Chats(0, Array.Empty<long>()),
                GetTopChats => new Chats(0, Array.Empty<long>()),
                SearchPublicPosts => new FoundPublicPosts(Array.Empty<Message>(), string.Empty, new PublicPostSearchLimits(0, 0, 0, 0L, false), false),
                GetPublicPostSearchLimits => new PublicPostSearchLimits(0, 0, 0, 0L, false),
                SearchHashtags => new Hashtags(Array.Empty<string>()),
                GetInlineQueryResults => new InlineQueryResults(0L, null, Array.Empty<InlineQueryResult>(), string.Empty),
                SendInlineQueryResultMessage => new Message(),
                AddQuickReplyShortcutInlineQueryResultMessage => new QuickReplyMessage(),
                OpenWebApp => new Error(400, "MINI_APPS_DISABLED"),
                GetWebAppUrl => new Error(400, "MINI_APPS_DISABLED"),
                GetMainWebApp => new Error(400, "MINI_APPS_DISABLED"),
                GetGrossingWebAppBots => new FoundUsers(Array.Empty<long>(), string.Empty),
                _ => new Error(400, "Blocked by PureGram policy")
            };
        }
    }
}
