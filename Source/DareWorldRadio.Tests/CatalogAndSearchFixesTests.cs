// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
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
public sealed class CatalogAndSearchFixesTests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public CatalogAndSearchFixesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_CatalogSearchTest_" + Guid.NewGuid().ToString("N"));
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

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    [Fact]
    public void SearchTextBox_PreservesAllNativeEditingAndCaretNavigationKeys()
    {
        // Unmodified editing & navigation keys must always reach TextBox
        foreach (var key in new[] { Key.Back, Key.Delete, Key.Left, Key.Right, Key.Home, Key.End, Key.Space, Key.A })
        {
            Assert.True(MainWindow.ShouldPreserveNativeTextEditingKey(key, ModifierKeys.None), $"Unmodified {key} must be preserved");
            Assert.True(MainWindow.ShouldPreserveNativeTextEditingKey(key, ModifierKeys.Shift), $"Shift+{key} must be preserved");
        }

        // Standard Ctrl text-editing and word-navigation shortcuts (previously Ctrl+Left/Right were hijacked)
        foreach (var key in new[] { Key.Left, Key.Right, Key.Home, Key.End, Key.Back, Key.Delete, Key.A, Key.C, Key.V, Key.X, Key.Z, Key.Y })
        {
            Assert.True(MainWindow.ShouldPreserveNativeTextEditingKey(key, ModifierKeys.Control), $"Ctrl+{key} must be preserved");
        }
        Assert.True(MainWindow.ShouldPreserveNativeTextEditingKey(Key.Left, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.True(MainWindow.ShouldPreserveNativeTextEditingKey(Key.Right, ModifierKeys.Control | ModifierKeys.Shift));

        // Global app shortcuts like Ctrl+P, Ctrl+F, F6 remain active
        Assert.False(MainWindow.ShouldPreserveNativeTextEditingKey(Key.P, ModifierKeys.Control));
        Assert.False(MainWindow.ShouldPreserveNativeTextEditingKey(Key.F, ModifierKeys.Control));
        Assert.False(MainWindow.ShouldPreserveNativeTextEditingKey(Key.F6, ModifierKeys.None));
    }

    [Fact]
    public void SearchTextBox_And_ClearButton_SupportEditingCaretAndNvdaAccessibility()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var uiDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_SearchUi_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(uiDir);
            try
            {
                var app = System.Windows.Application.Current ?? new System.Windows.Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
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
                var theme = new ThemeService();
                var a11y = new AccessibilityService(settings);
                var db = new DatabaseService(paths, log);
                db.InitializeAsync().GetAwaiter().GetResult();
                using var api = new RadioBrowserApiService(log);
                using var player = new RadioPlayerService(log, db, settings);
                using var recorder = new RecordingService(paths, settings, log);
                using var updater = new UpdateService(paths, log);
                using var voice = new VoiceCommandService(paths, log);
                using var tray = new TrayIconService(log);
                using var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, log);

                var win = new MainWindow(vm, tray, startMinimized: false)
                {
                    ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    Left = -32000,
                    Top = -32000,
                    Width = 1280,
                    Height = 820,
                    Opacity = 0
                };
                win.Show();
                win.UpdateLayout();

                try
                {
                    var searchBox = win.FindName("SearchTextBox") as System.Windows.Controls.TextBox;
                    var clearBtn = win.FindName("ClearSearchTextButton") as System.Windows.Controls.Button;
                    Assert.NotNull(searchBox);
                    Assert.NotNull(clearBtn);

                    // Verify NVDA UIA properties & bindings on SearchTextBox and ClearSearchTextButton
                    Assert.NotNull(System.Windows.Data.BindingOperations.GetBinding(searchBox!, AutomationProperties.NameProperty));
                    Assert.NotNull(System.Windows.Data.BindingOperations.GetBinding(searchBox!, AutomationProperties.HelpTextProperty));
                    Assert.NotNull(System.Windows.Data.BindingOperations.GetBinding(clearBtn!, AutomationProperties.NameProperty));
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(searchBox!)));
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(searchBox)));
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(clearBtn!)));
                    Assert.False(searchBox.IsReadOnly);
                    Assert.True(searchBox.IsUndoEnabled);

                    // Verify single-character editing in middle of text without selecting all
                    searchBox.Text = "Beogrda";
                    searchBox.CaretIndex = 5;
                    searchBox.Text = searchBox.Text.Remove(5, 2) + "ad";
                    win.UpdateLayout();
                    Assert.Equal("Beograd", searchBox.Text);
                    Assert.Equal("Beograd", vm.SearchText);
                    Assert.Equal(Visibility.Visible, clearBtn.Visibility);

                    // Verify ClearSearchTextCommand clears text and hides clear button cleanly
                    var clearTask = vm.ClearSearchTextAsync();
                    var frame = new System.Windows.Threading.DispatcherFrame();
                    clearTask.ContinueWith(_ => frame.Continue = false);
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                    clearTask.GetAwaiter().GetResult();
                    win.UpdateLayout();
                    Assert.Equal(string.Empty, vm.SearchText);
                    Assert.Equal(string.Empty, searchBox.Text);
                    Assert.Equal(Visibility.Collapsed, clearBtn.Visibility);
                }
                finally
                {
                    win.Close();
                }
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                try { if (Directory.Exists(uiDir)) Directory.Delete(uiDir, true); } catch { }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(threadEx);
    }

    [Fact]
    public void NormalizeStreamUrlKey_DeduplicatesHttpHttpsZenoTokensAndShoutcastVariants_WhileKeepingDistinctMounts()
    {
        // Same stream via http vs https
        Assert.Equal(
            RadioBrowserApiService.NormalizeStreamUrlKey("http://stream.otvoreni.hr/otvoreni"),
            RadioBrowserApiService.NormalizeStreamUrlKey("https://stream.otvoreni.hr/otvoreni"));

        // Same Zeno stream across rotating edge nodes & JWT tokens
        Assert.Equal(
            RadioBrowserApiService.NormalizeStreamUrlKey("http://node-34.zeno.fm/ws8xprc44d0uv"),
            RadioBrowserApiService.NormalizeStreamUrlKey("https://stream-175.zeno.fm/ws8xprc44d0uv?zt=token123"));

        // Same Shoutcast port with /; vs /stream?2701
        Assert.Equal(
            RadioBrowserApiService.NormalizeStreamUrlKey("http://streams.extrafm.hr:8110/;"),
            RadioBrowserApiService.NormalizeStreamUrlKey("http://streams.extrafm.hr:8110/stream?2701"));

        // Different sub-programs MUST remain distinct
        Assert.NotEqual(
            RadioBrowserApiService.NormalizeStreamUrlKey("https://audio.social3.hr/listen/antena_aac/radio.mp3"),
            RadioBrowserApiService.NormalizeStreamUrlKey("https://audio.social3.hr/listen/antena_rock/radio.mp3"));
    }

    [Fact]
    public void MrtPlayDynamicResolver_RecognizesAndExtractsSignedHlsUrl()
    {
        Assert.True(RadioPlayerService.IsMrtPlayLiveUrl(new Uri("https://play.mrt.com.mk/live/50")));
        Assert.False(RadioPlayerService.IsMrtPlayLiveUrl(new Uri("https://audio.social3.hr/listen/antena_aac/radio.mp3")));

        var sampleHtml = """
            <script>
            var src = "https:\/\/vod-c57.interspace.com:443\/channel_abr\/50\/playlist.m3u8?wmsAuthSign=abc123&amp;validminutes=30";
            </script>
            """;
        var extracted = RadioPlayerService.ExtractMrtPlayHlsUrl(sampleHtml);
        Assert.Equal("https://vod-c57.interspace.com:443/channel_abr/50/playlist.m3u8?wmsAuthSign=abc123&validminutes=30", extracted);
    }

    [Fact]
    public async Task CentralCatalogSyncService_AppliesUpsertsAndRemovals_PreservesFavoritesAndCustomStations_AndIsIdempotent()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        // Seed an existing broken station + duplicate + favorite + custom station
        await db.SyncRadioBrowserStationsAsync([
            new RadioStation
            {
                StationUuid = "broken-antena",
                Name = "Antena Zagreb",
                Url = "http://dead.example/stream",
                UrlResolved = "http://dead.example/stream",
                Country = "Croatia",
                CountryCode = "HR",
                Continent = "Europe",
                LastCheckOk = true
            },
            new RadioStation
            {
                StationUuid = "dup-to-delete",
                Name = "Duplicate Station",
                Url = "http://dup.example/stream",
                UrlResolved = "http://dup.example/stream",
                Country = "Croatia",
                CountryCode = "HR",
                Continent = "Europe",
                LastCheckOk = true
            }
        ]);

        var custom = new RadioStation
        {
            StationUuid = "custom-user-1",
            Name = "Moja Privatna Stanica",
            Url = "https://custom.example/live.mp3",
            UrlResolved = "https://custom.example/live.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = "Europe",
            IsCustom = true,
            LastCheckOk = true
        };
        await db.SaveCustomStationAsync(custom);

        var curatedJson = """
        {
          "schema_version": 1,
          "catalog_version": "2.6.2",
          "updated_at_utc": "2026-12-05T11:30:00Z",
          "upsert_stations": [
            {
              "station_uuid": "broken-antena",
              "name": "Antena Zagreb",
              "url": "https://audio.social3.hr/listen/antena_aac/radio.mp3",
              "url_resolved": "https://audio.social3.hr/listen/antena_aac/radio.mp3",
              "country": "Croatia",
              "country_code": "HR",
              "continent": "Europe",
              "city": "Zagreb",
              "codec": "AAC",
              "bitrate": 96,
              "votes": 6407
            },
            {
              "station_uuid": "dwr-rs-music-maestro-valjevo",
              "name": "Radio Music Maestro Valjevo",
              "url": "https://srv.mediastriming.com:7009/;?",
              "url_resolved": "https://srv.mediastriming.com:7009/;?",
              "country": "Serbia",
              "country_code": "RS",
              "continent": "Europe",
              "city": "Valjevo",
              "codec": "MP3",
              "bitrate": 128,
              "votes": 120
            }
          ],
          "remove_uuids": ["dup-to-delete", "custom-user-1"]
        }
        """;

        using var http = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(curatedJson, Encoding.UTF8, "application/json")
            }));

        using var sync = new CentralCatalogSyncService(db, _log, http);

        // First sync applies updates
        var first = await sync.CheckAndApplyUpdateAsync();
        Assert.True(first.Checked);
        Assert.True(first.AppliedUpdate);
        Assert.Equal(2, first.UpsertedCount);
        Assert.Equal(1, first.RemovedCount); // dup-to-delete removed; custom-user-1 preserved!

        var antena = await db.GetStationByUuidAsync("broken-antena");
        Assert.NotNull(antena);
        Assert.Equal("https://audio.social3.hr/listen/antena_aac/radio.mp3", antena!.UrlResolved);

        var maestro = await db.GetStationByUuidAsync("dwr-rs-music-maestro-valjevo");
        Assert.NotNull(maestro);
        Assert.Equal("Radio Music Maestro Valjevo", maestro!.Name);

        Assert.Null(await db.GetStationByUuidAsync("dup-to-delete"));
        Assert.NotNull(await db.GetStationByUuidAsync("custom-user-1"));

        // Second sync with same version/timestamp is an instant no-op
        var second = await sync.CheckAndApplyUpdateAsync();
        Assert.True(second.Checked);
        Assert.False(second.AppliedUpdate);
    }

    [Fact]
    public void ShippedSharedCatalog_WindowsAndAndroid_AreInSync_Deduplicated_AndContainAllCuratedStations()
    {
        // Locate repository roots relative to test bin dir
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Database", "dare_world_radio.db")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);

        var winDb = Path.Combine(dir!.FullName, "Database", "dare_world_radio.db");
        var winGz = Path.Combine(dir.FullName, "Catalog", "catalog.db.gz");
        var winManifestPath = Path.Combine(dir.FullName, "Catalog", "catalog-manifest.json");
        var androidDir = Path.Combine(dir.Parent!.FullName, "Dare World Radio Android", "app", "src", "main", "assets", "catalog");
        var androidBin = Path.Combine(androidDir, "catalog.db.bin");
        var androidManifestPath = Path.Combine(androidDir, "catalog-manifest.json");

        Assert.True(File.Exists(winDb));
        Assert.True(File.Exists(winGz));
        Assert.True(File.Exists(winManifestPath));

        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "version.json")));
        var isWindowsOnly = vDoc.RootElement.TryGetProperty("releasePlatform", out var rp) && rp.GetString() == "windows";
        var hasSiblingAndroid = !isWindowsOnly && File.Exists(androidBin) && File.Exists(androidManifestPath);
        var winManifestText = File.ReadAllText(winManifestPath, Encoding.UTF8);
        if (hasSiblingAndroid)
        {
            // 1. Both manifests share identical station_count, db_sha256, and gzip_sha256 when sibling Android repo is present
            using var winDoc = JsonDocument.Parse(winManifestText);
            using var andDoc = JsonDocument.Parse(File.ReadAllText(androidManifestPath, Encoding.UTF8));
            Assert.Equal(
                winDoc.RootElement.GetProperty("station_count").GetInt32(),
                andDoc.RootElement.GetProperty("station_count").GetInt32());
            Assert.Equal(
                winDoc.RootElement.GetProperty("db_sha256").GetString(),
                andDoc.RootElement.GetProperty("db_sha256").GetString());
            Assert.Equal(
                winDoc.RootElement.GetProperty("gzip_sha256").GetString(),
                andDoc.RootElement.GetProperty("gzip_sha256").GetString());
        }

        using var doc = JsonDocument.Parse(winManifestText);
        var expectedCount = doc.RootElement.GetProperty("station_count").GetInt32();
        var expectedDbSha = doc.RootElement.GetProperty("db_sha256").GetString()!;
        var expectedGzSha = doc.RootElement.GetProperty("gzip_sha256").GetString()!;

        var gzipToVerify = hasSiblingAndroid ? androidBin : winGz;

        // 2. Verify SHA-256 of catalog gzip archive and extracted catalog.db
        using (var fs = File.OpenRead(gzipToVerify))
        using (var sha = SHA256.Create())
        {
            var actualGzSha = Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
            Assert.Equal(expectedGzSha, actualGzSha);
        }

        var extractedAndroidDb = Path.Combine(_tempDir, "android_verify.db");
        using (var fs = File.OpenRead(gzipToVerify))
        using (var gz = new GZipStream(fs, CompressionMode.Decompress))
        using (var outFs = File.Create(extractedAndroidDb))
        {
            gz.CopyTo(outFs);
        }
        using (var fs = File.OpenRead(extractedAndroidDb))
        using (var sha = SHA256.Create())
        {
            var actualDbSha = Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
            Assert.Equal(expectedDbSha, actualDbSha);
        }

        // 3. Verify identical station counts & key curated stations in BOTH Windows and Android DBs
        string[] requiredUuids =
        [
            "961fce21-0601-11e8-ae97-52543be04c81", // Antena Zagreb
            "99db57d2-fae1-4cd9-a9cd-a361274123be", // BH Radio 1
            "097b746e-cc96-4432-99f2-9d33b0a5137c", // Federalni Radio
            "33f25513-5120-4a20-9f1c-dbaa26e0b9cc", // Radio Kameleon Tuzla
            "dwr-ba-rtv7-tuzla",                    // RTV 7 Tuzla
            "dwr-mk-mrt-radio-sat",                 // Makedonsko Radio Sat (MRT 4)
            "dwr-rs-music-maestro-valjevo",         // Music Maestro Valjevo
            "dwr-rs-aleksandar-juzni-novi-sad",     // Radio Aleksandar Juzni
            "dwr-rs-hit-radio-pozarevac",           // Hit Radio Pozarevac
            "dwr-rs-romano-ilo-obrenovac",          // Radio Romano Ilo
            "d24068ef-3cdb-41fd-b929-175490049a17", // Radio S2 - Index Radio
            "dwr-ba-radio-8-sarajevo",              // Radio 8 Sarajevo
            "dwr-ba-izvorni-radio-exs-tuzla",       // Izvorni Radio Exs Tuzla
            "dwr-ba-radio-jablanica",               // Radio Jablanica
            "8774cb71-f2ac-4e37-a02a-e15da844eff2", // Koprivljanski Radio
            "dwr-ba-radio-m-exyu-sarajevo",         // Radio M Ex-Yu Sarajevo
            "dwr-ba-nim-radio-tesanj",              // Nim Radio Tesanj
            "dwr-ba-radio-osm-pale",                // Radio OSM Pale
            "dwr-ba-hitfm-sarajevo",                // Hit FM Radio Sarajevo
            "7ace76fa-d18b-4f18-82f8-73694a86b2aa", // Radio Sevdah Sehercani Banjaluka
            "e17c4dc1-42ff-4466-9925-bab2408cecac", // Radio Velkaton Velika Kladusa
            "7bfed392-e763-4f16-9aa5-0016dbec901c"  // Pumpaj Radio Beograd
        ];

        foreach (var dbPath in new[] { winDb, extractedAndroidDb })
        {
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
            conn.Open();

            using (var cntCmd = conn.CreateCommand())
            {
                cntCmd.CommandText = "SELECT COUNT(*) FROM stations;";
                Assert.Equal(expectedCount, Convert.ToInt32(cntCmd.ExecuteScalar()));
            }

            // Bosnia and North Macedonia each have exactly 1 canonical country string
            using (var ccCmd = conn.CreateCommand())
            {
                ccCmd.CommandText = "SELECT COUNT(DISTINCT country) FROM stations WHERE country_code = 'BA';";
                Assert.Equal(1, Convert.ToInt32(ccCmd.ExecuteScalar()));
                ccCmd.CommandText = "SELECT COUNT(DISTINCT country) FROM stations WHERE country_code = 'MK';";
                Assert.Equal(1, Convert.ToInt32(ccCmd.ExecuteScalar()));
            }

            // All required curated stations exist
            using (var chk = conn.CreateCommand())
            {
                chk.CommandText = "SELECT COUNT(*) FROM stations WHERE station_uuid = $u;";
                var p = chk.Parameters.Add("$u", SqliteType.Text);
                foreach (var u in requiredUuids)
                {
                    p.Value = u;
                    Assert.Equal(1, Convert.ToInt32(chk.ExecuteScalar()));
                }
            }
        }
    }

    [Fact]
    public async Task Favorites_CustomStations_And_History_SurviveCentralCatalogSync_AndReceiveFixedUrls()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var oldBrokenAntena = new RadioStation
        {
            StationUuid = "961fce21-0601-11e8-ae97-52543be04c81",
            Name = "Antena Zagreb",
            Url = "http://live.antenazagreb.hr:8002/;",
            UrlResolved = "http://live.antenazagreb.hr:8002/;",
            Country = "Croatia",
            CountryCode = "HR",
            Continent = "Europe",
            LastCheckOk = true
        };
        var favMarkedForRemoval = new RadioStation
        {
            StationUuid = "dup-fav-keep-me",
            Name = "Moja Omiljena Stanica",
            Url = "https://example.org/keep.mp3",
            UrlResolved = "https://example.org/keep.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = "Europe",
            LastCheckOk = true
        };
        await db.SyncRadioBrowserStationsAsync([oldBrokenAntena, favMarkedForRemoval]);

        // Add user favorites, custom category, custom station, and listening history
        var customCat = await db.AddFavoriteCategoryAsync("Moji Favoriti");
        await db.AddFavoriteAsync(oldBrokenAntena, customCat.Id);
        await db.AddFavoriteAsync(favMarkedForRemoval, "default");
        await db.RecordListeningHistoryAsync(oldBrokenAntena);

        var customStation = new RadioStation
        {
            StationUuid = "custom-keep-forever",
            Name = "Privatni Stream",
            Url = "https://custom.example.org/stream.mp3",
            UrlResolved = "https://custom.example.org/stream.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            Continent = "Europe",
            IsCustom = true,
            LastCheckOk = true
        };
        await db.SaveCustomStationAsync(customStation);

        // Apply central curated sync that updates Antena Zagreb URL AND tries to remove dup-fav-keep-me + custom-keep-forever
        var patchJson = """
        {
          "schema_version": 1,
          "catalog_version": "2.6.3",
          "updated_at_utc": "2026-12-05T12:00:00Z",
          "upsert_stations": [
            {
              "station_uuid": "961fce21-0601-11e8-ae97-52543be04c81",
              "name": "Antena Zagreb",
              "url": "https://audio.social3.hr/listen/antena_aac/radio.mp3",
              "url_resolved": "https://audio.social3.hr/listen/antena_aac/radio.mp3",
              "country": "Croatia",
              "country_code": "HR",
              "continent": "Europe",
              "city": "Zagreb",
              "codec": "AAC",
              "bitrate": 96,
              "votes": 6407
            }
          ],
          "remove_uuids": ["dup-fav-keep-me", "custom-keep-forever"]
        }
        """;

        using var http = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(patchJson, Encoding.UTF8, "application/json")
            }));

        using var sync = new CentralCatalogSyncService(db, _log, http);
        var result = await sync.CheckAndApplyUpdateAsync();
        Assert.True(result.AppliedUpdate);

        // Verify ALL favorites survived AND Antena Zagreb now automatically has the fixed HTTPS URL
        var allFavs = await db.GetFavoritesAsync();
        Assert.Equal(2, allFavs.Count);
        var updatedAntenaFav = allFavs.Single(f => f.StationUuid == oldBrokenAntena.StationUuid);
        Assert.Equal("https://audio.social3.hr/listen/antena_aac/radio.mp3", updatedAntenaFav.EffectiveStreamUrl);
        Assert.Contains(allFavs, f => f.StationUuid == favMarkedForRemoval.StationUuid);

        // Verify custom favorite category, custom station, and listening history are untouched
        var cats = await db.GetFavoriteCategoriesAsync();
        Assert.Contains(cats, c => c.Id == customCat.Id && c.Name == "Moji Favoriti");
        var customSaved = await db.GetStationByUuidAsync(customStation.StationUuid);
        Assert.NotNull(customSaved);
        Assert.True(customSaved!.IsCustom);
        var history = await db.GetHistoryAsync();
        Assert.Contains(history, h => h.StationUuid == oldBrokenAntena.StationUuid);
    }

    [Fact]
    public async Task OfflineMode_WorksWithoutInternet_UsingLocallySavedCatalog_AndSearchFindsAllTxtStations()
    {
        // Locate shipped bundled DB
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Database", "dare_world_radio.db")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        var bundledDbPath = Path.Combine(dir!.FullName, "Database", "dare_world_radio.db");

        var offlineDir = Path.Combine(_tempDir, "OfflineUser");
        var offlinePaths = new AppPaths(offlineDir, bundledDatabasePathOverride: bundledDbPath);
        var offlineLog = new LogService(offlinePaths);
        var db = new DatabaseService(offlinePaths, offlineLog);
        await db.InitializeAsync();

        // Simulate complete loss of internet (every HTTP call throws HttpRequestException)
        using var offlineHttp = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new HttpRequestException("Simulated offline environment — no network access.")));

        using var sync = new CentralCatalogSyncService(db, offlineLog, offlineHttp);
        var syncResult = await sync.CheckAndApplyUpdateAsync();
        Assert.False(syncResult.Checked);
        Assert.False(syncResult.AppliedUpdate);

        // Local catalog remains 100% functional offline
        var stats = await db.GetStatsAsync();
        Assert.True(stats.TotalStations >= 62_000, $"Expected >= 62,000 offline stations, got {stats.TotalStations}");

        // Verify FTS5 offline search finds all key TXT + fixed + MRT stations (including Exc/Exs and HitFM aliases)
        var queries = new (string Query, string ExpectedNameFragment)[]
        {
            ("Music Maestro", "Music Maestro"),
            ("Aleksandar", "Aleksandar"),
            ("Hit Radio Požarevac", "Požarevac"),
            ("Pumpaj", "Pumpaj"),
            ("Romano Ilo", "Romano Ilo"),
            ("Index Radio", "Index Radio"),
            ("Radio 8 Sarajevo", "Radio 8"),
            ("Izvorni radio Exc", "Izvorni Radio Exs"),
            ("Radio Jablanica", "Jablanica"),
            ("Koprivljanski", "Koprivljanski"),
            ("Radio M Ex-Yu", "Radio M Ex-Yu"),
            ("Radio NiM", "Radio NiM"),
            ("Nim Radio", "Radio NiM"),
            ("Radio OSM", "OSM"),
            ("hitfm", "Hit FM"),
            ("Sevdah Šeherčani", "Šeherčani"),
            ("Velkaton", "Velkaton"),
            ("Makedonsko Radio Sat", "Makedonsko Radio Sat"),
            ("Antena Zagreb", "Antena Zagreb"),
            ("BH Radio 1", "BH Radio 1"),
            ("Federalni Radio", "Federalni Radio"),
            ("Radio Kameleon", "Kameleon"),
            ("RTV 7 Tuzla", "RTV 7")
        };

        foreach (var (query, expected) in queries)
        {
            var res = await db.QueryStationsAsync(new StationQuery { SearchText = query, OnlyWorking = true, PageSize = 25 });
            Assert.True(
                res.Items.Any(s => s.Name.Contains(expected, StringComparison.OrdinalIgnoreCase)),
                $"Offline search for '{query}' did not find expected station containing '{expected}' (got {res.TotalCount} results).");
        }
    }

    [Fact]
    public async Task RadioNiM_Tesanj_IsSearchable_FilterableByCountryAndCity_SavedInFavorites_AndUniqueOnBothPlatforms()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Database", "dare_world_radio.db")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        var bundledDbPath = Path.Combine(dir!.FullName, "Database", "dare_world_radio.db");

        var testDir = Path.Combine(_tempDir, "RadioNiMTest");
        var testPaths = new AppPaths(testDir, bundledDatabasePathOverride: bundledDbPath);
        var testLog = new LogService(testPaths);
        var db = new DatabaseService(testPaths, testLog);
        await db.InitializeAsync();

        // 1. Direct lookup & exact metadata
        var nim = await db.GetStationByUuidAsync("dwr-ba-nim-radio-tesanj");
        Assert.NotNull(nim);
        Assert.Equal("Radio NiM", nim!.Name);
        Assert.Equal("Bosnia and Herzegovina", nim.Country);
        Assert.Equal("BA", nim.CountryCode);
        Assert.Equal("Tešanj", nim.City);
        Assert.Equal("MP3", nim.Codec);
        Assert.Equal("http://s19.myradiostream.com:6564/", nim.Url);
        Assert.Equal("http://s19.myradiostream.com:6564/", nim.EffectiveStreamUrl);

        // 2. Filter by Country (BA) and City (Tešanj)
        var citiesInBa = await db.GetCitiesAsync(countryCode: "BA");
        Assert.Contains(citiesInBa, c => c.Key.Equals("Tešanj", StringComparison.OrdinalIgnoreCase));

        var byCountryAndCity = await db.QueryStationsAsync(new StationQuery
        {
            CountryCode = "BA",
            City = "Tešanj",
            OnlyWorking = true,
            PageSize = 50
        });
        Assert.Contains(byCountryAndCity.Items, s => s.StationUuid == "dwr-ba-nim-radio-tesanj" && s.Name == "Radio NiM");

        // 3. No duplicate on port 6564 in Windows DB
        using (var conn = new SqliteConnection($"Data Source={bundledDbPath};Mode=ReadOnly"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM stations WHERE url LIKE '%s19.myradiostream.com:6564%' OR url_resolved LIKE '%s19.myradiostream.com:6564%';";
            Assert.Equal(1, Convert.ToInt32(cmd.ExecuteScalar()));
        }

        // 4. Proper Favorites save & display name preservation
        await db.AddFavoriteAsync(nim);
        var favs = await db.GetFavoritesAsync();
        var savedFav = Assert.Single(favs, f => f.StationUuid == "dwr-ba-nim-radio-tesanj");
        Assert.Equal("Radio NiM", savedFav.Name);
        Assert.Equal("http://s19.myradiostream.com:6564/", savedFav.EffectiveStreamUrl);
    }
}
