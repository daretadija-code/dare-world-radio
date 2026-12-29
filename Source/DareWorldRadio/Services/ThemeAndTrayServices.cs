// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed record RadioThemeDefinition(
    int Index,
    string Id,
    string DisplayName,
    string Subtitle,
    string IconGlyph,
    AppTheme LegacyTheme,
    string AppBackground,
    string SidebarBackground,
    string SidebarBrandBackground,
    string CardBackground,
    string CardAltBackground,
    string PlayerBarBackground,
    string BorderColor,
    string PrimaryText,
    string SecondaryText,
    string Accent,
    string AccentHover,
    string AccentText,
    string HoverBackground,
    string SelectedBackground,
    string SelectedText,
    string FocusBorder,
    string Danger,
    string Success,
    string InputBackground,
    string ListAltRow,
    string BadgeBackground,
    string BadgeText,
    string StatAccent,
    string HeroStart,
    string HeroEnd)
{
    public System.Windows.Media.Brush PreviewBackgroundBrush => ThemeService.FreezeBrush(AppBackground);
    public System.Windows.Media.Brush PreviewSidebarBrush => ThemeService.FreezeBrush(SidebarBackground);
    public System.Windows.Media.Brush PreviewCardBrush => ThemeService.FreezeBrush(CardBackground);
    public System.Windows.Media.Brush PreviewAccentBrush => ThemeService.FreezeBrush(Accent);
    public System.Windows.Media.Brush PreviewTextBrush => ThemeService.FreezeBrush(PrimaryText);
    public System.Windows.Media.Brush PreviewBorderBrush => ThemeService.FreezeBrush(BorderColor);
    public string AccessibleLabel => $"{Index} / 16: {DisplayName} — {Subtitle}";
    public override string ToString() => $"{Index}. {DisplayName}";
}

public static class RadioThemeCatalog
{
    public const string DefaultThemeId = "midnight-broadcast";

