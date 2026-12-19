// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System.IO;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version386Tests
{
    [Fact]
    public void MergeSingleFileParts_Mp3_ProducesSingleValidFileWithoutDuplicateId3()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"dwr_386_mp3_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var part1 = Path.Combine(dir, "rec.mp3");
            var part2 = Path.Combine(dir, ".rec.dwrpart02.mp3");
            // Part 1: valid MPEG sync frame
            File.WriteAllBytes(part1, [0xFF, 0xFB, 0x90, 0x00, 0x11, 0x22, 0x33, 0x44]);
            // Part 2: ID3v2 header (10 bytes, size 0) + MPEG sync frame
            File.WriteAllBytes(part2, [(byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0, 0, 0, 0, 0xFF, 0xFB, 0x90, 0x00, 0x55, 0x66]);

            var ok = RecordingService.MergeSingleFileParts([part1, part2], part1, RecordingFormat.Mp3);
            Assert.True(ok);
            var merged = File.ReadAllBytes(part1);
            // 8 bytes from part1 + 6 MPEG frame bytes from part2 (ID3 header skipped)
            Assert.Equal(14, merged.Length);
            Assert.Equal(0xFF, merged[8]);
            Assert.Equal(0xFB, merged[9]);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void MergeSingleFileParts_Wav_UpdatesRiffAndDataSizesCorrectly()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"dwr_386_wav_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var part1 = Path.Combine(dir, "rec.wav");
            var part2 = Path.Combine(dir, ".rec.dwrpart02.wav");
            var header = new byte[44];
            header[0] = (byte)'R'; header[1] = (byte)'I'; header[2] = (byte)'F'; header[3] = (byte)'F';
            var p1 = new byte[44 + 16];
            Buffer.BlockCopy(header, 0, p1, 0, 44);
            var p2 = new byte[44 + 24];
            Buffer.BlockCopy(header, 0, p2, 0, 44);
            File.WriteAllBytes(part1, p1);
            File.WriteAllBytes(part2, p2);

            var ok = RecordingService.MergeSingleFileParts([part1, part2], part1, RecordingFormat.Wav);
            Assert.True(ok);
            var merged = File.ReadAllBytes(part1);
            Assert.Equal(44 + 40, merged.Length);
            Assert.Equal(36 + 40, BitConverter.ToInt32(merged, 4));
            Assert.Equal(40, BitConverter.ToInt32(merged, 40));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void ScheduledRecordingService_PersistsAddAndRemoveSchedules()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"dwr_386_sched_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var paths = new AppPaths(dir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            using var recorder = new RecordingService(paths, settings, log);
            using var scheduler = new ScheduledRecordingService(paths, recorder, log);

            var station = new RadioStation
            {
                StationUuid = "test-uuid-1",
                Name = "Radio Beograd 1",
                Url = "https://rts.example.org/stream"
            };
            var start = DateTime.Now.AddHours(2);
            var end = start.AddHours(2);
            var job = scheduler.AddSchedule(station, start, end, RecordingFormat.Mp3, 128);

            Assert.Single(scheduler.GetJobs());
            Assert.Equal("Radio Beograd 1", job.StationName);

            using var reloaded = new ScheduledRecordingService(paths, recorder, log);
            Assert.Single(reloaded.GetJobs());
            Assert.True(reloaded.RemoveSchedule(job.Id));
            Assert.Empty(reloaded.GetJobs());
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void RadioNetworkService_MatchesKnownNetworksAccurately()
    {
        var aktual = RadioNetworkService.KnownNetworks.First(n => n.Id == "radio-aktual");
        Assert.True(RadioNetworkService.MatchesNetwork(
            new RadioStation { Name = "Radio Aktual Dalmacija", Country = "Slovenia" }, aktual));
        Assert.False(RadioNetworkService.MatchesNetwork(
            new RadioStation { Name = "Radio Beograd 1", Country = "Serbia" }, aktual));
    }

    [Fact]
    public void AppSettings_DefaultLanguageIsEnglish()
    {
        var s = new AppSettings();
        Assert.Equal("en", s.LanguageCode);
        s.LanguageCode = "";
        s.EnsureValidDefaults();
        Assert.Equal("en", s.LanguageCode);
    }
}
