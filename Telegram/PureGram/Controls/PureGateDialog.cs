//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Common;
using Telegram.Controls;
using Telegram.Navigation;
using Telegram.Navigation.Services;
using Telegram.PureGram.Gates;
using Telegram.PureGram.Guard;
using Telegram.PureGram.Resources;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Telegram.PureGram.Controls
{
    /// <summary>
    /// Displays security gate advisory dialogs for blocked, locked, or unscanned channels.
    /// Acts as the UI presentation layer when channel navigation is rejected by PureChannelAccessGate.
    /// </summary>
    public static class PureGateDialog
    {
        private static int _isShowingDialog;

        public static void Show(INavigationService navigationService, Chat? chat, GateDecision decision)
        {
            Show(navigationService, chat, chat?.Id ?? 0, decision);
        }

        public static void Show(INavigationService navigationService, long chatId, GateDecision decision)
        {
            Show(navigationService, null, chatId, decision);
        }

        public static void Show(INavigationService navigationService, Chat? chat, long chatId, GateDecision decision)
        {
            if (chat == null && chatId == 0)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref _isShowingDialog, 1, 0) != 0)
            {
                return;
            }

            var titleText = chat?.Title ?? "قناة";
            var id = chat?.Id ?? chatId;
            var reason = id != 0 ? PureChannelAccessGate.GetBanReason(id) : string.Empty;
            Logger.Warning($"[PureGateDialog] Navigation blocked for chat {id} ({titleText}). Decision: {decision}. Reason: {reason}");

            string title;
            string message;

            switch (decision)
            {
                case GateDecision.BlockedExplicit:
                    title = PureStrings.GateDialogBlockedTitle;
                    message = !string.IsNullOrEmpty(reason)
                        ? PureStrings.GateDialogBlockedBody + PureStrings.GateDialogBanReasonPrefix + reason
                        : PureStrings.GateDialogBlockedBody;
                    break;

                case GateDecision.LockedOffline:
                    title = PureStrings.GateDialogOfflineTitle;
                    message = PureStrings.GateDialogOfflineBody;
                    break;

                default: // LockedUnscanned, Syncing, etc.
                    title = PureStrings.GateDialogLockedTitle;
                    message = PureStrings.GateDialogLockedBody;
                    break;
            }

            try
            {
                var dispatcher = navigationService?.Dispatcher ?? WindowContext.Active?.Dispatcher ?? WindowContext.Current?.Dispatcher;
                if (dispatcher != null && !dispatcher.HasThreadAccess)
                {
                    dispatcher.Dispatch(() => _ = ShowDialogInternalAsync(navigationService, message, title, decision, chat, id));
                }
                else
                {
                    _ = ShowDialogInternalAsync(navigationService, message, title, decision, chat, id);
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"[PureGateDialog] Dispatch failed: {ex.Message}");
                Interlocked.Exchange(ref _isShowingDialog, 0);
            }
        }

        private static async Task ShowDialogInternalAsync(INavigationService? navigationService, string message, string title, GateDecision decision, Chat? chat, long id)
        {
            try
            {
                var xamlRoot = navigationService?.XamlRoot ?? WindowContext.Active?.XamlRoot ?? WindowContext.Current?.XamlRoot;
                if (xamlRoot == null)
                {
                    return;
                }

                if (decision == GateDecision.LockedUnscanned)
                {
                    ContentDialogResult result;
                    if (navigationService != null)
                    {
                        result = await navigationService.ShowPopupAsync(message, title, "فحص مباشر بالذكاء الاصطناعي", PureStrings.Close);
                    }
                    else
                    {
                        result = await MessagePopup.ShowAsync(xamlRoot, message, title, "فحص مباشر بالذكاء الاصطناعي", PureStrings.Close);
                    }

                    if (result == ContentDialogResult.Primary)
                    {
                        var client = Telegram.Services.LifetimeService.Current.ActiveItem?.ClientService;
                        if (client != null)
                        {
                            var canonicalId = chat != null ? ChannelAccessGate.CanonicalIdForChat(chat, client) : ChannelAccessGate.ToCanonicalId(id, true);
                            if (canonicalId != 0)
                            {
                                _ = Task.Run(async () =>
                                {
                                    try
                                    {
                                        await Telegram.PureGram.AI.AIChannelAnalyzer.InspectAsync(client, canonicalId);
                                    }
                                    catch (Exception ex)
                                    {
                                        Logger.Warning($"[PureGateDialog] Direct scan trigger failed: {ex.Message}");
                                    }
                                });
                            }
                        }
                    }
                }
                else
                {
                    if (navigationService != null)
                    {
                        await navigationService.ShowPopupAsync(message, title, PureStrings.Close);
                    }
                    else
                    {
                        await MessagePopup.ShowAsync(xamlRoot, message, title, PureStrings.Close);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"[PureGateDialog] Popup failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _isShowingDialog, 0);
            }
        }
    }
}
