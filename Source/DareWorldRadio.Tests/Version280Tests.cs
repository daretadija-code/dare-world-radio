// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version280Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version280Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V280Test_" + Guid.NewGuid().ToString("N"));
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

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Source")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repository root.");
    }

    [Fact]
    public void BnRadioBijeljina_HasVerifiedHttpsStream_AndNoDeadDuplicatesInBundledCatalog()
    {
        var root = FindRepoRoot();
        var dbPath = Path.Combine(root, "Database", "dare_world_radio.db");
        Assert.True(File.Exists(dbPath));

        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT station_uuid, name, url, url_resolved, country_code, city, bitrate FROM stations WHERE station_uuid = '961d91a2-0601-11e8-ae97-52543be04c81';";
        using var r = cmd.ExecuteReader();
        Assert.True(r.Read(), "Canonical BN Radio Bijeljina row must exist.");
        Assert.Equal("BN Radio Bijeljina", r.GetString(1));
        Assert.Equal("https://stream.radiobn.net/;.mp3", r.GetString(2));
        Assert.Equal("https://stream.radiobn.net/;.mp3", r.GetString(3));
        Assert.Equal("BA", r.GetString(4));
        Assert.Equal("Bijeljina", r.GetString(5));
        Assert.Equal(192, r.GetInt32(6));

        using var deadCmd = conn.CreateCommand();
        deadCmd.CommandText = "SELECT COUNT(*) FROM stations WHERE station_uuid IN ('dwr-v27-23629f1afb2eb380','dwr-v27-116ea74f25fdd972','dwr-v27-86fa71306a4e3171');";
        var deadCount = Convert.ToInt32(deadCmd.ExecuteScalar());
        Assert.Equal(0, deadCount);
    }

    [Fact]
    public void SettingsService_QuarantinesCorruptJson_AndRecoversCleanly()
    {
        File.WriteAllText(_paths.SettingsFilePath, "{ broken json !!!");
        var svc = new SettingsService(_paths, _log);

        Assert.False(svc.SettingsFileExistedOnLoad);
        Assert.NotNull(svc.Current);
        Assert.Equal(75, svc.Current.DefaultVolume);
        var backups = Directory.GetFiles(_paths.DataDirectory, "settings.json.corrupt.*");
        Assert.NotEmpty(backups);
    }

    [Fact]
    public async Task DatabaseService_Favorites_DeduplicatesByNormalizedStreamUrl()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var st1 = new RadioStation
        {
            StationUuid = "bn-uuid-1",
            Name = "BN Radio Bijeljina",
            Url = "https://stream.radiobn.net/;.mp3",
            UrlResolved = "https://stream.radiobn.net/;.mp3",
            Country = "Bosnia and Herzegovina",
            CountryCode = "BA",
            City = "Bijeljina"
        };
        var st2SameUrl = new RadioStation
        {
            StationUuid = "bn-uuid-2",
            Name = "BN Radio Duplicate",
            Url = "http://stream.radiobn.net/;.mp3",
            UrlResolved = "http://stream.radiobn.net/;.mp3",
            Country = "Bosnia and Herzegovina",
            CountryCode = "BA",
            City = "Bijeljina"
        };

        await db.AddFavoriteAsync(st1, "default");
        await db.AddFavoriteAsync(st2SameUrl, "default");

        var favs = await db.GetFavoritesAsync();
        Assert.Single(favs);
        Assert.True(await db.IsFavoriteAsync("bn-uuid-2", st2SameUrl.EffectiveStreamUrl));

        await db.RemoveFavoriteAsync("bn-uuid-2", st2SameUrl.EffectiveStreamUrl);
        Assert.Empty(await db.GetFavoritesAsync());
    }

    [Fact]
    public void RecordingService_TrackSplitNaming_Sanitization_AndEmptyFileDetection()
    {
        var stamp = new DateTime(2026, 12, 6, 20, 15, 0);

        var trackPath = RecordingService.BuildTrackSplitFilePath(
            _tempDir,
            "BN Radio Bijeljina",
            "Zdravko Colic - Ti mozes sve",
            RecordingFormat.Mp3,
            stamp);
        Assert.EndsWith("Zdravko_Colic_Ti_mozes_sve.mp3", trackPath);

        // Fallback when station sends no track metadata or repeats station name
        var fallbackPath = RecordingService.BuildTrackSplitFilePath(
            _tempDir,
            "BN Radio Bijeljina",
            "BN Radio Bijeljina",
            RecordingFormat.Mp3,
            stamp);
        Assert.EndsWith("BN_Radio_Bijeljina_2026-12-06_20-15-00.mp3", fallbackPath);

        // Reserved Windows device name guard
        Assert.NotEqual("CON", RecordingService.SanitizeFileName("CON"));
        Assert.NotEqual("NUL", RecordingService.SanitizeFileName("NUL"));

        // Empty / header-only detection
        Assert.True(RecordingService.IsEffectivelyEmptyFile(0, RecordingFormat.Mp3));
        Assert.True(RecordingService.IsEffectivelyEmptyFile(44, RecordingFormat.Wav));
        Assert.False(RecordingService.IsEffectivelyEmptyFile(2048, RecordingFormat.Mp3));
    }

    [Fact]
    public void FavoritesTransferService_ExportsAndImportsJsonCsvM3u_WithDedupAndValidation()
    {
        var cats = new List<FavoriteCategory>
        {
            new() { Id = "default", Name = "Opšte", SortOrder = 0 }
        };
        var favs = new List<RadioStation>
        {
            new()
            {
                StationUuid = "961d91a2-0601-11e8-ae97-52543be04c81",
                Name = "BN Radio Bijeljina",
                Url = "https://stream.radiobn.net/;.mp3",
                UrlResolved = "https://stream.radiobn.net/;.mp3",
                Country = "Bosnia and Herzegovina",
                City = "Bijeljina",
                Codec = "MP3",
                Bitrate = 192,
                FavoriteCategoryId = "default"
            }
        };

        var json = FavoritesTransferService.ExportToJson(cats, favs);
        Assert.Contains("\"schema_version\": 1", json);
        Assert.Contains("\"station_uuid\": \"961d91a2-0601-11e8-ae97-52543be04c81\"", json);

        // Re-importing same JSON against existing favorites detects 1 duplicate, 0 new
        var dupPreview = FavoritesTransferService.ParseImportContent(json, "favorites.json", favs);
        Assert.Empty(dupPreview.StationsToImport);
        Assert.Equal(1, dupPreview.DuplicateCount);

        // Importing CSV with ExYu/RadioBox-style aliases + 1 invalid URL + 1 duplicate
        var csv = """
            station,stream_url,country,city
            BN Radio Bijeljina,https://stream.radiobn.net/;.mp3,Bosnia and Herzegovina,Bijeljina
            Srpski Radio Podgorica,https://montestream.xyz/listen/srpska_rtv/radio.mp3,Montenegro,Podgorica
            Broken Station,ftp://invalid.local/stream,Serbia,Beograd
            """;
        var csvPreview = FavoritesTransferService.ParseImportContent(csv, "exyu_export.csv", favs);
        Assert.Single(csvPreview.StationsToImport);
        Assert.Equal("Srpski Radio Podgorica", csvPreview.StationsToImport[0].Name);
        Assert.Equal(1, csvPreview.DuplicateCount);
        Assert.Equal(1, csvPreview.InvalidUrlCount);
    }

    [Fact]
    public void SlovenianLocalization_HasCompleteTranslations_AndNoPopularFavoritesCollision()
    {
        var root = FindRepoRoot();
        var slPath = Path.Combine(root, "Resources", "Localization", "sl.json");
        var enPath = Path.Combine(root, "Resources", "Localization", "en.json");
        var sl = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(slPath))!;
        var en = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(enPath))!;

        Assert.Equal(en.Count, sl.Count);
        Assert.NotEqual(sl["Nav_Popular"], sl["Nav_Favorites"]);
        Assert.NotEqual(en["Rec_Btn_Pause"], sl["Rec_Btn_Pause"]);
        Assert.NotEqual(en["Rec_Mode_SplitByTrack"], sl["Rec_Mode_SplitByTrack"]);
        Assert.NotEqual(en["Err_StartupFailed"], sl["Err_StartupFailed"]);
        Assert.NotEqual(en["Favorites_RemoveConfirm"], sl["Favorites_RemoveConfirm"]);
    }
}
