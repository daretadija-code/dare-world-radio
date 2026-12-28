// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using NAudio.CoreAudioApi;
using Xunit;
using Xunit.Abstractions;

namespace DareWorldRadio.Tests;

public sealed class Version465Tests
{
    private readonly ITestOutputHelper _output;

    public Version465Tests(ITestOutputHelper output)
    {
        _output = output;
    }
    [Fact]
    public void LibVlcVolumeMapping_CompensatesCubicAttenuation_WithoutDigitalClipping()
    {
        // 0% -> exact silence
        Assert.Equal(0, RadioPlayerService.MapUiVolumeToLibVlcVolume(0));
        Assert.Equal(0.0, RadioPlayerService.EstimateLibVlcLinearGain(0), 6);

        // 30% -> quiet, clearly audible (-15 dB range instead of old -31.4 dB whisper)
        var vlc30 = RadioPlayerService.MapUiVolumeToLibVlcVolume(30);
        var gain30 = RadioPlayerService.EstimateLibVlcLinearGain(vlc30);
        Assert.InRange(vlc30, 52, 60);
        Assert.InRange(gain30, 0.14, 0.22);

        // 50% -> comfortable medium (-8.6 dB range instead of old -18.1 dB)
        var vlc50 = RadioPlayerService.MapUiVolumeToLibVlcVolume(50);
        var gain50 = RadioPlayerService.EstimateLibVlcLinearGain(vlc50);
        Assert.InRange(vlc50, 68, 76);
        Assert.InRange(gain50, 0.32, 0.44);

        // 70% -> normal, full, clear volume (-4.5 dB range vs old quiet -9.3 dB / 0.343)
        var vlc70 = RadioPlayerService.MapUiVolumeToLibVlcVolume(70);
        var gain70 = RadioPlayerService.EstimateLibVlcLinearGain(vlc70);
        Assert.InRange(vlc70, 82, 88);
        Assert.InRange(gain70, 0.54, 0.68);
        Assert.True(gain70 > 0.343 * 1.6, "70% must deliver substantially stronger output than old cubic 0.343 gain.");

        // 100% -> exact unity gain (1.000 = 0.0 dB): ZERO digital amplification, ZERO clipping/crackling!
        var vlc100 = RadioPlayerService.MapUiVolumeToLibVlcVolume(100, VolumeBoostLevel.Off);
        var gain100 = RadioPlayerService.EstimateLibVlcLinearGain(vlc100);
        Assert.Equal(100, vlc100);
        Assert.Equal(1.0, gain100, 6);
    }

    [Fact]
    public void LibVlcVolumeMapping_IsSmoothAndMonotonicAcrossEntireRange()
    {
        var prev = -1;
        for (var ui = 0; ui <= 100; ui++)
        {
            var mapped = RadioPlayerService.MapUiVolumeToLibVlcVolume(ui, VolumeBoostLevel.Off);
            Assert.InRange(mapped, 0, 100);
            Assert.True(mapped >= prev, $"Volume mapping must be monotonic at UI={ui}: {mapped} < {prev}");
            prev = mapped;
        }

        // Key test steps must be strictly increasing
        var v0 = RadioPlayerService.MapUiVolumeToLibVlcVolume(0);
        var v30 = RadioPlayerService.MapUiVolumeToLibVlcVolume(30);
        var v50 = RadioPlayerService.MapUiVolumeToLibVlcVolume(50);
        var v70 = RadioPlayerService.MapUiVolumeToLibVlcVolume(70);
        var v85 = RadioPlayerService.MapUiVolumeToLibVlcVolume(85);
        var v100 = RadioPlayerService.MapUiVolumeToLibVlcVolume(100);
        Assert.True(v0 < v30 && v30 < v50 && v50 < v70 && v70 < v85 && v85 < v100);
    }

    [Fact]
    public void VolumeBoost_RemainsClipSafeAndNeverExceedsSafeCeiling()
    {
        foreach (var level in Enum.GetValues<VolumeBoostLevel>())
        {
            Assert.Equal(0, RadioPlayerService.MapUiVolumeToLibVlcVolume(0, level));
            var maxVlc = RadioPlayerService.MapUiVolumeToLibVlcVolume(100, level);
            Assert.True(maxVlc <= RadioPlayerService.MaxClipSafeBoostedLibVlcVolume,
                $"Boost level {level} returned {maxVlc}, exceeding clip-safe ceiling {RadioPlayerService.MaxClipSafeBoostedLibVlcVolume}.");
        }
    }

    [Fact]
    public void StartupVolume_DefaultsTo70_AndRespectsRestoreLastVolumeSetting()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_Vol465_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            var db = new DatabaseService(paths, log);