    public static readonly IReadOnlyList<RadioThemeDefinition> Themes =
    [
        new(1, "midnight-broadcast", "Midnight Broadcast", "Tamni studijski radio (podrazumevano)", "📻", AppTheme.Dark,
            "#0A1222", "#0E1930", "#132344", "#15233E", "#1D3054", "#0C172B", "#273E66",
            "#F8FAFC", "#CBD5E1", "#2563EB", "#3B82F6", "#FFFFFF", "#223860", "#1D4ED8", "#FFFFFF",
            "#38BDF8", "#EF4444", "#22C55E", "#081020", "#111E36", "#1B3668", "#7DD3FC", "#38BDF8", "#142952", "#1A3566"),

        new(2, "daylight-studio", "Daylight Studio", "Čista svetla tema za dnevni rad", "☀", AppTheme.Light,
            "#F1F5F9", "#E2E8F0", "#DBEAFE", "#FFFFFF", "#F8FAFC", "#E2E8F0", "#CBD5E1",
            "#0F172A", "#475569", "#1D4ED8", "#2563EB", "#FFFFFF", "#E2E8F0", "#1D4ED8", "#FFFFFF",
            "#0284C7", "#DC2626", "#16A34A", "#FFFFFF", "#F8FAFC", "#DBEAFE", "#1E40AF", "#0369A1", "#EFF6FF", "#DBEAFE"),

        new(3, "oceanic-fm", "Oceanic FM", "Duboki okeanski plavi FM signal", "🌊", AppTheme.Blue,
            "#071A2F", "#0A2540", "#0E3256", "#0F2D4A", "#153B5E", "#081E36", "#1E4E79",
            "#F0F9FF", "#BAE6FD", "#0284C7", "#0EA5E9", "#FFFFFF", "#164E63", "#0369A1", "#FFFFFF",
            "#38BDF8", "#F43F5E", "#10B981", "#051426", "#0C243D", "#0C4A6E", "#7DD3FC", "#38BDF8", "#0C3559", "#0E4A73"),

        new(4, "emerald-signal", "Emerald Signal", "Zeleni radio-prijemnik i smaragdni tonovi", "📡", AppTheme.Green,
            "#071E17", "#0B2920", "#103B2E", "#0F3126", "#164234", "#08221A", "#1F5B48",
            "#ECFDF5", "#A7F3D0", "#059669", "#10B981", "#FFFFFF", "#154D3B", "#047857", "#FFFFFF",
            "#34D399", "#EF4444", "#22C55E", "#051711", "#0C2920", "#064E3B", "#6EE7B7", "#34D399", "#0B3A2C", "#11513E"),

        new(5, "high-contrast-aaa", "High Contrast AAA", "Maksimalni kontrast za slabovide korisnike", "♿", AppTheme.HighContrast,
            "#000000", "#000000", "#000000", "#000000", "#111111", "#000000", "#FFFFFF",
            "#FFFFFF", "#FFFF00", "#FFFF00", "#FFD700", "#000000", "#1F1F1F", "#00FFFF", "#000000",
            "#00FF00", "#FF4444", "#00FF00", "#000000", "#0D0D0D", "#FFFF00", "#000000", "#00FFFF", "#000000", "#111111"),

        new(6, "vintage-tube-amber", "Vintage Tube Amber", "Lampaški radio — topli ćilibar i orah", "🎛", AppTheme.Dark,
            "#1A120B", "#241910", "#322215", "#2B1E13", "#382718", "#1F150D", "#5C3E24",
            "#FEF3C7", "#FDE68A", "#D97706", "#F59E0B", "#FFFFFF", "#422C1A", "#B45309", "#FFFFFF",
            "#FBBF24", "#EF4444", "#22C55E", "#140D07", "#23180F", "#451A03", "#FCD34D", "#F59E0B", "#3A2512", "#4E3219"),

        new(7, "vinyl-nocturne", "Vinyl Nocturne", "Grafitni vinil i zlatna igla gramofona", "💿", AppTheme.Dark,
            "#111114", "#18181C", "#222228", "#1C1C22", "#26262E", "#141418", "#3B3B47",
            "#FAFAFA", "#D4D4D8", "#CA8A04", "#EAB308", "#000000", "#2C2C36", "#A16207", "#FFFFFF",
            "#FACC15", "#EF4444", "#22C55E", "#0C0C0F", "#17171C", "#422006", "#FDE047", "#EAB308", "#231F14", "#332B18"),

        new(8, "balkan-sunset", "Balkan Sunset", "Večernji etar — tamni bordo i zalazak sunca", "🌅", AppTheme.Dark,
            "#1B0E14", "#26131C", "#361A27", "#2D1721", "#3D1F2D", "#201018", "#613047",
            "#FFF1F2", "#FECDD3", "#E11D48", "#F43F5E", "#FFFFFF", "#472234", "#BE123C", "#FFFFFF",
            "#FB7185", "#EF4444", "#22C55E", "#140A0F", "#24121A", "#4C0519", "#FDA4AF", "#FB923C", "#3D1827", "#542235"),

        new(9, "nordic-frost", "Nordic Frost", "Svetla skandinavska ledena tema", "❄", AppTheme.Light,
            "#ECFEFF", "#CFFAFE", "#A5F3FC", "#FFFFFF", "#F0FDFA", "#E0F2FE", "#99F6E4",
            "#0F172A", "#334155", "#0284C7", "#0369A1", "#FFFFFF", "#E0F2FE", "#0369A1", "#FFFFFF",
            "#0EA5E9", "#DC2626", "#059669", "#FFFFFF", "#F0F9FF", "#CFFAFE", "#0E7490", "#0284C7", "#E0F2FE", "#CFFAFE"),

        new(10, "cyber-synthwave", "Cyber Synthwave", "Noćni FM synth — ljubičasta i neon cijan", "⚡", AppTheme.Dark,
            "#120A24", "#1A0F33", "#26164A", "#20123D", "#2D1A54", "#150C2B", "#4C2E85",
            "#F5F3FF", "#DDD6FE", "#9333EA", "#A855F7", "#FFFFFF", "#352063", "#7E22CE", "#FFFFFF",
            "#22D3EE", "#F43F5E", "#34D399", "#0D071A", "#190E30", "#3B0764", "#67E8F9", "#22D3EE", "#2A1454", "#3E1D7A"),

        new(11, "acoustic-wood", "Acoustic Wood", "Klasični drveni radio — mahagoni i krem", "🎻", AppTheme.Dark,
            "#1C1412", "#261B18", "#342521", "#2D201C", "#3B2A25", "#211714", "#5E433B",
            "#FDF8F6", "#E7D5CF", "#B45309", "#D97706", "#FFFFFF", "#45312B", "#9A3412", "#FFFFFF",
            "#FDBA74", "#EF4444", "#22C55E", "#150F0D", "#251A17", "#431407", "#FED7AA", "#F59E0B", "#3B2620", "#4F332B"),

        new(12, "emerald-jazz-club", "Emerald Jazz Club", "Džez klub — duboka tirkizna i mesing", "🎷", AppTheme.Green,
            "#081C1E", "#0C272A", "#12383C", "#103034", "#174147", "#0A2124", "#245D63",
            "#F0FDFA", "#CCFBF1", "#0D9488", "#14B8A6", "#FFFFFF", "#1B4E54", "#0F766E", "#FFFFFF",
            "#FBBF24", "#F43F5E", "#22C55E", "#061517", "#0D272A", "#134E4A", "#5EEAD4", "#FBBF24", "#113B40", "#175057"),

        new(13, "crimson-on-air", "Crimson On-Air", "Emitovanje uživo — studijska crna i ON-AIR crvena", "🔴", AppTheme.Dark,
            "#120B0D", "#1B1114", "#29181D", "#221519", "#2F1D23", "#160D10", "#52303A",
            "#FEF2F2", "#FECACA", "#DC2626", "#EF4444", "#FFFFFF", "#3B222A", "#B91C1C", "#FFFFFF",
            "#F87171", "#EF4444", "#22C55E", "#0C0708", "#1B1013", "#450A0A", "#FCA5A5", "#F87171", "#33161D", "#4A1E29"),

        new(14, "solar-sand", "Solar Sand", "Topla peščana svetla tema bez odsjaja", "🏜", AppTheme.Light,
            "#FAF5EB", "#F3E8D2", "#EBD9B7", "#FFFDF9", "#F7EFE0", "#EFE2C8", "#D6C29F",
            "#292116", "#5C4D38", "#B45309", "#D97706", "#FFFFFF", "#EFE2C8", "#B45309", "#FFFFFF",
            "#D97706", "#DC2626", "#15803D", "#FFFFFF", "#F8F1E3", "#FEF3C7", "#92400E", "#B45309", "#F5E9D3", "#EAD8B8"),

        new(15, "slate-minimal", "Slate Minimal", "Moderna antracit siva i čelično plava", "🎚", AppTheme.Dark,
            "#111827", "#1F2937", "#273449", "#1F2937", "#2B374B", "#161F2E", "#374151",
            "#F9FAFB", "#D1D5DB", "#4F46E5", "#6366F1", "#FFFFFF", "#374151", "#4338CA", "#FFFFFF",
            "#818CF8", "#EF4444", "#22C55E", "#0D131F", "#1A2332", "#312E81", "#C7D2FE", "#818CF8", "#1F2937", "#2E3B52"),

        new(16, "deep-space-shortwave", "Deep Space Shortwave", "Kratkotalasni kosmos — indigo i srebrna", "🛰", AppTheme.Blue,
            "#090D1A", "#10162B", "#182142", "#141C36", "#1D284D", "#0C1124", "#2F3E73",
            "#EEF2FF", "#C7D2FE", "#6366F1", "#818CF8", "#FFFFFF", "#253361", "#4F46E5", "#FFFFFF",
            "#A5B4FC", "#F43F5E", "#34D399", "#060912", "#10172E", "#1E1B4B", "#C7D2FE", "#A5B4FC", "#151D3D", "#222E5E")
    ];

