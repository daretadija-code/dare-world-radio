// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version380Tests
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

    // 1. Playback URL sanitization & HLS TS -> ADTS AAC audio extraction
    [Fact]
    public void SanitizeStreamUrl_CleansEscapedAmpersandAndBurstTime()
    {
        var raw = @"https://27863.live.streamtheworld.com/PROGRAM2AAC.aac?dist=hrt\u0026burst-time=15&foo=bar";
        var cleaned = RadioPlayerService.SanitizeStreamUrl(raw);
        Assert.DoesNotContain(@"\u0026", cleaned);
        Assert.DoesNotContain("burst-time", cleaned, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("dist=hrt", cleaned);
        Assert.Contains("foo=bar", cleaned);

        var htmlAmp = "https://playerservices.streamtheworld.com/api/livestream-redirect/PROGRAM2.mp3?dist=hrt&amp;burst-time=15";
        var cleaned2 = RadioPlayerService.SanitizeStreamUrl(htmlAmp);
        Assert.DoesNotContain("&amp;", cleaned2);
        Assert.DoesNotContain("burst-time", cleaned2, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("dist=hrt", cleaned2);
    }

    [Fact]
    public void ExtractAudioFromTsSegment_ExtractsAdtsPayloadFromValidMpegTs()
    {
        // Construct minimal valid 3-packet MPEG-TS (PAT -> PMT with AAC stream_type 0x0F -> PES with ADTS sync 0xFFF1)
        var ts = new byte[188 * 3];

        // Packet 0: PAT (PID 0x0000), PUSI=1, payload only
        ts[0] = 0x47; ts[1] = 0x40; ts[2] = 0x00; ts[3] = 0x10;
        ts[4] = 0x00; // pointer_field
        ts[5] = 0x00; // table_id PAT
        ts[6] = 0xB0; ts[7] = 0x0D; // section_length = 13
        ts[8] = 0x00; ts[9] = 0x01; // transport_stream_id
        ts[10] = 0xC1; ts[11] = 0x00; ts[12] = 0x00;
        ts[13] = 0x00; ts[14] = 0x01; // program_number = 1
        ts[15] = 0xE1; ts[16] = 0x00; // PMT PID = 0x0100

        // Packet 1: PMT (PID 0x0100), PUSI=1
        int p1 = 188;
        ts[p1 + 0] = 0x47; ts[p1 + 1] = 0x41; ts[p1 + 2] = 0x00; ts[p1 + 3] = 0x10;
        ts[p1 + 4] = 0x00; // pointer_field
        ts[p1 + 5] = 0x02; // table_id PMT
        ts[p1 + 6] = 0xB0; ts[p1 + 7] = 0x12; // section_length = 18
        ts[p1 + 8] = 0x00; ts[p1 + 9] = 0x01;
        ts[p1 + 10] = 0xC1; ts[p1 + 11] = 0x00; ts[p1 + 12] = 0x00;
        ts[p1 + 13] = 0xE1; ts[p1 + 14] = 0x01; // PCR PID
        ts[p1 + 15] = 0xF0; ts[p1 + 16] = 0x00; // program_info_length = 0
        ts[p1 + 17] = 0x0F; // stream_type = ADTS AAC
        ts[p1 + 18] = 0xE1; ts[p1 + 19] = 0x01; // elementary_PID = 0x0101
        ts[p1 + 20] = 0xF0; ts[p1 + 21] = 0x00; // ES_info_length = 0

        // Packet 2: Audio PES (PID 0x0101), PUSI=1
        int p2 = 376;
        ts[p2 + 0] = 0x47; ts[p2 + 1] = 0x41; ts[p2 + 2] = 0x01; ts[p2 + 3] = 0x10;
        // PES header: 00 00 01 C0 00 00 80 00 00 (9 bytes)
        ts[p2 + 4] = 0x00; ts[p2 + 5] = 0x00; ts[p2 + 6] = 0x01; ts[p2 + 7] = 0xC0;
        ts[p2 + 8] = 0x00; ts[p2 + 9] = 0x00; ts[p2 + 10] = 0x80; ts[p2 + 11] = 0x00; ts[p2 + 12] = 0x00;
        // Fake ADTS frame bytes starting with 0xFF 0xF1
        ts[p2 + 13] = 0xFF; ts[p2 + 14] = 0xF1; ts[p2 + 15] = 0x50; ts[p2 + 16] = 0x80;

        var extracted = LocalStreamProxyService.ExtractAudioFromTsSegment(ts, out var isMp3);
        Assert.False(isMp3);
        Assert.True(extracted.Length >= 4);
        Assert.Equal(0xFF, extracted[0]);
        Assert.Equal(0xF1, extracted[1]);
    }

    // 2. PLS & TXT station import parser tests (all formats, Windows-1250, duplicates, invalid URLs, multi-file)
    [Fact]
    public void FavoritesTransferService_ParsesPlsTxtAndDetectsDuplicatesAndErrors()
    {
        var existing = new List<RadioStation>
        {
            new() { Name = "Radio Klik FM Kula", UrlResolved = "https://radio.dukahosting.com:7046/stream", Country = "Serbia", City = "Kula" }
        };

        // PLS inside a .txt file (real-world edge case!)
        var plsInsideTxt = """
            [playlist]
            NumberOfEntries=2
            File1=https://radio.dukahosting.com:7046/stream
            Title1=Radio Klik FM Kula
            File2=https://rtsradio-live.morescreens.com/RTS_2_001/playlist.m3u8
            Title2=Radio Beograd 1
            """;
        var plsPreview = FavoritesTransferService.ParseImportContent(plsInsideTxt, "lista.txt", existing);
        Assert.Equal("PLS", plsPreview.SourceFormat);
        Assert.Single(plsPreview.StationsToImport);
        Assert.Equal("Radio Beograd 1", plsPreview.StationsToImport[0].Name);
        Assert.Equal(1, plsPreview.DuplicateCount);
        Assert.Single(plsPreview.DuplicateStations);

        // Diverse TXT formats (Name\nURL, Pipe metadata, Dash, Colon block, invalid URL)
        var txtContent = """
            # Komentar
            Radio Čačak
            https://example.com/cacak.mp3

            Radio Niš | https://example.com/nis.mp3 | Serbia | Niš | pop
            Radio Podgorica - https://example.com/podgorica.aac
            Name: Radio Kula Test
            Country: Serbia
            City: Kula
            Genre: rock
            URL: https://example.com/kulatest.mp3
            ftp://invalid-scheme.example.com/stream
            """;
        var txtPreview = FavoritesTransferService.ParseImportContent(txtContent, "stanice.txt", existing);
        Assert.Equal("TXT", txtPreview.SourceFormat);
        Assert.Equal(4, txtPreview.StationsToImport.Count);
        Assert.Contains(txtPreview.StationsToImport, s => s.Name == "Radio Čačak");
        Assert.Contains(txtPreview.StationsToImport, s => s.Name == "Radio Niš" && s.City == "Niš" && s.Country == "Serbia");
        Assert.Contains(txtPreview.StationsToImport, s => s.Name == "Radio Podgorica");
        Assert.Contains(txtPreview.StationsToImport, s => s.Name == "Radio Kula Test" && s.City == "Kula");
        Assert.True(txtPreview.InvalidUrlCount >= 1);

        // Windows-1250 decoding check (Serbian Č, Ć, Š, Ž, Đ)
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var cp1250 = Encoding.GetEncoding(1250);
        var cpBytes = cp1250.GetBytes("Radio Čačak Šabac\r\nhttps://example.com/cp1250.mp3\r\n");
        var decoded = FavoritesTransferService.DecodeBytes(cpBytes);
        Assert.Contains("Čačak", decoded);
        Assert.Contains("Šabac", decoded);
    }

    // 3. Unified 3.8.0 catalog & diacritic-insensitive city/country search (Kula, Cacak, Nis, Banja Luka, Novi Sad, Podgorica, Srbija)
    [Fact]
    public async Task SearchAndCatalog380_FindsKeyRegionalCitiesAndVerifiedStations()
    {
        var root = FindRepoRoot();
        var tempDir = Path.Combine(Path.GetTempPath(), $"dwr_test380_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var dbSrc = Path.Combine(root, "Database", "dare_world_radio.db");
            Assert.True(File.Exists(dbSrc), "Bundled 3.8.0 dare_world_radio.db must exist.");
            var paths = new AppPaths(tempDir);
            paths.EnsureDirectoriesExist();
            File.Copy(dbSrc, paths.DatabaseFilePath, overwrite: true);

            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            // Kula -> must return Radio Klik FM Kula with verified active stream
            var kulaRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Kula", PageSize = 50 });
            Assert.Contains(kulaRes.Items, s =>
                s.City.Equals("Kula", StringComparison.OrdinalIgnoreCase) &&
                s.Name.Contains("Klik", StringComparison.OrdinalIgnoreCase) &&
                s.EffectiveStreamUrl.Contains("radio.dukahosting.com:7046/stream", StringComparison.OrdinalIgnoreCase));

            // Cacak (without diacritics) == Čačak
            var cacakRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Cacak", PageSize = 50 });
            Assert.Contains(cacakRes.Items, s => s.City.Contains("Čačak", StringComparison.OrdinalIgnoreCase));

            // Nis (without diacritics) == Niš
            var nisRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Nis", PageSize = 50 });
            Assert.Contains(nisRes.Items, s => s.City.Equals("Niš", StringComparison.OrdinalIgnoreCase));

            // Multi-word cities: Banja Luka, Novi Sad, Podgorica
            var blRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Banja Luka", PageSize = 50 });
            Assert.Contains(blRes.Items, s => s.City.Equals("Banja Luka", StringComparison.OrdinalIgnoreCase));

            var nsRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Novi Sad", PageSize = 50 });
            Assert.Contains(nsRes.Items, s => s.City.Equals("Novi Sad", StringComparison.OrdinalIgnoreCase));

            var pgRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Podgorica", PageSize = 50 });
            Assert.Contains(pgRes.Items, s => s.City.Equals("Podgorica", StringComparison.OrdinalIgnoreCase));

            // Localized country name: Srbija
            var srbRes = await db.QueryStationsAsync(new StationQuery { SearchText = "Srbija", PageSize = 50 });
            Assert.NotEmpty(srbRes.Items);
            Assert.Contains(srbRes.Items, s => s.CountryCode.Equals("RS", StringComparison.OrdinalIgnoreCase));

            // Radio Beograd 1 & clean HRT 2 must exist
            var bg1 = await db.QueryStationsAsync(new StationQuery { SearchText = "Radio Beograd 1", PageSize = 20 });
            Assert.Contains(bg1.Items, s => s.Name.Contains("Beograd 1", StringComparison.OrdinalIgnoreCase));

            var hrt2 = await db.QueryStationsAsync(new StationQuery { SearchText = "HRT HR 2", PageSize = 20 });
            Assert.Contains(hrt2.Items, s =>
                s.Name.Contains("HRT", StringComparison.OrdinalIgnoreCase) &&
                !s.EffectiveStreamUrl.Contains(@"\u0026") &&
                !s.EffectiveStreamUrl.Contains("burst-time", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    // 4. GitHub Download & Update Statistics (14th Tab) — parsing, asset filtering, comparison, caching & offline fallback
    [Fact]
    public async Task GitHubDownloadStatsService_AggregatesCorrectly_ExcludesAuxiliary_CachesAndFallsBackOffline()
    {
        var winJson = """
            [
              {
                "tag_name": "v3.8.0",
                "published_at": "2026-12-13T19:00:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare.World.Radio.3.8.0.Setup.exe", "download_count": 120, "size": 50000000 },
                  { "name": "Dare.World.Radio.3.8.0.Portable.zip", "download_count": 45, "size": 52000000 },
                  { "name": "Dare.World.Radio.3.8.0.Update.zip", "download_count": 80, "size": 48000000 },
                  { "name": "update-manifest.json", "download_count": 9999, "size": 1024 },
                  { "name": "SHA256SUMS.txt", "download_count": 500, "size": 512 }
                ]
              },
              {
                "tag_name": "v2.0.0",
                "published_at": "2026-10-01T12:00:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "DareWorldRadioSetup2.0.0.exe", "download_count": 300, "size": 40000000 }
                ]
              }
            ]
            """;

        var andJson = """
            [
              {
                "tag_name": "v3.8.0",
                "published_at": "2026-12-13T19:05:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare-World-Radio-3.8.0-Android.apk", "download_count": 210, "size": 25000000 },
                  { "name": "update-manifest.json", "download_count": 5000, "size": 900 }
                ]
              },
              {
                "tag_name": "v2.7.0",
                "published_at": "2026-11-01T10:00:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare-World-Radio-2.7.0-Android.apk", "download_count": 150, "size": 22000000 }
                ]
              }
            ]
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), $"dwr_stats380_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var failNetwork = false;
            var handler = new StubHttpHandler(req =>
            {
                if (failNetwork) throw new HttpRequestException("Simulated offline");
                var u = req.RequestUri!.AbsoluteUri;
                var body = u.Contains("dare-world-radio-linux")
                    ? "[]"
                    : (u.Contains("dare-world-radio-android") ? andJson : winJson);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };
            });

            using var http = new HttpClient(handler);
            using var svc = new GitHubDownloadStatsService(paths, log, http);

            // Live fetch
            var live = await svc.LoadStatisticsAsync(forceRefresh: true);
            Assert.NotNull(live.Snapshot);
            Assert.False(live.FromCache);
            Assert.False(live.GitHubUnavailableFallback);

            var s = live.Snapshot!;
            // Auxiliary files (9999 + 500 + 5000) MUST NOT be counted!
            Assert.Equal(545, s.TotalWindowsDownloads); // 120 + 45 + 80 + 300
            Assert.Equal(420, s.WindowsSetupDownloads); // 120 + 300
            Assert.Equal(45, s.WindowsPortableDownloads);
            Assert.Equal(80, s.WindowsUpdateZipDownloads);
            Assert.Equal(245, s.WindowsUpdateReleasesDownloads); // v3.8.0 (excludes initial v2.0.0)
            Assert.Equal("3.8.0", s.LatestWindowsVersion);
            Assert.Equal(245, s.LatestWindowsDownloads);

            Assert.Equal(360, s.TotalAndroidDownloads); // 210 + 150
            Assert.Equal(360, s.AndroidApkDownloads);
            Assert.Equal(210, s.AndroidUpdateReleasesDownloads); // v3.8.0 (excludes initial v2.7.0)
            Assert.Equal("3.8.0", s.LatestAndroidVersion);
            Assert.Equal(210, s.LatestAndroidDownloads);

            Assert.Equal(905, s.TotalCombinedDownloads); // 545 + 360
            Assert.Equal(4, s.AllReleasesHistory.Count);
            Assert.Contains(s.VersionComparisons, r => r.Version == "3.8.0" && r.WindowsDownloads == 245 && r.AndroidDownloads == 210 && r.CombinedDownloads == 455);

            // Second call without forceRefresh MUST serve from cache without hitting network
            failNetwork = true;
            var cached = await svc.LoadStatisticsAsync(forceRefresh: false);
            Assert.True(cached.FromCache);
            Assert.False(cached.GitHubUnavailableFallback);
            Assert.Equal(905, cached.Snapshot!.TotalCombinedDownloads);

            // Force refresh while offline MUST return cached data + GitHubUnavailableFallback = true
            var offline = await svc.LoadStatisticsAsync(forceRefresh: true);
            Assert.True(offline.GitHubUnavailableFallback);
            Assert.True(offline.FromCache);
            Assert.NotNull(offline.Snapshot);
            Assert.Equal(905, offline.Snapshot!.TotalCombinedDownloads);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    // 5. Version 3.8.0 & 18-locale localization completeness
    [Fact]
    public void Version380_AllLocalesHaveAllNewKeysAndExact380Version()
    {
        var root = FindRepoRoot();
        var required380Keys = new[]
        {
            "Bulk_SelectAll", "Bulk_DeselectAll",
            "ImportPreview_Title", "ImportPreview_ListLabel", "ImportPreview_Summary",
            "ImportPreview_DuplicatesNote", "ImportPreview_SelectedCount", "ImportPreview_Btn_Import",
            "Settings_Cat_DownloadStats", "Stats_Btn_Refresh", "Stats_Btn_CopySummary",
            "Stats_LastRefreshedLabel", "Stats_NeverRefreshed", "Stats_Loading",
            "Stats_OfflineCachedNotice", "Stats_UnavailableNoCache", "Stats_LoadedFromCache",
            "Stats_RefreshedSuccess", "Stats_Section_Overall", "Stats_Section_Windows",
            "Stats_Section_Android", "Stats_Section_UpdatesComparison", "Stats_Section_ReleaseHistory",
            "Stats_TotalWindowsLabel", "Stats_TotalAndroidLabel", "Stats_TotalCombinedLabel",
            "Stats_WinSetupLabel", "Stats_WinPortableLabel", "Stats_WinUpdateZipLabel",
            "Stats_AndroidApkLabel", "Stats_LatestVersionLabel",
            "Stats_UpdatesWindowsDetail", "Stats_UpdatesAndroidDetail",
            "Stats_AccuracyHeading", "Stats_AccuracyDisclaimer"
        };

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.Equal("4.6.7", doc.RootElement.GetProperty("App_Version").GetString());
            foreach (var key in required380Keys)
            {
                Assert.True(
                    doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
