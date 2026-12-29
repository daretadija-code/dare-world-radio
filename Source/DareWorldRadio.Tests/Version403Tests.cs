// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.Services.Sources;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version403Tests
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
    public void Version403_Metadata_And_AllNineConnectors_AreRegistered()
    {
        var root = GetRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.6.6", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.6.6.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal("v4.6.6", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Contains(vDoc.RootElement.GetProperty("releasePlatform").GetString(), new[] { "windows", "both", "all" });
        Assert.Equal("4.6.6", LicenseContentProvider.AppVersion);

        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_403_Connectors_" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(overrideDataDirectory: tempDir);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            using var svc = new MultiSourceCatalogService(paths, db, log);

            Assert.Equal(9, svc.Connectors.Count);
            var expectedUrls = new[]
            {
                "https://radioko.com/",
                "https://roulette.streamitter.com/",
                "https://openradio.world/radio/",
                "https://onlineradiobox.com/",
                "https://mytuner-radio.com/",
                "https://www.webradioguide.com/en",
                "https://radaradio.com/",
                "https://balkanradio24.com/",
                "https://www.radiobalkanuzivo.com/"
            };

            for (var i = 0; i < 9; i++)
            {
                Assert.Equal(i + 1, svc.Connectors[i].Descriptor.OrderIndex);
                Assert.Equal(expectedUrls[i], svc.Connectors[i].Descriptor.RequestedUrl);
            }

            // Documentation covers all 9 sources
            var docPath = Path.Combine(root, "Documentation", "MULTI_SOURCE_INTEGRATION_4.0.3.md");
            Assert.True(File.Exists(docPath));
            var docText = File.ReadAllText(docPath);
            foreach (var url in expectedUrls)
            {
                Assert.Contains(url, docText);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task MultiSourceImportTracker_PersistsResumeCheckpoints_And_BackupEnrichmentPreservesPrimary()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_403_Tracker_" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(overrideDataDirectory: tempDir);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            using var svc = new MultiSourceCatalogService(paths, db, log);
            var overview = await svc.GetImportOverviewAsync();
            Assert.Equal(9, overview.Count);

            var rec = overview.First(r => r.SourceId == "radioko");
            rec.State = SourceImportStateKind.Paused;
            rec.ResumeCursor = "12:45";
            rec.AddedCount = 7;
            await svc.Tracker.SaveRecordAsync(rec);
            await svc.Tracker.MarkItemProcessedAsync("radioko", "example.com/stream.mp3", "added_working");

            Assert.True(await svc.Tracker.IsItemProcessedAsync("radioko", "example.com/stream.mp3"));
            Assert.False(await svc.Tracker.IsItemProcessedAsync("radioko", "example.com/other.mp3"));

            var reloaded = (await svc.GetImportOverviewAsync()).First(r => r.SourceId == "radioko");
            Assert.Equal("12:45", reloaded.ResumeCursor);
            Assert.Equal(SourceImportStateKind.Paused, reloaded.State);
            Assert.Equal(7, reloaded.AddedCount);

            // Seed one existing station and verify EnrichBackupUrlsOnlyAsync never alters primary URL
            var existing = new RadioStation
            {
                StationUuid = "test-existing-1",
                Name = "Radio Test Beograd",
                Url = "https://primary.example.rs/live.mp3",
                UrlResolved = "https://primary.example.rs/live.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Continent = ContinentMapper.Europe,
                City = "Belgrade",
                LastCheckOk = true
            };
            await db.UpsertNewStationsAsync([existing]);

            var updatedCount = await db.EnrichBackupUrlsOnlyAsync(
            [
                (existing, "https://backup1.example.rs/live.mp3"),
                (existing, "https://backup2.example.rs/live.aac"),
                (existing, "https://backup3.example.rs/extra.mp3")
            ]);
            Assert.Equal(2, updatedCount);

            var snap = await db.GetAllStationsDedupSnapshotAsync();
            var saved = Assert.Single(snap, s => s.StationUuid == "test-existing-1");
            Assert.Equal("https://primary.example.rs/live.mp3", saved.Url);
            Assert.Equal("https://backup1.example.rs/live.mp3", saved.BackupUrl1);
            Assert.Equal("https://backup2.example.rs/live.aac", saved.BackupUrl2);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void SourceParsers_ExtractRealFieldsFromSampleHtml()
    {
        var rkHtml = "<h1>Naxi Radio</h1><script>var x={&quot;stream&quot;:&quot;https://naxi.streaming.rs/naxi128&quot;,&quot;hls&quot;:0,&quot;f&quot;:&quot;mp3&quot;,&quot;logo&quot;:&quot;/logos/naxi.webp&quot;};</script>";
        var rk = RadiokoConnector.ParseStationPage(rkHtml, "https://radioko.com/rs/naxi/", "rs");
        Assert.NotNull(rk);
        Assert.Equal("Naxi Radio", rk!.Name);
        Assert.Equal("https://naxi.streaming.rs/naxi128", rk.StreamUrl);
        Assert.Equal("RS", rk.CountryCode);
        Assert.Equal("MP3", rk.Codec);

        var strHtml = "<h1>Radio Studio B</h1><a href=\"/country/serbia\">Serbia</a><audio src=\"http://radio.studiob.rs:8004/;\"></audio>";
        var str = StreamitterConnector.ParseStationPage(strHtml, "https://streamitter.com/station/radio-studio-b");
        Assert.NotNull(str);
        Assert.Equal("Radio Studio B", str!.Name);
        Assert.Equal("http://radio.studiob.rs:8004/;", str.StreamUrl);
        Assert.Equal("Serbia", str.Country);

        var orbHtml = "<li class=\"stations__station\"><a href=\"/rs/okradio/\"><img class=\"station__title__logo\" src=\"//cdn.orb/logo.png\"/><span class=\"station__title__name\">OK Radio</span></a><button stream=\"https://stream1.okradio.net/\"></button><a href=\"/rs/genre/pop/\">Pop</a></li>";
        var orbList = OnlineRadioBoxConnector.ParseListingPage(orbHtml, "rs");
        Assert.Single(orbList);
        Assert.Equal("OK Radio", orbList[0].Name);
        Assert.Equal("https://stream1.okradio.net/", orbList[0].StreamUrl);
        Assert.Equal("Pop", orbList[0].Tags);
    }

    [Fact]
    public void SystemTray_HardeningInvariants_ArePresent()
    {
        var root = GetRepoRoot();
        var mainCs = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml.cs"));
        var trayCs = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Services", "ThemeAndTrayServices.cs"));

        // Explorer restart recovery
        Assert.Contains("RegisterWindowMessage(\"TaskbarCreated\")", mainCs);
        Assert.Contains("_tray.EnsureVisible()", mainCs);
        // Preserves maximized state & safe fallback when tray unavailable
        Assert.Contains("_restoreMaximizedOnUnminimize", mainCs);
        Assert.Contains("if (!_tray.IsAvailable)", mainCs);
        // Prevents hiding owner underneath modal dialog
        Assert.Contains("OwnedWindows.Cast<Window>().Any(w => w.IsVisible)", mainCs);
        // Dynamic tray state & clean disposal
        Assert.Contains("public bool IsAvailable", trayCs);
        Assert.Contains("public void EnsureVisible()", trayCs);
        Assert.Contains("public void UpdatePlaybackState(", trayCs);
        Assert.Contains("_menu.Dispose()", trayCs);
    }
}
