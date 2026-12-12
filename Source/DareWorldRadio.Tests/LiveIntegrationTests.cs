// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class LiveIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public LiveIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_LiveTest_" + Guid.NewGuid().ToString("N"));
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
    public async Task Live_RadioBrowserApi_And_LibVlcPlayback_WorkEndToEnd()
    {
        if (Environment.GetEnvironmentVariable("DWR_LIVE_TEST") != "1")
        {
            // Skipped during offline sandbox builds; executed explicitly during live verification.
            return;
        }

        using var api = new RadioBrowserApiService(_log);
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        // 1. Discover live Radio Browser server & fetch full country list
        var server = await api.ResolveActiveServerAsync();
        Assert.StartsWith("https://", server);

        var apiCountries = await api.FetchCountriesAsync();
        Assert.True(apiCountries.Count >= 100, $"Expected >= 100 countries from API, got {apiCountries.Count}");

        // 2. Fetch full live catalog from Radio Browser API
        var progressCount = 0;
        var stations = await api.FetchAllStationsAsync(new Progress<SyncProgress>(p => progressCount = p.DownloadedCount));
        Assert.True(stations.Count >= 10000, $"Expected large global catalog (>= 10,000 stations), got {stations.Count}");
        Assert.True(progressCount >= 10000);

        // 3. Persist into SQLite and verify global distribution & all 6 Ex-Yu countries
        var (upserted, _) = await db.SyncRadioBrowserStationsAsync(stations);
        Assert.Equal(stations.Count, upserted);

        var stats = await db.GetStatsAsync();
        Assert.True(stats.TotalCountries >= 100, $"Expected >= 100 countries, got {stats.TotalCountries}");
        Assert.True(stats.TotalCities >= 100, $"Expected >= 100 cities/regions, got {stats.TotalCities}");

        foreach (var priorityCode in CountryLocalizationService.PriorityWorldCountryCodes)
        {
            var res = await db.QueryStationsAsync(new StationQuery { CountryCode = priorityCode, PageSize = 1000 });
            Assert.True(res.TotalCount > 0, $"Expected active stations for priority country {priorityCode}");
        }
        var serbiaRes = await db.QueryStationsAsync(new StationQuery { CountryCode = "RS", PageSize = 1000 });
        Assert.True(serbiaRes.TotalCount > 100, $"Expected > 100 Serbian stations (no 100-cap), got {serbiaRes.TotalCount}");

        // Verify all 6 station categories are populated
        var catCounts = await db.GetCategoryCountsAsync(onlyWorking: true);
        Assert.Equal(6, catCounts.Count);
        Assert.All(catCounts, c => Assert.True(c.Count > 0, $"Category {c.Key} should have active stations."));

        // Verify incremental new-station fetch works live
        var newlyUpdated = await api.FetchNewStationsAsync(limit: 200);
        Assert.NotEmpty(newlyUpdated);

        // Verify Radio Beograd voice lookup works on live catalog
        var radioBeograd = await db.FindBestStationByVoiceQueryAsync("Radio Beograd");
        Assert.NotNull(radioBeograd);

        var continents = await db.GetContinentCountsAsync();
        Assert.All(continents, c => Assert.True(c.Count > 0, $"Continent {c.Key} should have stations."));

        // 4. Test real LibVLCSharp playback on top popular MP3/AAC streams
        var settings = new SettingsService(_paths, _log);
        using var player = new RadioPlayerService(_log, db, settings);
        await player.InitializeAsync();
        Assert.True(player.IsEngineReady);

        var topStations = await db.QueryStationsAsync(new StationQuery
        {
            SortBy = StationSortBy.Listeners,
            Page = 1,
            PageSize = 20
        });

        var playedCount = 0;
        foreach (var candidate in topStations.Items.Take(12))
        {
            var playingTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Handler(object? s, PlaybackStateChangedEventArgs args)
            {
                if (args.Status == PlaybackStatus.Playing) playingTcs.TrySetResult(true);
                else if (args.Status == PlaybackStatus.Error) playingTcs.TrySetResult(false);
            }

            player.StateChanged += Handler;
            try
            {
                player.SetVolume(0); // Silent during automated verification
                await player.PlayStationAsync(candidate);
                var completed = await Task.WhenAny(playingTcs.Task, Task.Delay(TimeSpan.FromSeconds(10)));
                if (completed == playingTcs.Task && await playingTcs.Task)
                {
                    playedCount++;

                    if (playedCount == 1)
                    {
                        // Test Pause, Resume, Volume, Mute, Stop
                        await player.PauseOrResumeAsync();
                        Assert.Equal(PlaybackStatus.Paused, player.Status);

                        await player.PauseOrResumeAsync();
                        await Task.Delay(600);
                        Assert.True(player.Status is PlaybackStatus.Playing or PlaybackStatus.Connecting or PlaybackStatus.Buffering);

                        player.SetVolume(40);
                        Assert.Equal(40, player.Volume);

                        player.ToggleMute();
                        Assert.True(player.IsMuted);
                    }

                    await player.StopAsync();
                    Assert.Equal(PlaybackStatus.Stopped, player.Status);

                    if (playedCount >= 3) break;
                }
                else
                {
                    await player.StopAsync();
                }
            }
            finally
            {
                player.StateChanged -= Handler;
            }
        }

        Assert.True(playedCount >= 3, $"LibVLCSharp should successfully play at least 3 different radio stations, played {playedCount}.");

        // 5. Verify unavailable stream reports Error cleanly instead of hanging
        settings.Current.AutoReconnect = false;
        var errTcs = new TaskCompletionSource<PlaybackStateChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        void ErrHandler(object? s, PlaybackStateChangedEventArgs args)
        {
            if (args.Status == PlaybackStatus.Error) errTcs.TrySetResult(args);
        }
        player.StateChanged += ErrHandler;
        try
        {
            await player.PlayStationAsync(new RadioStation
            {
                StationUuid = "dead-stream-test",
                Name = "Unavailable Test Station",
                Url = "http://127.0.0.1:1/nonexistent.mp3",
                UrlResolved = "http://127.0.0.1:1/nonexistent.mp3"
            });
            var done = await Task.WhenAny(errTcs.Task, Task.Delay(TimeSpan.FromSeconds(12)));
            Assert.Equal(errTcs.Task, done);
            var errArgs = await errTcs.Task;
            Assert.Equal(PlaybackStatus.Error, errArgs.Status);
        }
        finally
        {
            player.StateChanged -= ErrHandler;
            await player.StopAsync();
        }
    }

    [Fact]
    public async Task Live_Recording_Mp3_AviRejection_DuplicateBlock_StreamDrop_And_GitHubUpdateCheck_Work()
    {
        if (Environment.GetEnvironmentVariable("DWR_LIVE_TEST") != "1")
        {
            return;
        }

        // 1. Live GitHub Releases auto-update API check against official repo
        using var updater = new UpdateService(_paths, _log);
        var checkResult = await updater.CheckForUpdatesAsync();
        Assert.True(checkResult.Success, $"GitHub update check failed: {checkResult.ErrorKey} {checkResult.ErrorDetail}");
        Assert.NotNull(checkResult.LatestRelease);
        Assert.True(UpdateService.IsTrustedOfficialDownloadUrl(checkResult.LatestRelease!.PackageDownloadUrl));

        // 2. Discover a working live radio station from Radio Browser
        using var api = new RadioBrowserApiService(_log);
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        var settings = new SettingsService(_paths, _log);
        using var player = new RadioPlayerService(_log, db, settings);
        using var recorder = new RecordingService(_paths, settings, _log);

        var stations = await api.FetchStationsByCountryAsync("RS");
        var candidates = stations
            .Where(s => RadioBrowserApiService.IsValidStreamUrl(s.EffectiveStreamUrl) && !s.IsHls)
            .OrderByDescending(s => s.Votes)
            .Take(12)
            .ToList();
        Assert.NotEmpty(candidates);

        RadioStation? workingStation = null;
        string? recordedMp3Path = null;

        foreach (var st in candidates)
        {
            // 3. Test AVI rejection on audio-only internet radio stream
            var aviRes = await recorder.StartRecordingAsync(st, RecordingFormat.Avi, 192);
            if (!aviRes.Success && aviRes.ErrorKey == "Rec_Err_AviNoVideo")
            {
                // Confirmed: AVI properly refused for audio-only radio stream!
            }
            else if (aviRes.Success)
            {
                await recorder.StopRecordingAsync();
                continue;
            }

            // 4. Test real MP3 recording (192 kbps) independently of playback
            var mp3Res = await recorder.StartRecordingAsync(st, RecordingFormat.Mp3, 192);
            if (!mp3Res.Success) continue;

            // 5. Verify duplicate concurrent recording of same station is blocked
            var dupRes = await recorder.StartRecordingAsync(st, RecordingFormat.Mp3, 192);
            Assert.False(dupRes.Success);
            Assert.Equal("Rec_Err_AlreadyRecordingSameStation", dupRes.ErrorKey);

            // Record for 5 seconds so encoder writes substantial MP3 frames
            await Task.Delay(TimeSpan.FromSeconds(5));
            var stopRes = await recorder.StopRecordingAsync();
            if (stopRes.FileSaved && stopRes.FileSizeBytes > 5000)
            {
                workingStation = st;
                recordedMp3Path = stopRes.FilePath;
                break;
            }
        }

        Assert.NotNull(workingStation);
        Assert.NotNull(recordedMp3Path);
        Assert.True(File.Exists(recordedMp3Path!));
        Assert.True(new FileInfo(recordedMp3Path!).Length > 5000);

        // 6. Verify recorded MP3 appears in Recordings list and plays back locally
        var listed = recorder.ListRecordings();
        Assert.Contains(listed, r => r.FilePath.Equals(recordedMp3Path, StringComparison.OrdinalIgnoreCase));

        player.SetVolume(0);
        await player.PlayLocalFileAsync(recordedMp3Path!, "Recorded Test");
        await Task.Delay(1200);
        await player.StopAsync();

        // 7. Test 320 kbps MP3 recording on the same working station
        var res320 = await recorder.StartRecordingAsync(workingStation!, RecordingFormat.Mp3, 320, "Test320");
        Assert.True(res320.Success, $"320 kbps recording failed: {res320.ErrorKey}");
        await Task.Delay(TimeSpan.FromSeconds(4));
        var stop320 = await recorder.StopRecordingAsync();
        Assert.True(stop320.FileSaved && stop320.FileSizeBytes > 5000, $"Expected saved 320kbps MP3, got {stop320.FileSizeBytes} bytes");

        // 8. Test stream drop mid-recording using a local HTTP listener streaming the recorded MP3 then closing abruptly
        var listener = new System.Net.HttpListener();
        var port = 49152 + Random.Shared.Next(1000, 10000);
        var url = $"http://127.0.0.1:{port}/drop.mp3";
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();

        var mp3Bytes = await File.ReadAllBytesAsync(recordedMp3Path!);
        var serverTask = Task.Run(async () =>
        {
            try
            {
                var ctx = await listener.GetContextAsync();
                ctx.Response.ContentType = "audio/mpeg";
                ctx.Response.SendChunked = true;
                // Stream audio data in chunks then abruptly end broadcast & take server offline
                for (var i = 0; i < 4; i++)
                {
                    await ctx.Response.OutputStream.WriteAsync(mp3Bytes);
                    await ctx.Response.OutputStream.FlushAsync();
                    await Task.Delay(350);
                }
                ctx.Response.OutputStream.Close();
                ctx.Response.Close();
                listener.Stop();
            }
            catch { }
        });

        var interruptedTcs = new TaskCompletionSource<RecordingStateChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnRecState(object? s, RecordingStateChangedEventArgs args)
        {
            if (args.Status is RecordingStatus.Interrupted or RecordingStatus.Error or RecordingStatus.Completed)
                interruptedTcs.TrySetResult(args);
        }

        recorder.StateChanged += OnRecState;
        try
        {
            var dropStation = new RadioStation
            {
                StationUuid = "drop-test-1",
                Name = "Drop Test Station",
                Url = url,
                UrlResolved = url
            };
            var dropStart = await recorder.StartRecordingAsync(dropStation, RecordingFormat.Mp3, 128, "DropTest");
            Assert.True(dropStart.Success);

            var done = await Task.WhenAny(interruptedTcs.Task, Task.Delay(TimeSpan.FromSeconds(12)));
            Assert.Equal(interruptedTcs.Task, done);
            var endArgs = await interruptedTcs.Task;
            Assert.Equal(RecordingStatus.Interrupted, endArgs.Status);
            Assert.True(File.Exists(endArgs.FilePath) && new FileInfo(endArgs.FilePath).Length > 1000,
                "Recording should be safely preserved when the radio stream drops mid-broadcast.");
        }
        finally
        {
            recorder.StateChanged -= OnRecState;
            try { listener.Stop(); listener.Close(); } catch { }
            await serverTask;
        }
    }
}
