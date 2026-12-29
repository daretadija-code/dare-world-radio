// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version400Tests
{
    private static string GetRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "version.json")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Version400_MetadataAndHistoryParity()
    {
        var root = GetRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.6.6", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.6.6.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40606, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.6.6", vDoc.RootElement.GetProperty("releaseTag").GetString());

        using var hDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "version-history.json")));
        Assert.Equal("4.6.6", hDoc.RootElement.GetProperty("latestVersion").GetString());
        Assert.Equal("4.6.6", hDoc.RootElement.GetProperty("releases")[0].GetProperty("version").GetString());
    }

    [Fact]
    public void RecordingAutomationService_WishlistExcludeSingleSongAndM3u_WorkCorrectly()
    {
        var settings = new AppSettings
        {
            RecordingWishlistEnabled = true,
            RecordingWishlistKeywords = ["Toma Zdravković", "Šaban"],
            RecordingExcludeKeywords = ["Reklame", "Commercial", "Jingle"]
        };

        // 1. Wishlist match triggers auto-record when idle
        var d1 = RecordingAutomationService.EvaluateTrackChange(
            "Toma Zdravkovic - Kafana je moja sudbina", "", settings,
            isRecording: false, RecordingMode.SingleFile, startedByWishlist: false);
        Assert.Equal(TrackRecordingDecision.StartWishlistRecording, d1);

        // 2. Excluded track never triggers wishlist
        var d2 = RecordingAutomationService.EvaluateTrackChange(
            "Reklame - Toma Zdravkovic najava", "", settings,
            isRecording: false, RecordingMode.SingleFile, startedByWishlist: false);
        Assert.Equal(TrackRecordingDecision.None, d2);

        // 3. Single song mode auto-stops on track change
        var d3 = RecordingAutomationService.EvaluateTrackChange(
            "Next Artist - Next Song", "First Artist - First Song", settings,
            isRecording: true, RecordingMode.SingleSong, startedByWishlist: false);
        Assert.Equal(TrackRecordingDecision.StopSingleSongRecording, d3);

        // 4. Split-by-track skips excluded commercials
        var d4 = RecordingAutomationService.EvaluateTrackChange(
            "Radio Jingle Promo", "Previous Song", settings,
            isRecording: true, RecordingMode.SplitByTrack, startedByWishlist: false);
        Assert.Equal(TrackRecordingDecision.SkipExcludedTrack, d4);

        // 5. Per-station folder & M3U playlist generation
        var tmp = Path.Combine(Path.GetTempPath(), "DWR_V400_Test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var stationDir = RecordingAutomationService.ResolveStationRecordingDirectory(tmp, "Radio: Beograd 1 / Live?", true);
            Assert.True(Directory.Exists(stationDir));
            var fakeMp3 = Path.Combine(stationDir, "test_track.mp3");
            File.WriteAllBytes(fakeMp3, [0x49, 0x44, 0x33, 0x03]);
            var plPath = RecordingAutomationService.AppendToPlaylist(stationDir, fakeMp3, "Test Track");
            Assert.True(File.Exists(plPath));
            var plText = File.ReadAllText(plPath);
            Assert.Contains("#EXTM3U", plText);
            Assert.Contains("test_track.mp3", plText);

            var (genPath, count) = RecordingAutomationService.GeneratePlaylistFromFolder(stationDir);
            Assert.Equal(1, count);
            Assert.True(File.Exists(genPath));
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        }
    }

    [Fact]
    public void AudioBoost_PowerConfirmation_And_AllTapinRadioShortcuts_AreConfigured()
    {
        // Volume booster scaling (4.6.5: perceptual LibVLC mmdevice curve with clip-safe boost ceiling <= 115)
        var v80Off = RadioPlayerService.ComputeEffectiveBoostedVolume(80, VolumeBoostLevel.Off);
        var v80Low = RadioPlayerService.ComputeEffectiveBoostedVolume(80, VolumeBoostLevel.Low);
        var v80Med = RadioPlayerService.ComputeEffectiveBoostedVolume(80, VolumeBoostLevel.Medium);
        var v80High = RadioPlayerService.ComputeEffectiveBoostedVolume(80, VolumeBoostLevel.High);
        var v100High = RadioPlayerService.ComputeEffectiveBoostedVolume(100, VolumeBoostLevel.High);
        Assert.InRange(v80Off, 85, 95);
        Assert.True(v80Low > v80Off);
        Assert.True(v80Med > v80Low);
        Assert.True(v80High > v80Med);
        Assert.InRange(v100High, 110, RadioPlayerService.MaxClipSafeBoostedLibVlcVolume);

        // Power actions always require confirmation
        Assert.True(PowerAndEndActionService.RequiresUserConfirmation(TimerEndAction.ShutdownComputer));
        Assert.True(PowerAndEndActionService.RequiresUserConfirmation(TimerEndAction.SleepComputer));
        Assert.False(PowerAndEndActionService.RequiresUserConfirmation(TimerEndAction.StopRecording));

        // Default TapinRadio shortcuts present
        var shortcuts = AppSettings.CreateDefaultShortcuts();
        Assert.Equal("F2", shortcuts[ShortcutActionNames.QuickPlayStop]);
        Assert.Equal("F3", shortcuts[ShortcutActionNames.QuickRecord]);
        Assert.Equal("F4", shortcuts[ShortcutActionNames.RecordSingleSong]);
        Assert.Equal("Shift+F5", shortcuts[ShortcutActionNames.QuickAddFavorite]);
        Assert.Equal("Ctrl+Shift+A", shortcuts[ShortcutActionNames.ToggleAutoVolume]);
        Assert.Equal("F11", shortcuts[ShortcutActionNames.AnnounceNowPlaying]);
        Assert.Equal("Shift+F11", shortcuts[ShortcutActionNames.AnnounceStreamInfo]);
        Assert.Equal("F12", shortcuts[ShortcutActionNames.ToggleCompactWindow]);
        Assert.Equal("Ctrl+Shift+P", shortcuts[ShortcutActionNames.OpenPreferences]);
        Assert.Equal("Ctrl+Shift+Q", shortcuts[ShortcutActionNames.OpenScheduledRecordings]);

        // Scheduled recording recurrence advances cleanly
        var job = new ScheduledRecordingJob
        {
            StationName = "Test",
            StartLocal = new DateTime(2026, 12, 21, 10, 0, 0),
            EndLocal = new DateTime(2026, 12, 21, 11, 0, 0),
            Recurrence = ScheduleRecurrence.Daily
        };
        Assert.True(job.TryAdvanceRecurrence());
        Assert.Equal(new DateTime(2026, 12, 22, 10, 0, 0), job.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 22, 11, 0, 0), job.EndLocal);
    }
}
