//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Threading.Tasks;
using Telegram.Common;
using Telegram.Navigation.Services;
using Telegram.PureGram.AI;
using Telegram.PureGram.Guard;
using Telegram.PureGram.Models;
using Telegram.Services;
using Telegram.Td.Api;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Telegram.PureGram.UI
{
    public sealed partial class PuregramGateOverlay : UserControl
    {
        private GateVerdict? _currentVerdict;
        private IClientService? _clientService;
        private INavigationService? _navigationService;
        private Chat? _currentChat;

        public Action? ScanCompleted { get; set; }
        private System.Threading.CancellationTokenSource? _scanCts;
        private bool _isScanning;

        public void Clear()
        {
            _scanCts?.Cancel();
            _scanCts?.Dispose();
            _scanCts = null;
            _isScanning = false;

            _currentVerdict = null;
            _clientService = null;
            _navigationService = null;
            _currentChat = null;

            SyncRing.IsActive = false;
            SyncRing.Visibility = Visibility.Collapsed;
            Visibility = Visibility.Collapsed;
        }

        public PuregramGateOverlay()
        {
            InitializeComponent();
        }

        public void UpdateVerdict(GateVerdict? verdict, IClientService? clientService, INavigationService? navigationService, Chat? chat = null)
        {
            _currentVerdict = verdict;
            _clientService = clientService;
            _navigationService = navigationService;
            _currentChat = chat;

            if (verdict == null || verdict.IsOpen)
            {
                Visibility = Visibility.Collapsed;
                SyncRing.IsActive = false;
                return;
            }

            Visibility = Visibility.Visible;
            RenderVerdictState(verdict);
        }

        private void RenderVerdictState(GateVerdict verdict)
        {
            SyncRing.Visibility = Visibility.Collapsed;
            SyncRing.IsActive = false;
            StateIcon.Visibility = Visibility.Visible;
            ReasonBorder.Visibility = Visibility.Collapsed;
            ScanButton.IsEnabled = !_isScanning;

            bool isBot = false;
            bool isGroup = false;

            if (_currentChat?.Type is ChatTypePrivate pc && _clientService != null && _clientService.TryGetUser(pc.UserId, out var u) && u.Type is UserTypeBot)
            {
                isBot = true;
            }
            else if (_currentChat?.Type is ChatTypeBasicGroup || (_currentChat?.Type is ChatTypeSupergroup sg && !sg.IsChannel))
            {
                isGroup = true;
            }

            string entityName = isBot ? "البوت" : (isGroup ? "المجموعة" : "القناة");
            string entityType = isBot ? "هذا البوت" : (isGroup ? "هذه المجموعة" : "هذه القناة");

            switch (verdict.Status)
            {
                case ChannelStatus.BLOCKED:
                    StateIcon.Glyph = "\uE7BA"; // Shield / Warning
                    StateIcon.Foreground = GetErrorBrush();
                    TitleBlock.Text = isBot ? "بوت محظور" : (isGroup ? "مجموعة محظورة" : "قناة محظورة");
                    DescriptionBlock.Text = isBot
                        ? "تم حظر هذا البوت وخدماته حمايةً للنقاء العائلي والقيم الإسلامية."
                        : $"تم حظر {entityType} ومحتواها حمايةً للنقاء العائلي والقيم الإسلامية.";
                    if (!string.IsNullOrWhiteSpace(verdict.Reason))
                    {
                        ReasonBlock.Text = $"سبب الحظر: {verdict.Reason}";
                        ReasonBorder.Visibility = Visibility.Visible;
                    }
                    ScanButton.Visibility = Visibility.Collapsed;
                    break;

                case ChannelStatus.REVIEW:
                    StateIcon.Glyph = "\uE7BA";
                    StateIcon.Foreground = GetCautionBrush();
                    TitleBlock.Text = "قيد المراجعة والاستيثاق";
                    DescriptionBlock.Text = $"تم قفل {entityType} احترازياً لوجود اشتباه في المحتوى أو الكلمات. يمكنك طلب فحص مباشر بالذكاء الاصطناعي لحسم الحكم.";
                    if (!string.IsNullOrWhiteSpace(verdict.Reason))
                    {
                        ReasonBlock.Text = $"ملاحظة الفحص: {verdict.Reason}";
                        ReasonBorder.Visibility = Visibility.Visible;
                    }
                    ScanButton.Visibility = Visibility.Visible;
                    break;

                case ChannelStatus.SYNCING:
                    StateIcon.Visibility = Visibility.Collapsed;
                    SyncRing.Visibility = Visibility.Visible;
                    SyncRing.IsActive = true;
                    TitleBlock.Text = "يجري الفحص بالذكاء الاصطناعي...";
                    DescriptionBlock.Text = $"يتم تحليل محتوى {entityName} عبر نماذج الفحص المتقدمة لحماية الأسرة، يرجى الانتظار لبضع ثوانٍ...";
                    ScanButton.Visibility = Visibility.Collapsed;
                    break;

                case ChannelStatus.UNKNOWN:
                default:
                    StateIcon.Glyph = "\uE72E"; // Lock
                    StateIcon.Foreground = GetBaseHighBrush();
                    TitleBlock.Text = "محتوى غير مفحوص";
                    DescriptionBlock.Text = isBot
                        ? "لم يخضع هذا البوت للفحص المسبق وهو مقفل احترازياً. اضغط على الزر أدناه لبدء الفحص الفوري بالذكاء الاصطناعي."
                        : $"لم تخضع {entityType} للفحص المسبق وهي مقفلة احترازياً. اضغط على الزر أدناه لبدء الفحص الفوري بالذكاء الاصطناعي.";
                    ScanButton.Visibility = Visibility.Visible;
                    break;
            }
        }

        private static Brush GetErrorBrush()
        {
            if (Application.Current.Resources.TryGetValue("SystemControlErrorTextForegroundBrush", out var res) && res is Brush brush)
            {
                return brush;
            }

            return new SolidColorBrush(Color.FromArgb(255, 235, 87, 87));
        }

        private static Brush GetCautionBrush()
        {
            if (Application.Current.Resources.TryGetValue("SystemFillColorCautionBrush", out var res) && res is Brush brush)
            {
                return brush;
            }

            if (Application.Current.Resources.TryGetValue("SystemControlForegroundBaseMediumBrush", out var fallback) && fallback is Brush fallbackBrush)
            {
                return fallbackBrush;
            }

            return new SolidColorBrush(Color.FromArgb(255, 242, 153, 74));
        }

        private static Brush GetBaseHighBrush()
        {
            if (Application.Current.Resources.TryGetValue("SystemControlForegroundBaseHighBrush", out var res) && res is Brush brush)
            {
                return brush;
            }

            if (Application.Current.Resources.TryGetValue("DefaultTextForegroundThemeBrush", out var defaultText) && defaultText is Brush textBrush)
            {
                return textBrush;
            }

            if (Application.Current.RequestedTheme == ApplicationTheme.Light)
            {
                return new SolidColorBrush(Windows.UI.Colors.Black);
            }

            return new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
        }

        private async void OnScanClicked(object sender, RoutedEventArgs e)
        {
            if (_isScanning || _clientService == null || _currentVerdict == null || _currentVerdict.CanonicalId == 0)
            {
                return;
            }

            _isScanning = true;
            _scanCts?.Cancel();
            _scanCts?.Dispose();
            _scanCts = new System.Threading.CancellationTokenSource();
            var ct = _scanCts.Token;

            var targetCanonicalId = _currentVerdict.CanonicalId;

            ScanButton.IsEnabled = false;
            StateIcon.Visibility = Visibility.Collapsed;
            SyncRing.Visibility = Visibility.Visible;
            SyncRing.IsActive = true;
            TitleBlock.Text = "يجري الفحص المباشر...";
            DescriptionBlock.Text = "يتم تحليل آخر الرسائل والصور للتأكد من سلامة المحتوى...";

            try
            {
                string? username = null;
                if (_currentChat?.Type is ChatTypeSupergroup sg && _clientService != null && _clientService.TryGetSupergroup(sg.SupergroupId, out var supergroup))
                {
                    if (supergroup.HasActiveUsername(out var un))
                    {
                        username = un;
                    }
                }
                else if (_currentChat?.Type is ChatTypePrivate pc && _clientService != null && _clientService.TryGetUser(pc.UserId, out var botUser))
                {
                    if (botUser.HasActiveUsername(out var botUsername))
                    {
                        username = botUsername;
                    }
                }

                var scanResult = await AIChannelAnalyzer.InspectAsync(_clientService, targetCanonicalId, username, ct);

                if (_currentVerdict?.CanonicalId != targetCanonicalId)
                {
                    return;
                }

                var newStatus = scanResult.ResolveStatus();
                var newVerdict = new GateVerdict
                {
                    CanonicalId = targetCanonicalId,
                    Status = newStatus,
                    Reason = scanResult.Reason,
                    Confidence = scanResult.Confidence,
                    ReviewedBy = scanResult.ReviewedBy,
                    Timestamp = scanResult.ScannedAt
                };

                UpdateVerdict(newVerdict, _clientService, _navigationService, _currentChat);
                ScanCompleted?.Invoke();
            }
            catch (Exception ex)
            {
                Telegram.Logger.Warning($"[PuregramGateOverlay] Scan failed for {targetCanonicalId}: {ex.Message}");
                if (_currentVerdict?.CanonicalId != targetCanonicalId)
                {
                    return;
                }

                SyncRing.IsActive = false;
                SyncRing.Visibility = Visibility.Collapsed;
                StateIcon.Visibility = Visibility.Visible;
                StateIcon.Glyph = "\uE7BA"; // Warning / Error icon
                StateIcon.Foreground = GetErrorBrush();
                TitleBlock.Text = "فشل الفحص";
                DescriptionBlock.Text = $"حدث خطأ أثناء الاتصال بخادم الفحص: {ex.Message}";
            }
            finally
            {
                _isScanning = false;
                if (_currentVerdict?.CanonicalId == targetCanonicalId && ScanButton.Visibility == Visibility.Visible)
                {
                    ScanButton.IsEnabled = true;
                }
            }
        }

        private void OnBackClicked(object sender, RoutedEventArgs e)
        {
            if (_navigationService != null && _navigationService.CanGoBack)
            {
                _navigationService.GoBack();
            }
        }
    }
}
