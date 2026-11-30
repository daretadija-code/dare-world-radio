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

        foreach (var exYu in CountryLocalizationService.ExYuCountryCodes)
        {
            var res = await db.QueryStationsAsync(new StationQuery { CountryCode = exYu, PageSize = 1000 });
            Assert.True(res.TotalCount > 0, $"Expected stations for Ex-Yu country {exYu}");
        }
        var serbiaRes = await db.QueryStationsAsync(new StationQuery { CountryCode = "RS", PageSize = 1000 });
        Assert.True(serbiaRes.TotalCount > 100, $"Expected > 100 Serbian stations (no 100-cap), got {serbiaRes.TotalCount}");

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

        var playedSuccessfully = false;
        foreach (var candidate in topStations.Items.Take(8))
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
                    playedSuccessfully = true;

                    // Test Pause, Resume, Volume, Mute, Stop
                    await player.PauseOrResumeAsync();
                    Assert.Equal(PlaybackStatus.Paused, player.Status);

                    player.SetVolume(40);
                    Assert.Equal(40, player.Volume);

                    player.ToggleMute();
                    Assert.True(player.IsMuted);

                    await player.StopAsync();
                    Assert.Equal(PlaybackStatus.Stopped, player.Status);
                    break;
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

        Assert.True(playedSuccessfully, "LibVLCSharp should successfully stream and play at least one top global radio station.");
    }
}
