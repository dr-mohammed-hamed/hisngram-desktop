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
    /// Tier 1 Stream Interceptor: executes directly inside ClientService.OnResult.
    /// Intercepts inbound TDLib updates before they are published to ViewModels or XAML controls.
    /// - Tracks file IDs in PuregramFileOriginTracker.
    /// - Purges in-memory Minithumbnails to prevent blurred leaks.
    /// - Cleanses forwarded messages from blocked sources (SanitizeForwardedFromBlocked).
    /// </summary>
    public static class PuregramStreamInterceptor
    {
        /// <summary>
        /// Main interception hook called on the TDLib update thread at the entry of ClientService.OnResult.
        /// </summary>
        public static void InterceptInboundUpdate(IClientService clientService, Object update)
        {
            if (update == null)
            {
                return;
            }

            try
            {
                switch (update)
                {
                    case UpdateNewMessage updateNewMessage:
                        HandleNewMessage(updateNewMessage.Message);
                        break;

                    case UpdateChatLastMessage updateChatLastMessage:
                        if (updateChatLastMessage.LastMessage != null)
                        {
                            HandleNewMessage(updateChatLastMessage.LastMessage);
                        }
                        break;

                    case UpdateMessageContent updateMessageContent:
                        HandleMessageContent(updateMessageContent.ChatId, updateMessageContent.NewContent);
                        break;

                    case UpdateNewChat updateNewChat:
                        HandleNewChat(clientService, updateNewChat.Chat);
                        break;

                    case UpdateChatPhoto updateChatPhoto:
                        HandleChatPhoto(updateChatPhoto.ChatId, updateChatPhoto.Photo);
                        break;

                    case UpdateUser updateUser:
                        HandleUser(updateUser.User);
                        break;
                }
            }
            catch
            {
                // Never crash the TDLib update loop on inspection errors (fail-safe)
            }
        }

        private static void HandleNewMessage(Message? message)
        {
            if (message == null || message.ChatId == 0)
            {
                return;
            }

            // 1. Sanitize forwarded content if origin is blocked or under review
            ContentGuardManager.Instance.SanitizeForwardedFromBlocked(message);

            // Exempt 1:1 human chats and basic groups from quarantine
            if (PuregramFileOriginTracker.IsExemptPeer(message.ChatId))
            {
                return;
            }

            // 2. Check if the message's dialog itself is subject to inspection
            var status = ContentGuardManager.Instance.Decide(message.ChatId);
            if (status != ChannelStatus.ALLOWED)
            {
                // Register all file IDs to choke off downloads
                var fileIds = PuregramFileOriginTracker.ExtractFileIds(message.Content);
                PuregramFileOriginTracker.RegisterFiles(fileIds, message.ChatId);

                // Purge in-memory minithumbnails
                PuregramFileOriginTracker.PurgeMinithumbnails(message.Content);
            }
        }

        private static void HandleMessageContent(long chatId, MessageContent? content)
        {
            if (chatId == 0 || content == null || PuregramFileOriginTracker.IsExemptPeer(chatId))
            {
                return;
            }

            var status = ContentGuardManager.Instance.Decide(chatId);
            if (status != ChannelStatus.ALLOWED)
            {
                var fileIds = PuregramFileOriginTracker.ExtractFileIds(content);
                PuregramFileOriginTracker.RegisterFiles(fileIds, chatId);
                PuregramFileOriginTracker.PurgeMinithumbnails(content);
            }
        }

        private static void HandleNewChat(IClientService clientService, Chat? chat)
        {
            if (chat == null || chat.Id == 0)
            {
                return;
            }

            // Register photo files in origin tracker
            if (chat.Photo != null)
            {
                PuregramFileOriginTracker.RegisterChatPhoto(chat.Photo, chat.Id);
            }

            // Evaluate Tier 1 native violations and keywords
            var verdict = ChannelAccessGate.Decide(chat, clientService);
            if (!verdict.IsOpen)
            {
                if (chat.Photo != null)
                {
                    chat.Photo.Minithumbnail = null;
                }

                if (chat.LastMessage != null)
                {
                    HandleNewMessage(chat.LastMessage);
                }
            }
        }

        private static void HandleChatPhoto(long chatId, ChatPhotoInfo? photo)
        {
            if (chatId == 0 || photo == null || PuregramFileOriginTracker.IsExemptPeer(chatId))
            {
                return;
            }

            PuregramFileOriginTracker.RegisterChatPhoto(photo, chatId);

            var status = ContentGuardManager.Instance.Decide(chatId);
            if (status != ChannelStatus.ALLOWED)
            {
                photo.Minithumbnail = null;
            }
        }

        private static void HandleUser(User? user)
        {
            if (user == null || user.Id == 0)
            {
                return;
            }

            // If user is a bot, register its profile photo
            if (user.Type is UserTypeBot)
            {
                if (user.ProfilePhoto != null)
                {
                    PuregramFileOriginTracker.RegisterProfilePhoto(user.ProfilePhoto, user.Id);

                    var status = ContentGuardManager.Instance.Decide(user.Id);
                    if (status != ChannelStatus.ALLOWED)
                    {
                        user.ProfilePhoto.Minithumbnail = null;
                    }
                }
            }
        }
    }
}
