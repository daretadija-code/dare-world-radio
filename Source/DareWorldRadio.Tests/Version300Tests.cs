// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version300Tests
{
    [Fact]
    public void GitHubSubmission_ValidatesDraft_AndBuildsPreFilledIssueFormUrl()
    {
        var invalidEmpty = GitHubSubmissionService.ValidateDraft(new StationSubmissionDraft());
        Assert.False(invalidEmpty.IsValid);
        Assert.Equal("Sub_Err_RequiredFields", invalidEmpty.ErrorKey);

        var invalidNonStream = GitHubSubmissionService.ValidateDraft(new StationSubmissionDraft
        {
            Name = "Test Radio",
            Country = "Slovenija",
            City = "Kranj",
            StreamUrl = "https://www.youtube.com/watch?v=12345",
            Genre = "Pop"
        });
        Assert.False(invalidNonStream.IsValid);
        Assert.Equal("Sub_Err_NotAudioStream", invalidNonStream.ErrorKey);

        var invalidNonsense = GitHubSubmissionService.ValidateDraft(new StationSubmissionDraft
        {
            Name = "aaaaaa",
            Country = "Slovenija",
            City = "Kranj",
            StreamUrl = "https://live.radio.si/Kranj",
            Genre = "Pop"
        });
        Assert.False(invalidNonsense.IsValid);
        Assert.Equal("Sub_Err_MeaninglessData", invalidNonsense.ErrorKey);

        var validDraft = new StationSubmissionDraft
        {
            Name = "Radio Kranj",
            Country = "Slovenija",
            City = "Kranj",
            StreamUrl = "https://live.radio.si/Kranj",
            Genre = "Pop, Lokalni",
            Website = "https://radio-kranj.si/",
            Notes = "97.3 FM",
            Platform = "Windows"
        };
        Assert.True(GitHubSubmissionService.ValidateDraft(validDraft).IsValid);

        var url = GitHubSubmissionService.BuildPreFilledIssueFormUrl(validDraft);
        Assert.StartsWith("https://github.com/daretadija-code/dare-world-radio/issues/new?", url);
        Assert.Contains("template=station-submission.yml", url);
        Assert.Contains("station_name=Radio%20Kranj", url);
        Assert.Contains("platform=Windows", url);
    }

    [Fact]
    public void GitHubSubmission_ParsesPublicIssuesJson_AcrossAllStatuses()
    {
        const string sampleJson = """
        [
          {
            "number": 42,
            "title": "[Station] Sportsko Radio 90.3 FM",
            "html_url": "https://github.com/daretadija-code/dare-world-radio/issues/42",
            "state": "open",
            "created_at": "2026-12-07T12:00:00Z",
            "labels": [{"name": "station-submission"}, {"name": "pending"}],
            "body": "### Naziv radio-stanice\n\nSportsko Radio 90.3 FM\n\n### Država\n\nSeverna Makedonija\n\n### Grad\n\nSkoplje\n\n### Direktna stream adresa (URL)\n\nhttps://streaming.zemi.mk:8080/1;\n\n### Muzički žanr ili vrsta programa\n\nSport\n\n### Zvanični sajt (opciono)\n\nhttps://sportskoradio903.com.mk/\n\n### Dodatna napomena (opciono)\n\n90.3 FM\n\n### Platforma\n\nAndroid"
          },
          {
            "number": 43,
            "title": "[Station] Radio Kranj",
            "html_url": "https://github.com/daretadija-code/dare-world-radio/issues/43",
            "state": "closed",
            "created_at": "2026-12-07T13:00:00Z",
            "labels": [{"name": "station-submission"}, {"name": "approved"}],
            "body": "### Naziv radio-stanice\n\nRadio Kranj\n\n### Država\n\nSlovenija\n\n### Grad\n\nKranj\n\n### Direktna stream adresa (URL)\n\nhttps://live.radio.si/Kranj\n\n### Muzički žanr ili vrsta programa\n\nPop\n\n### Platforma\n\nWindows"
          }
        ]
        """;

        var items = GitHubSubmissionService.ParseIssuesJson(sampleJson);
        Assert.Equal(2, items.Count);

        Assert.Equal(42, items[0].IssueNumber);
        Assert.Equal("Sportsko Radio 90.3 FM", items[0].StationName);
        Assert.Equal("Severna Makedonija", items[0].Country);
        Assert.Equal("Skoplje", items[0].City);
        Assert.Equal("https://streaming.zemi.mk:8080/1;", items[0].StreamUrl);
        Assert.Equal("Android", items[0].Platform);
        Assert.Equal(SubmissionStatus.Pending, items[0].Status);

        Assert.Equal(43, items[1].IssueNumber);
        Assert.Equal("Radio Kranj", items[1].StationName);
        Assert.Equal("Windows", items[1].Platform);
        Assert.Equal(SubmissionStatus.Approved, items[1].Status);
    }

    [Fact]
    public async Task Favorites_AddPlacesAtTop_AndDeletedHistoryRestoresAndPurges()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr-v300-fav-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(overrideDataDirectory: tempDir);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            var st1 = new RadioStation { StationUuid = "u-1", Name = "First Radio", Url = "https://ex.test/1.mp3", Country = "Serbia", CountryCode = "RS" };
            var st2 = new RadioStation { StationUuid = "u-2", Name = "Second Radio", Url = "https://ex.test/2.mp3", Country = "Slovenia", CountryCode = "SI" };

            await db.AddFavoriteAsync(st1);
            await db.AddFavoriteAsync(st2);

            // Newly added favorite MUST appear at the TOP of the list
            var favs = await db.GetFavoritesAsync();
            Assert.Equal(2, favs.Count);
            Assert.Equal("u-2", favs[0].StationUuid);
            Assert.Equal("u-1", favs[1].StationUuid);

            // Removing a favorite archives it in deleted_favorites_history
            await db.RemoveFavoriteAsync("u-2", st2.Url);
            var deleted = await db.GetDeletedFavoritesHistoryAsync();
            Assert.Single(deleted);
            Assert.Equal("Second Radio", deleted[0].Name);

            // Restoring puts it back at the TOP of favorites and removes it from deleted history
            var restored = await db.RestoreDeletedFavoriteAsync(deleted[0].Id);
            Assert.NotNull(restored);
            Assert.Empty(await db.GetDeletedFavoritesHistoryAsync());
            var afterRestore = await db.GetFavoritesAsync();
            Assert.Equal("u-2", afterRestore[0].StationUuid);

            // Remove again and permanently delete from history
            await db.RemoveFavoriteAsync("u-2", st2.Url);
            var deletedAgain = await db.GetDeletedFavoritesHistoryAsync();
            Assert.Single(deletedAgain);
            await db.PermanentlyDeleteFavoriteHistoryAsync(deletedAgain[0].Id);
            Assert.Empty(await db.GetDeletedFavoritesHistoryAsync());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task CustomStation_ResolvesEuropeContinent_ForLocalizedExYuCountries()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr-v300-custom-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(overrideDataDirectory: tempDir);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            var custom = new RadioStation
            {
                StationUuid = "custom-cg-1",
                Name = "Radio Crna Gora Test",
                Url = "https://example.me/stream.mp3",
                Country = "Crna Gora",
                City = "Podgorica"
            };
            await db.SaveCustomStationAsync(custom);
            var loaded = await db.GetStationByUuidAsync("custom-cg-1");
            Assert.NotNull(loaded);
            Assert.Equal("ME", loaded!.CountryCode);
            Assert.Equal(ContinentMapper.Europe, loaded.Continent);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task UnifiedCatalogV300_ContainsRadioKranjAndSportskoRadio_WithoutDuplicates()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var curatedPath = Path.Combine(repoRoot, "Catalog", "curated_stations.json");
        Assert.True(File.Exists(curatedPath));

        var doc = CentralCatalogSyncService.ParseCuratedCatalogJson(await File.ReadAllTextAsync(curatedPath));
        Assert.NotNull(doc);
        Assert.True(Version.Parse(doc!.CatalogVersion) >= new Version(3, 0, 0));
        Assert.Contains(doc.UpsertStations, s => s.StationUuid == "dwr-v27-b9ffc1d2681ea781" && s.Name == "Radio Kranj" && s.Url == "https://live.radio.si/Kranj");
        Assert.Contains(doc.UpsertStations, s => s.StationUuid == "dwr-v27-c9f9af83df553a5f" && s.Name.Contains("Skopsko Radio"));
        Assert.Contains("dwr-v27-b2d5b928994000d5", doc.RemoveUuids);
    }
}