            // Fresh installation defaults to 70%
            Assert.Equal(70, settings.Current.DefaultVolume);
            Assert.Equal(70, settings.Current.LastVolume);

            using (var playerFresh = new RadioPlayerService(log, db, settings))
            {
                Assert.Equal(70, playerFresh.Volume);
            }

            // When RestoreLastVolumeOnStartup is false, player starts at DefaultVolume (not stale LastVolume)
            var custom = settings.Current.Clone();
            custom.DefaultVolume = 70;
            custom.LastVolume = 30;
            custom.RestoreLastVolumeOnStartup = false;
            settings.Save(custom);

            using (var playerDefault = new RadioPlayerService(log, db, settings))
            {
                Assert.Equal(70, playerDefault.Volume);
            }

            // When RestoreLastVolumeOnStartup is true, saved user volume is preserved
            custom.RestoreLastVolumeOnStartup = true;
            settings.Save(custom);
            using (var playerRestored = new RadioPlayerService(log, db, settings))
            {
                Assert.Equal(30, playerRestored.Volume);
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task LiveLibVlc_AppliesCalibratedVolumeAt30_50_70_100_AndPreservesAfterPlaybackStart()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_VlcVol465_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // Generate a tiny 4-second silent/ultra-quiet PCM WAV file so LibVLC opens mmdevice/WASAPI cleanly
            var wavPath = Path.Combine(tempDir, "test_tone.wav");
            WriteTestWavFile(wavPath, seconds: 4);

            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            var db = new DatabaseService(paths, log);

            using var player = new RadioPlayerService(log, db, settings);
            await player.InitializeAsync();
            await player.PlayLocalFileAsync(wavPath, "Volume Test");

            // Wait for LibVLC to enter Playing + complete post-play volume re-assertion
            var deadline = DateTime.UtcNow.AddSeconds(4);
            while (player.Status != PlaybackStatus.Playing && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }
            await Task.Delay(400);

            var hasAudioEndpoint = HasDefaultAudioRenderEndpoint();
            foreach (var (uiVol, expectedVlc) in new[] { (30, 56), (50, 72), (70, 84), (100, 100), (0, 0) })
            {
                player.SetVolume(uiVol);
                await Task.Delay(120);
                var actualVlc = player.AppliedLibVlcVolume;
                var wasapiVol = TryReadProcessWasapiVolume();
                _output.WriteLine($"UI={uiVol,3}% -> LibVLC={actualVlc,3} (expected {expectedVlc,3}), WASAPI={(wasapiVol.HasValue ? $"{wasapiVol.Value:0.000}" : "n/a")}, hasEndpoint={hasAudioEndpoint}");

                Assert.Equal(uiVol, player.Volume);
                Assert.Equal(expectedVlc, RadioPlayerService.MapUiVolumeToLibVlcVolume(uiVol));
                // Headless CI runners (e.g., GitHub Actions windows-latest) have no WASAPI audio endpoint,
                // causing LibVLC mmdevice to report 0 even though calibrated volume was requested.
                if (actualVlc >= 0 && (hasAudioEndpoint || actualVlc > 0 || expectedVlc == 0))
                {
                    Assert.InRange(actualVlc, Math.Max(0, expectedVlc - 1), Math.Min(100, expectedVlc + 1));
                }
            }

            await player.StopAsync();
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    private static bool HasDefaultAudioRenderEndpoint()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return device != null;
        }
        catch
        {
            return false;
        }
    }

    private static float? TryReadProcessWasapiVolume()
    {
        try
        {
            var pid = (uint)Environment.ProcessId;
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var sessions = device.AudioSessionManager.Sessions;
            for (var i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                if (s.GetProcessID == pid)
                {
                    return s.SimpleAudioVolume.Volume;
                }
            }
        }
        catch { }
        return null;
    }

    private static void WriteTestWavFile(string path, int seconds)
    {
        const int sampleRate = 44100;
        const short channels = 2;
        const short bitsPerSample = 16;
        var dataBytes = sampleRate * channels * (bitsPerSample / 8) * seconds;
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(sampleRate * channels * (bitsPerSample / 8));
        bw.Write((short)(channels * (bitsPerSample / 8)));
        bw.Write(bitsPerSample);
        bw.Write("data"u8);
        bw.Write(dataBytes);
        // Very low amplitude (-50 dB) 440 Hz tone so WASAPI opens without blasting speakers during automated tests
        var samples = sampleRate * seconds;
        for (var i = 0; i < samples; i++)
        {
            var val = (short)(Math.Sin(2.0 * Math.PI * 440.0 * i / sampleRate) * 90);
            bw.Write(val);
            bw.Write(val);
        }
    }
}