    public static RadioThemeDefinition ResolveById(string? id, AppTheme fallback = AppTheme.Dark)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            var match = Themes.FirstOrDefault(t => t.Id.Equals(id.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        return ResolveFromLegacyTheme(fallback);
    }

    public static RadioThemeDefinition ResolveFromLegacyTheme(AppTheme theme)
    {
        var effective = theme == AppTheme.System ? ThemeService.DetectWindowsSystemTheme() : theme;
        return effective switch
        {
            AppTheme.Light => Themes[1],
            AppTheme.Blue => Themes[2],
            AppTheme.Green => Themes[3],
            AppTheme.HighContrast => Themes[4],
            _ => Themes[0]
        };
    }
}

public sealed class ThemeService
{
    private ResourceDictionary? _currentThemeDict;

    public static SolidColorBrush FreezeBrush(string hex)
    {
        var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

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

    public static ResourceDictionary BuildThemeDictionary(RadioThemeDefinition def)
    {
        var dict = new ResourceDictionary
        {
            ["AppBackgroundBrush"] = FreezeBrush(def.AppBackground),
            ["SidebarBackgroundBrush"] = FreezeBrush(def.SidebarBackground),
            ["SidebarBrandBackgroundBrush"] = FreezeBrush(def.SidebarBrandBackground),
            ["CardBackgroundBrush"] = FreezeBrush(def.CardBackground),
            ["CardAltBackgroundBrush"] = FreezeBrush(def.CardAltBackground),
            ["PlayerBarBackgroundBrush"] = FreezeBrush(def.PlayerBarBackground),
            ["PlayerBarAccentBorderBrush"] = FreezeBrush(def.Accent),
            ["BorderBrushColor"] = FreezeBrush(def.BorderColor),
            ["PrimaryTextBrush"] = FreezeBrush(def.PrimaryText),
            ["SecondaryTextBrush"] = FreezeBrush(def.SecondaryText),
            ["AccentBrush"] = FreezeBrush(def.Accent),
            ["AccentHoverBrush"] = FreezeBrush(def.AccentHover),
            ["AccentTextBrush"] = FreezeBrush(def.AccentText),
            ["HoverBackgroundBrush"] = FreezeBrush(def.HoverBackground),
            ["SelectedBackgroundBrush"] = FreezeBrush(def.SelectedBackground),
            ["SelectedTextBrush"] = FreezeBrush(def.SelectedText),
            ["FocusBorderBrush"] = FreezeBrush(def.FocusBorder),
            ["DangerBrush"] = FreezeBrush(def.Danger),
            ["SuccessBrush"] = FreezeBrush(def.Success),
            ["InputBackgroundBrush"] = FreezeBrush(def.InputBackground),
            ["ListAltRowBrush"] = FreezeBrush(def.ListAltRow),
            ["BadgeBackgroundBrush"] = FreezeBrush(def.BadgeBackground),
            ["BadgeTextBrush"] = FreezeBrush(def.BadgeText),
            ["StatAccentBrush"] = FreezeBrush(def.StatAccent)
        };

        var hero = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        hero.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(def.HeroStart), 0));
        hero.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(def.HeroEnd), 1));
        hero.Freeze();
        dict["BrandHeroBackgroundBrush"] = hero;

        return dict;
    }

    public void ApplyTheme(AppTheme theme, double fontSize, bool highContrastOverride)
    {
        var def = highContrastOverride
            ? RadioThemeCatalog.Themes[4]
            : RadioThemeCatalog.ResolveFromLegacyTheme(theme);
        ApplyThemeDefinition(def, fontSize);
    }

    public void ApplyThemeById(string? themeId, AppTheme fallbackTheme, double fontSize, bool highContrastOverride)
    {
        var def = highContrastOverride
            ? RadioThemeCatalog.Themes[4]
            : RadioThemeCatalog.ResolveById(themeId, fallbackTheme);
        ApplyThemeDefinition(def, fontSize);
    }

    public void ApplyThemeDefinition(RadioThemeDefinition def, double fontSize)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        var newDict = BuildThemeDictionary(def);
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
    private System.Windows.Forms.ContextMenuStrip? _menu;
    private System.Windows.Forms.ToolStripMenuItem? _openItem;
    private System.Windows.Forms.ToolStripMenuItem? _playPauseItem;
    private System.Windows.Forms.ToolStripMenuItem? _stopItem;
    private System.Windows.Forms.ToolStripMenuItem? _recordItem;
    private System.Windows.Forms.ToolStripMenuItem? _muteItem;
    private System.Windows.Forms.ToolStripMenuItem? _exitItem;
    private System.Drawing.Icon? _icon;
    private readonly LogService _log;
    private bool? _lastIsPlaying;
    private bool? _lastIsRecording;
    private bool? _lastIsMuted;
    private string? _lastTooltipText;

    public bool IsAvailable => _notifyIcon is not null && _notifyIcon.Visible;

    public event EventHandler? RestoreRequested;
    public event EventHandler? PlayPauseRequested;
    public event EventHandler? StopRequested;
    public event EventHandler? ToggleRecordingRequested;
    public event EventHandler? ToggleMuteRequested;
    public event EventHandler? LeftClickRequested;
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
            if (File.Exists(iconPath))
            {
                _icon = new System.Drawing.Icon(iconPath);
            }
            else
            {
                var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/DareWorldRadio;component/Assets/app.ico"));
                if (streamInfo is not null)
                {
                    _icon = new System.Drawing.Icon(streamInfo.Stream);
                }
            }

            _menu = new System.Windows.Forms.ContextMenuStrip();
            _openItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_Open"], null, (_, _) => RestoreRequested?.Invoke(this, EventArgs.Empty));
            _openItem.Font = new System.Drawing.Font(_openItem.Font, System.Drawing.FontStyle.Bold);
            _playPauseItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_PlayPause"], null, (_, _) => PlayPauseRequested?.Invoke(this, EventArgs.Empty));
            _stopItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_Stop"], null, (_, _) => StopRequested?.Invoke(this, EventArgs.Empty));
            _recordItem = new System.Windows.Forms.ToolStripMenuItem(loc["Rec_Menu_StartStop"], null, (_, _) => ToggleRecordingRequested?.Invoke(this, EventArgs.Empty));
            _muteItem = new System.Windows.Forms.ToolStripMenuItem(loc["Btn_Mute"], null, (_, _) => ToggleMuteRequested?.Invoke(this, EventArgs.Empty));
            _exitItem = new System.Windows.Forms.ToolStripMenuItem(loc["Tray_Exit"], null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

            _menu.Items.Add(_openItem);
            _menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            _menu.Items.Add(_playPauseItem);
            _menu.Items.Add(_stopItem);
            _menu.Items.Add(_recordItem);
            _menu.Items.Add(_muteItem);
            _menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            _menu.Items.Add(_exitItem);

            _notifyIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = _icon ?? System.Drawing.SystemIcons.Application,
                Text = "Dare World Radio",
                Visible = true,
                ContextMenuStrip = _menu
            };
            _notifyIcon.DoubleClick += (_, _) => RestoreRequested?.Invoke(this, EventArgs.Empty);
            _notifyIcon.MouseClick += (_, e) =>
            {
                if (e.Button == System.Windows.Forms.MouseButtons.Left)
                {
                    LeftClickRequested?.Invoke(this, EventArgs.Empty);
                }
            };
        }
        catch (Exception ex)
        {
            _log.Warn("Could not initialize system tray icon.", ex);
        }
    }

    /// <summary>
    /// Ensures the notification area icon stays visible (for example after Windows Explorer restarts).
    /// </summary>
    public void EnsureVisible()
    {
        if (_notifyIcon is null) return;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Visible = true;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not refresh system tray icon visibility.", ex);
        }
    }

    public void UpdatePlaybackState(bool isPlaying, bool isRecording, bool isMuted, string? stationName, string? songTitle = null)
    {
        try
        {
            if (_playPauseItem is not null && _lastIsPlaying != isPlaying)
            {
                _playPauseItem.Checked = isPlaying;
                _lastIsPlaying = isPlaying;
            }
            if (_recordItem is not null && _lastIsRecording != isRecording)
            {
                _recordItem.Checked = isRecording;
                _lastIsRecording = isRecording;
            }
            if (_muteItem is not null && _lastIsMuted != isMuted)
            {
                _muteItem.Checked = isMuted;
                _lastIsMuted = isMuted;
            }
        }
        catch { }
        UpdateNowPlayingTooltip(stationName, songTitle);
    }

    public void UpdateLanguage(LocalizationService loc)
    {
        try
        {
            if (_openItem is not null) _openItem.Text = loc["Tray_Open"];
            if (_playPauseItem is not null) _playPauseItem.Text = loc["Tray_PlayPause"];
            if (_stopItem is not null) _stopItem.Text = loc["Tray_Stop"];
            if (_recordItem is not null) _recordItem.Text = loc["Rec_Menu_StartStop"];
            if (_muteItem is not null) _muteItem.Text = loc["Btn_Mute"];
            if (_exitItem is not null) _exitItem.Text = loc["Tray_Exit"];
        }
        catch { }
    }

    public void UpdateNowPlayingTooltip(string? stationName, string? songTitle = null)
    {
        if (string.IsNullOrWhiteSpace(stationName))
        {
            UpdateTooltip("Dare World Radio");
            return;
        }
        var text = string.IsNullOrWhiteSpace(songTitle)
            ? $"Dare World Radio — {stationName}"
            : $"{stationName}: {songTitle}";
        UpdateTooltip(text);
    }

    public void UpdateTooltip(string text)
    {
        if (_notifyIcon is null) return;
        try
        {
            // NotifyIcon.Text has a 63-char limit in WinForms; skip unchanged values
            // to avoid redundant synchronous Shell_NotifyIconW IPC calls to explorer.exe.
            var safe = string.IsNullOrWhiteSpace(text) ? "Dare World Radio" : text;
            var truncated = safe.Length > 63 ? safe[..60] + "..." : safe;
            if (string.Equals(_lastTooltipText, truncated, StringComparison.Ordinal)) return;
            _notifyIcon.Text = truncated;
            _lastTooltipText = truncated;
        }
        catch { }
    }

    public void Dispose()
    {
        if (_notifyIcon is not null)
        {
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch { }
            _notifyIcon = null;
        }
        if (_menu is not null)
        {
            try { _menu.Dispose(); } catch { }
            _menu = null;
        }
        if (_icon is not null)
        {
            try { _icon.Dispose(); } catch { }
            _icon = null;
        }
    }
}
