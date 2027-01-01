// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version402Tests
{
    private static string GetRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "version.json")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Version402_Metadata_SidebarOnly_NineHomeCards_And_DedicatedTrayExitButtons()
    {
        var root = GetRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.7.1", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.1.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal("v4.7.1", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Contains(vDoc.RootElement.GetProperty("releasePlatform").GetString(), new[] { "windows", "both", "all" });
        Assert.Equal("4.7.1", LicenseContentProvider.AppVersion);

        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"));
        // 4.0.4: Both ClassicMenuBar (default, from v4.0.1) AND SidebarBorder (new menu) exist side by side
        Assert.Contains("x:Name=\"ClassicMenuBar\"", mainXaml);
        Assert.Contains("x:Name=\"SidebarBorder\"", mainXaml);
        // 4.0.5: Header Equalizer quick button restored alongside dedicated Settings -> Equalizer tab
        Assert.Contains("x:Name=\"HeaderEqualizerButton\"", mainXaml);
        // Dedicated Minimize to System Tray + emphasized Exit buttons exist
        Assert.Contains("x:Name=\"SidebarMinimizeToTrayButton\"", mainXaml);
        Assert.Contains("x:Name=\"SidebarExitButton\"", mainXaml);
        // 9 Home Screen Cards present
        Assert.Contains("x:Name=\"HomeNineCardsGrid\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardFile\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardPlayback\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardStations\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardFavorites\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardRecording\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardView\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardTools\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardSettings\"", mainXaml);
        Assert.Contains("x:Name=\"HomeCardHelp\"", mainXaml);
        // Full station context menu shared across station lists
        Assert.Contains("x:Key=\"FullStationContextMenu\"", mainXaml);

        var settingsXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"));
        Assert.Contains("x:Name=\"TabMenuLayout\"", settingsXaml);
        Assert.Contains("x:Name=\"TabEqualizer\"", settingsXaml);
        Assert.Contains("x:Name=\"ThemeGalleryListBox\"", settingsXaml);
        Assert.Contains("x:Name=\"SelectedThemeCounterTextBlock\"", settingsXaml);
        Assert.Contains("x:Name=\"ResetAppearanceButton\"", settingsXaml);
    }

    [Fact]
    public void SixteenOriginalRadioThemes_AreDefined_Unique_And_BuildValidDictionaries()
    {
        Assert.Equal(16, RadioThemeCatalog.Themes.Count);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < RadioThemeCatalog.Themes.Count; i++)
        {
            var theme = RadioThemeCatalog.Themes[i];
            Assert.Equal(i + 1, theme.Index);
            Assert.True(ids.Add(theme.Id), $"Duplicate theme id: {theme.Id}");
            Assert.False(string.IsNullOrWhiteSpace(theme.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(theme.IconGlyph));

            var dict = ThemeService.BuildThemeDictionary(theme);
            Assert.True(dict.Contains("AppBackgroundBrush"));
            Assert.True(dict.Contains("SidebarBackgroundBrush"));
            Assert.True(dict.Contains("PrimaryTextBrush"));
            Assert.True(dict.Contains("AccentBrush"));
            Assert.True(dict.Contains("FocusBorderBrush"));
            Assert.True(dict.Contains("BrandHeroBackgroundBrush"));
        }

        Assert.Equal("midnight-broadcast", RadioThemeCatalog.ResolveById(null).Id);
        Assert.Equal("vintage-tube-amber", RadioThemeCatalog.ResolveById("vintage-tube-amber").Id);
    }

    [Fact]
    public void ShortcutConflictF6_IsResolved_And_MigratedCleanly()
    {
        var defaults = AppSettings.CreateDefaultShortcuts();
        Assert.Equal("Ctrl+Shift+A", defaults[ShortcutActionNames.ToggleAutoVolume]);
        Assert.DoesNotContain("F6", defaults.Values, StringComparer.OrdinalIgnoreCase);

        // Old user settings with conflicting F6 automatically migrate; user's explicit menu choice stays preserved once 4.0.4 initialized
        var oldSettings = new AppSettings();
        oldSettings.Shortcuts[ShortcutActionNames.ToggleAutoVolume] = "F6";
        oldSettings.MenuLayout404Initialized = true;
        oldSettings.MenuLayoutMode = MenuLayoutMode.LegacySidebar;
        oldSettings.EnsureValidDefaults();
        Assert.Equal("Ctrl+Shift+A", oldSettings.Shortcuts[ShortcutActionNames.ToggleAutoVolume]);
        Assert.Equal(MenuLayoutMode.LegacySidebar, oldSettings.MenuLayoutMode);
    }

    [Fact]
    public void PreRecordRingBuffer_OverwriteSameRecordingFile_And_FadeSteps_WorkCorrectly()
    {
        // 1. Pre-record ring buffer captures preceding N seconds of audio bytes
        var ring = new LocalStreamProxyService.PreRecordRingBuffer(maxSeconds: 60, maxBytes: 1024 * 1024);
        var t0 = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        ring.Append("https://radio.example/stream.mp3", new byte[] { 1, 2, 3, 4 }, t0.AddSeconds(-40));
        ring.Append("https://radio.example/stream.mp3", new byte[] { 5, 6, 7, 8 }, t0.AddSeconds(-10));
        ring.Append("https://radio.example/stream.mp3", new byte[] { 9, 10 }, t0.AddSeconds(-2));

        var last15s = ring.GetSnapshot("https://radio.example/stream.mp3", 15, t0);
        Assert.Equal(new byte[] { 5, 6, 7, 8, 9, 10 }, last15s);

        var last50s = ring.GetSnapshot("https://radio.example/stream.mp3", 50, t0);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, last50s);

        // 2. OverwriteSameRecordingFile returns exact path without _2 suffix when enabled
        var tmp = Path.Combine(Path.GetTempPath(), "DWR_402_RecTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            var existing = Path.Combine(tmp, "MyShow.mp3");
            File.WriteAllBytes(existing, [1, 2, 3]);

            var noOverwrite = RecordingService.BuildUniqueFilePath(tmp, "Radio", RecordingFormat.Mp3, DateTime.Now, "MyShow", 1, overwriteExisting: false);
            Assert.EndsWith("MyShow_2.mp3", noOverwrite);

            var withOverwrite = RecordingService.BuildUniqueFilePath(tmp, "Radio", RecordingFormat.Mp3, DateTime.Now, "MyShow", 1, overwriteExisting: true);
            Assert.Equal(existing, withOverwrite);
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        }

        // 3. Fade-in / Fade-out steps ramp smoothly
        var fadeIn = RadioPlayerService.ComputeFadeSteps(0, 80, 4);
        Assert.Equal(new[] { 20, 40, 60, 80 }, fadeIn);
        var fadeOut = RadioPlayerService.ComputeFadeSteps(80, 0, 4);
        Assert.Equal(new[] { 60, 40, 20, 0 }, fadeOut);

        // 4. Windows Task Scheduler naming helper
        Assert.Equal("DareWorldRadio_Sched_abc123", ScheduledRecordingService.GetWindowsTaskName("abc123"));
    }
}
