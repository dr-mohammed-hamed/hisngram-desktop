//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Common;
using Telegram.Navigation;
using Telegram.Navigation.Services;
using Telegram.PureGram.AI;
using Telegram.PureGram.Guard;
using Telegram.PureGram.Models;
using Telegram.Services;
using Telegram.Td.Api;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Telegram.PureGram.ViewModels
{
    /// <summary>
    /// MVVM ViewModel responsible for PureGram interactive gate overlay state,
    /// inspection triggers, cancellations, and safe navigation exits.
    /// Eliminates network and async orchestration logic from View code-behind.
    /// </summary>
    public sealed class PuregramGateViewModel : BindableBase, IDisposable
    {
        private static readonly SolidColorBrush s_fallbackBlack = new(Colors.Black);
        private static readonly SolidColorBrush s_fallbackWhite = new(Colors.White);
        private GateVerdict? _currentVerdict;
        private IClientService? _clientService;
        private INavigationService? _navigationService;
        private Chat? _currentChat;

        private CancellationTokenSource? _scanCts;
        private bool _isScanning;

        private string _glyph = "\uE72E";
        private string _title = string.Empty;
        private string _description = string.Empty;
        private string _reason = string.Empty;
        private Brush? _stateForeground;

        private Visibility _overlayVisibility = Visibility.Collapsed;
        private Visibility _stateIconVisibility = Visibility.Visible;
        private Visibility _syncRingVisibility = Visibility.Collapsed;
        private Visibility _reasonBorderVisibility = Visibility.Collapsed;
        private Visibility _scanButtonVisibility = Visibility.Visible;
        private bool _isSyncRingActive;
        private bool _isScanButtonEnabled = true;

        public Action? ScanCompleted { get; set; }

        public GateVerdict? CurrentVerdict => _currentVerdict;

        public string Glyph
        {
            get => _glyph;
            set => Set(ref _glyph, value);
        }

        public string Title
        {
            get => _title;
            set => Set(ref _title, value);
        }

        public string Description
        {
            get => _description;
            set => Set(ref _description, value);
        }

        public string Reason
        {
            get => _reason;
            set => Set(ref _reason, value);
        }

        public Brush? StateForeground
        {
            get => _stateForeground;
            set => Set(ref _stateForeground, value);
        }

        public Visibility OverlayVisibility
        {
            get => _overlayVisibility;
            set => Set(ref _overlayVisibility, value);
        }

        public Visibility StateIconVisibility
        {
            get => _stateIconVisibility;
            set => Set(ref _stateIconVisibility, value);
        }

        public Visibility SyncRingVisibility
        {
            get => _syncRingVisibility;
            set => Set(ref _syncRingVisibility, value);
        }

        public Visibility ReasonBorderVisibility
        {
            get => _reasonBorderVisibility;
            set => Set(ref _reasonBorderVisibility, value);
        }

        public Visibility ScanButtonVisibility
        {
            get => _scanButtonVisibility;
            set => Set(ref _scanButtonVisibility, value);
        }

        public bool IsSyncRingActive
        {
            get => _isSyncRingActive;
            set => Set(ref _isSyncRingActive, value);
        }

        public bool IsScanButtonEnabled
        {
            get => _isScanButtonEnabled;
            set => Set(ref _isScanButtonEnabled, value);
        }

        public void Clear()
        {
            try
            {
                _scanCts?.Cancel();
                _scanCts?.Dispose();
            }
            catch { }
            finally
            {
                _scanCts = null;
                _isScanning = false;
            }

            _currentVerdict = null;
            _clientService = null;
            _navigationService = null;
            _currentChat = null;
            ScanCompleted = null;

            IsSyncRingActive = false;
            SyncRingVisibility = Visibility.Collapsed;
            OverlayVisibility = Visibility.Collapsed;
        }

        public void UpdateVerdict(GateVerdict? verdict, IClientService? clientService, INavigationService? navigationService, Chat? chat = null)
        {
            _currentVerdict = verdict;
            _clientService = clientService;
            _navigationService = navigationService;
            _currentChat = chat;

            if (verdict == null || verdict.IsOpen)
            {
                OverlayVisibility = Visibility.Collapsed;
                IsSyncRingActive = false;
                SyncRingVisibility = Visibility.Collapsed;
                return;
            }

            OverlayVisibility = Visibility.Visible;
            RenderVerdictState(verdict);
        }

        private void RenderVerdictState(GateVerdict verdict)
        {
            SyncRingVisibility = Visibility.Collapsed;
            IsSyncRingActive = false;
            StateIconVisibility = Visibility.Visible;
            ReasonBorderVisibility = Visibility.Collapsed;
            IsScanButtonEnabled = !_isScanning;

            bool isPrivate = _currentChat?.Type is ChatTypePrivate;
            bool isBot = false;
            bool isGroup = false;

            if (_currentChat?.Type is ChatTypePrivate pc)
            {
                if (_clientService != null && _clientService.TryGetUser(pc.UserId, out var u))
                {
                    isBot = u.Type is UserTypeBot;
                }
                else
                {
                    isBot = true;
                }
            }
            else if (_currentChat?.Type is ChatTypeBasicGroup || (_currentChat?.Type is ChatTypeSupergroup sg && !sg.IsChannel))
            {
                isGroup = true;
            }

            string entityName = isBot ? "البوت" : (isPrivate ? "المستخدم" : (isGroup ? "المجموعة" : "القناة"));
            string entityType = isBot ? "هذا البوت" : (isPrivate ? "هذا المستخدم" : (isGroup ? "هذه المجموعة" : "هذه القناة"));

            switch (verdict.Status)
            {
                case ChannelStatus.BLOCKED:
                    Glyph = "\uE7BA"; // Shield / Warning
                    StateForeground = GetErrorBrush();
                    Title = isBot ? "بوت محظور" : (isPrivate ? "مستخدم محظور" : (isGroup ? "مجموعة محظورة" : "قناة محظورة"));
                    Description = isBot
                        ? "تم حظر هذا البوت وخدماته حمايةً للنقاء العائلي والقيم الإسلامية."
                        : $"تم حظر {entityType} ومحتواها حمايةً للنقاء العائلي والقيم الإسلامية.";
                    if (!string.IsNullOrWhiteSpace(verdict.Reason))
                    {
                        Reason = $"سبب الحظر: {verdict.Reason}";
                        ReasonBorderVisibility = Visibility.Visible;
                    }
                    ScanButtonVisibility = Visibility.Collapsed;
                    break;

                case ChannelStatus.REVIEW:
                    Glyph = "\uE7BA";
                    StateForeground = GetCautionBrush();
                    Title = "قيد المراجعة والاستيثاق";
                    Description = $"تم قفل {entityType} احترازياً لوجود اشتباه في المحتوى أو الكلمات. يمكنك طلب فحص مباشر بالذكاء الاصطناعي لحسم الحكم.";
                    if (!string.IsNullOrWhiteSpace(verdict.Reason))
                    {
                        Reason = $"ملاحظة الفحص: {verdict.Reason}";
                        ReasonBorderVisibility = Visibility.Visible;
                    }
                    ScanButtonVisibility = Visibility.Visible;
                    break;

                case ChannelStatus.SYNCING:
                    StateIconVisibility = Visibility.Collapsed;
                    SyncRingVisibility = Visibility.Visible;
                    IsSyncRingActive = true;
                    Title = "يجري الفحص بالذكاء الاصطناعي...";
                    Description = $"يتم تحليل محتوى {entityName} عبر نماذج الفحص المتقدمة لحماية الأسرة، يرجى الانتظار لبضع ثوانٍ...";
                    ScanButtonVisibility = Visibility.Collapsed;
                    break;

                case ChannelStatus.UNKNOWN:
                default:
                    Glyph = "\uE72E"; // Lock
                    StateForeground = GetBaseHighBrush();
                    Title = "محتوى غير مفحوص";
                    Description = isBot
                        ? "لم يخضع هذا البوت للفحص المسبق وهو مقفل احترازياً. اضغط على الزر أدناه لبدء الفحص الفوري بالذكاء الاصطناعي."
                        : (isPrivate
                            ? "لم يخضع هذا المستخدم للفحص المسبق وهو مقفل احترازياً. اضغط على الزر أدناه لبدء الفحص الفوري بالذكاء الاصطناعي."
                            : $"لم تخضع {entityType} للفحص المسبق وهي مقفلة احترازياً. اضغط على الزر أدناه لبدء الفحص الفوري بالذكاء الاصطناعي.");
                    ScanButtonVisibility = Visibility.Visible;
                    break;
            }
        }

        public async Task ScanAsync()
        {
            if (_isScanning || _clientService == null || _currentVerdict == null || _currentVerdict.CanonicalId == 0)
            {
                return;
            }

            var targetCanonicalId = _currentVerdict.CanonicalId;

            try
            {
                _isScanning = true;
                try
                {
                    _scanCts?.Cancel();
                    _scanCts?.Dispose();
                }
                catch { }

                _scanCts = new CancellationTokenSource();
                var ct = _scanCts.Token;

                IsScanButtonEnabled = false;
                StateIconVisibility = Visibility.Collapsed;
                SyncRingVisibility = Visibility.Visible;
                IsSyncRingActive = true;
                Title = "يجري الفحص المباشر...";
                Description = "يتم تحليل آخر الرسائل والصور للتأكد من سلامة المحتوى...";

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

                BeginOnUIThread(() =>
                {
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
                });
            }
            catch (Exception ex)
            {
                Telegram.Logger.Warning($"[PuregramGateViewModel] Scan failed for {targetCanonicalId}: {ex.Message}");
                BeginOnUIThread(() =>
                {
                    if (_currentVerdict?.CanonicalId != targetCanonicalId)
                    {
                        return;
                    }

                    IsSyncRingActive = false;
                    SyncRingVisibility = Visibility.Collapsed;
                    StateIconVisibility = Visibility.Visible;
                    Glyph = "\uE7BA"; // Warning / Error icon
                    StateForeground = GetErrorBrush();
                    Title = "فشل الفحص";
                    Description = $"حدث خطأ أثناء الاتصال بخادم الفحص: {ex.Message}";
                });
            }
            finally
            {
                BeginOnUIThread(() =>
                {
                    _isScanning = false;
                    if (_currentVerdict?.CanonicalId == targetCanonicalId && ScanButtonVisibility == Visibility.Visible)
                    {
                        IsScanButtonEnabled = true;
                    }
                });
            }
        }

        public void BeginOnUIThread(Action action)
        {
            var dispatcher = _navigationService?.Dispatcher
                ?? WindowContext.Active?.Dispatcher
                ?? WindowContext.Main?.Dispatcher
                ?? WindowContext.Current?.Dispatcher
                ?? BootStrapper.Current?.Dispatcher;

            if (dispatcher != null)
            {
                dispatcher.Dispatch(() => action());
            }
            else
            {
                try
                {
                    action();
                }
                catch
                {
                }
            }
        }

        public void GoBack(FrameworkElement? visualElement = null)
        {
            if (_navigationService != null)
            {
                if (_navigationService.CanGoBack)
                {
                    _navigationService.GoBack();
                    return;
                }

                try
                {
                    _navigationService.Navigate(typeof(Telegram.Views.BlankPage));
                    return;
                }
                catch { }
            }

            if (visualElement != null)
            {
                var master = visualElement.GetParent<Telegram.Controls.MasterDetailView>();
                if (master?.NavigationService != null)
                {
                    if (master.NavigationService.CanGoBack)
                    {
                        master.NavigationService.GoBack();
                    }
                    else
                    {
                        master.NavigationService.Navigate(typeof(Telegram.Views.BlankPage));
                    }
                }
            }
        }

        private static Brush GetErrorBrush()
        {
            if (Application.Current.Resources.TryGetValue("SystemControlErrorTextForegroundBrush", out var res) && res is Brush brush)
            {
                return brush;
            }

            if (Application.Current.Resources.TryGetValue("SystemFillColorCriticalBrush", out var critical) && critical is Brush criticalBrush)
            {
                return criticalBrush;
            }

            if (Application.Current.Resources.TryGetValue("SystemControlForegroundAccentBrush", out var accent) && accent is Brush accentBrush)
            {
                return accentBrush;
            }

            return GetBaseHighBrush();
        }

        private static Brush GetCautionBrush()
        {
            if (Application.Current.Resources.TryGetValue("SystemFillColorCautionBrush", out var res) && res is Brush brush)
            {
                return brush;
            }

            if (Application.Current.Resources.TryGetValue("SystemFillColorAttentionBrush", out var attention) && attention is Brush attentionBrush)
            {
                return attentionBrush;
            }

            if (Application.Current.Resources.TryGetValue("SystemControlForegroundBaseMediumBrush", out var fallback) && fallback is Brush fallbackBrush)
            {
                return fallbackBrush;
            }

            return GetBaseHighBrush();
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

            if (Application.Current.Resources.TryGetValue("TextControlForeground", out var textControl) && textControl is Brush textControlBrush)
            {
                return textControlBrush;
            }

            return Application.Current.RequestedTheme == ApplicationTheme.Light ? s_fallbackBlack : s_fallbackWhite;
        }

        /// <summary>
        /// Copies current verdict error details to the Windows clipboard for troubleshooting.
        /// </summary>
        public bool CopyErrorDetails()
        {
            var textToCopy = !string.IsNullOrWhiteSpace(_reason) ? _reason : _description;
            if (string.IsNullOrWhiteSpace(textToCopy))
            {
                return false;
            }

            try
            {
                var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
                dataPackage.SetText(textToCopy);
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);
                return true;
            }
            catch (Exception ex)
            {
                Telegram.Logger.Warning($"[PuregramGateViewModel] Failed to copy error details: {ex.Message}");
                return false;
            }
        }

        public void Dispose()
        {
            Clear();
        }
    }
}
