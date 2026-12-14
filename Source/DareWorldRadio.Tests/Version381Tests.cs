// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System.IO;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version381Tests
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
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repo root.");
    }

    [Fact]
    public void RadioStation_GetOrderedFallbackUrls_ReturnsPrimaryBackup1Backup2WithoutDuplicates()
    {
        var st = new RadioStation
        {
            StationUuid = "test-failover",
            Name = "BN Radio Bijeljina",
            Url = "https://stream.radiobn.net/;.mp3",
            UrlResolved = "https://stream.radiobn.net/;.mp3",
            BackupUrl1 = "https://stream.radiobn.net/;stream.mp3",
            BackupUrl2 = "http://stream.radiobn.net:8000/;"
        };

        var ordered = st.GetOrderedFallbackUrls();
        Assert.Equal(2, ordered.Count);
        Assert.Equal(("https://stream.radiobn.net/;stream.mp3", 1), ordered[0]);
        Assert.Equal(("http://stream.radiobn.net:8000/;", 2), ordered[1]);

        // Duplicate backup URL must be deduplicated cleanly (zero infinite loops)
        st.BackupUrl2 = "https://stream.radiobn.net/;stream.mp3";
        Assert.Single(st.GetOrderedFallbackUrls());
    }

    [Fact]
    public void RadioPlayerService_DecodeFourCcCodec_SupportsAllRequiredAudioCodecs()
    {
        static uint FourCc(string s) =>
            (uint)(byte)s[0] | ((uint)(byte)s[1] << 8) | ((uint)(byte)s[2] << 16) | ((uint)(byte)s[3] << 24);

        Assert.Equal("MP3", RadioPlayerService.DecodeFourCcCodec(FourCc("mpga")));
        Assert.Equal("AAC", RadioPlayerService.DecodeFourCcCodec(FourCc("mp4a")));
        Assert.Equal("HE-AAC", RadioPlayerService.DecodeFourCcCodec(FourCc("aacp")));
        Assert.Equal("OGG Vorbis", RadioPlayerService.DecodeFourCcCodec(FourCc("vorb")));
        Assert.Equal("Opus", RadioPlayerService.DecodeFourCcCodec(FourCc("Opus")));
        Assert.Equal("FLAC", RadioPlayerService.DecodeFourCcCodec(FourCc("fLaC")));
        Assert.Equal("WAV / PCM", RadioPlayerService.DecodeFourCcCodec(FourCc("s16l")));
        Assert.Equal(string.Empty, RadioPlayerService.DecodeFourCcCodec(0));
    }

    [Fact]
    public void LiveAudioQualityInfo_FormatDisplaySummary_NeverFabricatesMissingValues()
    {
        Assert.Equal(string.Empty, LiveAudioQualityInfo.Empty.FormatDisplaySummary());

        var full = new LiveAudioQualityInfo("AAC", 128, 48000, 2, "HLS", "LibVLC (HLS Bridge)", 0, PlaybackStatus.Playing);
        Assert.Equal("AAC • 128 kbps • 48 kHz • Stereo • HLS • LibVLC (HLS Bridge)", full.FormatDisplaySummary());

        var partial = new LiveAudioQualityInfo("MP3", 0, 44100, 1, "HTTP/ICY", "LibVLC", 1, PlaybackStatus.Playing);
        var summary = partial.FormatDisplaySummary();
        Assert.Contains("MP3", summary);
        Assert.Contains("44.1 kHz", summary);
        Assert.Contains("Mono", summary);
        Assert.DoesNotContain("kbps", summary);
    }

    [Fact]
    public void StreamCatalogAuditService_InspectAudioPayload_VerifiesRealFramesAndRejectsFakeHttp200Html()
    {
        // Fake HTTP 200 HTML page must NEVER be treated as valid audio
        var html = Encoding.UTF8.GetBytes("<!DOCTYPE html><html><body>Stream Offline</body></html>");
        var htmlRes = StreamCatalogAuditService.InspectAudioPayload(html, "text/html");
        Assert.False(htmlRes.HasRealAudio);

        // Real MP3 frame header (MPEG-1 Layer III, 128 kbps, 44100 Hz, Stereo: FF FB 90 00)
        var mp3 = new byte[64];
        mp3[0] = 0xFF; mp3[1] = 0xFB; mp3[2] = 0x90; mp3[3] = 0x00;
        var mp3Res = StreamCatalogAuditService.InspectAudioPayload(mp3, "audio/mpeg");
        Assert.True(mp3Res.HasRealAudio);
        Assert.Equal("MP3", mp3Res.Codec);
        Assert.Equal(128, mp3Res.BitrateKbps);
        Assert.Equal(44100, mp3Res.SampleRateHz);
        Assert.Equal(2, mp3Res.Channels);

        // Real ADTS AAC header (48 kHz = idx 3, stereo = 2ch: FF F1 4C 80)
        var aac = new byte[64];
        aac[0] = 0xFF; aac[1] = 0xF1; aac[2] = 0x4C; aac[3] = 0x80;
        var aacRes = StreamCatalogAuditService.InspectAudioPayload(aac, "audio/aac");
        Assert.True(aacRes.HasRealAudio);
        Assert.Equal("AAC", aacRes.Codec);
        Assert.Equal(48000, aacRes.SampleRateHz);
        Assert.Equal(2, aacRes.Channels);

        // Real OGG Opus header
        var opus = Encoding.ASCII.GetBytes("OggS\0\x02\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\x01\x13OpusHead\x01\x02\0\0");
        var opusRes = StreamCatalogAuditService.InspectAudioPayload(opus, "audio/ogg");
        Assert.True(opusRes.HasRealAudio);
        Assert.Equal("Opus", opusRes.Codec);
        Assert.Equal(48000, opusRes.SampleRateHz);

        // Real FLAC header ("fLaC")
        var flac = new byte[32];
        flac[0] = (byte)'f'; flac[1] = (byte)'L'; flac[2] = (byte)'a'; flac[3] = (byte)'C';
        var flacRes = StreamCatalogAuditService.InspectAudioPayload(flac, "audio/flac");
        Assert.True(flacRes.HasRealAudio);
        Assert.Equal("FLAC", flacRes.Codec);

        // Unsupported WMA/ASF signature
        var asf = new byte[] { 0x30, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11 };
        var asfRes = StreamCatalogAuditService.InspectAudioPayload(asf, "video/x-ms-asf");
        Assert.False(asfRes.HasRealAudio);
        Assert.True(asfRes.IsUnsupportedFormat);
    }

    [Fact]
    public void StreamCatalogAuditService_AllSevenCategoriesAndTxtCsvExportWork()
    {
        Assert.Equal("Ispravan strim", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.ValidStream));
        Assert.Equal("Nestabilan strim", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.UnstableStream));
        Assert.Equal("Neispravan strim", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.BrokenStream));
        Assert.Equal("Nedostupan server", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.ServerUnreachable));
        Assert.Equal("Nepodržan audio-format", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.UnsupportedAudioFormat));
        Assert.Equal("Potrebna ručna provera", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.ManualReviewRequired));
        Assert.Equal("Pronađen alternativni strim", StreamCatalogAuditService.GetCategoryLabelSr(StreamAuditCategory.AlternativeStreamFound));

        var report = new StreamAuditReport(
            GeneratedAtUtc: DateTime.UtcNow,
            TotalChecked: 1,
            ValidCount: 1,
            UnstableCount: 0,
            BrokenCount: 0,
            UnreachableCount: 0,
            UnsupportedFormatCount: 0,
            ManualReviewCount: 0,
            AlternativeFoundCount: 0,
            Entries:
            [
                new StreamAuditEntry(
                    "dwr-me-radio-danilovgrad", "Radio Danilovgrad", "ME", "Montenegro", "Danilovgrad",
                    "http://sirius.shoutca.st:8604/stream", "http://sirius.shoutca.st:8604/stream", "",
                    StreamAuditCategory.ValidStream, "Ispravan strim", 200, true, "MP3", 128, 44100, 2, true, false, 180,
                    DateTime.UtcNow, "MP3 audio potvrđen")
            ]);

        var tempDir = Path.Combine(Path.GetTempPath(), "dwr-audit-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var txtPath = Path.Combine(tempDir, "audit.txt");
            var csvPath = Path.Combine(tempDir, "audit.csv");
            StreamCatalogAuditService.ExportReportToTxt(report, txtPath);
            StreamCatalogAuditService.ExportReportToCsv(report, csvPath);

            var txt = File.ReadAllText(txtPath);
            var csv = File.ReadAllText(csvPath);
            Assert.Contains("Radio Danilovgrad", txt);
            Assert.Contains("Ispravan strim", txt);
            Assert.Contains("CheckedAtUtc,Category,StationUuid", csv);
            Assert.Contains("dwr-me-radio-danilovgrad", csv);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void AudioEqualizerEngine_VolumeNormalizationToggleTriggersCleanFilterRestart()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr-eq-norm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var log = new LogService(new AppPaths(tempDir));
            using var engine = new AudioEqualizerEngine(log);
            var eq = new EqualizerSettings { Enabled = false };
            Assert.False(engine.NeedsMediaFilterRestart(eq, prevVolumeNormalization: false, nextVolumeNormalization: false));
            Assert.True(engine.NeedsMediaFilterRestart(eq, prevVolumeNormalization: false, nextVolumeNormalization: true));
            Assert.True(engine.NeedsMediaFilterRestart(eq, prevVolumeNormalization: true, nextVolumeNormalization: false));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task DatabaseService_OtaCatalogUpgradeRejectsCorruptFileWithoutDamagingExistingCatalog()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr-ota-rollback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();
            await db.SaveCustomStationAsync(new RadioStation
            {
                StationUuid = "custom-keep",
                Name = "Moja Stanica",
                Url = "https://example.com/stream.mp3",
                Country = "Serbia",
                CountryCode = "RS"
            });

            var corruptFile = Path.Combine(tempDir, "corrupt.db");
            await File.WriteAllTextAsync(corruptFile, "NOT A VALID SQLITE DATABASE");

            var (ok, _, msg) = await db.ApplyVerifiedCatalogDatabaseWithRollbackAsync(corruptFile, "9.9.9");
            Assert.False(ok);
            Assert.False(string.IsNullOrWhiteSpace(msg));

            // Existing user station must remain completely untouched
            var kept = await db.GetStationByUuidAsync("custom-keep");
            Assert.NotNull(kept);
            Assert.Equal("Moja Stanica", kept!.Name);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task UnifiedCatalog381_ContainsAllPriorityStationsFixesAndBackupStreams()
    {
        var root = FindRepoRoot();
        var bundledDb = Path.Combine(root, "Database", "dare_world_radio.db");
        Assert.True(File.Exists(bundledDb));

        var tempDir = Path.Combine(Path.GetTempPath(), "dwr-cat381-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            File.Copy(bundledDb, paths.DatabaseFilePath, overwrite: true);
            var db = new DatabaseService(paths, new LogService(paths));
            await db.InitializeAsync();

            // Priority new station: Radio Danilovgrad
            var danilovgrad = await db.GetStationByUuidAsync("dwr-me-radio-danilovgrad");
            Assert.NotNull(danilovgrad);
            Assert.Equal("Radio Danilovgrad", danilovgrad!.Name);
            Assert.Equal("ME", danilovgrad.CountryCode);
            Assert.Equal("Danilovgrad", danilovgrad.City);
            Assert.Equal("http://sirius.shoutca.st:8604/stream", danilovgrad.EffectiveStreamUrl);

            // Priority backup streams
            var bn = await db.GetStationByUuidAsync("961d91a2-0601-11e8-ae97-52543be04c81");
            Assert.NotNull(bn);
            Assert.False(string.IsNullOrWhiteSpace(bn!.BackupUrl1));
            Assert.False(string.IsNullOrWhiteSpace(bn.BackupUrl2));

            var kalman = await db.GetStationByUuidAsync("dae342d7-42ae-43bb-90ff-43450af4523f");
            Assert.NotNull(kalman);
            Assert.Equal(2, kalman!.GetOrderedFallbackUrls().Count);

            var mrt1 = await db.GetStationByUuidAsync("de34f39b-d35d-4570-a6fe-92d0031a1681");
            var mrt2 = await db.GetStationByUuidAsync("dwr-mk-mrt-radio-2");
            var mrt3 = await db.GetStationByUuidAsync("dwr-mk-mrt-radio-3");
            var mrtSat = await db.GetStationByUuidAsync("dwr-mk-mrt-radio-sat");
            Assert.All([mrt1, mrt2, mrt3, mrtSat], st =>
            {
                Assert.NotNull(st);
                Assert.False(string.IsNullOrWhiteSpace(st!.BackupUrl1));
            });

            var bg1 = await db.GetStationByUuidAsync("539684b6-9542-4cdc-be2d-1bb570ee545d");
            Assert.NotNull(bg1);
            Assert.Contains("chunklist.m3u8", bg1!.BackupUrl1);

            var klik = await db.GetStationByUuidAsync("a8e12e86-f5f7-4a2b-a122-a4c1248ce834");
            Assert.NotNull(klik);
            Assert.Equal("Kula", klik!.City);
            Assert.False(string.IsNullOrWhiteSpace(klik.BackupUrl1));

            // Fixed stations
            var inBrcko = await db.GetStationByUuidAsync("dwr-v27-bf4566caf605c62c");
            Assert.NotNull(inBrcko);
            Assert.Equal("http://91.191.0.45:8000/;", inBrcko!.EffectiveStreamUrl);

            var koper = await db.GetStationByUuidAsync("dwr-v27-dbc246893e6686ef");
            Assert.NotNull(koper);
            Assert.Equal("https://mp3.rtvslo.si/rakp", koper!.EffectiveStreamUrl);

            // Search for Srpski Radio Crna Gora matches Srpski Radio Podgorica cleanly
            var srCg = await db.QueryStationsAsync(new StationQuery { SearchText = "Srpski Radio Crna Gora", PageSize = 20 });
            Assert.Contains(srCg.Items, s => s.StationUuid == "dwr-me-srpski-radio-podgorica");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void Version381_All18LocalesContainNew381KeysAndVersion()
    {
        var root = FindRepoRoot();
        var locDir = Path.Combine(root, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(18, files.Length);
        string[] requiredKeys = [
            "App_Version",
            "Set_VolumeNormalization",
            "Player_AudioQuality",
            "Player_BackupStreamSlot",
            "Audit_SectionTitle",
            "Audit_Btn_RunExYu",
            "Audit_Btn_ExportTxt",
            "Audit_Btn_ExportCsv"
        ];
        foreach (var f in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            Assert.Equal("3.8.4", doc.RootElement.GetProperty("App_Version").GetString());
            foreach (var k in requiredKeys)
            {
                Assert.True(doc.RootElement.TryGetProperty(k, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{k}' in {Path.GetFileName(f)}");
            }
        }
    }
}
