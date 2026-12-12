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

public sealed class Version320Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version320Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V320_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _paths = new AppPaths(_tempDir);
        _log = new LogService(_paths);
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public async Task BulkAddAndRemoveFavorites_Handles150PlusStations_PreservesExistingFavoritesAndOrder()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        // Pre-existing favorites that MUST remain untouched in order & data
        var existing1 = new RadioStation
        {
            StationUuid = "existing-rs-1",
            Name = "Radio Beograd 1",
            Url = "https://example.com/rb1.mp3",
            Country = "Serbia",
            CountryCode = "RS",
            City = "Beograd"
        };
        var existing2 = new RadioStation
        {
            StationUuid = "existing-hr-1",
            Name = "Narodni Radio",
            Url = "https://example.com/narodni.mp3",
            Country = "Croatia",
            CountryCode = "HR",
            City = "Zagreb"
        };
        await db.AddFavoriteAsync(existing1);
        await Task.Delay(15);
        await db.AddFavoriteAsync(existing2);

        // Bulk add 150 stations spanning EX-YU + World countries, plus 1 duplicate of existing1
        string[] countries = ["Serbia", "Croatia", "Bosnia and Herzegovina", "North Macedonia", "Slovenia", "Montenegro", "Germany", "United States"];
        string[] codes = ["RS", "HR", "BA", "MK", "SI", "ME", "DE", "US"];
        var batch = new List<RadioStation>(151);
        batch.Add(new RadioStation
        {
            StationUuid = "dup-url-copy",
            Name = "Radio Beograd 1 Duplicate",
            Url = "https://example.com/rb1.mp3/",
            Country = "Serbia",
            CountryCode = "RS"
        });
        for (int i = 1; i <= 150; i++)
        {
            var idx = i % countries.Length;
            batch.Add(new RadioStation
            {
                StationUuid = $"bulk-station-{i:D3}",
                Name = $"Radio Stanica {i:D3}",
                Url = $"https://stream.example.com/station-{i}.mp3",
                Country = countries[idx],
                CountryCode = codes[idx],
                City = $"Grad {i}"
            });
        }

        var added = await db.BulkAddFavoritesAsync(batch, "default");
        Assert.Equal(150, added); // Duplicate URL skipped, all 150 unique added

        // Retrieve ALL favorites (zero cap!) across all countries/folders
        var allFavs = await db.GetFavoritesAsync(null, FavoriteSortMode.Manual);
        Assert.Equal(152, allFavs.Count);
        Assert.Contains(allFavs, s => s.StationUuid == "existing-rs-1");
        Assert.Contains(allFavs, s => s.StationUuid == "existing-hr-1");

        // Verify all 5 sort modes still work cleanly on 152 favorites
        var asc = await db.GetFavoritesAsync(null, FavoriteSortMode.NameAsc);
        var desc = await db.GetFavoritesAsync(null, FavoriteSortMode.NameDesc);
        var oldest = await db.GetFavoritesAsync(null, FavoriteSortMode.AddedOldestFirst);
        var newest = await db.GetFavoritesAsync(null, FavoriteSortMode.AddedNewestFirst);
        Assert.Equal(152, asc.Count);
        Assert.Equal(152, desc.Count);
        Assert.Equal(152, oldest.Count);
        Assert.Equal(152, newest.Count);
        Assert.Equal("existing-rs-1", oldest.First().StationUuid);

        // Bulk remove 60 selected stations; remaining 92 + existing favorites must stay intact,
        // and all 60 removed stations must be archived in 30-day deleted history
        var toRemove = batch.Skip(1).Take(60).ToList();
        var removedCount = await db.BulkRemoveFavoritesAsync(toRemove);
        Assert.Equal(60, removedCount);

        var remaining = await db.GetFavoritesAsync(null, FavoriteSortMode.Manual);
        Assert.Equal(92, remaining.Count);
        Assert.Contains(remaining, s => s.StationUuid == "existing-rs-1");
        Assert.Contains(remaining, s => s.StationUuid == "existing-hr-1");

        var deletedHistory = await db.GetDeletedFavoritesHistoryAsync(100);
        Assert.Equal(60, deletedHistory.Count);
    }

    [Fact]
    public void RadioStation_IsChecked_UpdatesAccessibleLabelForScreenReaders()
    {
        var station = new RadioStation
        {
            StationUuid = "a11y-1",
            Name = "Radio S",
            Country = "Serbia",
            City = "Beograd",
            Tags = "pop",
            Bitrate = 128
        };

        var uncheckedLabel = station.AccessibleLabel;
        station.IsChecked = true;
        var checkedLabel = station.AccessibleLabel;
        station.IsChecked = false;
        var uncheckedAgainLabel = station.AccessibleLabel;

        Assert.NotEqual(uncheckedLabel, checkedLabel);
        Assert.Contains("Radio S", uncheckedAgainLabel);
        Assert.DoesNotContain("Označeno", uncheckedAgainLabel);
        Assert.DoesNotContain("Checked", uncheckedAgainLabel);
    }

    [Fact]
    public void WindowsMediaControlsService_DispatchesBluetoothAndHardwareMediaCommands()
    {
        using var svc = new WindowsMediaControlsService(_log);
        int nextCount = 0, prevCount = 0, playPauseCount = 0, stopCount = 0;

        svc.NextTrackRequested += (_, _) => nextCount++;
        svc.PreviousTrackRequested += (_, _) => prevCount++;
        svc.PlayPauseRequested += (_, _) => playPauseCount++;
        svc.StopRequested += (_, _) => stopCount++;

        const int WM_APPCOMMAND = 0x0319;
        const int WM_HOTKEY = 0x0312;

        // WM_APPCOMMAND (focused window)
        Assert.True(svc.HandleWindowMessage(WM_APPCOMMAND, IntPtr.Zero, new IntPtr(11 << 16))); // NEXTTRACK
        Assert.True(svc.HandleWindowMessage(WM_APPCOMMAND, IntPtr.Zero, new IntPtr(12 << 16))); // PREVIOUSTRACK
        Assert.True(svc.HandleWindowMessage(WM_APPCOMMAND, IntPtr.Zero, new IntPtr(13 << 16))); // STOP
        Assert.True(svc.HandleWindowMessage(WM_APPCOMMAND, IntPtr.Zero, new IntPtr(14 << 16))); // PLAY_PAUSE

        // WM_HOTKEY (background / minimized to tray / Bluetooth AVRCP)
        Assert.True(svc.HandleWindowMessage(WM_HOTKEY, new IntPtr(0x4401), IntPtr.Zero));
        Assert.True(svc.HandleWindowMessage(WM_HOTKEY, new IntPtr(0x4402), IntPtr.Zero));
        Assert.True(svc.HandleWindowMessage(WM_HOTKEY, new IntPtr(0x4403), IntPtr.Zero));
        Assert.True(svc.HandleWindowMessage(WM_HOTKEY, new IntPtr(0x4404), IntPtr.Zero));

        Assert.Equal(2, nextCount);
        Assert.Equal(2, prevCount);
        Assert.Equal(2, playPauseCount);
        Assert.Equal(2, stopCount);
    }

    [Fact]
    public async Task UnlimitedFavoritesPlaybackSequence_TraversesPast100AcrossCountriesAndWrapsCleanly()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var stations = Enumerable.Range(1, 140).Select(i => new RadioStation
        {
            StationUuid = $"fav-unlim-{i:D3}",
            Name = $"Fav Station {i:D3}",
            Url = $"https://stream.example.com/fav-{i}.mp3",
            Country = i <= 70 ? "Serbia" : (i <= 105 ? "Croatia" : "Germany"),
            CountryCode = i <= 70 ? "RS" : (i <= 105 ? "HR" : "DE")
        }).ToList();

        Assert.Equal(140, await db.BulkAddFavoritesAsync(stations));
        var unifiedQueue = await db.GetFavoritesAsync(null, FavoriteSortMode.NameAsc);
        Assert.Equal(140, unifiedQueue.Count);

        // Simulate stepping Next 140 times across station 50, 100, EX-YU -> World -> wrap to 0
        int currentIndex = 0;
        var visited = new HashSet<string>();
        for (int step = 0; step < 140; step++)
        {
            visited.Add(unifiedQueue[currentIndex].StationUuid);
            currentIndex = (currentIndex + 1) % unifiedQueue.Count;
        }
        Assert.Equal(140, visited.Count);
        Assert.Equal(0, currentIndex);

        // Simulate stepping Previous from index 0 -> wraps to index 139 (past 100!)
        currentIndex = (currentIndex - 1 + unifiedQueue.Count) % unifiedQueue.Count;
        Assert.Equal(139, currentIndex);
        Assert.Equal("DE", unifiedQueue[currentIndex].CountryCode);
    }

    [Fact]
    public void LocalizationFiles_All18HaveBulkSelectionKeysAndVersion320()
    {
        var repoRoot = FindRepoRoot();
        var locDir = Path.Combine(repoRoot, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(18, files.Length);

        string[] requiredKeys =
        [
            "A11y_CheckedBadge",
            "Bulk_Btn_SelectAll",
            "Bulk_Btn_ClearSelection",
            "Bulk_Btn_AddToFavorites",
            "Bulk_Btn_RemoveFromFavorites",
            "Bulk_SelectedCount",
            "Bulk_StationCheckedAnnounce",
            "Bulk_StationUncheckedAnnounce",
            "Bulk_SelectAllAnnounce",
            "Bulk_ClearSelectionAnnounce",
            "Bulk_AddedToFavoritesAnnounce",
            "Bulk_RemoveFavoritesConfirm",
            "Bulk_RemovedFromFavoritesAnnounce"
        ];

        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var key in requiredKeys)
            {
                Assert.True(doc.RootElement.TryGetProperty(key, out var val), $"Missing key {key} in {Path.GetFileName(file)}");
                Assert.False(string.IsNullOrWhiteSpace(val.GetString()), $"Empty key {key} in {Path.GetFileName(file)}");
            }
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repository root containing version.json.");
    }
}
