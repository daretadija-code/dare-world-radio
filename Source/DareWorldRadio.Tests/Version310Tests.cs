// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version310Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version310Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V310_" + Guid.NewGuid().ToString("N"));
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
    public void EqualizerPresets_HasAll18RequiredPresets_With10BandsEach()
    {
        Assert.Equal(18, EqualizerPresets.BuiltIn.Count);
        Assert.Equal(10, EqualizerPresets.BandCount);
        Assert.Equal(10, EqualizerPresets.BandLabels.Length);
        Assert.Equal("31 Hz", EqualizerPresets.BandLabels[0]);
        Assert.Equal("16 kHz", EqualizerPresets.BandLabels[9]);

        string[] expectedNames =
        [
            "Normal", "Pop", "Rock", "Jazz", "Classical", "Dance",
            "Electronic", "Hip-Hop", "Bass Boost", "Deep Bass", "Vocal",
            "Treble Boost", "Acoustic", "Podcast", "Speech", "Radio",
            "Soft", "Loudness"
        ];
        foreach (var name in expectedNames)
        {
            var preset = EqualizerPresets.FindBuiltIn(name);
            Assert.NotNull(preset);
            Assert.Equal(name, preset!.Name);
            Assert.Equal(10, preset.BandsDb.Length);
        }
    }

    [Fact]
    public void EqualizerSettings_ComputesEffective10Bands_WithToneAndEffects_AndClamps()
    {
        var eq = new EqualizerSettings
        {
            Enabled = true,
            PreampDb = 2.0f,
            BassDb = 3.0f,
            MidDb = -1.0f,
            TrebleDb = 2.0f,
            BassBoostEnabled = true,
            BassBoostStrength = 100,
            LoudnessEnabled = true,
            LoudnessStrength = 50
        };
        eq.ApplyBuiltInPreset(EqualizerPresets.FindBuiltIn("Rock")!);
        eq.PreampDb = 2.0f;
        eq.BassDb = 3.0f;

        var effective = eq.ComputeEffective10Bands();
        Assert.Equal(10, effective.Length);
        foreach (var db in effective)
        {
            Assert.InRange(db, -18f, 18f);
        }
        Assert.True(effective[0] > 4f);
        Assert.True(eq.ComputeEffectivePreampDb() > 2.0f);
    }

    [Fact]
    public void EqualizerSettings_SupportsMultipleNamedCustomProfiles_AndPersistsInSettingsService()
    {
        var svc = new SettingsService(_paths, _log);

        var eq = svc.Current.Equalizer;
        eq.Enabled = true;
        eq.PreampDb = 1.5f;
        eq.BandsDb = [4f, 3f, 2f, 0f, -1f, 0f, 1f, 2f, 3f, 2f];
        eq.BassBoostEnabled = true;
        eq.BassBoostStrength = 70;
        eq.Balance = -25;
        eq.OutputMode = AudioOutputMode.Mono;
        eq.CustomProfiles.Add(eq.ToCustomProfile("Moj radio"));

        eq.ApplyBuiltInPreset(EqualizerPresets.FindBuiltIn("Speech")!);
        eq.CustomProfiles.Add(eq.ToCustomProfile("Čist govor"));
        eq.ActivePresetName = "Čist govor";
        eq.IsCustomProfile = true;

        svc.Current.FavoriteSortMode = FavoriteSortMode.NameAsc;
        svc.Save(svc.Current);

        var reloaded = new SettingsService(_paths, _log);
        Assert.Equal(FavoriteSortMode.NameAsc, reloaded.Current.FavoriteSortMode);
        Assert.Equal(2, reloaded.Current.Equalizer.CustomProfiles.Count);
        Assert.True(reloaded.Current.Equalizer.IsCustomProfile);
        Assert.Equal("Čist govor", reloaded.Current.Equalizer.ActivePresetName);

        var myRadio = reloaded.Current.Equalizer.CustomProfiles.First(p => p.Name == "Moj radio");
        Assert.Equal(4.0f, myRadio.BandsDb[0]);
        Assert.Equal(-25, myRadio.Balance);
        Assert.Equal(AudioOutputMode.Mono, myRadio.OutputMode);
    }

    [Fact]
    public async Task Favorites_SupportsAll5SortModes_AndClearAllWith30DayArchive()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        var s1 = new RadioStation { StationUuid = "fav-1", Name = "Čačak Radio", Url = "https://example.com/1.mp3", Country = "Serbia", CountryCode = "RS" };
        var s2 = new RadioStation { StationUuid = "fav-2", Name = "Beograd 202", Url = "https://example.com/2.mp3", Country = "Serbia", CountryCode = "RS" };
        var s3 = new RadioStation { StationUuid = "fav-3", Name = "Šabac FM", Url = "https://example.com/3.mp3", Country = "Serbia", CountryCode = "RS" };

        await db.AddFavoriteAsync(s1);
        await Task.Delay(25);
        await db.AddFavoriteAsync(s2);
        await Task.Delay(25);
        await db.AddFavoriteAsync(s3);

        // 1. NameAsc (true Serbian A-Š: Beograd < Čačak < Šabac)
        var asc = await db.GetFavoritesAsync(null, FavoriteSortMode.NameAsc);
        Assert.Equal(["Beograd 202", "Čačak Radio", "Šabac FM"], asc.Select(x => x.Name).ToArray());

        // 2. NameDesc (true Serbian Š-A: Šabac > Čačak > Beograd)
        var desc = await db.GetFavoritesAsync(null, FavoriteSortMode.NameDesc);
        Assert.Equal(["Šabac FM", "Čačak Radio", "Beograd 202"], desc.Select(x => x.Name).ToArray());

        // 3. AddedOldestFirst
        var oldest = await db.GetFavoritesAsync(null, FavoriteSortMode.AddedOldestFirst);
        Assert.Equal(["Čačak Radio", "Beograd 202", "Šabac FM"], oldest.Select(x => x.Name).ToArray());

        // 4. AddedNewestFirst
        var newest = await db.GetFavoritesAsync(null, FavoriteSortMode.AddedNewestFirst);
        Assert.Equal(["Šabac FM", "Beograd 202", "Čačak Radio"], newest.Select(x => x.Name).ToArray());

        // 5. Manual order
        await db.ReorderFavoritesAsync(["fav-2", "fav-3", "fav-1"]);
        var manual = await db.GetFavoritesAsync(null, FavoriteSortMode.Manual);
        Assert.Equal(["Beograd 202", "Šabac FM", "Čačak Radio"], manual.Select(x => x.Name).ToArray());

        // Clear all favorites archives them into 30-day deleted history
        var removed = await db.ClearAllFavoritesAsync();
        Assert.Equal(3, removed);
        Assert.Empty(await db.GetFavoritesAsync(null, FavoriteSortMode.Manual));

        var deletedHistory = await db.GetDeletedFavoritesHistoryAsync(10);
        Assert.Equal(3, deletedHistory.Count);
    }

    [Fact]
    public async Task SmartSearch_MatchesWithAndWithoutDiacritics_IncludingD_Dj_Đ()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        await db.SyncRadioBrowserStationsAsync(
        [
            new RadioStation
            {
                StationUuid = "sr-balasevic",
                Name = "Radio Đorđe Balašević",
                Url = "https://example.com/balasevic.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                City = "Novi Sad",
                Tags = "pop,ex-yu",
                LastCheckOk = true
            },
            new RadioStation
            {
                StationUuid = "sr-cacak",
                Name = "Radio Čačak Šumadija",
                Url = "https://example.com/cacak.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                City = "Čačak",
                Tags = "folk,narodna",
                LastCheckOk = true
            }
        ]);

        var resPlainD = await db.QueryStationsAsync(new StationQuery { SearchText = "dorde", OnlyWorking = false });
        Assert.Contains(resPlainD.Items, s => s.StationUuid == "sr-balasevic");

        var resDj = await db.QueryStationsAsync(new StationQuery { SearchText = "djordje", OnlyWorking = false });
        Assert.Contains(resDj.Items, s => s.StationUuid == "sr-balasevic");

        var resCyr = await db.QueryStationsAsync(new StationQuery { SearchText = "ђорђе", OnlyWorking = false });
        Assert.Contains(resCyr.Items, s => s.StationUuid == "sr-balasevic");

        var resCacak = await db.QueryStationsAsync(new StationQuery { SearchText = "cacak sumadija", OnlyWorking = false });
        Assert.Contains(resCacak.Items, s => s.StationUuid == "sr-cacak");
    }
}
