// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;

namespace DareWorldRadio.Views;

public partial class NowPlayingWindow : Window
{
    private static readonly Uri FallbackLogoUri =
        new("pack://application:,,,/DareWorldRadio;component/Assets/app.png", UriKind.Absolute);

    private readonly MainViewModel _vm;

    public NowPlayingWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        LoadStationLogo(vm.CurrentStation?.Favicon);
        _vm.PropertyChanged += OnViewModelPropertyChanged;
        Closed += (_, _) => _vm.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentStation))
        {
            Dispatcher.BeginInvoke(() => LoadStationLogo(_vm.CurrentStation?.Favicon));
        }
    }

    private void LoadStationLogo(string? faviconUrl)
    {
        // Always start with clean neutral Dare World Radio graphic so no broken image ever appears
        SetFallbackLogo();

        if (string.IsNullOrWhiteSpace(faviconUrl) ||
            (!faviconUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
             !faviconUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(faviconUrl.Trim(), UriKind.Absolute);
            bmp.DecodePixelWidth = 128;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DownloadFailed += (_, _) => SetFallbackLogo();
            bmp.DecodeFailed += (_, _) => SetFallbackLogo();
            bmp.DownloadCompleted += (_, _) =>
            {
                if (bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
                    StationLogoImage.Source = bmp;
            };
            bmp.EndInit();
            if (!bmp.IsDownloading && bmp.PixelWidth > 0)
            {
                StationLogoImage.Source = bmp;
            }
        }
        catch
        {
            SetFallbackLogo();
        }
    }

    private void SetFallbackLogo()
    {
        try
        {
            StationLogoImage.Source = new BitmapImage(FallbackLogoUri);
        }
        catch { }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        var copyGesture = _vm.SettingsService.Current.Shortcuts.GetValueOrDefault(ShortcutActionNames.CopyStreamUrl) ?? "Ctrl+Shift+C";
        if (ShortcutParser.Matches(e, copyGesture))
        {
            _vm.CopyStationUrl(_vm.CurrentStation);
            e.Handled = true;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
