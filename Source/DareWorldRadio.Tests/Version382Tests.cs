// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

public class Version382Tests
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
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root.");
    }

    [Fact]
    public void UnifiedCatalog382_ContainsAll7OfficialRadioAktualChannelsWithDistinctUrls()
    {
        var root = FindRepoRoot();
        var gzPath = Path.Combine(root, "Catalog", "catalog.db.gz");
        var tempDb = Path.Combine(Path.GetTempPath(), $"dwr_382_aktual_{Guid.NewGuid():N}.db");
        try
        {
            using (var fsIn = File.OpenRead(gzPath))
            using (var gz = new GZipStream(fsIn, CompressionMode.Decompress))
            using (var fsOut = File.Create(tempDb))
                gz.CopyTo(fsOut);

            using var conn = new SqliteConnection($"Data Source={tempDb};Mode=ReadOnly");
            conn.Open();
            var expectedUrls = new[]
            {
                "https://live.radio.si/Aktual",
                "https://live.radio.si/AktualO",
                "https://live.radio.si/AktualD",
                "https://live.radio.si/AktualK",
                "https://live.radio.si/AktualDalmacija",
                "https://live.radio.si/AktualGalama",
                "https://live.radio.si/AktualNostalgija",
            };

            var foundUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT url_resolved FROM stations WHERE country_code = 'SI' AND LOWER(url_resolved) LIKE '%live.radio.si/aktual%'";
            using var r = cmd.ExecuteReader();
            while (r.Read()) foundUrls.Add(r.GetString(0));

            foreach (var u in expectedUrls)
                Assert.Contains(u, foundUrls);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { File.Delete(tempDb); } catch { }
        }
    }

    [Fact]
    public void UnifiedCatalog382_ContainsAll4OfficialMrtMacedoniaChannelsDistinctly()
    {
        var root = FindRepoRoot();
        var gzPath = Path.Combine(root, "Catalog", "catalog.db.gz");
        var tempDb = Path.Combine(Path.GetTempPath(), $"dwr_382_mrt_{Guid.NewGuid():N}.db");
        try
        {
            using (var fsIn = File.OpenRead(gzPath))
            using (var gz = new GZipStream(fsIn, CompressionMode.Decompress))
            using (var fsOut = File.Create(tempDb))
                gz.CopyTo(fsOut);

            using var conn = new SqliteConnection($"Data Source={tempDb};Mode=ReadOnly");
            conn.Open();
            var expectedIds = new[]
            {
                "de34f39b-d35d-4570-a6fe-92d0031a1681",
                "dwr-mk-mrt-radio-2",
                "dwr-mk-mrt-radio-3",
                "dwr-mk-mrt-radio-sat",
            };

            var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in expectedIds)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT name, url_resolved, country_code FROM stations WHERE station_uuid = $id";
                cmd.Parameters.AddWithValue("$id", id);
                using var r = cmd.ExecuteReader();
                Assert.True(r.Read(), $"Expected official MRT channel {id} to exist in 3.8.2 catalog");
                Assert.Equal("MK", r.GetString(2));
                Assert.True(urls.Add(r.GetString(1)), $"MRT channel {id} must have a distinct primary stream URL");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { File.Delete(tempDb); } catch { }
        }
    }

    [Fact]
    public async Task PermanentFavorites_ReconcilesChangedUrlByStableId_AndPreservesMissingStation()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"dwr_382_fav_reconcile_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var db = new DatabaseService(paths, new LogService(paths));
            await db.InitializeAsync();
            var dbFile = paths.DatabaseFilePath;

            var stHealed = new RadioStation
            {
                StationUuid = "dwr-test-heal-382",
                Name = "Test Heal FM",
                Url = "https://old.example.invalid/stream.mp3",
                UrlResolved = "https://old.example.invalid/stream.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                City = "Beograd",
                Codec = "MP3",
                Bitrate = 128,
            };
            var stMissing = new RadioStation
            {
                StationUuid = "dwr-test-missing-382",
                Name = "Test Removed FM",
                Url = "https://gone.example.invalid/live.mp3",
                UrlResolved = "https://gone.example.invalid/live.mp3",
                Country = "Slovenia",
                CountryCode = "SI",
                City = "Ljubljana",
                Codec = "MP3",
                Bitrate = 128,
            };

            using (var conn = new SqliteConnection($"Data Source={dbFile}"))
            {
                conn.Open();
                using var ins = conn.CreateCommand();
                ins.CommandText = """
                    INSERT INTO stations (station_uuid, name, name_lower, url, url_resolved, country, country_code, city, codec, bitrate, is_custom)
                    VALUES
                      ('dwr-test-heal-382', 'Test Heal FM', 'test heal fm', 'https://old.example.invalid/stream.mp3', 'https://old.example.invalid/stream.mp3', 'Serbia', 'RS', 'Beograd', 'MP3', 128, 0),
                      ('dwr-test-missing-382', 'Test Removed FM', 'test removed fm', 'https://gone.example.invalid/live.mp3', 'https://gone.example.invalid/live.mp3', 'Slovenia', 'SI', 'Ljubljana', 'MP3', 128, 0);
                    """;
                ins.ExecuteNonQuery();
            }

            await db.AddFavoriteAsync(stHealed);
            await db.AddFavoriteAsync(stMissing);

            // Simulate catalog update: stHealed gets a new URL; stMissing is removed from stations table
            using (var conn = new SqliteConnection($"Data Source={dbFile}"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE stations
                    SET url = 'https://new.example.invalid/stream-hq.mp3',
                        url_resolved = 'https://new.example.invalid/stream-hq.mp3'
                    WHERE station_uuid = 'dwr-test-heal-382';
                    DELETE FROM stations WHERE station_uuid = 'dwr-test-missing-382';
                    """;
                cmd.ExecuteNonQuery();
            }

            var (updatedUrls, missingCount) = await db.ReconcileFavoritesWithCatalogAsync();
            Assert.Equal(1, updatedUrls);
            Assert.Equal(1, missingCount);

            var favs = await db.GetFavoritesAsync();
            Assert.Equal(2, favs.Count);

            var healed = favs.Single(f => f.StationUuid == "dwr-test-heal-382");
            Assert.Equal("https://new.example.invalid/stream-hq.mp3", healed.EffectiveStreamUrl);
            Assert.False(healed.IsMissingFromCatalog);

            var preservedMissing = favs.Single(f => f.StationUuid == "dwr-test-missing-382");
            Assert.Equal("Test Removed FM", preservedMissing.Name);
            Assert.Equal("https://gone.example.invalid/live.mp3", preservedMissing.EffectiveStreamUrl);
            Assert.True(preservedMissing.IsMissingFromCatalog);
            Assert.True(
                preservedMissing.AccessibleLabel.Contains("katalog", StringComparison.OrdinalIgnoreCase) ||
                preservedMissing.AccessibleLabel.Contains("catalog", StringComparison.OrdinalIgnoreCase) ||
                preservedMissing.AccessibleLabel.Contains("каталог", StringComparison.OrdinalIgnoreCase),
                $"Expected missing-from-catalog badge in AccessibleLabel, got: {preservedMissing.AccessibleLabel}");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void Version382_ManifestAndVersionJsonAreAligned()
    {
        var root = FindRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.0.4", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal(40004, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());

        using var mDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "catalog-manifest.json")));
        Assert.Equal("4.0.4", mDoc.RootElement.GetProperty("catalog_version").GetString());
        Assert.True(mDoc.RootElement.GetProperty("station_count").GetInt32() >= 63_090);
    }
}
