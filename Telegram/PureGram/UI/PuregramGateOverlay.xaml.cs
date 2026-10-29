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
            ScanButton.IsEnabled = true;

            switch (verdict.Status)
            {
                case ChannelStatus.BLOCKED:
                    StateIcon.Glyph = "\uE7BA"; // Shield / Warning
                    StateIcon.Foreground = GetErrorBrush();
                    TitleBlock.Text = "قناة محظورة";
                    DescriptionBlock.Text = "تم حظر هذه القناة ومحتواها حمايةً للنقاء العائلي والقيم الإسلامية.";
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
                    DescriptionBlock.Text = "تم قفل هذه القناة احترازياً لوجود اشتباه في المحتوى أو الكلمات. يمكنك طلب فحص مباشر بالذكاء الاصطناعي لحسم الحكم.";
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
                    TitleBlock.Text = "جاري الفحص بالذكاء الاصطناعي...";
                    DescriptionBlock.Text = "يتم تحليل محتوى القناة عبر نماذج الفحص المتقدمة لحماية الأسرة، يرجى الانتظار ثوانٍ معدودة...";
                    ScanButton.Visibility = Visibility.Collapsed;
                    break;

                case ChannelStatus.UNKNOWN:
                default:
                    StateIcon.Glyph = "\uE72E"; // Lock
                    StateIcon.Foreground = GetBaseHighBrush();
                    TitleBlock.Text = "محتوى غير مفحوص";
                    DescriptionBlock.Text = "لم تخضع هذه القناة للفحص المسبق وهي مقفلة احترازياً. اضغط على الزر أدناه لبدء الفحص الفوري بالذكاء الاصطناعي.";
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

            return new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
        }

        private async void OnScanClicked(object sender, RoutedEventArgs e)
        {
            if (_clientService == null || _currentVerdict == null || _currentVerdict.CanonicalId == 0)
            {
                return;
            }

            var targetCanonicalId = _currentVerdict.CanonicalId;

            ScanButton.IsEnabled = false;
            StateIcon.Visibility = Visibility.Collapsed;
            SyncRing.Visibility = Visibility.Visible;
            SyncRing.IsActive = true;
            TitleBlock.Text = "جاري الفحص المباشر...";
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
                    if (botUser.Usernames?.ActiveUsernames != null && botUser.Usernames.ActiveUsernames.Count > 0)
                    {
                        username = botUser.Usernames.ActiveUsernames[0];
                    }
                }

                var scanResult = await AIChannelAnalyzer.InspectAsync(_clientService, targetCanonicalId, username);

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
            }
            catch (Exception ex)
            {
                if (_currentVerdict?.CanonicalId != targetCanonicalId)
                {
                    return;
                }

                ScanButton.IsEnabled = true;
                SyncRing.IsActive = false;
                SyncRing.Visibility = Visibility.Collapsed;
                StateIcon.Visibility = Visibility.Visible;
                TitleBlock.Text = "فشل الفحص";
                DescriptionBlock.Text = $"حدث خطأ أثناء الاتصال بخادم الفحص: {ex.Message}";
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
