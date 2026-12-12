// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class DareWorldRadioTests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public DareWorldRadioTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_Test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _paths = new AppPaths(_tempDir);
        _log = new LogService(_paths);
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }
        catch { }
    }

    [Fact]
    public async Task Database_Sync_Search_Filter_Pagination_And_AlternateStreams_Work()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var stations = new List<RadioStation>
        {
            new()
            {
                StationUuid = "uuid-1", Name = "Radio Beograd 1", Url = "https://stream1.example.com/rb1.mp3",
                UrlResolved = "https://stream1.example.com/rb1.mp3", Country = "Serbia", CountryCode = "RS",
                Continent = ContinentMapper.ResolveContinent("RS", "Serbia"), City = "Belgrade",
                Tags = "news, pop, talk", Language = "serbian", Codec = "MP3", Bitrate = 128, Votes = 500, ClickCount = 1200
            },
            new()
            {
                StationUuid = "uuid-1-alt", Name = "Radio Beograd 1", Url = "https://stream2.example.com/rb1-aac.aac",
                UrlResolved = "https://stream2.example.com/rb1-aac.aac", Country = "Serbia", CountryCode = "RS",
                Continent = ContinentMapper.ResolveContinent("RS", "Serbia"), City = "Belgrade",
                Tags = "news, pop", Language = "serbian", Codec = "AAC", Bitrate = 96, Votes = 250, ClickCount = 600
            },
            new()
            {
                StationUuid = "uuid-2", Name = "Jazz FM Tokyo", Url = "https://tokyo.example.com/jazz.ogg",
                UrlResolved = "https://tokyo.example.com/jazz.ogg", Country = "Japan", CountryCode = "JP",
                Continent = ContinentMapper.ResolveContinent("JP", "Japan"), City = "Tokyo",
                Tags = "jazz, smooth jazz", Language = "japanese, english", Codec = "OGG", Bitrate = 192, Votes = 800, ClickCount = 2400
            },
            new()
            {
                StationUuid = "uuid-3", Name = "Rock New York", Url = "https://ny.example.com/rock.mp3",
                UrlResolved = "https://ny.example.com/rock.mp3", Country = "United States", CountryCode = "US",
                Continent = ContinentMapper.ResolveContinent("US", "United States"), City = "New York",
                Tags = "rock, classic rock", Language = "english", Codec = "MP3", Bitrate = 256, Votes = 650, ClickCount = 1900
            }
        };

        var (inserted, removed) = await db.SyncRadioBrowserStationsAsync(stations);
        Assert.Equal(4, inserted);
        Assert.Equal(0, removed);

        // Multi-filter search: continent + genre + search text
        var res = await db.QueryStationsAsync(new StationQuery
        {
            Continent = ContinentMapper.Europe,
            Genre = "pop",
            SearchText = "Beograd",
            SortBy = StationSortBy.Popularity
        });
        Assert.Equal(2, res.TotalCount);
        Assert.Equal("uuid-1", res.Items[0].StationUuid);

        // Alternate stream lookup for failover
        var alternates = await db.FindAlternateStreamsAsync(res.Items[0]);
        Assert.Single(alternates);
        Assert.Equal("uuid-1-alt", alternates[0].StationUuid);

        // Facets
        var continents = await db.GetContinentCountsAsync();
        Assert.Equal(2, continents.Single(c => c.Key == ContinentMapper.Europe).Count);
        Assert.Equal(1, continents.Single(c => c.Key == ContinentMapper.Asia).Count);
        Assert.Equal(1, continents.Single(c => c.Key == ContinentMapper.NorthAmerica).Count);

        var countries = await db.GetCountriesAsync(ContinentMapper.Asia);
        Assert.Single(countries);
        Assert.Equal("Japan", countries[0].Key);

        // Custom station survives a Radio Browser sync that drops stale stations!
        await db.SaveCustomStationAsync(new RadioStation
        {
            Name = "Moja Privatna Stanica",
            Url = "https://custom.example.com/live.mp3",
            Country = "Serbia",
            City = "Novi Sad",
            Tags = "ambient",
            Language = "serbian"
        });

        var (_, removedSecond) = await db.SyncRadioBrowserStationsAsync([stations[0], stations[2]]);
        Assert.Equal(2, removedSecond); // uuid-1-alt and uuid-3 removed, custom untouched!

        var customRes = await db.QueryStationsAsync(new StationQuery { CustomOnly = true });
        Assert.Single(customRes.Items);
        Assert.Equal("Moja Privatna Stanica", customRes.Items[0].Name);
    }

    [Fact]
    public async Task Favorites_Categories_Reordering_And_History_Work()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var s1 = new RadioStation { StationUuid = "f1", Name = "Station A", Url = "https://a.example.com/1", UrlResolved = "https://a.example.com/1", Country = "Serbia", Continent = ContinentMapper.Europe };
        var s2 = new RadioStation { StationUuid = "f2", Name = "Station B", Url = "https://b.example.com/2", UrlResolved = "https://b.example.com/2", Country = "Croatia", Continent = ContinentMapper.Europe };
        await db.SyncRadioBrowserStationsAsync([s1, s2]);

        var cat = await db.AddFavoriteCategoryAsync("Rok muzika");
        await db.AddFavoriteAsync(s1, cat.Id);
        await db.AddFavoriteAsync(s2, cat.Id);

        var favs = await db.GetFavoritesAsync(cat.Id);
        Assert.Equal(2, favs.Count);
        Assert.Equal("f2", favs[0].StationUuid);

        // Reorder: move f1 before f2
        await db.ReorderFavoritesAsync(["f1", "f2"]);
        var reordered = await db.GetFavoritesAsync(cat.Id);
        Assert.Equal("f1", reordered[0].StationUuid);
        Assert.Equal("f2", reordered[1].StationUuid);

        // History & Recently Played
        await db.RecordListeningHistoryAsync(s1);
        await db.RecordListeningHistoryAsync(s2);
        await db.RecordListeningHistoryAsync(s1);

        var history = await db.GetHistoryAsync();
        Assert.Equal(3, history.Count);

        var recent = await db.GetRecentlyPlayedStationsAsync();
        Assert.Equal(2, recent.Count); // Deduplicated!
        Assert.Equal("f1", recent[0].StationUuid);

        await db.DeleteHistoryEntryAsync(history[0].Id);
        Assert.Equal(2, (await db.GetHistoryAsync()).Count);

        await db.ClearHistoryAsync();
        Assert.Empty(await db.GetHistoryAsync());
    }

    [Fact]
    public void Settings_Persistence_And_ShortcutParser_Work()
    {
        var svc = new SettingsService(_paths, _log);
        var s = svc.Current.Clone();
        s.Theme = AppTheme.HighContrast;
        s.FontSize = 18;
        s.LanguageCode = "en";
        s.DefaultVolume = 60;
        s.Shortcuts[ShortcutActionNames.FocusSearch] = "Alt+S";
        svc.Save(s);

        var reloadedSvc = new SettingsService(_paths, _log);
        Assert.Equal(AppTheme.HighContrast, reloadedSvc.Current.Theme);
        Assert.Equal(18, reloadedSvc.Current.FontSize);
        Assert.Equal("en", reloadedSvc.Current.LanguageCode);
        Assert.Equal("Alt+S", reloadedSvc.Current.Shortcuts[ShortcutActionNames.FocusSearch]);

        Assert.True(ShortcutParser.TryParse("Ctrl+Up", out var mod, out var key));
        Assert.Equal(ModifierKeys.Control, mod);
        Assert.Equal(Key.Up, key);

        var defaults = reloadedSvc.ResetToDefaults();
        Assert.Equal("sr-Latn", defaults.LanguageCode);
        Assert.Equal("Ctrl+F", defaults.Shortcuts[ShortcutActionNames.FocusSearch]);
    }

    [Fact]
    public void AllEightLanguages_ContainAllRequiredKeys()
    {
        var locDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Resources", "Localization"));
        Assert.True(Directory.Exists(locDir), $"Localization folder missing: {locDir}");

        var baseJson = File.ReadAllText(Path.Combine(locDir, "sr-Latn.json"));
        var baseDict = JsonSerializer.Deserialize<Dictionary<string, string>>(baseJson)!;
        Assert.True(baseDict.Count > 120);

        foreach (var lang in LocalizationService.SupportedLanguages)
        {
            var path = Path.Combine(locDir, $"{lang.Code}.json");
            Assert.True(File.Exists(path), $"Missing language file: {path}");
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
            foreach (var key in baseDict.Keys)
            {
                Assert.True(dict.ContainsKey(key) && !string.IsNullOrWhiteSpace(dict[key]),
                    $"Language '{lang.Code}' is missing key '{key}'");
            }
        }
    }

    [Fact]
    public void ContinentMapper_ResolvesAllSixContinents()
    {
        Assert.Equal(ContinentMapper.Europe, ContinentMapper.ResolveContinent("RS"));
        Assert.Equal(ContinentMapper.Asia, ContinentMapper.ResolveContinent("JP"));
        Assert.Equal(ContinentMapper.Africa, ContinentMapper.ResolveContinent("ZA"));
        Assert.Equal(ContinentMapper.NorthAmerica, ContinentMapper.ResolveContinent("US"));
        Assert.Equal(ContinentMapper.SouthAmerica, ContinentMapper.ResolveContinent("BR"));
        Assert.Equal(ContinentMapper.Oceania, ContinentMapper.ResolveContinent("AU"));
    }

    [Fact]
    public void PlaylistExtraction_SupportsM3uAndPls()
    {
        var pls = "[playlist]\nNumberOfEntries=1\nFile1=https://radio.example.com:8000/stream.mp3\nTitle1=Test\n";
        Assert.Equal("https://radio.example.com:8000/stream.mp3", RadioBrowserApiService.ExtractFirstStreamFromPlaylist(pls));

        var m3u = "#EXTM3U\n#EXTINF:-1,Test Radio\nhttp://stream.example.org/live.aac\n";
        Assert.Equal("http://stream.example.org/live.aac", RadioBrowserApiService.ExtractFirstStreamFromPlaylist(m3u));

        var asx = "<asx version=\"3.0\"><entry><ref href=\"https://asx.example.com/radio.mp3\"/></entry></asx>";
        Assert.Equal("https://asx.example.com/radio.mp3", RadioBrowserApiService.ExtractFirstStreamFromPlaylist(asx));

        var xspf = "<?xml version=\"1.0\"?><playlist><trackList><track><location>https://xspf.example.com/live.ogg</location></track></trackList></playlist>";
        Assert.Equal("https://xspf.example.com/live.ogg", RadioBrowserApiService.ExtractFirstStreamFromPlaylist(xspf));
    }

    [Fact]
    public async Task CountryLocalization_CityExtraction_CrossScriptSearch_And_License_Work()
    {
        // 1. Country names in Serbian Latin and Serbian Cyrillic for all 6 former Yugoslav republics
        Assert.Equal("Srbija", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "sr-Latn"));
        Assert.Equal("Србија", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "sr-Cyrl"));
        Assert.Equal("Hrvatska", CountryLocalizationService.GetLocalizedCountryName("HR", "Croatia", "sr-Latn"));
        Assert.Equal("Хрватска", CountryLocalizationService.GetLocalizedCountryName("HR", "Croatia", "sr-Cyrl"));
        Assert.Equal("Bosna i Hercegovina", CountryLocalizationService.GetLocalizedCountryName("BA", "Bosnia and Herzegovina", "sr-Latn"));
        Assert.Equal("Босна и Херцеговина", CountryLocalizationService.GetLocalizedCountryName("BA", "Bosnia and Herzegovina", "sr-Cyrl"));
        Assert.Equal("Crna Gora", CountryLocalizationService.GetLocalizedCountryName("ME", "Montenegro", "sr-Latn"));
        Assert.Equal("Црна Гора", CountryLocalizationService.GetLocalizedCountryName("ME", "Montenegro", "sr-Cyrl"));
        Assert.Equal("Slovenija", CountryLocalizationService.GetLocalizedCountryName("SI", "Slovenia", "sr-Latn"));
        Assert.Equal("Словенија", CountryLocalizationService.GetLocalizedCountryName("SI", "Slovenia", "sr-Cyrl"));
        Assert.Equal("Severna Makedonija", CountryLocalizationService.GetLocalizedCountryName("MK", "North Macedonia", "sr-Latn"));
        Assert.Equal("Северна Македонија", CountryLocalizationService.GetLocalizedCountryName("MK", "North Macedonia", "sr-Cyrl"));

        // 2. Smart city extraction when state is missing
        Assert.Equal("Bajina Bašta", CountryLocalizationService.ExtractCity("", "Radio Bajina Bašta", "folk, pop", "RS", "Serbia"));
        Assert.Equal("Užice", CountryLocalizationService.ExtractCity("", "Radio Luna Uzice", "pop", "RS", "Serbia"));
        Assert.Equal("Čačak", CountryLocalizationService.ExtractCity("Cacak", "Radio Dzenarika", "folk", "RS", "Serbia"));
        Assert.Equal("Beograd", CountryLocalizationService.ExtractCity("Belgrade", "Studio B", "rock", "RS", "Serbia"));

        // 3. Cross-script & diacritic-insensitive SQLite search
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        await db.SyncRadioBrowserStationsAsync(
        [
            new RadioStation
            {
                StationUuid = "rs-bb-1",
                Name = "Radio Bajina Bašta",
                Url = "https://bb.example.com/live.mp3",
                UrlResolved = "https://bb.example.com/live.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Continent = ContinentMapper.Europe,
                City = "Bajina Bašta",
                Tags = "folk, local",
                Language = "serbian"
            }
        ]);

        var cyrillicCountrySearch = await db.QueryStationsAsync(new StationQuery { SearchText = "Србија" });
        Assert.Single(cyrillicCountrySearch.Items);

        var cyrillicCitySearch = await db.QueryStationsAsync(new StationQuery { SearchText = "Бајина Башта" });
        Assert.Single(cyrillicCitySearch.Items);

        var asciiCitySearch = await db.QueryStationsAsync(new StationQuery { SearchText = "Bajina Basta" });
        Assert.Single(asciiCitySearch.Items);

        // 4. Stream URL normalization for deduplication
        Assert.Equal(
            RadioBrowserApiService.NormalizeStreamUrlKey("HTTP://Stream.Example.COM:80/live/"),
            RadioBrowserApiService.NormalizeStreamUrlKey("http://stream.example.com/live"));

        // 5. License text present in all 18 locales (17 languages) with author and contact info
        foreach (var lang in LocalizationService.SupportedLanguages)
        {
            var license = LicenseContentProvider.GetLicenseText(lang.Code);
            Assert.Contains("Dare World Radio", license);
            Assert.Contains(LicenseContentProvider.AppVersion, license);
            Assert.Contains("dare.tadija@gmail.com", license);
            Assert.Contains("https://t.me/Dare988", license);
            Assert.Contains("10.", license);
        }
    }

    [Fact]
    public void RecordingService_Naming_Sout_Rename_Delete_And_Settings_Work()
    {
        var settings = new SettingsService(_paths, _log);
        using var rec = new RecordingService(_paths, settings, _log);

        // 1. Auto-naming & sanitization (station + date + unique collision suffix)
        var recDir = rec.GetEffectiveRecordingsDirectory();
        var now = new DateTime(2026, 11, 30, 14, 25, 10);
        var path1 = RecordingService.BuildUniqueFilePath(recDir, "Radio Beograd 1: Live/FM?", RecordingFormat.Mp3, now);
        Assert.EndsWith(".mp3", path1);
        Assert.Contains("Radio-Beograd-1", Path.GetFileName(path1));
        Assert.Contains("2026-11-30_14-25-10", Path.GetFileName(path1));
        Assert.DoesNotContain(":", Path.GetFileName(path1));

        File.WriteAllBytes(path1, new byte[4096]);
        var path2 = RecordingService.BuildUniqueFilePath(recDir, "Radio Beograd 1: Live/FM?", RecordingFormat.Mp3, now);
        Assert.NotEqual(path1, path2);
        Assert.EndsWith("_2.mp3", path2);

        // 2. Sout options for 128, 192, 320 kbps MP3 and AVI
        Assert.Contains("acodec=mp3,ab=128", RecordingService.BuildSoutOption(path1, RecordingFormat.Mp3, 128));
        Assert.Contains("acodec=mp3,ab=192", RecordingService.BuildSoutOption(path1, RecordingFormat.Mp3, 192));
        Assert.Contains("acodec=mp3,ab=320", RecordingService.BuildSoutOption(path1, RecordingFormat.Mp3, 320));
        Assert.Contains("mux=avi", RecordingService.BuildSoutOption(path1, RecordingFormat.Avi, 192));

        // 3. List, Rename, Delete recordings
        var list = rec.ListRecordings(recDir);
        Assert.Single(list);
        Assert.Equal("MP3", list[0].Format);

        var (renamedOk, newPath, errKey) = rec.RenameRecording(path1, "Moja Emisija ČĆŽŠĐ");
        Assert.True(renamedOk, $"Rename failed: {errKey}");
        Assert.NotNull(newPath);
        Assert.True(File.Exists(newPath!));
        Assert.False(File.Exists(path1));
        Assert.EndsWith(".mp3", newPath);

        var (deletedOk, delErr) = rec.DeleteRecording(newPath);
        Assert.True(deletedOk, $"Delete failed: {delErr}");
        Assert.False(File.Exists(newPath));
        Assert.Empty(rec.ListRecordings(recDir));

        // 4. Genuine video track check rejects null/empty
        Assert.False(RecordingService.ContainsGenuineVideoTrack(null));
        Assert.False(RecordingService.ContainsGenuineVideoTrack([]));
    }

    [Fact]
    public async Task UpdateService_VersionCompare_TrustPolicy_Sha256_And_PortableRollback_Work()
    {
        // 1. Version comparison
        Assert.Equal("3.7.2", LicenseContentProvider.AppVersion);
        Assert.True(UpdateService.IsNewerVersion("2.5.0", "2.6.2"));
        Assert.True(UpdateService.IsNewerVersion("2.6.1", "v2.6.2"));
        Assert.True(UpdateService.IsNewerVersion("2.6.2", "v2.6.3"));
        Assert.True(UpdateService.IsNewerVersion("2.6.2", "v3.0.0"));
        Assert.False(UpdateService.IsNewerVersion("2.6.2", "v2.6.2"));
        Assert.False(UpdateService.IsNewerVersion("2.6.2", "v2.6.1"));

        // 2. Strict official GitHub repo URL validation
        Assert.True(UpdateService.IsTrustedOfficialDownloadUrl(
            "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.1.0/Dare.World.Radio.Setup.exe"));
        Assert.False(UpdateService.IsTrustedOfficialDownloadUrl(
            "http://github.com/daretadija-code/dare-world-radio/releases/download/v2.1.0/Dare.World.Radio.Setup.exe"));
        Assert.False(UpdateService.IsTrustedOfficialDownloadUrl(
            "https://github.com/other-user/dare-world-radio/releases/download/v2.1.0/Dare.World.Radio.Setup.exe"));
        Assert.False(UpdateService.IsTrustedOfficialDownloadUrl(
            "https://evil.example.com/Dare.World.Radio.Setup.exe"));

        // 3. Parse GitHub release JSON (both Installer and Portable modes) + SHA-256 extraction
        var fakeShaSetup = "1111111111111111111111111111111111111111111111111111111111111111";
        var fakeShaPortable = "2222222222222222222222222222222222222222222222222222222222222222";
        var releaseJson = $$"""
            {
              "tag_name": "v2.2.0",
              "name": "Dare World Radio 2.2.0",
              "html_url": "https://github.com/daretadija-code/dare-world-radio/releases/tag/v2.2.0",
              "body": "## SHA-256 Checksums\n| `Dare World Radio Setup.exe` | 100 MB | `{{fakeShaSetup}}` |\n| `Dare World Radio Portable.zip` | 105 MB | `{{fakeShaPortable}}` |",
              "assets": [
                {
                  "name": "Dare.World.Radio.Setup.exe",
                  "size": 100000000,
                  "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.2.0/Dare.World.Radio.Setup.exe"
                },
                {
                  "name": "Dare.World.Radio.Portable.zip",
                  "size": 105000000,
                  "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.2.0/Dare.World.Radio.Portable.zip"
                }
              ]
            }
            """;

        using var updater = new UpdateService(_paths, _log);
        var portableParsed = await updater.ParseReleaseJsonAsync(releaseJson, isPortableMode: true);
        Assert.NotNull(portableParsed);
        Assert.Equal("2.2.0", portableParsed!.Version);
        Assert.Equal("Dare.World.Radio.Portable.zip", portableParsed.PackageFileName);
        Assert.Equal(fakeShaPortable, portableParsed.ExpectedSha256);

        var installerParsed = await updater.ParseReleaseJsonAsync(releaseJson, isPortableMode: false);
        Assert.NotNull(installerParsed);
        Assert.Equal("Dare.World.Radio.Setup.exe", installerParsed!.PackageFileName);
        Assert.Equal(fakeShaSetup, installerParsed.ExpectedSha256);

        // 4. SHA-256 computation check
        var sampleFile = Path.Combine(_tempDir, "sample.bin");
        await File.WriteAllTextAsync(sampleFile, "Dare World Radio 2.1.0");
        var sha = await UpdateService.ComputeSha256Async(sampleFile);
        Assert.Equal(64, sha.Length);

        // 5. Portable update preserves user data AND rolls back cleanly on failure
        var portableTarget = Path.Combine(_tempDir, "PortableTarget");
        var stagingDir = Path.Combine(_tempDir, "StagingPayload");
        var backupDir = Path.Combine(_tempDir, "Backup");

        Directory.CreateDirectory(Path.Combine(portableTarget, "Data", "Database"));
        Directory.CreateDirectory(Path.Combine(portableTarget, "Data", "Recordings"));
        await File.WriteAllTextAsync(Path.Combine(portableTarget, "Dare World Radio Portable.exe"), "OLD_EXE_2.0.0");
        await File.WriteAllTextAsync(Path.Combine(portableTarget, "portable.flag"), "portable");
        await File.WriteAllTextAsync(Path.Combine(portableTarget, "Data", "settings.json"), "{\"Theme\":\"Dark\"}");
        await File.WriteAllTextAsync(Path.Combine(portableTarget, "Data", "Database", "dare_world_radio.db"), "USER_DB");
        await File.WriteAllTextAsync(Path.Combine(portableTarget, "Data", "Recordings", "emisija.mp3"), "USER_MP3");

        Directory.CreateDirectory(stagingDir);
        await File.WriteAllTextAsync(Path.Combine(stagingDir, "Dare World Radio Portable.exe"), "NEW_EXE_2.1.0");
        await File.WriteAllTextAsync(Path.Combine(stagingDir, "new_feature.dll"), "NEW_DLL");

        // 5a. Simulated failure triggers automatic rollback while keeping all user data intact!
        var failRes = UpdateService.ApplyPortableUpdateWithRollback(portableTarget, stagingDir, backupDir, simulateFailureAfterCopy: true);
        Assert.False(failRes.Success);
        Assert.True(failRes.RolledBack);
        Assert.Equal("OLD_EXE_2.0.0", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Dare World Radio Portable.exe")));
        Assert.False(File.Exists(Path.Combine(portableTarget, "new_feature.dll")));
        Assert.Equal("USER_DB", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Data", "Database", "dare_world_radio.db")));
        Assert.Equal("USER_MP3", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Data", "Recordings", "emisija.mp3")));
        Assert.True(File.Exists(Path.Combine(portableTarget, "portable.flag")));

        // 5b. Successful portable update replaces program files and preserves ALL user data!
        var okRes = UpdateService.ApplyPortableUpdateWithRollback(portableTarget, stagingDir, backupDir, simulateFailureAfterCopy: false);
        Assert.True(okRes.Success, okRes.ErrorMessage);
        Assert.False(okRes.RolledBack);
        Assert.Equal("NEW_EXE_2.1.0", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Dare World Radio Portable.exe")));
        Assert.True(File.Exists(Path.Combine(portableTarget, "new_feature.dll")));
        Assert.Equal("USER_DB", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Data", "Database", "dare_world_radio.db")));
        Assert.Equal("USER_MP3", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Data", "Recordings", "emisija.mp3")));
        Assert.Equal("{\"Theme\":\"Dark\"}", await File.ReadAllTextAsync(Path.Combine(portableTarget, "Data", "settings.json")));
        Assert.True(File.Exists(Path.Combine(portableTarget, "portable.flag")));
    }

    [Fact]
    public async Task ModelToString_SearchByField_RandomStation_CopyUrl_And_ContinentCountryFlow_Work()
    {
        // 1. Verify no model ToString() leaks CLR type names to NVDA/JAWS
        var facet = new FacetCount { Key = "Serbia", CountryCode = "RS", DisplayName = "Srbija", Count = 120 };
        Assert.DoesNotContain("DareWorldRadio", facet.ToString());
        Assert.Contains("Srbija", facet.ToString());

        var favCat = new FavoriteCategory { Id = "c1", Name = "Rok", StationCount = 5 };
        Assert.DoesNotContain("DareWorldRadio", favCat.ToString());
        Assert.Equal("Rok (5)", favCat.ToString());

        var langOpt = new LanguageOption("sr-Latn", "Srpski (latinica)");
        Assert.DoesNotContain("LanguageOption", langOpt.ToString());
        Assert.Equal("Srpski (latinica)", langOpt.ToString());

        // 2. Database: Search by Name, Country, Genre + Random station
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var stations = new List<RadioStation>
        {
            new()
            {
                StationUuid = "s-rs-1", Name = "Radio Beograd 202", Url = "https://rb202.example.com/raw",
                UrlResolved = "https://rb202.example.com/live.mp3", Homepage = "https://rts.rs",
                Country = "Serbia", CountryCode = "RS", Continent = ContinentMapper.Europe, City = "Beograd",
                Tags = "rock, pop", Language = "serbian", Codec = "MP3", Bitrate = 128, Votes = 400, LastCheckOk = true
            },
            new()
            {
                StationUuid = "s-de-1", Name = "Berlin Jazz Club", Url = "https://berlin.example.com/jazz.aac",
                UrlResolved = "https://berlin.example.com/jazz.aac", Homepage = "https://berlinjazz.de",
                Country = "Germany", CountryCode = "DE", Continent = ContinentMapper.Europe, City = "Berlin",
                Tags = "jazz, lounge", Language = "german", Codec = "AAC", Bitrate = 192, Votes = 300, LastCheckOk = true
            },
            new()
            {
                StationUuid = "s-jp-1", Name = "Tokyo Anime Hits", Url = "https://tokyo.example.com/hits.mp3",
                UrlResolved = "https://tokyo.example.com/hits.mp3", Homepage = "https://tokyo.jp",
                Country = "Japan", CountryCode = "JP", Continent = ContinentMapper.Asia, City = "Tokyo",
                Tags = "anime, jpop", Language = "japanese", Codec = "MP3", Bitrate = 128, Votes = 500, LastCheckOk = true
            }
        };
        await db.SyncRadioBrowserStationsAsync(stations);

        var byName = await db.QueryStationsAsync(new StationQuery { SearchText = "Berlin", SearchField = SearchField.Name });
        Assert.Single(byName.Items);
        Assert.Equal("s-de-1", byName.Items[0].StationUuid);

        var byCountry = await db.QueryStationsAsync(new StationQuery { SearchText = "Srbija", SearchField = SearchField.Country });
        Assert.Single(byCountry.Items);
        Assert.Equal("s-rs-1", byCountry.Items[0].StationUuid);

        var byGenre = await db.QueryStationsAsync(new StationQuery { SearchText = "jazz", SearchField = SearchField.Genre });
        Assert.Single(byGenre.Items);
        Assert.Equal("s-de-1", byGenre.Items[0].StationUuid);

        var randomEurope = await db.GetRandomStationAsync(new StationQuery { Continent = ContinentMapper.Europe }, excludeUuid: "s-rs-1");
        Assert.NotNull(randomEurope);
        Assert.Equal("s-de-1", randomEurope!.StationUuid);

        // 3. ViewModel: Copy Stream URL (copies real stream URL, never Homepage/Name; handles missing URL)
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
        using var vm = new ViewModels.MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };

        string? copiedText = null;
        vm.CopyToClipboardAction = text => copiedText = text;

        vm.CopyStationUrl(stations[0]);
        Assert.Equal("https://rb202.example.com/live.mp3", copiedText);
        Assert.False(vm.IsNotificationError);
        Assert.Contains("Radio Beograd 202", vm.NotificationMessage);

        // Invalid/missing URL produces error notification and does not overwrite clipboard
        copiedText = null;
        vm.CopyStationUrl(new RadioStation { StationUuid = "bad-1", Name = "Broken Station", Homepage = "https://homepage.only", Url = "", UrlResolved = "" });
        Assert.Null(copiedText);
        Assert.True(vm.IsNotificationError);

        // 4. ViewModel: PlaySelected with no selection gives clear notification instead of silent no-op
        vm.SelectedStation = null;
        await vm.PlaySelectedAsync();
        Assert.True(vm.HasNotification);
        Assert.True(vm.IsNotificationError);

        // 5. ViewModel: Continent -> Country -> Stations & Back navigation
        vm.NavigateToSection(NavigationSection.Continents);
        await vm.LoadActiveSectionAsync();
        Assert.NotEmpty(vm.PrimaryFacets);

        var europeFacet = vm.PrimaryFacets.First(f => f.Key == ContinentMapper.Europe);
        vm.SelectedPrimaryFacet = europeFacet;
        await vm.LoadCountriesForContinentAsync(europeFacet.Key);
        Assert.True(vm.SecondaryFacets.Count >= 3); // "All" + Serbia + Germany

        var serbiaFacet = vm.SecondaryFacets.First(f => f.CountryCode == "RS");
        vm.SelectedSecondaryFacet = serbiaFacet;
        await Task.Delay(120);
        Assert.Single(vm.Stations);
        Assert.Equal("s-rs-1", vm.Stations[0].StationUuid);

        Assert.True(vm.CanGoBack);
        Assert.True(vm.NavigateBack());
        Assert.Equal(NavigationSection.Home, vm.ActiveSection);
    }

    [Fact]
    public async Task VoiceCommands_SerbianAndEnglish_Parsing_Execution_And_NoMicFallback_Work()
    {
        // 1. Parse all 14 required Serbian (Latin, Cyrillic, ASCII) & English voice commands
        Assert.Equal(VoiceCommandAction.PlayRadio, VoiceCommandParser.Parse("Pokreni radio.").Action);
        Assert.Equal(VoiceCommandAction.PlayRadio, VoiceCommandParser.Parse("Покрени радио").Action);
        Assert.Equal(VoiceCommandAction.PlayRadio, VoiceCommandParser.Parse("Play radio").Action);

        Assert.Equal(VoiceCommandAction.StopRadio, VoiceCommandParser.Parse("Zaustavi radio.").Action);
        Assert.Equal(VoiceCommandAction.StopRadio, VoiceCommandParser.Parse("Stop radio").Action);

        Assert.Equal(VoiceCommandAction.PausePlayback, VoiceCommandParser.Parse("Pauziraj reprodukciju.").Action);
        Assert.Equal(VoiceCommandAction.PausePlayback, VoiceCommandParser.Parse("Pause playback").Action);

        Assert.Equal(VoiceCommandAction.VolumeUp, VoiceCommandParser.Parse("Pojačaj zvuk.").Action);
        Assert.Equal(VoiceCommandAction.VolumeUp, VoiceCommandParser.Parse("Pojacaj zvuk").Action);
        Assert.Equal(VoiceCommandAction.VolumeUp, VoiceCommandParser.Parse("Volume up").Action);

        Assert.Equal(VoiceCommandAction.VolumeDown, VoiceCommandParser.Parse("Smanji zvuk.").Action);
        Assert.Equal(VoiceCommandAction.VolumeDown, VoiceCommandParser.Parse("Volume down").Action);

        Assert.Equal(VoiceCommandAction.Mute, VoiceCommandParser.Parse("Isključi zvuk.").Action);
        Assert.Equal(VoiceCommandAction.Mute, VoiceCommandParser.Parse("Mute").Action);

        Assert.Equal(VoiceCommandAction.Unmute, VoiceCommandParser.Parse("Uključi zvuk.").Action);
        Assert.Equal(VoiceCommandAction.Unmute, VoiceCommandParser.Parse("Unmute").Action);

        Assert.Equal(VoiceCommandAction.NextStation, VoiceCommandParser.Parse("Sledeća radio stanica.").Action);
        Assert.Equal(VoiceCommandAction.NextStation, VoiceCommandParser.Parse("Next radio station").Action);

        Assert.Equal(VoiceCommandAction.PreviousStation, VoiceCommandParser.Parse("Prethodna radio stanica.").Action);
        Assert.Equal(VoiceCommandAction.PreviousStation, VoiceCommandParser.Parse("Previous radio station").Action);

        var rb = VoiceCommandParser.Parse("Pusti Radio Beograd.");
        Assert.Equal(VoiceCommandAction.PlayNamedStation, rb.Action);
        Assert.Equal("Radio Beograd", rb.TargetStationQuery);

        var named = VoiceCommandParser.Parse("Play BBC Radio 1");
        Assert.Equal(VoiceCommandAction.PlayNamedStation, named.Action);
        Assert.Equal("BBC Radio 1", named.TargetStationQuery);

        Assert.Equal(VoiceCommandAction.OpenFavorites, VoiceCommandParser.Parse("Otvori omiljene stanice.").Action);
        Assert.Equal(VoiceCommandAction.OpenFavorites, VoiceCommandParser.Parse("Open favorites").Action);

        Assert.Equal(VoiceCommandAction.OpenSettings, VoiceCommandParser.Parse("Otvori podešavanja.").Action);
        Assert.Equal(VoiceCommandAction.OpenSettings, VoiceCommandParser.Parse("Open settings").Action);

        Assert.Equal(VoiceCommandAction.CloseApplication, VoiceCommandParser.Parse("Zatvori program.").Action);
        Assert.Equal(VoiceCommandAction.CloseApplication, VoiceCommandParser.Parse("Close program").Action);

        // 2. End-to-end ViewModel execution + opt-in privacy + no-microphone graceful handling
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        await db.SyncRadioBrowserStationsAsync(
        [
            new RadioStation
            {
                StationUuid = "rb-1", Name = "Radio Beograd 1", Url = "https://rts.example.com/rb1.mp3",
                UrlResolved = "https://rts.example.com/rb1.mp3", Country = "Serbia", CountryCode = "RS",
                Continent = ContinentMapper.Europe, City = "Beograd", Tags = "news, national, music",
                Language = "serbian", Votes = 900, ClickCount = 3000, LastCheckOk = true
            },
            new RadioStation
            {
                StationUuid = "rs-2", Name = "Radio S", Url = "https://radios.example.com/live.mp3",
                UrlResolved = "https://radios.example.com/live.mp3", Country = "Serbia", CountryCode = "RS",
                Continent = ContinentMapper.Europe, City = "Beograd", Tags = "pop, entertainment",
                Language = "serbian", Votes = 700, ClickCount = 2000, LastCheckOk = true
            }
        ]);

        var settings = new SettingsService(_paths, _log);
        var loc = new LocalizationService(_paths, _log);
        loc.SetLanguage("sr-Latn");
        var a11y = new AccessibilityService(settings);
        var theme = new ThemeService();
        using var api = new RadioBrowserApiService(_log);
        using var player = new RadioPlayerService(_log, db, settings);
        using var recorder = new RecordingService(_paths, settings, _log);
        using var updater = new UpdateService(_paths, _log);
        using var voice = new VoiceCommandService(_paths, _log)
        {
            MicrophoneAvailabilityCheckOverride = () => false
        };
        using var vm = new ViewModels.MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };

        // Microphone MUST NEVER listen automatically on startup
        Assert.False(voice.IsListening);
        Assert.False(vm.IsVoiceListening);
        Assert.Equal(VoiceRecognitionStatus.Off, voice.Status);

        // No microphone -> graceful accessible notification, no crash
        await vm.StartVoiceListeningAsync();
        Assert.False(vm.IsVoiceListening);
        Assert.True(vm.HasNotification);
        Assert.True(vm.IsNotificationError);

        // Volume / Mute / Unmute / OpenFavorites / OpenSettings / CloseApplication commands
        var startVol = vm.Volume;
        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Pojačaj zvuk"));
        Assert.Equal(Math.Min(100, startVol + 5), vm.Volume);

        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Smanji zvuk"));
        Assert.Equal(startVol, vm.Volume);

        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Isključi zvuk"));
        Assert.True(player.IsMuted);

        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Uključi zvuk"));
        Assert.False(player.IsMuted);

        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Otvori omiljene stanice"));
        Assert.Equal(NavigationSection.Favorites, vm.ActiveSection);

        var settingsOpened = false;
        vm.OpenSettingsDialogRequested += (_, _) => settingsOpened = true;
        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Otvori podešavanja"));
        Assert.True(settingsOpened);

        var exitRequested = false;
        vm.ExitApplicationRequested += (_, _) => exitRequested = true;
        await vm.ExecuteVoiceCommandAsync(VoiceCommandParser.Parse("Zatvori program"));
        Assert.True(exitRequested);

        // Smart voice station lookup for "Radio Beograd"
        var bestMatch = await db.FindBestStationByVoiceQueryAsync("Radio Beograd");
        Assert.NotNull(bestMatch);
        Assert.Equal("rb-1", bestMatch!.StationUuid);
    }

    [Fact]
    public async Task Settings_SaveChanges_Persists_AutoCloses_And_StaysOpenOnFailure()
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
        using var mainVm = new ViewModels.MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };

        var settingsVm = new ViewModels.SettingsViewModel(mainVm);
        bool? closeResult = null;
        settingsVm.CloseRequested += (_, saved) => closeResult = saved;

        // 1. Simulate invalid recording directory -> Save fails, dialog MUST stay open with clear error
        settingsVm.RecordingDirectory = "C:\\Invalid\0Path\\Bad";
        settingsVm.SaveCommand.Execute(null);
        Assert.Null(closeResult);
        Assert.False(settingsVm.SaveSucceeded);
        Assert.True(settingsVm.HasSaveError);
        Assert.False(string.IsNullOrWhiteSpace(settingsVm.SaveErrorMessage));

        // 2. Fix settings, modify multiple options -> Save succeeds & immediately auto-closes (CloseRequested == true)
        var validRecDir = Path.Combine(_tempDir, "CustomRecordings");
        settingsVm.RecordingDirectory = validRecDir;
        settingsVm.DefaultVolume = 65;
        settingsVm.FontSize = 16;
        settingsVm.OnlyWorkingStations = false;
        settingsVm.CheckUpdatesOnStartup = false;
        settingsVm.SelectedTheme = settingsVm.ThemeOptions.First(t => t.Value == AppTheme.Blue);
        settingsVm.SelectedLanguage = settingsVm.Languages.First(l => l.Code == "en");
        settingsVm.SelectedVoiceLanguage = settingsVm.VoiceLanguages.First(v => v.Code == "en-US");
        settingsVm.SaveCommand.Execute(null);

        Assert.True(settingsVm.SaveSucceeded);
        Assert.False(settingsVm.HasSaveError);
        Assert.Equal(true, closeResult);

        // 3. Reload from disk (simulating app restart) and confirm every saved option persisted
        var reloaded = new SettingsService(_paths, _log);
        Assert.Equal(65, reloaded.Current.DefaultVolume);
        Assert.Equal(16, reloaded.Current.FontSize);
        Assert.False(reloaded.Current.OnlyWorkingStations);
        Assert.False(reloaded.Current.CheckUpdatesOnStartup);
        Assert.Equal(AppTheme.Blue, reloaded.Current.Theme);
        Assert.Equal("en", reloaded.Current.LanguageCode);
        Assert.Equal("en-US", reloaded.Current.VoiceRecognitionLanguage);
        Assert.Equal(validRecDir, reloaded.Current.RecordingDirectory);
    }

    [Fact]
    public async Task Categories_CitySearch_CleanupDuplicatesAndBroken_And_ManualDownload_Work()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var stations = new List<RadioStation>
        {
            new()
            {
                StationUuid = "cat-1", Name = "Radio Beograd 1", Url = "https://rts.example.com/rb1.mp3",
                UrlResolved = "https://rts.example.com/rb1.mp3", Country = "Serbia", CountryCode = "RS",
                Continent = ContinentMapper.Europe, City = "Beograd", Tags = "news, public radio",
                Language = "serbian", Votes = 900, ClickCount = 2000, LastCheckOk = true
            },
            new()
            {
                StationUuid = "cat-1-dup", Name = "Radio Beograd 1 Copy", Url = "https://rts.example.com/rb1.mp3/",
                UrlResolved = "https://rts.example.com/rb1.mp3/", Country = "Serbia", CountryCode = "RS",
                Continent = ContinentMapper.Europe, City = "Beograd", Tags = "news",
                Language = "serbian", Votes = 100, ClickCount = 50, LastCheckOk = true
            },
            new()
            {
                StationUuid = "cat-2", Name = "London Sports FM", Url = "https://london.example.com/sport.mp3",
                UrlResolved = "https://london.example.com/sport.mp3", Country = "United Kingdom", CountryCode = "GB",
                Continent = ContinentMapper.Europe, City = CountryLocalizationService.ExtractCity("", "London Sports FM", "sport, football", "GB", "United Kingdom"),
                Tags = "sport, football, local", Language = "english", Votes = 500, ClickCount = 1500, LastCheckOk = true
            },
            new()
            {
                StationUuid = "cat-3", Name = "Berlin Party Hits", Url = "https://berlin.example.com/party.mp3",
                UrlResolved = "https://berlin.example.com/party.mp3", Country = "Germany", CountryCode = "DE",
                Continent = ContinentMapper.Europe, City = CountryLocalizationService.ExtractCity("", "Berlin Party Hits", "pop, party, entertainment", "DE", "Germany"),
                Tags = "pop, party, entertainment", Language = "german", Votes = 450, ClickCount = 1200, LastCheckOk = true
            },
            new()
            {
                StationUuid = "cat-broken", Name = "Dead Station", Url = "https://dead.example.com/offline.mp3",
                UrlResolved = "https://dead.example.com/offline.mp3", Country = "Austria", CountryCode = "AT",
                Continent = ContinentMapper.Europe, City = "Wien", Tags = "music",
                Language = "german", Votes = 10, ClickCount = 5, LastCheckOk = false
            }
        };

        await db.SyncRadioBrowserStationsAsync(stations);

        // Verify world city extraction
        Assert.Equal("London", stations[2].City);
        Assert.Equal("Berlin", stations[3].City);

        // Verify all 9 categories (including EXYU, Diaspora, and RecentlyAdded) classify and query cleanly
        var catCounts = await db.GetCategoryCountsAsync(onlyWorking: true);
        Assert.Equal(9, catCounts.Count);
        Assert.True(catCounts.Single(c => c.Key == StationCategoryClassifier.National).Count >= 1);
        Assert.True(catCounts.Single(c => c.Key == StationCategoryClassifier.Local).Count >= 1);
        Assert.True(catCounts.Single(c => c.Key == StationCategoryClassifier.News).Count >= 1);
        Assert.True(catCounts.Single(c => c.Key == StationCategoryClassifier.Music).Count >= 1);
        Assert.True(catCounts.Single(c => c.Key == StationCategoryClassifier.Sports).Count >= 1);
        Assert.True(catCounts.Single(c => c.Key == StationCategoryClassifier.Entertainment).Count >= 1);

        // Verify SearchField.City
        var berlinSearch = await db.QueryStationsAsync(new StationQuery { SearchText = "Berlin", SearchField = SearchField.City });
        Assert.Single(berlinSearch.Items);
        Assert.Equal("cat-3", berlinSearch.Items[0].StationUuid);

        // Verify OnlyWorking filters out broken station
        var workingOnly = await db.QueryStationsAsync(new StationQuery { OnlyWorking = true });
        Assert.DoesNotContain(workingOnly.Items, s => s.StationUuid == "cat-broken");

        // Verify SyncRadioBrowserStationsAsync prevented cat-1-dup from being inserted in the first place
        Assert.Null(await db.GetStationByUuidAsync("cat-1-dup"));

        // Inject a legacy duplicate row directly to verify CleanupDuplicatesAndBrokenStationsAsync removes both duplicates and broken entries
        using (var rawConn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_paths.DatabaseFilePath}"))
        {
            rawConn.Open();
            using var insDup = rawConn.CreateCommand();
            insDup.CommandText = """
                INSERT INTO stations (station_uuid, name, name_lower, url, url_resolved, country, country_code, continent, city, tags, language, votes, click_count, last_check_ok, is_custom)
                VALUES ('cat-1-legacy-dup', 'Radio Beograd 1 Legacy Copy', 'radio beograd 1 legacy copy', 'https://rts.example.com/rb1.mp3/', 'https://rts.example.com/rb1.mp3/', 'Serbia', 'RS', 'Europe', 'Beograd', 'news', 'serbian', 100, 50, 1, 0);
                """;
            insDup.ExecuteNonQuery();
        }

        // Verify CleanupDuplicatesAndBrokenStationsAsync removes 1 duplicate + 1 broken station
        var (dupsRemoved, brokenRemoved) = await db.CleanupDuplicatesAndBrokenStationsAsync();
        Assert.Equal(1, dupsRemoved);
        Assert.Equal(1, brokenRemoved);

        // Verify manual download button opens official GitHub Releases latest page
        var settings = new SettingsService(_paths, _log);
        var loc = new LocalizationService(_paths, _log);
        var a11y = new AccessibilityService(settings);
        var theme = new ThemeService();
        using var api = new RadioBrowserApiService(_log);
        using var player = new RadioPlayerService(_log, db, settings);
        using var recorder = new RecordingService(_paths, settings, _log);
        using var updater = new UpdateService(_paths, _log);
        using var voice = new VoiceCommandService(_paths, _log);
        using var vm = new ViewModels.MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };

        string? openedUrl = null;
        vm.OpenExternalUrlAction = url => openedUrl = url;
        vm.OpenManualDownloadPageCommand.Execute(null);
        Assert.Equal(UpdateService.OfficialLatestReleasePageUrl, openedUrl);

        // Verify PE header check for EXE integrity
        var fakeExe = Path.Combine(_tempDir, "fake_setup.exe");
        await File.WriteAllBytesAsync(fakeExe, new byte[128].Select((_, i) => i == 0 ? (byte)'M' : i == 1 ? (byte)'Z' : (byte)0).ToArray());
        Assert.True(UpdateService.IsValidWindowsExecutableHeader(fakeExe));

        var badExe = Path.Combine(_tempDir, "bad_setup.exe");
        await File.WriteAllTextAsync(badExe, "not a windows executable");
        Assert.False(UpdateService.IsValidWindowsExecutableHeader(badExe));
    }

    [Fact]
    public async Task ShortcutsTab_Customize_DuplicateWarning_SingleReset_FactoryReset_And_AutoSavePersist_Work()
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
        using var mainVm = new ViewModels.MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };

        var settingsVm = new ViewModels.SettingsViewModel(mainVm);
        Assert.Equal(18, settingsVm.ShortcutRows.Count);

        var playPauseRow = settingsVm.ShortcutRows.Single(r => r.ActionKey == ShortcutActionNames.PlayPause);
        var stopRow = settingsVm.ShortcutRows.Single(r => r.ActionKey == ShortcutActionNames.Stop);
        Assert.Equal("Ctrl+P", playPauseRow.Gesture);
        Assert.Equal("Ctrl+S", stopRow.Gesture);

        // 1. Duplicate check MUST block assigning Stop's shortcut (Ctrl+S) to PlayPause and display a warning
        var dupOk = settingsVm.TryAssignShortcut(playPauseRow, ModifierKeys.Control, Key.S);
        Assert.False(dupOk);
        Assert.Equal("Ctrl+P", playPauseRow.Gesture);
        Assert.True(settingsVm.IsShortcutFeedbackWarning);
        Assert.Contains("Ctrl+S", settingsVm.ShortcutFeedbackMessage);

        // 2. Reject unmodified regular letter or reserved F6
        Assert.False(settingsVm.TryAssignShortcut(playPauseRow, ModifierKeys.None, Key.A));
        Assert.False(settingsVm.TryAssignShortcut(playPauseRow, ModifierKeys.None, Key.F6));

        // 3. Assign valid new combination (Ctrl+Alt+P) -> auto-saves IMMEDIATELY to disk without clicking Save!
        var ok = settingsVm.TryAssignShortcut(playPauseRow, ModifierKeys.Control | ModifierKeys.Alt, Key.P);
        Assert.True(ok);
        Assert.Equal("Ctrl+Alt+P", playPauseRow.Gesture);
        Assert.False(settingsVm.IsShortcutFeedbackWarning);
        Assert.Contains("Ctrl+Alt+P", settingsVm.ShortcutFeedbackMessage);

        // 4. Function key assignment (F8) works and auto-saves immediately
        Assert.True(settingsVm.TryAssignShortcut(stopRow, ModifierKeys.None, Key.F8));
        Assert.Equal("F8", stopRow.Gesture);

        // 5. Simulate app restart -> reload settings from disk and verify BOTH customized shortcuts persisted
        var restarted = new SettingsService(_paths, _log);
        Assert.Equal("Ctrl+Alt+P", restarted.Current.Shortcuts[ShortcutActionNames.PlayPause]);
        Assert.Equal("F8", restarted.Current.Shortcuts[ShortcutActionNames.Stop]);

        // 6. Reset single shortcut (PlayPause) restores Ctrl+P and auto-saves
        settingsVm.SelectedShortcutRow = playPauseRow;
        settingsVm.ResetSelectedShortcutCommand.Execute(null);
        Assert.Equal("Ctrl+P", playPauseRow.Gesture);
        var afterSingleReset = new SettingsService(_paths, _log);
        Assert.Equal("Ctrl+P", afterSingleReset.Current.Shortcuts[ShortcutActionNames.PlayPause]);
        Assert.Equal("F8", afterSingleReset.Current.Shortcuts[ShortcutActionNames.Stop]);

        // 7. Reset all shortcuts restores all 18 factory defaults and auto-saves
        settingsVm.ConfirmRequested += _ => true;
        settingsVm.ResetAllShortcutsCommand.Execute(null);
        Assert.Equal("Ctrl+S", stopRow.Gesture);
        var afterAllReset = new SettingsService(_paths, _log);
        Assert.Equal("Ctrl+S", afterAllReset.Current.Shortcuts[ShortcutActionNames.Stop]);

        // 8. Help topics exist in all 8 languages and cover real features
        foreach (var lang in LocalizationService.SupportedLanguages)
        {
            loc.SetLanguage(lang.Code);
            var topics = HelpContentProvider.GetTopics(loc, afterAllReset.Current.Shortcuts);
            Assert.True(topics.Count >= 12, $"Language {lang.Code} should have complete + 12 help topics");
            Assert.Contains("Ctrl+F", topics[0].Content);
        }
    }

    [Fact]
    public async Task AutomaticUpdater_SmallAndMajor_WizardFreeArgs_DataBackup_Lock_PatchRollback_And_ClassicWizard_Work()
    {
        // 1. Small vs Major update classification
        Assert.Equal(UpdateKind.SmallUpdate, UpdateService.ClassifyUpdateKind("2.3.0", "2.3.1"));
        Assert.Equal(UpdateKind.SmallUpdate, UpdateService.ClassifyUpdateKind("2.3.0", "2.4.0"));
        Assert.Equal(UpdateKind.MajorUpdate, UpdateService.ClassifyUpdateKind("2.3.0", "3.0.0"));

        // 2. Wizard-free silent installer arguments preserve install path and saved language across all 8 languages
        var silentArgs = UpdateService.BuildSilentInstallerArguments(@"C:\Users\Dare\AppData\Local\Programs\Dare World Radio", "sr-Cyrl", @"C:\Logs\upd.log");
        Assert.Contains("/VERYSILENT", silentArgs);
        Assert.Contains("/SUPPRESSMSGBOXES", silentArgs);
        Assert.Contains("/NORESTART", silentArgs);
        Assert.Contains("/SP-", silentArgs);
        Assert.Contains("/AUTOUPDATE=1", silentArgs);
        Assert.Contains("/CURRENTUSER", silentArgs);
        Assert.Contains("/LANG=serbian_cyrillic", silentArgs);
        Assert.Contains("/DIR=\"C:\\Users\\Dare\\AppData\\Local\\Programs\\Dare World Radio\"", silentArgs);
        var elevatedArgs = UpdateService.BuildSilentInstallerArguments(@"C:\Program Files\Dare World Radio", "en", @"C:\Logs\upd.log", requiresElevation: true);
        Assert.Contains("/ALLUSERS", elevatedArgs);
        Assert.Contains("/LANG=english", elevatedArgs);
        Assert.Equal("serbian_latin", UpdateService.MapLanguageCodeToInnoLang("sr-Latn"));
        Assert.Equal("english", UpdateService.MapLanguageCodeToInnoLang("en"));
        Assert.Equal("german", UpdateService.MapLanguageCodeToInnoLang("de"));

        // Verify generated PowerShell supervisor scripts use Copy-MergeTree (never nest Resources\Resources)
        var archiveScript = UpdateService.BuildArchiveUpdatePowerShellScript(
            999999, _tempDir, _tempDir, _tempDir, _tempDir, _tempDir,
            Path.Combine(_tempDir, "settings.json"), Path.Combine(_tempDir, "db.db"),
            "DareWorldRadio.exe", Path.Combine(_tempDir, "lock"), Path.Combine(_tempDir, "fail.json"),
            Path.Combine(_tempDir, "upd.log"), "2.3.0", "2.3.1", isOverlayPatch: true);
        Assert.Contains("function Copy-MergeTree", archiveScript);
        Assert.Contains("Copy-MergeTree -srcDir $payloadDir -dstDir $targetDir", archiveScript);

        var silentScript = UpdateService.BuildSilentInstallerUpdateScript(
            999999, "setup.exe", silentArgs, _tempDir, "DareWorldRadio.exe", _tempDir, _tempDir, _tempDir,
            Path.Combine(_tempDir, "db.db"), Path.Combine(_tempDir, "settings.json"),
            Path.Combine(_tempDir, "lock"), Path.Combine(_tempDir, "fail.json"),
            Path.Combine(_tempDir, "upd.log"), "2.3.0", "3.0.0", requiresElevation: false);
        Assert.Contains("function Copy-MergeTree", silentScript);
        Assert.Contains("Copy-MergeTree -srcDir $appBackupDir -dstDir $installDir", silentScript);

        // 3. Release JSON parsing selects SmallPatchZip for SmallUpdate (when writable & present) and SilentInstaller for MajorUpdate
        var shaSetup = new string('1', 64);
        var shaPatch = new string('2', 64);
        var shaPortable = new string('3', 64);
        string MakeReleaseJson(string tag) => $$"""
            {
              "tag_name": "{{tag}}",
              "name": "Dare World Radio {{tag}}",
              "html_url": "https://github.com/daretadija-code/dare-world-radio/releases/tag/{{tag}}",
              "body": "SHA256:\nDare.World.Radio.Setup.exe {{shaSetup}}\nDare.World.Radio.Update.zip {{shaPatch}}\nDare.World.Radio.Portable.zip {{shaPortable}}",
              "assets": [
                { "name": "Dare.World.Radio.Setup.exe", "size": 150000000, "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/{{tag}}/Dare.World.Radio.Setup.exe" },
                { "name": "Dare.World.Radio.Update.zip", "size": 8000000, "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/{{tag}}/Dare.World.Radio.Update.zip" },
                { "name": "Dare.World.Radio.Portable.zip", "size": 155000000, "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/{{tag}}/Dare.World.Radio.Portable.zip" }
              ]
            }
            """;

        using var updater = new UpdateService(_paths, _log);
        var smallWritable = await updater.ParseReleaseJsonAsync(MakeReleaseJson("v2.3.1"), isPortableMode: false, currentVersion: "2.3.0", allowSmallPatchZip: true);
        Assert.NotNull(smallWritable);
        Assert.Equal(UpdateKind.SmallUpdate, smallWritable!.UpdateKind);
        Assert.Equal(UpdateDeliveryMode.SmallPatchZip, smallWritable.DeliveryMode);
        Assert.Equal("Dare.World.Radio.Update.zip", smallWritable.PackageFileName);
        Assert.Equal(shaPatch, smallWritable.ExpectedSha256);

        var majorRelease = await updater.ParseReleaseJsonAsync(MakeReleaseJson("v3.0.0"), isPortableMode: false, currentVersion: "2.3.0", allowSmallPatchZip: true);
        Assert.NotNull(majorRelease);
        Assert.Equal(UpdateKind.MajorUpdate, majorRelease!.UpdateKind);
        Assert.Equal(UpdateDeliveryMode.SilentInstaller, majorRelease.DeliveryMode);
        Assert.Equal("Dare.World.Radio.Setup.exe", majorRelease.PackageFileName);
        Assert.Equal(shaSetup, majorRelease.ExpectedSha256);

        // 4. User data backup snapshot preserves settings.json + SQLite DB
        var settingsSvc = new SettingsService(_paths, _log);
        var s = settingsSvc.Current.Clone();
        s.LanguageCode = "en";
        s.Shortcuts[ShortcutActionNames.ToggleMute] = "Alt+M";
        settingsSvc.Save(s);
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        var backupDir = updater.BackupUserDataSnapshot();
        Assert.True(File.Exists(Path.Combine(backupDir, "settings.json")));
        Assert.True(File.Exists(Path.Combine(backupDir, "dare_world_radio.db")));

        // 5. Small overlay patch preserves untouched runtime files & user data AND rolls back cleanly on failure
        var appDir = Path.Combine(_tempDir, "InstalledApp");
        var patchDir = Path.Combine(_tempDir, "PatchPayload");
        var patchBackup = Path.Combine(_tempDir, "PatchBackup");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(Path.Combine(appDir, "libvlc"));
        await File.WriteAllTextAsync(Path.Combine(appDir, "DareWorldRadio.exe"), "OLD_EXE");
        await File.WriteAllTextAsync(Path.Combine(appDir, "DareWorldRadio.dll"), "OLD_DLL_230");
        await File.WriteAllTextAsync(Path.Combine(appDir, "libvlc", "libvlc.dll"), "UNTAMPERED_LIBVLC");

        Directory.CreateDirectory(patchDir);
        await File.WriteAllTextAsync(Path.Combine(patchDir, "DareWorldRadio.dll"), "NEW_DLL_231");

        var failOverlay = UpdateService.ApplyPortableUpdateWithRollback(appDir, patchDir, patchBackup, simulateFailureAfterCopy: true, isOverlayPatch: true);
        Assert.False(failOverlay.Success);
        Assert.True(failOverlay.RolledBack);
        Assert.Equal("OLD_DLL_230", await File.ReadAllTextAsync(Path.Combine(appDir, "DareWorldRadio.dll")));
        Assert.Equal("UNTAMPERED_LIBVLC", await File.ReadAllTextAsync(Path.Combine(appDir, "libvlc", "libvlc.dll")));

        var okOverlay = UpdateService.ApplyPortableUpdateWithRollback(appDir, patchDir, patchBackup, simulateFailureAfterCopy: false, isOverlayPatch: true);
        Assert.True(okOverlay.Success, okOverlay.ErrorMessage);
        Assert.Equal("NEW_DLL_231", await File.ReadAllTextAsync(Path.Combine(appDir, "DareWorldRadio.dll")));
        Assert.Equal("UNTAMPERED_LIBVLC", await File.ReadAllTextAsync(Path.Combine(appDir, "libvlc", "libvlc.dll")));

        // 6. Active update lock blocks premature launch and cleans stale locks
        Directory.CreateDirectory(_paths.UpdatesDirectory);
        await File.WriteAllTextAsync(updater.UpdateLockFilePath, Environment.ProcessId.ToString());
        Assert.True(UpdateService.IsUpdateInProgress(_paths));
        await File.WriteAllTextAsync(updater.UpdateLockFilePath, "99999999");
        Assert.False(UpdateService.IsUpdateInProgress(_paths));

        // 7. Failure marker is consumed cleanly once after rollback
        var failureJson = JsonSerializer.Serialize(new UpdateFailureRecord
        {
            TargetVersion = "3.0.0",
            PreviousVersion = "2.3.0",
            ErrorDetail = "Simulated installer error",
            RolledBack = true,
            TimestampUtc = DateTime.UtcNow
        });
        await File.WriteAllTextAsync(updater.UpdateFailureMarkerPath, failureJson);
        var consumed = updater.ConsumeUpdateFailureMarker();
        Assert.NotNull(consumed);
        Assert.True(consumed!.RolledBack);
        Assert.Equal("3.0.0", consumed.TargetVersion);
        Assert.Null(updater.ConsumeUpdateFailureMarker());

        // 8. Inno Setup script retains classic first-install wizard, auto-detects OS language, and gates hooks for WizardSilent
        var issPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Installer", "DareWorldRadio.iss"));
        Assert.True(File.Exists(issPath), $"Missing Inno Setup script: {issPath}");
        var issContent = await File.ReadAllTextAsync(issPath);
        Assert.Contains($"#define MyAppVersion \"{LicenseContentProvider.AppVersion}\"", issContent);
        Assert.Contains("DisableWelcomePage=no", issContent);
        Assert.Contains("ShowLanguageDialog=no", issContent);
        Assert.Contains("if WizardSilent then", issContent);
        Assert.Contains("UsePreviousAppDir=yes", issContent);
    }
}
