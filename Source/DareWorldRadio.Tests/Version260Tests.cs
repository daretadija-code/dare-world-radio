// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version260Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version260Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V260Test_" + Guid.NewGuid().ToString("N"));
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
    public async Task BundledDatabaseV260_HasIntegrity_MultiSourceAttribution_ExpandedExYuAndBalkans_ZeroDuplicates_And_FastFts5Search()
    {
        var bundledDbPath = Path.Combine(GetRepoRoot(), "Database", "dare_world_radio.db");
        Assert.True(File.Exists(bundledDbPath));
        Assert.True(new FileInfo(bundledDbPath).Length < 95L * 1024 * 1024, "Bundled DB must fit safely under GitHub 100 MB limit.");

        // 1. Direct SQLite integrity & zero duplicate URL check
        using (var conn = new SqliteConnection($"Data Source={bundledDbPath};Mode=ReadOnly"))
        {
            conn.Open();
            using var ic = conn.CreateCommand();
            ic.CommandText = "PRAGMA integrity_check;";
            Assert.Equal("ok", ic.ExecuteScalar()?.ToString());

            using var dup = conn.CreateCommand();
            dup.CommandText = """
                SELECT COUNT(*) FROM (
                    SELECT LOWER(TRIM(CASE WHEN url_resolved <> '' THEN url_resolved ELSE url END)) AS u, COUNT(*) AS c
                    FROM stations GROUP BY u HAVING c > 1
                );
                """;
            Assert.Equal(0, Convert.ToInt32(dup.ExecuteScalar()));

            using var srcCmd = conn.CreateCommand();
            srcCmd.CommandText = "SELECT DISTINCT source FROM stations;";
            var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var r = srcCmd.ExecuteReader())
                while (r.Read()) sources.Add(r.GetString(0));
            Assert.Contains("radio-browser.info", sources);
            Assert.Contains("radioskala.com", sources);
            Assert.Contains("radiobalkan.net", sources);
            Assert.Contains("stream.balkanradio.cc", sources);
        }

        // 2. Seed fresh install & verify expanded counts
        var freshDir = Path.Combine(_tempDir, "FreshV260");
        var freshPaths = new AppPaths(freshDir, bundledDatabasePathOverride: bundledDbPath);
        var freshLog = new LogService(freshPaths);
        var db = new DatabaseService(freshPaths, freshLog);
        await db.InitializeAsync();

        var stats = await db.GetStatsAsync();
        Assert.True(stats.TotalStations >= 60_000, $"Expected >= 60,000 deduplicated stations, got {stats.TotalStations}");

        // Verify expanded & deduplicated Ex-YU and Balkan counts
        var countries = await db.GetCountriesAsync();
        int CountFor(string cc) => countries.FirstOrDefault(c => c.CountryCode.Equals(cc, StringComparison.OrdinalIgnoreCase))?.Count ?? 0;
        Assert.True(CountFor("RS") >= 420, $"Expected RS >= 420, got {CountFor("RS")}");
        Assert.True(CountFor("HR") >= 250, $"Expected HR >= 250, got {CountFor("HR")}");
        Assert.True(CountFor("BA") >= 170, $"Expected BA >= 170, got {CountFor("BA")}");
        Assert.True(CountFor("ME") >= 60, $"Expected ME >= 60, got {CountFor("ME")}");
        Assert.True(CountFor("SI") >= 120, $"Expected SI >= 120, got {CountFor("SI")}");
        Assert.True(CountFor("MK") >= 50, $"Expected MK >= 50, got {CountFor("MK")}");
        Assert.True(CountFor("GR") >= 1900, $"Expected GR >= 1900, got {CountFor("GR")}");
        Assert.True(CountFor("RO") >= 800, $"Expected RO >= 800, got {CountFor("RO")}");
        Assert.True(CountFor("TR") >= 680, $"Expected TR >= 680, got {CountFor("TR")}");

        // Verify Recently Added category populated
        var cats = await db.GetCategoryCountsAsync(onlyWorking: true);
        var recentCat = cats.FirstOrDefault(c => c.Key == StationCategoryClassifier.RecentlyAdded);
        Assert.NotNull(recentCat);
        Assert.True(recentCat!.Count >= 2500, $"Expected >= 2500 deduplicated recently_added stations, got {recentCat.Count}");

        // 3. Test ALL required Search scenarios & speed on 65,000+ stations!
        var sw = Stopwatch.StartNew();
        var beogradRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Beograd" });
        sw.Stop();
        Assert.True(beogradRes.TotalCount >= 20, $"Expected >= 20 Beograd results, got {beogradRes.TotalCount}");
        Assert.True(sw.ElapsedMilliseconds < 1500, $"Search 'Beograd' took too long: {sw.ElapsedMilliseconds}ms");

        var beogradCyr = await db.QueryStationsAsync(new StationQuery { SearchText = "Београд" });
        Assert.Equal(beogradRes.TotalCount, beogradCyr.TotalCount);

        var srbijaRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Srbija" });
        Assert.True(srbijaRes.TotalCount >= 400, $"Expected >= 400 Srbija results, got {srbijaRes.TotalCount}");

        var srbijaCyr = await db.QueryStationsAsync(new StationQuery { SearchText = "Србија" });
        Assert.True(srbijaCyr.TotalCount >= 400);

        var naxiRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Naxi" });
        Assert.True(naxiRes.TotalCount >= 10, $"Expected >= 10 Naxi stations, got {naxiRes.TotalCount}");
        Assert.Contains(naxiRes.Items, s => s.Name.Contains("Naxi", StringComparison.OrdinalIgnoreCase));

        var exYuRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Ex Yu" });
        Assert.True(exYuRes.TotalCount >= 500, $"Expected Ex Yu to find Ex-YU stations, got {exYuRes.TotalCount}");

        var sarajevoRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Sarajevo" });
        Assert.True(sarajevoRes.TotalCount >= 5, $"Expected Sarajevo stations, got {sarajevoRes.TotalCount}");

        var sarajevoCyr = await db.QueryStationsAsync(new StationQuery { SearchText = "Сарајево" });
        Assert.Equal(sarajevoRes.TotalCount, sarajevoCyr.TotalCount);

        // SearchField.Language (including localized Serbian name -> serbian)
        var byLangSrpski = await db.QueryStationsAsync(new StationQuery { SearchText = "srpski", SearchField = SearchField.Language });
        Assert.True(byLangSrpski.TotalCount >= 100, $"Expected >= 100 Serbian-language stations, got {byLangSrpski.TotalCount}");

        // Diacritic-insensitive City search
        var nisRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Nis", SearchField = SearchField.City });
        Assert.True(nisRes.TotalCount >= 1);

        // Mid-word partial name match fallback
        var partialRes = await db.QueryStationsAsync(new StationQuery { SearchText = "ograd", SearchField = SearchField.Name });
        Assert.True(partialRes.TotalCount >= 1);
    }

    [Fact]
    public async Task PlayStopButton_And_EnterKey_UseSameUnifiedController_ToggleLabelAndState_And_SwitchStationsCleanly()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        var settings = new SettingsService(_paths, _log);
        var loc = new LocalizationService(_paths, _log);
        loc.SetLanguage("sr-Latn");
        var a11y = new AccessibilityService(settings);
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
            StationUuid = "playbtn-rs-1",
            Name = "Radio Beograd 1",
            Url = "http://127.0.0.1:1/streamA.mp3",
            UrlResolved = "http://127.0.0.1:1/streamA.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            City = "Beograd"
        };
        var stationB = new RadioStation
        {
            StationUuid = "playbtn-rs-2",
            Name = "Naxi Radio",
            Url = "http://127.0.0.1:1/streamB.mp3",
            UrlResolved = "http://127.0.0.1:1/streamB.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            City = "Beograd"
        };

        // 1. Select Station A -> button says "Pusti" and is inactive
        vm.SelectedStation = stationA;
        Assert.False(vm.IsPlayStopButtonActive);
        Assert.Equal("Pusti", vm.PlayStopButtonText);
        Assert.Contains("Pusti", vm.PlayStopButtonAccessibleName);
        Assert.Contains("Radio Beograd 1", vm.PlayStopButtonAccessibleName);

        // 2. Click Play/Stop button (ToggleOrPlaySelectedCommand) -> starts Station A
        await vm.ToggleOrPlaySelectedCommand.ExecuteAsync(null);
        Assert.Equal(stationA.StationUuid, vm.CurrentStation?.StationUuid);

        // Simulate active playback -> button MUST show "Zaustavi" with full accessible state
        vm.IsPlaying = true;
        Assert.True(vm.IsPlayStopButtonActive);
        Assert.Equal("Zaustavi", vm.PlayStopButtonText);
        Assert.Contains("Zaustavi", vm.PlayStopButtonAccessibleName);
        Assert.Contains("Radio Beograd 1", vm.PlayStopButtonAccessibleName);

        // 3. Click Zaustavi (after debounce) -> stops playback -> button reverts to "Pusti"!
        await Task.Delay(280);
        await vm.ToggleOrPlaySelectedCommand.ExecuteAsync(null);
        Assert.False(vm.IsPlaying);
        Assert.False(vm.IsPlayStopButtonActive);
        Assert.Equal("Pusti", vm.PlayStopButtonText);

        // 4. Start A again, then select Station B while A is playing -> button for B says "Pusti", clicking switches from A to B!
        await Task.Delay(280);
        await vm.ToggleOrPlaySelectedCommand.ExecuteAsync(null);
        vm.IsPlaying = true;
        Assert.Equal("Zaustavi", vm.PlayStopButtonText);

        vm.SelectedStation = stationB;
        Assert.False(vm.IsPlayStopButtonActive);
        Assert.Equal("Pusti", vm.PlayStopButtonText);
        Assert.Contains("Naxi Radio", vm.PlayStopButtonAccessibleName);

        await vm.ToggleOrPlaySelectedCommand.ExecuteAsync(null);
        Assert.Equal(stationB.StationUuid, vm.CurrentStation?.StationUuid);

        await vm.StopPlaybackAsync();
    }

    [Fact]
    public async Task MultiSourceStations_SurviveRadioBrowserSync_And_NoDuplicatesAreReAdded()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var rbStation = new RadioStation
        {
            StationUuid = "rb-1",
            Name = "Radio Beograd 1",
            Url = "https://stream.example.com/rb1.mp3",
            UrlResolved = "https://stream.example.com/rb1.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = ContinentMapper.Europe,
            Source = "radio-browser.info"
        };
        var skalaStation = new RadioStation
        {
            StationUuid = "skala-1",
            Name = "Radio Skala Local",
            Url = "https://stream.example.com/skala.mp3",
            UrlResolved = "https://stream.example.com/skala.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = ContinentMapper.Europe,
            Source = "radioskala.com"
        };

        await db.UpsertNewStationsAsync([rbStation, skalaStation]);
        Assert.Equal(2, (await db.GetStatsAsync()).TotalStations);

        // Full Radio Browser sync containing a duplicate URL under a new UUID must NOT duplicate skalaStation AND must NOT delete skalaStation!
        var duplicateUrlIncoming = new RadioStation
        {
            StationUuid = "rb-dup-url",
            Name = "Radio Skala Dup",
            Url = "https://stream.example.com/skala.mp3",
            UrlResolved = "https://stream.example.com/skala.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = ContinentMapper.Europe,
            Source = "radio-browser.info"
        };

        await db.SyncRadioBrowserStationsAsync([rbStation, duplicateUrlIncoming]);
        var statsAfter = await db.GetStatsAsync();
        Assert.Equal(2, statsAfter.TotalStations);
        Assert.NotNull(await db.GetStationByUuidAsync("skala-1"));
        Assert.Null(await db.GetStationByUuidAsync("rb-dup-url"));
    }

    [Fact]
    public void UpdatePromptWindow_And_PlayStopButtons_PassAccessibilityAndLocalizationAudit()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var uiDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V260Ui_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(uiDir);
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

                var paths = new AppPaths(uiDir);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");
                var a11y = new AccessibilityService(settings);

                // Verify exact Serbian startup prompt message & Yes/No buttons
                Assert.Equal(
                    "Dostupna je nova verzija Dare World Radio. Da li želite da preuzmete i instalirate najnovije ažuriranje?",
                    loc["Update_StartupPromptMessage"]);
                Assert.Equal("Da", loc["Btn_Yes"]);
                Assert.Equal("Ne", loc["Btn_No"]);
                Assert.Equal("U redu", loc["Btn_Ok"]);
                Assert.Equal("Pusti", loc["Btn_Play"]);
                Assert.Equal("Zaustavi", loc["Btn_Stop"]);

                var release = new UpdateReleaseInfo
                {
                    TagName = "v2.6.0",
                    Version = "2.6.0",
                    ReleaseName = "Dare World Radio 2.6.0"
                };

                var promptWin = new UpdatePromptWindow(release, "2.5.0", loc, a11y);
                promptWin.Measure(new System.Windows.Size(520, 260));
                promptWin.Arrange(new Rect(0, 0, 520, 260));
                promptWin.UpdateLayout();

                var yesBtn = promptWin.FindName("YesButton") as System.Windows.Controls.Button;
                var noBtn = promptWin.FindName("NoButton") as System.Windows.Controls.Button;
                Assert.NotNull(yesBtn);
                Assert.NotNull(noBtn);
                Assert.Equal("Da", AutomationProperties.GetName(yesBtn!));
                Assert.Equal("Ne", AutomationProperties.GetName(noBtn!));

                // Verify MainWindow Play/Stop buttons bind to ToggleOrPlaySelectedCommand
                var theme = new ThemeService();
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

                    foreach (var btnName in new[] { "PlayBarButton", "ToolbarPlayStopButton", "MyStationsPlayStopButton", "HistoryPlayStopButton" })
                    {
                        var btn = mainWin.FindName(btnName) as System.Windows.Controls.Button;
                        Assert.NotNull(btn);
                        var cmdBinding = System.Windows.Data.BindingOperations.GetBinding(btn!, System.Windows.Controls.Primitives.ButtonBase.CommandProperty);
                        Assert.Equal(nameof(MainViewModel.ToggleOrPlaySelectedCommand), cmdBinding?.Path?.Path);
                        var nameBinding = System.Windows.Data.BindingOperations.GetBinding(btn!, AutomationProperties.NameProperty);
                        Assert.Equal(nameof(MainViewModel.PlayStopButtonAccessibleName), nameBinding?.Path?.Path);
                    }

                    // Visible PlayBarButton evaluates live Command, Content ("Pusti"), & AutomationProperties.Name directly
                    var playBarBtn = mainWin.FindName("PlayBarButton") as System.Windows.Controls.Button;
                    Assert.Equal(vm.ToggleOrPlaySelectedCommand, playBarBtn!.Command);
                    Assert.Equal("Pusti", playBarBtn.Content?.ToString());
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(playBarBtn)));
                }
                finally
                {
                    mainWin.Close();
                }

                // Verify Language search scope exists in SearchFieldOptions
                Assert.Contains(vm.SearchFieldOptions, o => o.Value == SearchField.Language);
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
                    if (Directory.Exists(uiDir)) Directory.Delete(uiDir, true);
                }
                catch { }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("Version 2.6.0 UI & Accessibility STA test failed.", threadEx);
    }
}
