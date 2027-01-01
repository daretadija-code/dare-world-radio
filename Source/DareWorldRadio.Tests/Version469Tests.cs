// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version469Tests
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

    [Fact]
    public void SplashWindow_IsHiddenFromUiaTree_SoNvdaNeverStallsOnLaunch()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            try
            {
                _ = System.Windows.Application.Current ?? new System.Windows.Application();
                var splash = new SplashWindow("4.6.9", "Autor: Darko Tadić", animationsEnabled: false);
                splash.Measure(new System.Windows.Size(520, 310));
                splash.Arrange(new Rect(0, 0, 520, 310));
                splash.UpdateLayout();

                var peer = UIElementAutomationPeer.CreatePeerForElement(splash);
                Assert.NotNull(peer);
                Assert.False(peer!.IsControlElement(), "SplashWindow must not appear in UIA Control View.");
                Assert.False(peer.IsContentElement(), "SplashWindow must not appear in UIA Content View.");
                Assert.Empty(peer.GetChildren());

                splash.CloseGracefully();
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("SplashWindow UIA isolation test failed.", threadEx);
    }

    [Fact]
    public async Task MainViewModel_Startup_DefersLibVlc_VersionHistory_AndHiddenFilterDropdowns()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_Startup469_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            settings.Current.CheckUpdatesOnStartup = false;
            settings.Current.AutoRefreshDatabase = false;
            settings.Current.AutoConnectLastStation = false;

            var loc = new LocalizationService(paths, log);
            loc.SetLanguage("sr-Latn");
            using var a11y = new AccessibilityService(settings);
            var theme = new ThemeService();
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();
            await db.UpsertNewStationsAsync([
                new RadioStation
                {
                    StationUuid = "startup-469-1",
                    Name = "Radio Beograd 1",
                    Url = "https://stream.example.rs/rb1.mp3",
                    Country = "Serbia",
                    CountryCode = "RS",
                    City = "Beograd",
                    Continent = "Europe",
                    Codec = "MP3",
                    Bitrate = 128,
                    LastCheckOk = true
                }
            ]);

            using var api = new RadioBrowserApiService(log);
            using var player = new RadioPlayerService(log, db, settings);
            using var recorder = new RecordingService(paths, settings, log);
            using var updater = new UpdateService(paths, log);
            using var voice = new VoiceCommandService(paths, log);
            using var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, log);
            vm.ForceSynchronousUiUpdates = true;

            // Home collections must use BulkObservableCollection to prevent 60+ individual UIA CollectionChanged events on launch
            Assert.IsType<BulkObservableCollection<RadioStation>>(vm.HomePopularStations);
            Assert.IsType<BulkObservableCollection<RadioStation>>(vm.HomeRecentStations);
            Assert.IsType<BulkObservableCollection<RadioStation>>(vm.HomeFavoriteStations);

            // VersionHistoryItems is NOT eagerly populated in constructor (prevents 530+ non-virtualized Expander controls on launch)
            Assert.Empty(vm.VersionHistoryItems);

            await vm.InitializeAsync();

            // LibVLC/WASAPI is NOT eagerly initialized on startup (prevents WASAPI/NVDA Audio Ducking race on app launch)
            Assert.False(player.IsEngineReady);
            // Hidden FilterBar ComboBoxes (2,000+ cities) are NOT eagerly dumped on Home startup
            Assert.Empty(vm.CityFilterOptions);

            // Navigating to What's New populates VersionHistoryItems cleanly on demand
            vm.ActiveSection = NavigationSection.WhatsNew;
            await vm.LoadActiveSectionAsync();
            Assert.NotEmpty(vm.VersionHistoryItems);
            Assert.Equal("4.7.1", vm.VersionHistoryItems[0].Version);

            // Navigating to AllStations loads FilterBar dropdowns cleanly on demand
            vm.ActiveSection = NavigationSection.AllStations;
            await vm.LoadActiveSectionAsync();
            Assert.NotEmpty(vm.CountryFilterOptions);
            Assert.NotEmpty(vm.CityFilterOptions);
        }
        finally
        {
            try
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
            catch { }
        }
    }

    [Fact]
    public void RadioPlayerService_StoresAudioPreferencesSafely_BeforeLazyInitialization()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_PreInit469_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            var db = new DatabaseService(paths, log);
            using var player = new RadioPlayerService(log, db, settings);

            Assert.False(player.IsEngineReady);
            player.SetAudioOutputDevice("sample-device-id");
            player.ApplyMonoOutput(true);
            player.SetVolume(65);
            Assert.Equal(65, player.Volume);
            Assert.False(player.IsEngineReady);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void Version469_WindowsOnlyMetadata_All27Locales_AndHistoryAreConsistent()
    {
        var root = FindRepoRoot();

        // 1. Central version.json: Windows-only 4.6.9, Android untouched at 40607
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json"), Encoding.UTF8));
        Assert.Equal("4.7.1", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.1.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40701, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.7.1", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("all", vDoc.RootElement.GetProperty("releasePlatform").GetString());

        // 2. AppVersion, csproj, Inno Setup, MainWindow title
        Assert.Equal("4.7.1", LicenseContentProvider.AppVersion);
        var csproj = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "DareWorldRadio.csproj"), Encoding.UTF8);
        Assert.Contains("<Version>4.7.1</Version>", csproj);
        var iss = File.ReadAllText(Path.Combine(root, "Installer", "DareWorldRadio.iss"), Encoding.UTF8);
        Assert.Contains("#define MyAppVersion \"4.7.1\"", iss);
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"), Encoding.UTF8);
        Assert.Contains("Title=\"Dare World Radio 4.7.1\"", mainXaml);

        // 3. Version history: 4.7.1 is latest across all 3 platforms; 4.6.9 & 4.6.8 remain Windows-only; 4.6.7 retains all 3 platforms
        var paths = new AppPaths(root);
        var log = new LogService(paths);
        var hist = new VersionHistoryService(log);
        Assert.NotNull(hist.LatestRelease);
        Assert.Equal("4.7.1", hist.LatestRelease!.Version);

        var rel469 = Assert.Single(hist.Releases, r => r.Version == "4.6.9");
        Assert.Single(rel469.Platforms);
        Assert.Contains("windows", rel469.Platforms, StringComparer.OrdinalIgnoreCase);

        var rel468 = Assert.Single(hist.Releases, r => r.Version == "4.6.8");
        Assert.Single(rel468.Platforms);
        Assert.Contains("windows", rel468.Platforms, StringComparer.OrdinalIgnoreCase);

        var rel467 = Assert.Single(hist.Releases, r => r.Version == "4.6.7");
        Assert.Contains("windows", rel467.Platforms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("android", rel467.Platforms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("linux", rel467.Platforms, StringComparer.OrdinalIgnoreCase);

        // 4. All 27 locales updated to 4.7.1
        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file, Encoding.UTF8));
            Assert.Equal("4.7.1", doc.RootElement.GetProperty("App_Version").GetString());
        }
    }
}
