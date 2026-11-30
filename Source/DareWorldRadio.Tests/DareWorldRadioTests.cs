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
        Assert.Equal("f1", favs[0].StationUuid);

        // Reorder: move f2 before f1
        await db.ReorderFavoritesAsync(["f2", "f1"]);
        var reordered = await db.GetFavoritesAsync(cat.Id);
        Assert.Equal("f2", reordered[0].StationUuid);
        Assert.Equal("f1", reordered[1].StationUuid);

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

        // 5. License text present in all 8 languages with author and contact info
        foreach (var lang in LocalizationService.SupportedLanguages)
        {
            var license = LicenseContentProvider.GetLicenseText(lang.Code);
            Assert.Contains("Dare World Radio", license);
            Assert.Contains("2.2.0", license);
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
        Assert.Contains("Radio Beograd 1", Path.GetFileName(path1));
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
        Assert.Equal("2.2.0", LicenseContentProvider.AppVersion);
        Assert.True(UpdateService.IsNewerVersion("2.1.0", "2.2.0"));
        Assert.True(UpdateService.IsNewerVersion("2.2.0", "v2.3.0"));
        Assert.False(UpdateService.IsNewerVersion("2.2.0", "v2.2.0"));
        Assert.False(UpdateService.IsNewerVersion("2.2.0", "v2.1.0"));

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
        using var vm = new ViewModels.MainViewModel(db, api, player, recorder, updater, settings, loc, a11y, theme, _log)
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
}
