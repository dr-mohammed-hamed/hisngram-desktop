//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using Telegram.Navigation.Services;
using Telegram.PureGram.Models;
using Telegram.PureGram.ViewModels;
using Telegram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Telegram.PureGram.UI
{
    /// <summary>
    /// Passive presentation layer for PureGram gate overlay.
    /// Strictly delegates all business logic, network I/O, and state to PuregramGateViewModel.
    /// Fully aligned with Constitution Principle I and Puregram MVVM standards.
    /// </summary>
    public sealed partial class PuregramGateOverlay : UserControl
    {
        public PuregramGateViewModel ViewModel { get; } = new();

        public Action? ScanCompleted
        {
            get => ViewModel.ScanCompleted;
            set => ViewModel.ScanCompleted = value;
        }

        public PuregramGateOverlay()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            RefreshVisualState();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            RefreshVisualState();
        }

        private void RefreshVisualState()
        {
            Visibility = ViewModel.OverlayVisibility;
            SyncRing.IsActive = ViewModel.IsSyncRingActive;
            SyncRing.Visibility = ViewModel.SyncRingVisibility;
            StateIcon.Visibility = ViewModel.StateIconVisibility;
            StateIcon.Glyph = ViewModel.Glyph;
            if (ViewModel.StateForeground != null)
            {
                StateIcon.Foreground = ViewModel.StateForeground;
            }

            TitleBlock.Text = ViewModel.Title;
            DescriptionBlock.Text = ViewModel.Description;

            ReasonBorder.Visibility = ViewModel.ReasonBorderVisibility;
            ReasonBlock.Text = ViewModel.Reason;

            var hasErrorDetails = !string.IsNullOrWhiteSpace(ViewModel.Reason) &&
                (ViewModel.CurrentVerdict?.Status == ChannelStatus.REVIEW || ViewModel.Reason.Contains("خطأ") || ViewModel.Reason.Contains("تعذر"));
            CopyErrorButton.Visibility = hasErrorDetails ? Visibility.Visible : Visibility.Collapsed;

            ScanButton.Visibility = ViewModel.ScanButtonVisibility;
            ScanButton.IsEnabled = ViewModel.IsScanButtonEnabled;
        }

        public void UpdateVerdict(GateVerdict? verdict, IClientService? clientService, INavigationService? navigationService, Chat? chat = null)
        {
            ViewModel.UpdateVerdict(verdict, clientService, navigationService, chat);
        }

        public void Clear()
        {
            ViewModel.Clear();
        }

        private async void OnScanClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                await ViewModel.ScanAsync();
            }
            catch (Exception ex)
            {
                Telegram.Logger.Warning($"[PuregramGateOverlay] Scan failed: {ex.Message}");
            }
        }

        private void OnBackClicked(object sender, RoutedEventArgs e)
        {
            ViewModel.GoBack(this);
        }
        private async void OnCopyErrorClicked(object sender, RoutedEventArgs e)
        {
            if (ViewModel.CopyErrorDetails())
            {
                CopyButtonText.Text = "تم نسخ التفاصيل للحافظة ✓";
                await System.Threading.Tasks.Task.Delay(2000);
                CopyButtonText.Text = "نسخ تفاصيل الخطأ";
            }
        }
    }
}
