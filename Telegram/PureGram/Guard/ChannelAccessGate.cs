//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using Telegram.PureGram.Models;
using Telegram.Services;
using Telegram.Td.Api;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// Central Access Gatekeeper responsible for Canonical ID unification,
    /// peer status resolution, and navigation interception.
    /// Strictly aligned with ChannelAccessGate in Puregram Android Blueprint.
    /// </summary>
    public static class ChannelAccessGate
    {
        #region Canonical ID Unification

        /// <summary>
        /// Converts any raw Telegram peer ID to its unified canonical format:
        /// - Channels and Supergroups: strictly -100xxxxxxxxxx
        /// - Basic groups: negative group ID
        /// - Bots: positive user ID
        /// Matches ChannelAccessGate.toCanonicalId in Android blueprint.
        /// </summary>
        public static long ToCanonicalId(long id, bool isChannel)
        {
            if (id < 0)
            {
                var str = id.ToString();
                if (str.StartsWith("-100", StringComparison.Ordinal))
                {
                    return id;
                }
                return isChannel ? (-1000000000000L + id) : id;
            }

            return isChannel ? (-1000000000000L - id) : -id;
        }

        /// <summary>
        /// Resolves the canonical ID for a TDLib Chat entity.
        /// Returns 0 for regular 1-to-1 human chats which are exempt from channel blocking.
        /// Returns privateChat.UserId if the user entity is not yet loaded to enforce Fail-Closed.
        /// </summary>
        public static long CanonicalIdForChat(Chat? chat, IClientService? clientService = null)
        {
            if (chat == null)
            {
                return 0;
            }

            switch (chat.Type)
            {
                case ChatTypeSupergroup supergroup:
                    var str = chat.Id.ToString();
                    if (str.StartsWith("-100", StringComparison.Ordinal))
                    {
                        return chat.Id;
                    }
                    return -1000000000000L - supergroup.SupergroupId;

                case ChatTypeBasicGroup basicGroup:
                    if (clientService != null && clientService.TryGetBasicGroup(basicGroup.BasicGroupId, out var groupInfo))
                    {
                        if (groupInfo.UpgradedToSupergroupId != 0)
                        {
                            return -1000000000000L - groupInfo.UpgradedToSupergroupId;
                        }
                    }
                    return chat.Id < 0 ? chat.Id : -chat.Id;

                case ChatTypePrivate privateChat:
                    if (clientService != null && clientService.TryGetUser(privateChat.UserId, out var user))
                    {
                        if (user.Type is UserTypeBot)
                        {
                            return user.Id;
                        }
                        // Regular human private chat is exempt from channel-level access gate
                        return 0;
                    }
                    // Amendment 1: If user is not yet loaded in cache, return UserId to enforce Fail-Closed SYNCING
                    return privateChat.UserId;

                case ChatTypeSecret:
                    // Secret chat is exempt
                    return 0;

                default:
                    return chat.Id;
            }
        }

        #endregion

        #region Peer Gating & Decision

        /// <summary>
        /// Evaluates access permission for a chat entity synchronously.
        /// Applies Tier 1 instant heuristics, then queries local memory cache.
        /// </summary>
        public static GateVerdict Decide(Chat? chat, IClientService? clientService = null)
        {
            if (chat == null)
            {
                return GateVerdict.Unknown(0);
            }

            // Exemption check: regular 1-to-1 human chats and secret chats are always allowed
            if (chat.Type is ChatTypeSecret)
            {
                return GateVerdict.Allow(chat.Id, "محادثة سرية شخصية");
            }

            if (chat.Type is ChatTypePrivate privateChat)
            {
                if (clientService != null && clientService.TryGetUser(privateChat.UserId, out var user))
                {
                    if (user.Type is not UserTypeBot)
                    {
                        return GateVerdict.Allow(chat.Id, "محادثة شخصية مصرح بها");
                    }
                }
                else
                {
                    // Amendment 1: Fail-Closed absolute! If user is not yet loaded in cache, mark as SYNCING
                    // and trigger fast background query to load user entity. Never open by default.
                    clientService?.Send(new GetUser(privateChat.UserId), res =>
                    {
                        if (res is User u)
                        {
                            if (u.Type is UserTypeBot)
                            {
                                if (ContentGuardManager.Instance.Decide(u.Id) == ChannelStatus.UNKNOWN)
                                {
                                    ContentGuardManager.Instance.ApplyVerdict(u.Id, ChannelStatus.REVIEW, "تم جلب بيانات المستخدم", 100, null, persist: false);
                                }
                            }
                            else
                            {
                                ContentGuardManager.Instance.ApplyVerdict(u.Id, ChannelStatus.ALLOWED, "تم جلب بيانات المستخدم", 100, null, persist: false);
                            }
                        }
                    });
                    return GateVerdict.Syncing(privateChat.UserId);
                }
            }

            var canonicalId = CanonicalIdForChat(chat, clientService);
            if (canonicalId == 0)
            {
                return GateVerdict.Allow(chat.Id);
            }

            // Tier 1 Fast-Path: Native Telegram Scam/Fake and Restriction checks
            User? chatUser = null;
            Supergroup? chatSupergroup = null;
            if (clientService != null)
            {
                if (chat.Type is ChatTypePrivate pc)
                {
                    clientService.TryGetUser(pc.UserId, out chatUser);
                }
                else if (chat.Type is ChatTypeSupergroup sg)
                {
                    clientService.TryGetSupergroup(sg.SupergroupId, out chatSupergroup);
                }
            }

            if (TelegramNativeGuardHelper.IsNativeViolation(chat, chatUser, chatSupergroup, null, out var nativeViolation))
            {
                ContentGuardManager.Instance.ApplyVerdict(canonicalId, ChannelStatus.BLOCKED, nativeViolation.Reason, nativeViolation.Confidence, null, persist: true);
                return GateVerdict.Block(canonicalId, nativeViolation.Reason, nativeViolation.Confidence, nativeViolation.ReviewedBy);
            }

            // Check Tier 1 Keyword Heuristics on UNKNOWN channels
            var status = ContentGuardManager.Instance.Decide(canonicalId);
            if (status == ChannelStatus.UNKNOWN)
            {
                string? publicUsername = null;
                if (clientService != null && clientService.HasActiveUsername(chat, out var resolvedUsername))
                {
                    publicUsername = resolvedUsername;
                }

                if (TelegramNativeGuardHelper.IsKeywordSuspicious(chat.Title, publicUsername, out var keywordHit))
                {
                    ContentGuardManager.Instance.ApplyVerdict(canonicalId, ChannelStatus.REVIEW, keywordHit.Reason, keywordHit.Confidence, publicUsername, persist: true);
                    return GateVerdict.Review(canonicalId, keywordHit.Reason, keywordHit.Confidence, keywordHit.ReviewedBy);
                }

                // Dual-Check Defense: check PureCloudClient cache before falling back to UNKNOWN
                if (Telegram.PureGram.Cloud.PureCloudClient.Instance.TryGetRule(canonicalId, publicUsername, out var cloudRule))
                {
                    var resolvedStatus = ChannelStatusExtensions.FromApiString(cloudRule.Status);
                    ContentGuardManager.Instance.ApplyVerdict(canonicalId, resolvedStatus, cloudRule.BanReason, 100, cloudRule.Username, persist: true);
                    return ContentGuardManager.Instance.GetVerdict(canonicalId);
                }

                // Trigger background live query from Cloudflare D1
                ContentGuardManager.Instance.QueryLiveAsync(canonicalId, publicUsername);
                return GateVerdict.Unknown(canonicalId);
            }

            var cachedVerdict = ContentGuardManager.Instance.GetVerdict(canonicalId);
            return cachedVerdict;
        }

        /// <summary>
        /// Fast check if a chat is allowed for view or interaction.
        /// </summary>
        public static bool IsChatAllowed(Chat? chat, IClientService? clientService = null)
        {
            var verdict = Decide(chat, clientService);
            return verdict.IsOpen;
        }

        /// <summary>
        /// Fast check if a canonical ID is allowed.
        /// </summary>
        public static bool IsAllowed(long canonicalId)
        {
            if (canonicalId == 0)
            {
                return true;
            }

            return ContentGuardManager.Instance.Decide(canonicalId) == ChannelStatus.ALLOWED;
        }

        #endregion
    }
}
