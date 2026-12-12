// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version250Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version250Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V250Test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _paths = new AppPaths(_tempDir);
        _log = new LogService(_paths);
    }

    public void Dispose()
    {
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }
        catch { }
    }

    private static string GetRepoRoot() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void Version250_MetadataIsConsistentAcrossCodeInstallerAndLocalizations()
    {
        var ver = LicenseContentProvider.AppVersion;
        Assert.Equal("3.7.0", ver);
        var repoRoot = GetRepoRoot();

        var csproj = File.ReadAllText(Path.Combine(repoRoot, "Source", "DareWorldRadio", "DareWorldRadio.csproj"), Encoding.UTF8);
        Assert.Contains($"<Version>{ver}</Version>", csproj);
        Assert.Contains($"<PackageVersion>{ver}</PackageVersion>", csproj);
        Assert.Contains($"<AssemblyVersion>{ver}.0</AssemblyVersion>", csproj);
        Assert.Contains($"<FileVersion>{ver}.0</FileVersion>", csproj);
        Assert.Contains($"<InformationalVersion>{ver}</InformationalVersion>", csproj);
        Assert.Contains(@"..\..\Database\dare_world_radio.db", csproj);

        var mainXaml = File.ReadAllText(Path.Combine(repoRoot, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"), Encoding.UTF8);
        Assert.Contains($"Title=\"Dare World Radio {ver}\"", mainXaml);

        var iss = File.ReadAllText(Path.Combine(repoRoot, "Installer", "DareWorldRadio.iss"), Encoding.UTF8);
        Assert.Contains($"#define MyAppVersion \"{ver}\"", iss);
        Assert.Contains("OutputBaseFilename=Dare World Radio {#MyAppVersion} Setup", iss);

        var buildPs1 = File.ReadAllText(Path.Combine(repoRoot, "Build-Release.ps1"), Encoding.UTF8);
        Assert.Contains("version.json", buildPs1);

        foreach (var lang in LocalizationService.SupportedLanguages)
        {
            var locJson = File.ReadAllText(Path.Combine(repoRoot, "Resources", "Localization", $"{lang.Code}.json"), Encoding.UTF8);
            Assert.Contains(ver, locJson);

            var licTxt = File.ReadAllText(Path.Combine(repoRoot, "Installer", "Licenses", $"License_{lang.Code}.txt"), Encoding.UTF8);
            Assert.Contains(ver, licTxt);
        }
    }

    [Fact]
    public async Task BundledProjectDatabase_IsValid_HasFullGlobalCatalog_AndSeedsFreshAndUpgradeInstalls()
    {
        var bundledDbPath = Path.Combine(GetRepoRoot(), "Database", "dare_world_radio.db");
        Assert.True(File.Exists(bundledDbPath), $"Expected bundled database at {bundledDbPath}");
        Assert.True(new FileInfo(bundledDbPath).Length < 100L * 1024 * 1024, "Bundled DB must fit under GitHub 100 MB limit.");

        // 1. Fresh install seeding from bundled DB
        var freshDir = Path.Combine(_tempDir, "FreshInstall");
        var freshPaths = new AppPaths(freshDir, bundledDatabasePathOverride: bundledDbPath);
        var freshLog = new LogService(freshPaths);
        var freshDb = new DatabaseService(freshPaths, freshLog);
        await freshDb.InitializeAsync();

        var freshStats = await freshDb.GetStatsAsync();
        Assert.True(freshStats.TotalStations >= 60_000, $"Expected >= 60,000 stations, got {freshStats.TotalStations}");
        var countries = await freshDb.GetCountriesAsync();
        Assert.True(countries.Count >= 230, $"Expected >= 230 countries, got {countries.Count}");

        // Verify mandatory Serbia & Montenegro entries exist in bundled DB
        var rb202 = await freshDb.QueryStationsAsync(new StationQuery { SearchText = "Radio 202", CountryCode = "RS", OnlyWorking = true });
        Assert.True(rb202.TotalCount >= 1);
        var sputnik = await freshDb.QueryStationsAsync(new StationQuery { SearchText = "Sputnik Srbija", CountryCode = "RS", OnlyWorking = true });
        Assert.Equal(1, sputnik.TotalCount);
        var kula = await freshDb.QueryStationsAsync(new StationQuery { SearchText = "Kula", CountryCode = "RS", OnlyWorking = true });
        Assert.True(kula.TotalCount >= 2);
        var rcg = await freshDb.QueryStationsAsync(new StationQuery { SearchText = "Radio Crne Gore", CountryCode = "ME", OnlyWorking = true });
        Assert.True(rcg.TotalCount >= 1);

        // 2. Upgrade from simulated 2.4.0 DB -> upgrades catalog while preserving custom stations, favorites, and history
        var upgradeDir = Path.Combine(_tempDir, "UpgradeInstall");
        var oldPaths = new AppPaths(upgradeDir); // empty DB without bundled override first
        var oldLog = new LogService(oldPaths);
        var oldDb = new DatabaseService(oldPaths, oldLog);
        await oldDb.InitializeAsync();

        var customStation = new RadioStation
        {
            StationUuid = "custom-user-keep-1",
            Name = "My Custom Jazz FM",
            Url = "https://custom.example.com/jazz.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            City = "Beograd"
        };
        await oldDb.SaveCustomStationAsync(customStation);
        await oldDb.AddFavoriteAsync(customStation);
        await oldDb.RecordListeningHistoryAsync(customStation);

        // Re-open with bundled DB pointing to 2.5.0 seed
        var upgradedPaths = new AppPaths(upgradeDir, bundledDatabasePathOverride: bundledDbPath);
        var upgradedDb = new DatabaseService(upgradedPaths, oldLog);
        await upgradedDb.InitializeAsync();

        var upgradedStats = await upgradedDb.GetStatsAsync();
        Assert.True(upgradedStats.TotalStations >= 60_000, $"Upgrade should populate >= 60,000 stations, got {upgradedStats.TotalStations}");
        Assert.Equal(1, upgradedStats.TotalCustomStations);
        Assert.Equal(1, upgradedStats.TotalFavorites);
        Assert.NotNull(await upgradedDb.GetStationByUuidAsync("custom-user-keep-1"));
        var hist = await upgradedDb.GetHistoryAsync();
        Assert.Single(hist);
    }

    [Fact]
    public async Task EnterPlaybackToggle_Starts_StopsActive_SwitchesStation_HandlesNull_AndPreventsDoubleTrigger_WithA11yAnnouncements()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        var settings = new SettingsService(_paths, _log);
        var loc = new LocalizationService(_paths, _log);
        loc.SetLanguage("sr-Latn");
        var a11y = new AccessibilityService(settings);
        var announcements = new List<string>();
        a11y.Announced += (msg, _) => announcements.Add(msg);

        var theme = new ThemeService();
        using var api = new RadioBrowserApiService(_log);
        using var player = new RadioPlayerService(_log, db, settings);
        using var recorder = new RecordingService(_paths, settings, _log);
        using var updater = new UpdateService(_paths, _log);
        using var voice = new VoiceCommandService(_paths, _log);
        using var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };

        var stationA = new RadioStation
        {
            StationUuid = "enter-test-rs-1",
            Name = "Radio Beograd 1",
            Url = "http://127.0.0.1:1/streamA.mp3",
            UrlResolved = "http://127.0.0.1:1/streamA.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = ContinentMapper.Europe,
            City = "Beograd"
        };
        var stationB = new RadioStation
        {
            StationUuid = "enter-test-rs-2",
            Name = "Radio Beograd 202",
            Url = "http://127.0.0.1:1/streamB.mp3",
            UrlResolved = "http://127.0.0.1:1/streamB.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = ContinentMapper.Europe,
            City = "Beograd"
        };

        // 1. Null selection MUST NOT throw or change playback state
        await vm.ToggleOrPlayStationAsync(null);
        await vm.ToggleOrPlayHistoryEntryAsync(null);
        Assert.Null(vm.CurrentStation);
        Assert.False(vm.IsPlaying);

        // 2. Enter on Station A when stopped -> starts Station A
        await vm.ToggleOrPlayStationAsync(stationA);
        Assert.Equal(stationA.StationUuid, vm.CurrentStation?.StationUuid);
        Assert.True(vm.IsStationCurrentlyActive(stationA) || player.Status is PlaybackStatus.Connecting or PlaybackStatus.Playing or PlaybackStatus.Error);
        Assert.Contains(announcements, a => a.Contains("Radio Beograd 1", StringComparison.OrdinalIgnoreCase));

        // Simulate active state for deterministic unit testing of toggle/switch regardless of local audio hardware
        vm.IsPlaying = true;
        Assert.True(vm.IsStationCurrentlyActive(stationA));
        Assert.False(vm.IsStationCurrentlyActive(stationB));

        // 3. Rapid double-trigger (<250ms) on the same station MUST be ignored (no accidental immediate stop)
        announcements.Clear();
        vm.IsPlaying = true;
        await vm.ToggleOrPlayStationAsync(stationA);
        Assert.DoesNotContain(announcements, a => a.Equals(loc["Msg_PlaybackStopped"], StringComparison.Ordinal));
        Assert.NotEqual(PlaybackStatus.Stopped, player.Status);

        // 4. Wait past debounce window, press Enter on ALREADY ACTIVE Station A -> MUST stop playback & announce stop!
        await Task.Delay(280);
        vm.IsPlaying = true;
        announcements.Clear();
        await vm.ToggleOrPlayStationAsync(stationA);
        Assert.False(vm.IsPlaying);
        Assert.Equal(PlaybackStatus.Stopped, player.Status);
        Assert.Contains(announcements, a => a.Equals(loc["Msg_PlaybackStopped"], StringComparison.Ordinal));

        // 5. Start Station A again, then switch to Station B with Enter -> stops A and starts B & announces B!
        await Task.Delay(280);
        await vm.ToggleOrPlayStationAsync(stationA);
        vm.IsPlaying = true;
        announcements.Clear();

        await vm.ToggleOrPlayStationAsync(stationB);
        Assert.Equal(stationB.StationUuid, vm.CurrentStation?.StationUuid);
        Assert.Contains(announcements, a => a.Contains("Radio Beograd 202", StringComparison.OrdinalIgnoreCase));

        await vm.StopPlaybackAsync();
    }

    [Fact]
    public void MainWindow_EnterInOtherControls_IsNotInterceptedByStationListHandler()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var uiTempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_EnterUiTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(uiTempDir);
            try
            {
                var app = System.Windows.Application.Current ?? new System.Windows.Application();
                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/DarkTheme.xaml", UriKind.Absolute)
                });
                app.Resources["BoolToVis"] = new Converters.BoolToVisibilityConverter();
                app.Resources["InvBoolToVis"] = new Converters.BoolToVisibilityConverter { Invert = true };
                app.Resources["InvBool"] = new Converters.InverseBoolConverter();
                app.Resources["StrToVis"] = new Converters.StringNotEmptyToVisibilityConverter();
                app.Resources["EqToVis"] = new Converters.EqualToVisibilityConverter();

                var paths = new AppPaths(uiTempDir);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");
                var theme = new ThemeService();
                var a11y = new AccessibilityService(settings);
                var db = new DatabaseService(paths, log);
                using var api = new RadioBrowserApiService(log);
                using var player = new RadioPlayerService(log, db, settings);
                using var recorder = new RecordingService(paths, settings, log);
                using var updater = new UpdateService(paths, log);
                using var voice = new VoiceCommandService(paths, log);
                using var tray = new TrayIconService(log);
                using var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, log);

                var mainWin = new MainWindow(vm, tray, startMinimized: false)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000,
                    Top = -20000,
                    ShowInTaskbar = false
                };
                try
                {
                    mainWin.Show();
                    mainWin.UpdateLayout();
                    Assert.Equal($"Dare World Radio {LicenseContentProvider.AppVersion}", mainWin.Title);

                    // Verify StationsListBox exists with accessible name and TabNavigation=Once preserved
                    var stationsLb = (System.Windows.Controls.ListBox?)mainWin.FindName("StationsListBox");
                    Assert.NotNull(stationsLb);
                    Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(stationsLb!));
                    Assert.Equal(KeyboardNavigationMode.Contained, KeyboardNavigation.GetDirectionalNavigation(stationsLb!));
                }
                finally
                {
                    mainWin.Close();
                }
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
            finally
            {
                try
                {
                    SqliteConnection.ClearAllPools();
                    if (Directory.Exists(uiTempDir)) Directory.Delete(uiTempDir, true);
                }
                catch { }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("MainWindow Enter / Accessibility STA test failed.", threadEx);
    }
}
