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
            Assert.Contains("dare.tadija@gmail.com", license);
            Assert.Contains("https://t.me/Dare988", license);
            Assert.Contains("10.", license);
        }
    }
}
