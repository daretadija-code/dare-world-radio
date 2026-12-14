// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Windows;
using Microsoft.Win32;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class ThemeService
{
    private ResourceDictionary? _currentThemeDict;

    public static AppTheme DetectWindowsSystemTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int lightVal)
            {
                return lightVal == 1 ? AppTheme.Light : AppTheme.Dark;
            }
        }
        catch { }
        return AppTheme.Dark;
    }

    public static AppTheme ResolveEffectiveTheme(AppTheme theme, bool highContrastOverride)
    {
        if (highContrastOverride) return AppTheme.HighContrast;
        if (theme == AppTheme.System) return DetectWindowsSystemTheme();
        return theme;
    }

    public void ApplyTheme(AppTheme theme, double fontSize, bool highContrastOverride)
    {
        var effectiveTheme = ResolveEffectiveTheme(theme, highContrastOverride);
        var uriPath = effectiveTheme switch
        {
            AppTheme.Light => "Themes/LightTheme.xaml",
            AppTheme.Blue => "Themes/BlueTheme.xaml",
            AppTheme.Green => "Themes/GreenTheme.xaml",
            AppTheme.HighContrast => "Themes/HighContrastTheme.xaml",
            _ => "Themes/DarkTheme.xaml"
        };

        var app = System.Windows.Application.Current;
        if (app is null) return;

        var newDict = new ResourceDictionary
        {
            Source = new Uri(uriPath, UriKind.Relative)
        };

        if (_currentThemeDict is not null)
        {
            app.Resources.MergedDictionaries.Remove(_currentThemeDict);
        }

        app.Resources.MergedDictionaries.Add(newDict);
        _currentThemeDict = newDict;

        var clampedSize = Math.Clamp(fontSize, 11, 24);
        app.Resources["AppFontSize"] = clampedSize;
        app.Resources["AppSmallFontSize"] = Math.Max(10, clampedSize - 2);
        app.Resources["AppLargeFontSize"] = clampedSize + 3;
        app.Resources["AppHeaderFontSize"] = clampedSize + 6;
        app.Resources["AppTitleFontSize"] = clampedSize + 10;

        ApplyLanguageFont(LocalizationService.Instance?.CurrentLanguageCode);
    }

    public void ApplyLanguageFont(string? languageCode)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        var fontName = LocalizationService.GetPreferredFontFamilyName(languageCode);
        app.Resources["AppFontFamily"] = new System.Windows.Media.FontFamily(fontName);
    }
}

public sealed class TrayIconService : IDisposable
{
    private System.Windows.Forms.NotifyIcon? _notifyIcon;
    private System.Windows.Forms.ToolStripMenuItem? _openItem;
    private System.Windows.Forms.ToolStripMenuItem? _playPauseItem;
    private System.Windows.Forms.ToolStripMenuItem? _stopItem;
    private System.Windows.Forms.ToolStripMenuItem? _exitItem;
    private readonly LogService _log;

    public event EventHandler? RestoreRequested;
    public event EventHandler? PlayPauseRequested;
    public event EventHandler? StopRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService(LogService log)
    {
        _log = log;
    }

    public void Initialize(LocalizationService loc)
    {
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            System.Drawing.Icon? icon = null;
            if (File.Exists(iconPath))
            {
                icon = new System.Drawing.Icon(iconPath);
            }
            else
            {
                var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/DareWorldRadio;component/Assets/app.ico"));
                if (streamInfo is not null)
                {
                    icon = new System.Drawing.Icon(streamInfo.Stream);
                }
            }

            var menu = new System.Windows.Forms.ContextMenuStrip();
            _openItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_Open"], null, (_, _) => RestoreRequested?.Invoke(this, EventArgs.Empty));
            _playPauseItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_PlayPause"], null, (_, _) => PlayPauseRequested?.Invoke(this, EventArgs.Empty));
            _stopItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_Stop"], null, (_, _) => StopRequested?.Invoke(this, EventArgs.Empty));
            _exitItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_Exit"], null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

            menu.Items.Add(_openItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(_playPauseItem);
            menu.Items.Add(_stopItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(_exitItem);

            _notifyIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = icon ?? System.Drawing.SystemIcons.Application,
                Text = "Dare World Radio",
                Visible = true,
                ContextMenuStrip = menu
            };
            _notifyIcon.DoubleClick += (_, _) => RestoreRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not initialize system tray icon.", ex);
        }
    }

    public void UpdateLanguage(LocalizationService loc)
    {
        try
        {
            if (_openItem is not null) _openItem.Text = loc["Tray_Open"];
            if (_playPauseItem is not null) _playPauseItem.Text = loc["Tray_PlayPause"];
            if (_stopItem is not null) _stopItem.Text = loc["Tray_Stop"];
            if (_exitItem is not null) _exitItem.Text = loc["Tray_Exit"];
        }
        catch { }
    }

    public void UpdateTooltip(string text)
    {
        if (_notifyIcon is null) return;
        try
        {
            // NotifyIcon.Text has a 63-char limit in WinForms
            var safe = string.IsNullOrWhiteSpace(text) ? "Dare World Radio" : text;
            _notifyIcon.Text = safe.Length > 63 ? safe[..60] + "..." : safe;
        }
        catch { }
    }

    public void Dispose()
    {
        if (_notifyIcon is null) return;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch { }
        _notifyIcon = null;
    }
}
