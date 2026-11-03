//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Common;
using Telegram.Controls;
using Telegram.Controls.Media;
using Telegram.Navigation.Services;
using Telegram.PureGram.Cloud;
using Telegram.PureGram.Controls;
using Telegram.PureGram.Core;
using Telegram.PureGram.Guard;
using Telegram.PureGram.Models;
using Telegram.PureGram.Resources;
using Telegram.Services;
using Telegram.Td.Api;

namespace Telegram.PureGram.Gates
{
    /// <summary>
    /// Represents the access control decision outcome for a Telegram chat, channel, or file.
    /// </summary>
    public enum GateDecision
    {
        /// <summary>
        /// Channel is explicitly verified and permitted for navigation and viewing.
        /// </summary>
        Allowed,

        /// <summary>
        /// Channel is explicitly blocked by PureGram security policy.
        /// </summary>
        BlockedExplicit,

        /// <summary>
        /// Channel has not been scanned or is quarantined pending review (fail-closed).
        /// </summary>
        LockedUnscanned,

        /// <summary>
        /// Channel rules cannot be verified due to offline status with no valid cache.
        /// </summary>
        LockedOffline,

        /// <summary>
        /// Channel rules are currently being synchronized with Cloudflare D1.
        /// </summary>
        Syncing
    }

    /// <summary>
    /// PureChannelAccessGate is the central choke-point gatekeeper enforcing fail-closed
    /// security policy on all channel navigations, message history queries, file downloads,
    /// and background toast notifications.
    /// </summary>
    public static class PureChannelAccessGate
    {
        private static readonly ConcurrentDictionary<int, long> _restrictedFileIds = new();


        /// <summary>
        /// Phase 2 Bridge interface for requesting on-demand channel scan from live inspectors.
        /// </summary>
        public interface IScanTriggerService
        {
            Task TriggerScanAsync(long chatId, string? username);
        }

        /// <summary>
        /// Active scanner bridge implementation (injected in Phase 2).
        /// </summary>
        public static IScanTriggerService? ScanTriggerService { get; set; }

        #region Restricted Files Registry

        /// <summary>
        /// Registers a single file ID as restricted from download, belonging to a restricted channel.
        /// </summary>
        public static void RegisterRestrictedFile(int fileId, long chatId)
        {
            if (fileId != 0)
            {
                _restrictedFileIds[fileId] = chatId;
                PuregramFileOriginTracker.RegisterFile(fileId, chatId);
            }
        }

        /// <summary>
        /// Registers a collection of file IDs as restricted from download.
        /// </summary>
        public static void RegisterRestrictedFiles(IEnumerable<int> fileIds, long chatId)
        {
            if (fileIds == null)
            {
                return;
            }

            foreach (var fileId in fileIds)
            {
                RegisterRestrictedFile(fileId, chatId);
            }
        }

        /// <summary>
        /// Checks whether the specified file ID has been restricted from download.
        /// </summary>
        public static bool IsFileRestricted(int fileId)
        {
            return fileId != 0 && (_restrictedFileIds.ContainsKey(fileId) || PuregramFileOriginTracker.IsFileBlocked(fileId, out _));
        }

        /// <summary>
        /// Clears all registered restricted file IDs.
        /// </summary>
        public static void ClearRestrictedFiles()
        {
            _restrictedFileIds.Clear();
        }

        #endregion

