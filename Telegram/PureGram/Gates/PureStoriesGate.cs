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
    /// PureStoriesGate intercepts and blocks every TDLib stories request in the application:
    /// list loading, viewing, posting, interactions, reactions, albums, stealth mode,
    /// live stories and statistics. Stories bypass all content review, so the whole
    /// feature is disabled by policy. Operates at the protocol choke point in
    /// ClientService through PureSearchGate.
    /// </summary>
    public static class PureStoriesGate
    {
        /// <summary>
        /// Checks if the given TDLib function belongs to the stories feature and must be
        /// blocked according to PureGram policy.
        /// </summary>
        public static bool ShouldBlock(Function function)
        {
            if (function == null)
            {
                return false;
            }

            if (!PurePolicy.IsStoriesBlocked)
            {
                return false;
            }

            return function is LoadActiveStories
                or GetStory
                or GetChatActiveStories
                or OpenStory
                or CloseStory
                or CanPostStory
                or PostStory
                or EditStory
                or EditStoryCover
                or SetStoryPrivacySettings
                or ToggleStoryIsPostedToChatPage
                or DeleteStory
                or SetStoryReaction
                or GetStoryAvailableReactions
                or GetStoryInteractions
                or GetChatStoryInteractions
                or GetStoryPublicForwards
                or SearchPublicStoriesByTag
                or GetStoryNotificationSettingsExceptions
                or SetChatActiveStoriesList
                or SetChatPinnedStories
                or ActivateStoryStealthMode
                or GetChatStoryAlbums
                or CreateStoryAlbum
                or SetStoryAlbumName
                or DeleteStoryAlbum
                or GetStoryAlbumStories
                or ReorderStoryAlbums
                or AddStoryAlbumStories
                or RemoveStoryAlbumStories
                or ReorderStoryAlbumStories
                or GetChatArchivedStories
                or GetChatPostedToChatPageStories
                or GetStoryStatistics
                or ReportStory
                or StartLiveStory
                or GetLiveStoryRtmpUrl
                or ReplaceLiveStoryRtmpUrl
                or JoinLiveStory
                or GetLiveStoryStreamer
                or SetLiveStoryMessageSender
                or GetLiveStoryAvailableMessageSenders
                or GetLiveStoryTopDonors
                or AddPendingLiveStoryReaction
                or CommitPendingLiveStoryReactions
                or RemovePendingLiveStoryReactions
                or AddBotMediaPreview
                or EditBotMediaPreview;
                // editBusinessStory/deleteBusinessStory are for bots only and have no C# binding
                // in this TDLib layer, so this client can never send them.
        }

        /// <summary>
        /// Synthesizes a valid, type-safe TDLib response so callers fail closed.
        /// Ok-returning functions receive Ok; data functions receive an Error that every
        /// existing call site already handles through error branches. LoadActiveStories
        /// receives error code 404 because the story list treats it as the end-of-list
        /// signal, so incremental loading terminates cleanly instead of looping on
        /// empty results.
        /// </summary>
        public static Object GetEmptyResult(Function function)
        {
            return function switch
            {
                LoadActiveStories => new Error(404, "Stories are disabled in this build"),
                OpenStory or CloseStory or EditStory or EditStoryCover
                    or SetStoryPrivacySettings or ToggleStoryIsPostedToChatPage
                    or DeleteStory or SetStoryReaction or SetChatActiveStoriesList
                    or SetChatPinnedStories or ActivateStoryStealthMode
                    or DeleteStoryAlbum or ReorderStoryAlbums
                    or SetLiveStoryMessageSender
                    or AddPendingLiveStoryReaction or CommitPendingLiveStoryReactions
                    or RemovePendingLiveStoryReactions => new Ok(),
                _ => new Error(400, "Stories are disabled in this build")
            };
        }
    }
}
