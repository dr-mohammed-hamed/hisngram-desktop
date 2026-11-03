//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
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
    /// Context harvester for Telegram Bots.
    /// Extracts bot profile info, about section, command list, description, and avatar.
    /// Strictly aligned with AIBotFetcher in Puregram Android Blueprint.
    /// </summary>
    public static class AIBotFetcher
    {
        /// <summary>
        /// Harvests metadata, commands, and visual avatar for a Telegram Bot.
        /// </summary>
        public static async Task<AIHarvestContext> FetchContextAsync(IClientService clientService, long botUserId, CancellationToken ct = default)
        {
            using var scope = PureInspectionScope.Begin(botUserId);
            ContentGuardManager.Instance.RegisterBypass(botUserId);

            var context = new AIHarvestContext
            {
                ChannelId = botUserId.ToString(),
                PreferredProvider = PuregramConfig.Instance.PreferredProvider,
                PreferredModel = PuregramConfig.Instance.PreferredModel
            };

            // 1. Resolve User entity
            ct.ThrowIfCancellationRequested();
            if (!clientService.TryGetUser(botUserId, out var user))
            {
                var userObj = await clientService.SendAsync(new GetUser(botUserId)).ConfigureAwait(false);
                user = userObj as User;
            }

            if (user == null)
            {
                return context;
            }

            context.Title = $"{user.FirstName} {user.LastName}".Trim();
            if (user.Usernames?.ActiveUsernames != null && user.Usernames.ActiveUsernames.Count > 0)
            {
                context.Username = user.Usernames.ActiveUsernames[0];
            }

            // 2. Query UserFullInfo for bio, bot description, and command list
            ct.ThrowIfCancellationRequested();
            var fullInfoObj = await clientService.SendAsync(new GetUserFullInfo(botUserId)).ConfigureAwait(false);
            if (fullInfoObj is UserFullInfo fullInfo)
            {
                var descParts = new List<string>();

                if (fullInfo.Bio != null && !string.IsNullOrWhiteSpace(fullInfo.Bio.Text))
                {
                    descParts.Add(fullInfo.Bio.Text);
                }

                if (fullInfo.BotInfo != null)
                {
                    if (!string.IsNullOrWhiteSpace(fullInfo.BotInfo.Description))
                    {
                        descParts.Add(fullInfo.BotInfo.Description);
                    }

                    if (fullInfo.BotInfo.Commands != null && fullInfo.BotInfo.Commands.Count > 0)
                    {
                        descParts.Add("قائمة الأوامر:");
                        foreach (var cmd in fullInfo.BotInfo.Commands)
                        {
                            descParts.Add($"/{cmd.Command} - {cmd.Description}");
                        }
                    }
                }

                context.Description = string.Join("\n", descParts);
            }

            // 3. Harvest recent private chat history if exists (up to 10 messages)
            ct.ThrowIfCancellationRequested();
            try
            {
                var historyObj = await clientService.SendAsync(new GetChatHistory(botUserId, 0, 0, 20, false)).ConfigureAwait(false);
                if (historyObj is Messages messages)
                {
                    foreach (var msg in messages.MessagesValue)
                    {
                        if (msg?.Content is MessageText text && !string.IsNullOrWhiteSpace(text.Text?.Text))
                        {
                            var trimmed = text.Text.Text.Length > 300
                                ? text.Text.Text.Substring(0, 300)
                                : text.Text.Text;

                            if (context.Messages.Count < 10)
                            {
                                context.Messages.Add(trimmed);
                            }
                        }
                    }
                }
            }
            catch
            {
                // History query may fail if chat not yet created
            }

            // 4. Download bot avatar under temporary 60-second bypass window
            ct.ThrowIfCancellationRequested();
            var photoFileId = 0;
            if (user.ProfilePhoto != null)
            {
                if (user.ProfilePhoto.Small != null && user.ProfilePhoto.Small.Id != 0)
                {
                    photoFileId = user.ProfilePhoto.Small.Id;
                }
                else if (user.ProfilePhoto.Big != null && user.ProfilePhoto.Big.Id != 0)
                {
                    photoFileId = user.ProfilePhoto.Big.Id;
                }
            }

            if (photoFileId != 0)
            {
                try
                {
                    ContentGuardManager.Instance.RegisterBypass(botUserId, PuregramConstants.BYPASS_DURATION_MS);

                    var downloadResult = await clientService.SendAsync(new DownloadFile(photoFileId, 32, 0, 0, true)).ConfigureAwait(false);
                    if (downloadResult is Telegram.Td.Api.File downloaded && downloaded.Local?.IsDownloadingCompleted == true && !string.IsNullOrWhiteSpace(downloaded.Local.Path))
                    {
                        if (System.IO.File.Exists(downloaded.Local.Path))
                        {
                            var bytes = System.IO.File.ReadAllBytes(downloaded.Local.Path);
                            if (bytes.Length > 0 && bytes.Length < 4 * 1024 * 1024)
                            {
                                context.ImageBase64 = Convert.ToBase64String(bytes);
                                context.ImageMimeType = "image/jpeg";
                            }
                        }
                    }
                }
                catch
                {
                    // Non-fatal if avatar download fails
                }
            }

            return context;
        }
    }
}
