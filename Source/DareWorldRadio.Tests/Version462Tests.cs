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
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version462Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Catalog")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    [Fact]
    public void UnifiedJsonCatalog_462_Exists_MatchesManifestSha256_AndContainsSputnjikRadio()
    {
        var root = FindRepoRoot();
        var manifestPath = Path.Combine(root, "Catalog", "catalog-manifest.json");
        var jsonGzPath = Path.Combine(root, "Catalog", "stations_catalog.json.gz");
        var dbPath = Path.Combine(root, "Database", "dare_world_radio.db");

        Assert.True(File.Exists(manifestPath));
        Assert.True(File.Exists(jsonGzPath));
        Assert.True(File.Exists(dbPath));

        var manifest = CentralCatalogSyncService.ParseCatalogManifestJson(File.ReadAllText(manifestPath));
        Assert.NotNull(manifest);
        Assert.Equal("4.6.2", manifest!.CatalogVersion);
        Assert.Equal(84863, manifest.StationCount);
        Assert.False(string.IsNullOrWhiteSpace(manifest.JsonUrl));
        Assert.False(string.IsNullOrWhiteSpace(manifest.JsonFallbackUrl));
        Assert.False(string.IsNullOrWhiteSpace(manifest.JsonSha256));
        Assert.False(string.IsNullOrWhiteSpace(manifest.JsonGzSha256));

        var gzBytes = File.ReadAllBytes(jsonGzPath);
        var actualGzSha = Convert.ToHexString(SHA256.HashData(gzBytes)).ToLowerInvariant();
        Assert.Equal(manifest.JsonGzSha256, actualGzSha);

        using var msIn = new MemoryStream(gzBytes);
        using var gz = new GZipStream(msIn, CompressionMode.Decompress);
        using var msOut = new MemoryStream();
        gz.CopyTo(msOut);
        var rawJsonBytes = msOut.ToArray();
        var actualJsonSha = Convert.ToHexString(SHA256.HashData(rawJsonBytes)).ToLowerInvariant();
        Assert.Equal(manifest.JsonSha256, actualJsonSha);

        using var doc = JsonDocument.Parse(rawJsonBytes);
        var stationsArr = doc.RootElement.GetProperty("stations");
        Assert.Equal(manifest.StationCount, stationsArr.GetArrayLength());

        // Confirm Sputnjik radio and DB metadata parity
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT name, country, city, url, backup_url_1, bitrate FROM stations WHERE station_uuid = 'dwr-rs-sputnik-srbija';";
            using var r = cmd.ExecuteReader();
            Assert.True(r.Read(), "Sputnjik radio must exist in unified 4.6.2 catalog");
            Assert.Equal("Sputnjik radio", r.GetString(0));
            Assert.Equal("Serbia", r.GetString(1));
            Assert.Equal("Beograd", r.GetString(2));
            Assert.Equal("https://icecast-rian.cdnvideo.ru/voicesrb", r.GetString(3));
            Assert.Equal("http://nfw.ria.ru/flv/audio.aspx?ID=95025336", r.GetString(4));
            Assert.Equal(128, r.GetInt32(5));
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT value FROM app_metadata WHERE key = 'unified_catalog_json_sha256';";
            Assert.Equal(manifest.JsonSha256, Convert.ToString(cmd.ExecuteScalar()));
        }
    }

    [Fact]
    public async Task SyncUnifiedCatalogAsync_DownloadsVerifiesImportsPrunesStale_AndPreservesFavoritesAndCustomStations()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"dwr_unified_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var paths = new AppPaths(tempRoot);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            // Seed a custom station, a favorited legacy station, and a stale non-favorite station
            var custom = new RadioStation
            {
                StationUuid = "custom-user-001",
                Name = "My Custom Radio",
                Url = "https://custom.example.org/live.mp3",
                UrlResolved = "https://custom.example.org/live.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Continent = "Europe",
                IsCustom = true
            };
            await db.SaveCustomStationAsync(custom);

            var staleNonFav = new RadioStation
            {
                StationUuid = "stale-removed-001",
                Name = "Stale Old Station",
                Url = "https://stale.example.org/old.mp3",
                UrlResolved = "https://stale.example.org/old.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Continent = "Europe",
                IsCustom = false
            };
            var favLegacy = new RadioStation
            {
                StationUuid = "fav-legacy-001",
                Name = "Favorited Legacy Station",
                Url = "https://legacy.example.org/live.mp3",
                UrlResolved = "https://legacy.example.org/live.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Continent = "Europe",
                IsCustom = false
            };
            await db.ApplyCuratedCatalogPatchAsync([staleNonFav, favLegacy], [], "4.6.1", "4.6.1|old");
            await db.ToggleFavoriteAsync(favLegacy);

            // Build gzipped unified JSON catalog payload
            var unifiedJson = """
            {
              "schema_version": 2,
              "catalog_version": "4.6.2",
              "updated_at_utc": "2026-12-27T14:30:00Z",
              "station_count": 2,
              "stations": [
                {
                  "station_uuid": "dwr-rs-sputnik-srbija",
                  "name": "Sputnjik radio",
                  "url": "https://icecast-rian.cdnvideo.ru/voicesrb",
                  "url_resolved": "https://icecast-rian.cdnvideo.ru/voicesrb",
                  "backup_url_1": "http://nfw.ria.ru/flv/audio.aspx?ID=95025336",
                  "country": "Serbia",
                  "country_code": "RS",
                  "continent": "Europe",
                  "city": "Beograd",
                  "tags": "news, talk",
                  "language": "serbian",
                  "codec": "MP3",
                  "bitrate": 128,
                  "votes": 500,
                  "is_hls": false,
                  "source": "dare-curated"
                },
                {
                  "station_uuid": "dwr-si-test-001",
                  "name": "Radio Slovenija Test",
                  "url": "https://si.example.org/stream.mp3",
                  "url_resolved": "https://si.example.org/stream.mp3",
                  "country": "Slovenia",
                  "country_code": "SI",
                  "continent": "Europe",
                  "city": "Ljubljana",
                  "tags": "pop, slovenia",
                  "language": "slovenian",
                  "codec": "MP3",
                  "bitrate": 128,
                  "votes": 120,
                  "is_hls": false,
                  "source": "lemon-radio.com"
                }
              ]
            }
            """;

            var rawBytes = Encoding.UTF8.GetBytes(unifiedJson);
            var jsonSha = Convert.ToHexString(SHA256.HashData(rawBytes)).ToLowerInvariant();
            byte[] gzBytes;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                    gz.Write(rawBytes, 0, rawBytes.Length);
                gzBytes = ms.ToArray();
            }
            var gzSha = Convert.ToHexString(SHA256.HashData(gzBytes)).ToLowerInvariant();

            var manifestJson = $$"""
            {
              "schema_version": 2,
              "catalog_version": "4.6.2",
              "updated_at_utc": "2026-12-27T14:30:00Z",
              "station_count": 2,
              "json_sha256": "{{jsonSha}}",
              "json_gz_sha256": "{{gzSha}}",
              "json_url": "https://mock.local/stations_catalog.json.gz",
              "json_fallback_url": "https://mock.local/fallback/stations_catalog.json.gz"
            }
            """;
            var curatedJson = """
            {
              "schema_version": 1,
              "catalog_version": "4.6.2",
              "updated_at_utc": "2026-12-27T14:30:00Z",
              "upsert_stations": [],
              "remove_uuids": []
            }
            """;

            using var http = new HttpClient(new StubHttpHandler(req =>
            {
                var u = req.RequestUri!.ToString();
                if (u.Contains("catalog-manifest.json"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(manifestJson, Encoding.UTF8, "application/json") };
                if (u.Contains("stations_catalog.json.gz"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(gzBytes) };
                if (u.Contains("curated_stations.json"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(curatedJson, Encoding.UTF8, "application/json") };
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }));

            using var sync = new CentralCatalogSyncService(
                db,
                log,
                http,
                curatedUrlOverride: "https://mock.local/curated_stations.json",
                manifestUrlOverride: "https://mock.local/catalog-manifest.json");

            var res1 = await sync.SyncUnifiedCatalogAsync(forceApply: false);
            Assert.True(res1.Checked);
            Assert.True(res1.AppliedUpdate);
            Assert.Equal("4.6.2", res1.CatalogVersion);
            Assert.Equal(2, res1.TotalStationsSynced);
            Assert.True(res1.RemovedCount >= 1);

            // Second call without forceApply must be idempotent (no re-download/re-apply)
            var res2 = await sync.SyncUnifiedCatalogAsync(forceApply: false);
            Assert.True(res2.Checked);
            Assert.False(res2.AppliedUpdate);

            // Verify synced stations exist, stale non-fav was pruned, custom & favorite preserved
            Assert.NotNull(await db.GetStationByUuidAsync("dwr-rs-sputnik-srbija"));
            Assert.NotNull(await db.GetStationByUuidAsync("dwr-si-test-001"));
            Assert.Null(await db.GetStationByUuidAsync("stale-removed-001"));
            Assert.NotNull(await db.GetStationByUuidAsync("custom-user-001"));
            Assert.NotNull(await db.GetStationByUuidAsync("fav-legacy-001"));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }
}
