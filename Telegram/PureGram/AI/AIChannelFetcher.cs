//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.PureGram.Config;
using Telegram.PureGram.Guard;
using Telegram.PureGram.Models;
using Telegram.Services;
using Telegram.Td.Api;

namespace Telegram.PureGram.AI
{
    /// <summary>
    /// Context harvester for Telegram Channels and Supergroups.
    /// Extracts metadata, recent text messages, and a single <= 512px visual thumbnail
    /// to build the payload for multimodal AI inspection.
    /// Strictly aligned with AIChannelFetcher in Puregram Android Blueprint.
    /// </summary>
    public static class AIChannelFetcher
    {
        /// <summary>
        /// Harvests up to 20 recent text messages and 1 visual sample from a channel.
        /// </summary>
        public static async Task<AIHarvestContext> FetchContextAsync(IClientService clientService, long chatId, CancellationToken ct = default)
        {
            using var scope = PureInspectionScope.Begin(chatId);
            ContentGuardManager.Instance.RegisterBypass(chatId);

            var context = new AIHarvestContext
            {
                ChannelId = chatId.ToString(),
                PreferredProvider = PuregramConfig.Instance.PreferredProvider,
                PreferredModel = PuregramConfig.Instance.PreferredModel
            };

            // 1. Resolve Chat entity
            ct.ThrowIfCancellationRequested();
            if (!clientService.TryGetChat(chatId, out var chat))
            {
                var chatObj = await clientService.SendAsync(new GetChat(chatId)).ConfigureAwait(false);
                chat = chatObj as Chat;
            }

            if (chat == null)
            {
                return context;
            }

            context.Title = chat.Title ?? string.Empty;

            // 2. Extract description and username
            ct.ThrowIfCancellationRequested();
            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                if (clientService.TryGetSupergroup(supergroup.SupergroupId, out var sgObj))
                {
                    if (sgObj.HasActiveUsername(out var un))
                    {
                        context.Username = un;
                    }
                }

                var fullInfoObj = await clientService.SendAsync(new GetSupergroupFullInfo(supergroup.SupergroupId)).ConfigureAwait(false);
                if (fullInfoObj is SupergroupFullInfo fullInfo)
                {
                    context.Description = fullInfo.Description ?? string.Empty;
                }
            }

            // 3. Harvest recent text messages (up to 20 messages, max 400 chars each)
            ct.ThrowIfCancellationRequested();
            var historyObj = await clientService.SendAsync(new GetChatHistory(chatId, 0, 0, 80, false)).ConfigureAwait(false);
            var photoFileId = 0;

            if (historyObj is Messages messages)
            {
                foreach (var msg in messages.MessagesValue)
                {
                    if (msg == null)
                    {
                        continue;
                    }

                    var text = ExtractMessageText(msg.Content);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        var trimmed = text.Length > PuregramConstants.MAX_TEXT_LENGTH
                            ? text.Substring(0, PuregramConstants.MAX_TEXT_LENGTH)
                            : text;

                        if (msg.TopicId is MessageTopicForum topicForum)
                        {
                            trimmed = $"[موضوع {topicForum.ForumTopicId}] {trimmed}";
                        }

                        if (context.Messages.Count < PuregramConstants.MAX_TEXT_MESSAGES)
                        {
                            context.Messages.Add(trimmed);
                        }
                    }

                    // Look for 1 media thumbnail sample from recent messages if not yet found
                    if (photoFileId == 0 && msg.Content is MessagePhoto messagePhoto && messagePhoto.Photo?.Sizes != null)
                    {
                        var bestSize = messagePhoto.Photo.Sizes.OrderBy(s => s.Width).FirstOrDefault();
                        if (bestSize?.Photo != null && bestSize.Photo.Id != 0)
                        {
                            photoFileId = bestSize.Photo.Id;
                        }
                    }
                }
            }

            // Fallback to chat avatar if no photo in messages
            if (photoFileId == 0 && chat.Photo != null)
            {
                if (chat.Photo.Small != null && chat.Photo.Small.Id != 0)
                {
                    photoFileId = chat.Photo.Small.Id;
                }
                else if (chat.Photo.Big != null && chat.Photo.Big.Id != 0)
                {
                    photoFileId = chat.Photo.Big.Id;
                }
            }

            // 4. Download 1 visual sample under scoped temporary bypass window
            ct.ThrowIfCancellationRequested();
            if (photoFileId != 0)
            {
                try
                {
                    // Open temporary 60-second bypass specifically for this canonical ID
                    ContentGuardManager.Instance.RegisterBypass(chatId, PuregramConstants.BYPASS_DURATION_MS);

                    var downloadResult = await clientService.SendAsync(new DownloadFile(photoFileId, 32, 0, 0, true)).ConfigureAwait(false);
                    if (downloadResult is Telegram.Td.Api.File downloaded && downloaded.Local?.IsDownloadingCompleted == true && !string.IsNullOrWhiteSpace(downloaded.Local.Path))
                    {
                        if (System.IO.File.Exists(downloaded.Local.Path))
                        {
                            var bytes = System.IO.File.ReadAllBytes(downloaded.Local.Path);
                            if (bytes.Length > 0 && bytes.Length < 4 * 1024 * 1024) // < 4MB limit
                            {
                                context.ImageBase64 = Convert.ToBase64String(bytes);
                                context.ImageMimeType = "image/jpeg";
                            }
                        }
                    }
                }
                catch
                {
                    // Non-fatal if thumbnail download fails
                }
            }

            return context;
        }

        private static string? ExtractMessageText(MessageContent? content)
        {
            return content switch
            {
                MessageText text => text.Text?.Text,
                MessagePhoto photo => photo.Caption?.Text,
                MessageVideo video => video.Caption?.Text,
                MessageAnimation animation => animation.Caption?.Text,
                MessageDocument doc => doc.Caption?.Text,
                MessageAudio audio => audio.Caption?.Text,
                _ => null
            };
        }
    }
}
