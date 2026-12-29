// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version404Tests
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
    public void Version404_UnifiedWindowsAndAndroid_Metadata_And_CatalogParity()
    {
        var root = GetRepoRoot();
        using var wDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.7.0", wDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.0.0", wDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40700, wDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.7.0", wDoc.RootElement.GetProperty("releaseTag").GetString());
        var releasePlatform = wDoc.RootElement.GetProperty("releasePlatform").GetString();
        Assert.Contains(releasePlatform, new[] { "windows", "both", "all" });
        Assert.Equal("4.7.0", LicenseContentProvider.AppVersion);

        var parent = Directory.GetParent(root)?.FullName;
        var andRoot = parent is null ? null : Path.Combine(parent, "Dare World Radio Android");
        if (andRoot is not null && Directory.Exists(andRoot) && releasePlatform != "windows")
        {
            using var aDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(andRoot, "version.json")));
            Assert.Equal("4.7.0", aDoc.RootElement.GetProperty("version").GetString());
            Assert.Equal(40700, aDoc.RootElement.GetProperty("androidVersionCode").GetInt32());

            var winGz = Path.Combine(root, "Catalog", "catalog.db.gz");
            var andBin = Path.Combine(andRoot, "app", "src", "main", "assets", "catalog", "catalog.db.bin");
            Assert.Equal(
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(winGz))),
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(andBin))));
        }

        using var mDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "catalog-manifest.json")));
        Assert.Equal("4.6.3", mDoc.RootElement.GetProperty("catalog_version").GetString());
        Assert.True(mDoc.RootElement.GetProperty("station_count").GetInt32() >= 84516);
    }

    [Fact]
    public void DualMenu_ClassicIsDefault_And_UserSwitchPersistsAcrossEnsureValidDefaults()
    {
        // 4.0.5: Restored LegacySidebar (Up/Down arrow-navigable sidebar) as default;
        // user switch to ClassicMenu ("Alternativni meni – klasična gornja traka") persists across restarts.
        var fresh = new AppSettings();
        Assert.Equal(MenuLayoutMode.LegacySidebar, fresh.MenuLayoutMode);
        fresh.EnsureValidDefaults();
        Assert.Equal(MenuLayoutMode.LegacySidebar, fresh.MenuLayoutMode);
        Assert.True(fresh.MenuLayout405SidebarDefaultInitialized);

        // Switching to Classic top bar persists
        fresh.MenuLayoutMode = MenuLayoutMode.ClassicMenu;
        fresh.EnsureValidDefaults();
        Assert.Equal(MenuLayoutMode.ClassicMenu, fresh.MenuLayoutMode);

        // Switching back to LegacySidebar also persists
        fresh.MenuLayoutMode = MenuLayoutMode.LegacySidebar;
        fresh.EnsureValidDefaults();
        Assert.Equal(MenuLayoutMode.LegacySidebar, fresh.MenuLayoutMode);
    }

    [Fact]
    public void BothMenus_And_StructuredArtistSongDisplay_ArePresentInWindowsAndAndroid()
    {
        var root = GetRepoRoot();
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"));
        var npXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "NowPlayingWindow.xaml"));
        var settingsXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"));

        Assert.Contains("x:Name=\"ClassicMenuBar\"", mainXaml);
        Assert.Contains("x:Name=\"SidebarBorder\"", mainXaml);
        Assert.Contains("OpenSourcesOverviewCommand", mainXaml);
        Assert.Contains("OpenStationLogCommand", mainXaml);
        Assert.Contains("ExportTrackHistoryCommand", mainXaml);
        Assert.Contains("NowPlayingArtist", mainXaml);
        Assert.Contains("NowPlayingSongTitle", mainXaml);
        Assert.Contains("NowPlayingArtist", npXaml);
        Assert.Contains("NowPlayingSongTitle", npXaml);
        Assert.Contains("x:Name=\"TabMenuLayout\"", settingsXaml);
        Assert.Contains("x:Name=\"RestoreClassicMenuButton\"", settingsXaml);
        Assert.Contains("x:Name=\"RestoreLegacyMenuButton\"", settingsXaml);

        // Check Android ICY metadata overwrite protection when sibling repo is present
        var parent = Directory.GetParent(root)?.FullName;
        var andService = parent is null ? null : Path.Combine(parent, "Dare World Radio Android", "app", "src", "main", "java", "com", "dareworldradio", "android", "player", "RadioPlaybackService.kt");
        if (andService is not null && File.Exists(andService))
        {
            var svcText = File.ReadAllText(andService);
            Assert.Contains("if (parsed.hasTrackInfo || !liveParsedMetadata.hasTrackInfo)", svcText);
        }
    }
}
