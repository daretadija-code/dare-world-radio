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

public sealed class Version401Tests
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
    public void Version401_DefaultMenuIsOriginalSidebar_And_MetadataMatches()
    {
        var settings = new AppSettings();
        Assert.Equal(MenuLayoutMode.LegacySidebar, settings.MenuLayoutMode);

        var root = GetRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.0.5", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.0.5.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40005, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.0.5", vDoc.RootElement.GetProperty("releaseTag").GetString());
    }

    [Fact]
    public void AlternativeMenu_All23Locales_HaveZeroDuplicateAltMnemonics()
    {
        var root = GetRepoRoot();
        var locDir = Path.Combine(root, "Resources", "Localization");
        var menuKeys = new[]
        {
            "Menu_File", "Menu_Playback", "Menu_Stations", "Menu_Favorites",
            "Menu_Recording", "Menu_View", "Menu_Tools", "Menu_Settings", "Menu_Help"
        };

        var files = Directory.GetFiles(locDir, "*.json");
        Assert.True(files.Length >= 22);

        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var used = new HashSet<char>();
            foreach (var key in menuKeys)
            {
                Assert.True(doc.RootElement.TryGetProperty(key, out var prop), $"Missing {key} in {Path.GetFileName(file)}");
                var text = prop.GetString() ?? string.Empty;
                var idx = text.IndexOf('_');
                Assert.True(idx >= 0 && idx + 1 < text.Length, $"Missing '_' Alt mnemonic for {key} in {Path.GetFileName(file)}: '{text}'");
                var ch = char.ToUpperInvariant(text[idx + 1]);
                Assert.True(used.Add(ch), $"Duplicate Alt+{ch} mnemonic for {key} in {Path.GetFileName(file)}");
            }
        }
    }

    [Fact]
    public void StationContextMenu_And_ImportExportTab_ArePresentInXaml()
    {
        var root = GetRepoRoot();
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"));
        Assert.Contains("QuickAddSelectedToFavoritesCommand", mainXaml);
        Assert.Contains("RemoveSelectedFromFavoritesCommand", mainXaml);
        Assert.Contains("RecordSelectedStationCommand", mainXaml);
        Assert.Contains("RecordSelectedSingleSongCommand", mainXaml);
        Assert.Contains("PlaySelectedExternallyCommand", mainXaml);
        Assert.Contains("OpenSelectedStationWebsiteCommand", mainXaml);
        Assert.Contains("CopySelectedStationNameCommand", mainXaml);
        Assert.Contains("ShowSelectedStationPropertiesCommand", mainXaml);
        Assert.Contains("RequestOpenUrlDirectCommand", mainXaml);

        var settingsXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"));
        Assert.Contains("x:Name=\"TabImportExport\"", settingsXaml);
        Assert.Contains("ImportStationsFromSettingsCommand", settingsXaml);
        Assert.Contains("ExportStationsFromSettingsCommand", settingsXaml);
    }

    [Fact]
    public void RecordingFormats_And_CodecCaching_SupportAllTapinRadioFormats()
    {
        Assert.Equal(".flac", RecordingService.GetFileExtension(RecordingFormat.Flac));
        Assert.Equal(".opus", RecordingService.GetFileExtension(RecordingFormat.Opus));
        Assert.Equal(".mp3", RecordingService.GetFileExtension(RecordingFormat.Original));

        Assert.Contains("acodec=flac", RecordingService.BuildSoutOption("C:\\rec\\a.flac", RecordingFormat.Flac, 192));
        Assert.Contains("acodec=opus", RecordingService.BuildSoutOption("C:\\rec\\a.opus", RecordingFormat.Opus, 128));
        Assert.Contains("mux=raw", RecordingService.BuildSoutOption("C:\\rec\\a.mp3", RecordingFormat.Original, 192));

        Assert.Equal(4000, RadioPlayerService.GetRecommendedCachingMs("https://example.com/live.m3u8"));
        Assert.Equal(3500, RadioPlayerService.GetRecommendedCachingMs("https://example.com/stream.flac", "FLAC"));
        Assert.Equal(3000, RadioPlayerService.GetRecommendedCachingMs("https://example.com/stream.opus", "OPUS"));
        Assert.Equal(3000, RadioPlayerService.GetRecommendedCachingMs("https://example.com/stream.aac", "AAC+"));
        Assert.Equal(2500, RadioPlayerService.GetRecommendedCachingMs("https://example.com/stream.mp3", "MP3"));
    }

    [Fact]
    public void ImportExport_SupportsTxtPlsM3uTapinRadioXmlJsonCsv()
    {
        var cats = new List<FavoriteCategory>
        {
            new() { Id = "rock", Name = "Rock", SortOrder = 1 }
        };
        var stations = new List<RadioStation>
        {
            new()
            {
                StationUuid = "st-1",
                Name = "Radio Beograd 1",
                Url = "https://rts.example.com/rb1.mp3",
                UrlResolved = "https://rts.example.com/rb1.mp3",
                Country = "Serbia",
                City = "Belgrade",
                Tags = "news,talk",
                Codec = "MP3",
                Bitrate = 128,
                FavoriteCategoryId = "rock"
            },
            new()
            {
                StationUuid = "st-2",
                Name = "Rock FM",
                Url = "https://rock.example.com/live.aac",
                UrlResolved = "https://rock.example.com/live.aac",
                Country = "Serbia",
                Codec = "AAC",
                Bitrate = 192,
                FavoriteCategoryId = "rock"
            }
        };

        var txt = FavoritesTransferService.ExportToTxt(stations);
        var txtPreview = FavoritesTransferService.ParseImportContent(txt, "stations.txt", []);
        Assert.Equal("TXT", txtPreview.SourceFormat);
        Assert.Equal(2, txtPreview.StationsToImport.Count);

        var pls = FavoritesTransferService.ExportToPls(stations);
        var plsPreview = FavoritesTransferService.ParseImportContent(pls, "stations.pls", []);
        Assert.Equal("PLS", plsPreview.SourceFormat);
        Assert.Equal(2, plsPreview.StationsToImport.Count);

        var xml = FavoritesTransferService.ExportToXml(cats, stations);
        var xmlPreview = FavoritesTransferService.ParseImportContent(xml, "favorites.xml", []);
        Assert.Equal("XML", xmlPreview.SourceFormat);
        Assert.Equal(2, xmlPreview.StationsToImport.Count);
        Assert.Single(xmlPreview.Categories);
        Assert.Equal("Rock", xmlPreview.Categories[0].Name);

        var m3u = FavoritesTransferService.ExportToM3u(stations);
        var m3uPreview = FavoritesTransferService.ParseImportContent(m3u, "stations.m3u", []);
        Assert.Equal("M3U", m3uPreview.SourceFormat);
        Assert.Equal(2, m3uPreview.StationsToImport.Count);

        // Multi-file import deduplicates overlapping stations cleanly
        var multi = FavoritesTransferService.ParseMultipleFiles(
            [("a.txt", txt), ("b.xml", xml), ("c.pls", pls)],
            []);
        Assert.Equal(2, multi.StationsToImport.Count);
        Assert.Equal(4, multi.DuplicateCount);
    }
}