        private static string? TryResolveUsername(long chatId, long supergroupId = 0)
        {
            try
            {
                foreach (var session in Telegram.Services.LifetimeService.Current.Items)
                {
                    if (session.ClientService is Telegram.Services.ClientService cs)
                    {
                        if (supergroupId != 0 && cs.TryGetSupergroup(supergroupId, out var sg) && sg.HasActiveUsername(out var un))
                        {
                            return un;
                        }
                        var chat = cs.GetChat(chatId);
                        if (chat != null && cs.HasActiveUsername(chat, out var u))
                        {
                            return u;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        #region Scope Verification

        /// <summary>
        /// Returns true if the chat is a public supergroup subject to PureGram filtering.
        /// Returns false for private 1:1, basic groups, and secret chats.
        /// </summary>
        public static bool IsChatInScope(Chat? chat)
        {
            if (chat?.Type is ChatTypeSupergroup super)
            {
                if (super.IsChannel)
                {
                    return true;
                }

                // For non-channel supergroups (groups): only in scope if public (has username)
                string? username = TryResolveUsername(chat.Id, super.SupergroupId);
                return !string.IsNullOrEmpty(username);
            }

            return false;
        }

        /// <summary>
        /// In TDLib, canonical channel and supergroup IDs fall in the range [-1997852516352, -1000000000001].
        /// IDs <= -1997852516353 belong to secret chats (ZERO_SECRET_CHAT_ID = -2000000000000 +/- int32)
        /// or monoforums, and are excluded from channel quarantine.
        /// </summary>
        public static bool IsChatInScope(long chatId)
        {
            return chatId < -1000000000000L && chatId > -1997852516353L;
        }

        #endregion

        #region Decision Engine

        /// <summary>
        /// Evaluates the access policy decision for a chat by its ID and optional username.
        /// </summary>
        public static GateDecision Decide(long chatId, string? username = null)
        {
            if (!PurePolicy.IsChannelQuarantineActive)
            {
                return GateDecision.Allowed;
            }

            // Always check ContentGuardManager for explicitly blocked bots (chatId > 0) or channels
            var guardStatus = ContentGuardManager.Instance.Decide(chatId, username);
            if (guardStatus == ChannelStatus.BLOCKED)
            {
                return GateDecision.BlockedExplicit;
            }

            // Chat ID 0 with no username represents global/non-chat context (e.g. animation picker)
            if (chatId == 0 && string.IsNullOrEmpty(username))
            {
                return GateDecision.Allowed;
            }

            if (chatId != 0 && !IsChatInScope(chatId))
            {
                return GateDecision.Allowed;
            }

            // Query ContentGuardManager RAM Cache first
            if (guardStatus == ChannelStatus.ALLOWED)
            {
                return GateDecision.Allowed;
            }
            if (guardStatus == ChannelStatus.SYNCING)
            {
                return GateDecision.Syncing;
            }
            if (guardStatus == ChannelStatus.REVIEW)
            {
                return GateDecision.LockedUnscanned;
            }

            // Query legacy in-memory O(1) rule store
            if (PureCloudClient.Instance.TryGetRule(chatId, username, out var rule))
            {
                if (rule.IsAllowed)
                {
                    return GateDecision.Allowed;
                }

                if (rule.IsBlocked)
                {
                    return GateDecision.BlockedExplicit;
                }

                if (rule.IsReview)
                {
                    return GateDecision.LockedUnscanned;
                }
            }

            // Fail-closed contract: any channel not explicitly allowed is locked
            return GateDecision.LockedUnscanned;
        }

        /// <summary>
        /// Evaluates the access policy decision for a Chat object.
        /// </summary>
        public static GateDecision Decide(Chat? chat, IClientService? clientService = null)
        {
            if (chat == null)
            {
                return GateDecision.Allowed;
            }

            if (clientService == null)
            {
                foreach (var session in Telegram.Services.LifetimeService.Current.Items)
                {
                    if (session.ClientService is Telegram.Services.ClientService cs)
                    {
                        clientService = cs;
                        break;
                    }
                }
            }

            var canonicalId = ChannelAccessGate.CanonicalIdForChat(chat, clientService);
            if (canonicalId != 0)
            {
                var guardStatus = ContentGuardManager.Instance.Decide(canonicalId);
                if (guardStatus == ChannelStatus.BLOCKED)
                {
                    return GateDecision.BlockedExplicit;
                }
                if (guardStatus == ChannelStatus.ALLOWED)
                {
                    return GateDecision.Allowed;
                }
            }

            if (!IsChatInScope(chat))
            {
                return GateDecision.Allowed;
            }

            long supergroupId = (chat.Type is ChatTypeSupergroup super) ? super.SupergroupId : 0;
            string? username = TryResolveUsername(chat.Id, supergroupId);

            return Decide(chat.Id, username);
        }

        /// <summary>
        /// Checks if a chat is explicitly allowed for viewing and navigation.
        /// </summary>
        public static bool IsChatAllowed(long chatId, string? username = null)
        {
            return Decide(chatId, username) == GateDecision.Allowed;
        }

        /// <summary>
        /// Checks if a chat is explicitly allowed for viewing and navigation.
        /// </summary>
        public static bool IsChatAllowed(Chat? chat)
        {
            return Decide(chat) == GateDecision.Allowed;
        }

        /// <summary>
        /// Validates whether a file can be downloaded based on file restriction and chat access.
        /// </summary>
        public static bool CanDownload(long chatId, int fileId = 0)
        {
            if (fileId > 0 && IsFileRestricted(fileId))
            {
                return false;
            }

            if (chatId != 0 && !IsChatAllowed(chatId))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets the human-readable ban or quarantine reason for a channel, if present.
        /// </summary>
        public static string GetBanReason(long chatId, string? username = null)
        {
            var verdict = ContentGuardManager.Instance.GetVerdict(chatId, username);
            if (!string.IsNullOrWhiteSpace(verdict.Reason))
            {
                return verdict.Reason;
            }

            if (PureCloudClient.Instance.TryGetRule(chatId, username, out var rule))
            {
                return rule.BanReason ?? string.Empty;
            }

            return string.Empty;
        }

        /// <summary>
        /// Helper for navigation pre-checks; outputs the exact decision for UI rendering.
        /// </summary>
        public static bool CheckCanNavigate(Chat chat, out GateDecision decision)
        {
            decision = Decide(chat);
            return decision == GateDecision.Allowed;
        }

        public static bool CheckBlockNavigation(INavigationService nav, Chat? chat)
        {
            // Interactive in-chat gating for ChatPage is delegated to PuregramGateOverlay and ClientService protocol choke-point.
            // This ensures the user is presented with the interactive shield/lock overlay and AI scan controls inside ChatView.
            return false;
        }

        public static bool CheckBlockSender(INavigationService nav, IClientService client, MessageSender sender)
        {
            if (sender is MessageSenderChat sc)
            {
                var chat = client?.GetChat(sc.ChatId);
                var decision = chat != null ? Decide(chat) : Decide(sc.ChatId);
                if (decision != GateDecision.Allowed)
                {
                    PureGateDialog.Show(nav, chat, sc.ChatId, decision);
                    return true;
                }
            }
            return false;
        }

        public static bool CheckBlockNavigation(INavigationService nav, IClientService client, Type page, object parameter)
        {
            // ChatPage is protected in-place by PuregramGateOverlay and ClientService protocol choke point
            if (page == typeof(Views.ProfilePage))
            {
                long chatId = 0;
                if (parameter is long id) chatId = id;
                else if (parameter is Telegram.ViewModels.ChatMessageTopic topic) chatId = topic.ChatId;
                else if (parameter is Chat c) chatId = c.Id;

                if (chatId != 0 && IsChatInScope(chatId) && !IsChatAllowed(chatId))
                {
                    var chat = client?.GetChat(chatId);
                    var decision = chat != null ? Decide(chat) : Decide(chatId);
                    PureGateDialog.Show(nav, chat, chatId, decision);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Helper for chat list cells to retrieve masked preview text if the channel is restricted.
        /// Keeps UI code-behind minimal according to Constitution Principle I and Principle VI.
        /// </summary>
        public static bool TryGetMaskedBrief(Chat chat, out FormattedText? brief)
        {
            var decision = Decide(chat);
            if (decision != GateDecision.Allowed)
            {
                var text = decision == GateDecision.BlockedExplicit
                    ? PureStrings.ChatCellBlockedPreview
                    : PureStrings.ChatCellLockedPreview;
                brief = text.AsFormattedText();
                return true;
            }
            brief = null;
            return false;
        }

        /// <summary>
        /// Retrieves a quarantined placeholder avatar (LockClosed for unscanned, ShieldError for blocked)
        /// on a neutral gray background, and registers the channel's photo file IDs as restricted to block TDLib downloads.
        /// </summary>
        /// <param name="chat">Telegram Chat instance.</param>
        /// <param name="shape">Profile picture shape.</param>
        /// <returns>A secure ProfilePictureSource placeholder.</returns>
        public static ProfilePictureSource GetMaskedAvatar(Chat? chat, ProfilePictureShape shape = ProfilePictureShape.Ellipse)
        {
            if (chat?.Photo != null)
            {
                if (chat.Photo.Small != null)
                {
                    RegisterRestrictedFile(chat.Photo.Small.Id, chat.Id);
                }

                if (chat.Photo.Big != null)
                {
                    RegisterRestrictedFile(chat.Photo.Big.Id, chat.Id);
                }
            }

            var decision = chat != null ? Decide(chat) : GateDecision.LockedUnscanned;
            var glyph = decision == GateDecision.BlockedExplicit
                ? Icons.ShieldError
                : Icons.LockClosedFilled24;

            return ProfilePictureSourceText.GetGlyph(glyph, long.MinValue, shape);
        }

        /// <summary>
        /// Helper to retrieve a masked avatar if the channel is not explicitly allowed.
        /// </summary>
        public static bool TryGetMaskedAvatar(Chat? chat, out ProfilePictureSource? maskedAvatar, ProfilePictureShape shape = ProfilePictureShape.Ellipse)
        {
            if (chat != null && !IsChatAllowed(chat))
            {
                maskedAvatar = GetMaskedAvatar(chat, shape);
                return true;
            }

            maskedAvatar = null;
            return false;
        }

        #endregion

        #region Protocol Choke Point (ClientService Function Interception)

        /// <summary>
        /// Intercepts TDLib functions targeting restricted or blocked channels/files at the protocol level.
        /// Synthesizes safe, empty responses to prevent message history or file leakage.
        /// </summary>
        /// <param name="function">Incoming TDLib function.</param>
        /// <param name="result">Synthesized response or null if allowed.</param>
        /// <returns>True if the function was intercepted and blocked; otherwise false.</returns>
        public static bool ShouldBlockFunction(Function function, out Object? result)
        {
            result = null;
            if (function == null)
            {
                return false;
            }

            if (function is OpenChat openChat && !IsChatAllowed(openChat.ChatId))
            {
                result = new Ok();
                return true;
            }

            if (function is SendMessage sendMessage && !IsChatAllowed(sendMessage.ChatId))
            {
                result = new Error(403, "Sending messages to blocked peers is forbidden by PureGram");
                return true;
            }

            if (function is SendMessageAlbum sendMessageAlbum && !IsChatAllowed(sendMessageAlbum.ChatId))
            {
                result = new Error(403, "Sending messages to blocked peers is forbidden by PureGram");
                return true;
            }

            if (function is SendChatAction sendChatAction && !IsChatAllowed(sendChatAction.ChatId))
            {
                result = new Ok();
                return true;
            }

            if (function is GetInlineQueryResults inlineQuery && inlineQuery.ChatId != 0 && !IsChatAllowed(inlineQuery.ChatId))
            {
                result = new InlineQueryResults(0L, null, Array.Empty<InlineQueryResult>(), string.Empty);
                return true;
            }

            if (function is GetCallbackQueryAnswer callback && !IsChatAllowed(callback.ChatId))
            {
                result = new CallbackQueryAnswer(string.Empty, false, string.Empty);
                return true;
            }

            if (function is ForwardMessages forwardMessages && (!IsChatAllowed(forwardMessages.ChatId) || !IsChatAllowed(forwardMessages.FromChatId)))
            {
                result = new Messages(0, Array.Empty<Message>());
                return true;
            }

            if (function is GetChatHistory getChatHistory && !IsChatAllowed(getChatHistory.ChatId))
            {
                if (!ContentGuardManager.Instance.IsBypassModeForChannel(getChatHistory.ChatId))
                {
                    result = new Messages(0, Array.Empty<Message>());
                    return true;
                }
            }

            if (function is GetMessages getMessages && !IsChatAllowed(getMessages.ChatId))
            {
                result = new Messages(0, Array.Empty<Message>());
                return true;
            }

            if (function is GetMessage getMessage && !IsChatAllowed(getMessage.ChatId))
            {
                result = new Error(404, "Message blocked by PureGram security gate");
                return true;
            }

            if (function is GetChatMessageByDate getByDate && !IsChatAllowed(getByDate.ChatId))
            {
                result = new Error(404, "Message blocked by PureGram security gate");
                return true;
            }

            if (function is GetChatMessageCalendar calendar && !IsChatAllowed(calendar.ChatId))
            {
                result = new Error(404, "Calendar blocked by PureGram security gate");
                return true;
            }

            if (function is GetChatMessageCount count && !IsChatAllowed(count.ChatId))
            {
                result = new Count(0);
                return true;
            }

            if (function is GetChatSponsoredMessages sponsored && !IsChatAllowed(sponsored.ChatId))
            {
                result = new SponsoredMessages(Array.Empty<SponsoredMessage>(), 0);
                return true;
            }

            if (function is GetChatScheduledMessages scheduled && !IsChatAllowed(scheduled.ChatId))
            {
                result = new Messages(0, Array.Empty<Message>());
                return true;
            }

            if (function is SearchChatMessages searchChatMessages && !IsChatAllowed(searchChatMessages.ChatId))
            {
                result = new FoundChatMessages(0, Array.Empty<Message>(), 0);
                return true;
            }

            if (function is GetChatPinnedMessage getPinned && !IsChatAllowed(getPinned.ChatId))
            {
                result = new Error(404, "Pinned message blocked by PureGram security gate");
                return true;
            }

            if (function is GetMessageThreadHistory threadHistory && !IsChatAllowed(threadHistory.ChatId))
            {
                result = new Messages(0, Array.Empty<Message>());
                return true;
            }

            if (function is DownloadFile downloadFile && IsFileRestricted(downloadFile.FileId))
            {
                var authId = PureInspectionScope.CurrentAuthorizedId;
                if (authId != 0)
                {
                    long originChatId = 0;
                    if (_restrictedFileIds.TryGetValue(downloadFile.FileId, out var directChatId))
                    {
                        originChatId = directChatId;
                    }
                    else if (PuregramFileOriginTracker.TryGetPeer(downloadFile.FileId, out var peerId))
                    {
                        originChatId = peerId;
                    }

                    if (originChatId == authId || (originChatId != 0 && ChannelAccessGate.ToCanonicalId(originChatId, true) == ChannelAccessGate.ToCanonicalId(authId, true)))
                    {
                        return false;
                    }
                }

                result = new Error(403, "File download blocked by PureGram security gate");
                return true;
            }

            return false;
        }

        #endregion
    }
}
