// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version467Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Catalog")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repo root.");
    }

    private static MainViewModel CreateViewModel(string tempDir, out List<string> announcements, out List<string> copiedTexts)
    {
        var paths = new AppPaths(tempDir);
        var log = new LogService(paths);
        var settings = new SettingsService(paths, log);
        var loc = new LocalizationService(paths, log);
        loc.SetLanguage("sr-Latn");
        var a11y = new AccessibilityService(settings);
        var spoken = new List<string>();
        a11y.Announced += (msg, _) => spoken.Add(msg);
        announcements = spoken;

        var theme = new ThemeService();
        var db = new DatabaseService(paths, log);
        var api = new RadioBrowserApiService(log);
        var player = new RadioPlayerService(log, db, settings);
        var recorder = new RecordingService(paths, settings, log);
        var updater = new UpdateService(paths, log);
        var voice = new VoiceCommandService(paths, log);

        var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, log);
        var clips = new List<string>();
        vm.CopyToClipboardAction = text => clips.Add(text);
        copiedTexts = clips;
        return vm;
    }

    [Fact]
    public void CopyStationUrl_CopiesExactResolvedOrFallbackUrl_AndAnnouncesToScreenReader()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"dwr_467_copy_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        try
        {
            var vm = CreateViewModel(tmp, out var announcements, out var copied);

            // 1. Prefers UrlResolved over Url
            var stResolved = new RadioStation
            {
                StationUuid = "st-1",
                Name = "Radio Beograd 1",
                Url = "http://primary.example.rs/rb1.pls",
                UrlResolved = "  https://stream.rts.rs/rb1.mp3  "
            };
            vm.CopyStationUrl(stResolved);
            Assert.Single(copied);
            Assert.Equal("https://stream.rts.rs/rb1.mp3", copied[0]);
            Assert.Contains(announcements, m => m.Contains("Radio Beograd 1"));

            // 2. Falls back to Url when UrlResolved is blank
            var stPrimary = new RadioStation
            {
                StationUuid = "st-2",
                Name = "Naxi Radio",
                Url = "https://naxi128.streaming.rs:9152/;"
            };
            vm.SelectedStation = stPrimary;
            vm.CopyStationUrl(null);
            Assert.Equal("https://naxi128.streaming.rs:9152/;", copied[^1]);
            Assert.Contains(announcements, m => m.Contains("Naxi Radio"));

            // 3. Falls back to BackupUrl1 when primary URLs are empty
            var stBackup = new RadioStation
            {
                StationUuid = "st-3",
                Name = "Backup FM",
                Url = "",
                UrlResolved = "",
                BackupUrl1 = "https://backup1.example.com/live.aac"
            };
            vm.CopyStationUrl(stBackup);
            Assert.Equal("https://backup1.example.com/live.aac", copied[^1]);

            // 4. History entry copy works
            var hist = new ListeningHistoryEntry
            {
                StationUuid = "hist-1",
                StationName = "Radio S",
                StreamUrl = "https://stream.radios.rs:9000/;"
            };
            vm.CopyStationUrl(hist);
            Assert.Equal("https://stream.radios.rs:9000/;", copied[^1]);
            Assert.Contains(announcements, m => m.Contains("Radio S"));

            // 5. Invalid/empty URL announces localized error and does not copy
            var countBefore = copied.Count;
            var stInvalid = new RadioStation
            {
                StationUuid = "st-bad",
                Name = "Invalid Station",
                Url = "ftp://not-valid-radio-stream",
                UrlResolved = ""
            };
            vm.CopyStationUrl(stInvalid);
            Assert.Equal(countBefore, copied.Count);
            Assert.Contains(announcements, m => m.Contains("nije dostupna", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    [Fact]
    public void Version467_All27Locales_XamlMenus_AndUnifiedHistoryAreSynced()
    {
        var root = FindRepoRoot();

        // 1. version.json == 4.6.8 (Windows-only update; Android untouched at 40701)
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.7.1", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.1.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40701, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.7.1", vDoc.RootElement.GetProperty("releaseTag").GetString());

        // 2. Unified version-history.json preserves 4.6.7 across all 3 platforms (latest is 4.6.8 Windows)
        var paths = new AppPaths(root);
        var log = new LogService(paths);
        var hist = new VersionHistoryService(log);
        Assert.NotNull(hist.LatestRelease);
        Assert.Equal("4.7.1", hist.LatestRelease!.Version);
        var rel467 = Assert.Single(hist.Releases, r => r.Version == "4.6.7");
        Assert.Contains("windows", rel467.Platforms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("android", rel467.Platforms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("linux", rel467.Platforms, StringComparer.OrdinalIgnoreCase);

        // 3. All 27 locales have unified Copy URL labels & messages
        var locDir = Path.Combine(root, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(27, files.Length);
        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var r = doc.RootElement;
            Assert.Contains("4.7.1", r.GetProperty("App_Version").GetString() ?? string.Empty);
            Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("Btn_CopyUrl").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("Msg_StreamUrlCopied").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("Msg_StreamUrlCopiedGeneric").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("Msg_StreamUrlUnavailable").GetString()));
        }

        using var srLatn = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "sr-Latn.json")));
        Assert.Equal("Kopiraj URL adresu", srLatn.RootElement.GetProperty("Btn_CopyUrl").GetString());

        using var srCyrl = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "sr-Cyrl.json")));
        Assert.Equal("Копирај URL адресу", srCyrl.RootElement.GetProperty("Btn_CopyUrl").GetString());

        // 4. MainWindow.xaml & NowPlayingWindow.xaml expose accessible Copy URL + Ctrl+Shift+C
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"));
        Assert.Contains("Title=\"Dare World Radio 4.7.1\"", mainXaml);
        Assert.Contains("Header=\"{Binding Loc[Btn_CopyUrl]}\" InputGestureText=\"Ctrl+Shift+C\"", mainXaml);

        var nowPlayingXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "NowPlayingWindow.xaml"));
        Assert.Contains("NowPlayingCopyUrlButton", nowPlayingXaml);
        Assert.Contains("CopyStationUrlCommand", nowPlayingXaml);

        // 5. Default shortcut for CopyStreamUrl is Ctrl+Shift+C
        var defaults = AppSettings.CreateDefaultShortcuts();
        Assert.Equal("Ctrl+Shift+C", defaults[ShortcutActionNames.CopyStreamUrl]);
    }
}
