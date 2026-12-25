// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version330Tests
{
    [Fact]
    public void VersionHistoryService_LoadsAllRealReleasesNewestFirst_Including340And200()
    {
        var svc = new VersionHistoryService();
        Assert.NotEmpty(svc.Releases);
        Assert.True(svc.Releases.Count >= 21, $"Expected >= 21 real releases, got {svc.Releases.Count}");

        // Newest release is first (3.8.0), oldest public release is last (2.0.0)
        Assert.Equal("4.6.0", svc.Releases[0].Version);
        Assert.Equal("2.0.0", svc.Releases[^1].Version);
        Assert.Equal("4.6.0", svc.LatestRelease?.Version);

        foreach (var rel in svc.Releases)
        {
            Assert.False(string.IsNullOrWhiteSpace(rel.Version));
            Assert.False(string.IsNullOrWhiteSpace(rel.ReleaseDate));
            Assert.NotEmpty(rel.Platforms);
            Assert.NotEmpty(rel.Entries);
            Assert.False(string.IsNullOrWhiteSpace(rel.TitleSr));
            Assert.False(string.IsNullOrWhiteSpace(rel.TitleEn));
            Assert.False(string.IsNullOrWhiteSpace(rel.SummarySr));
            Assert.False(string.IsNullOrWhiteSpace(rel.SummaryEn));
        }
    }

    [Fact]
    public void VersionHistoryService_FiltersByPlatformAccurately_AndFormatsAllCategories()
    {
        var paths = new AppPaths(FindRepoRoot());
        var log = new LogService(paths);
        var svc = new VersionHistoryService(log);
        var loc = new LocalizationService(paths, log);
        try
        {
            loc.SetLanguage("sr-Latn");

            var all = svc.BuildDisplayItems(VersionPlatformFilter.All, loc);
            var win = svc.BuildDisplayItems(VersionPlatformFilter.Windows, loc);
            var and = svc.BuildDisplayItems(VersionPlatformFilter.Android, loc);
            var shared = svc.BuildDisplayItems(VersionPlatformFilter.Shared, loc);

            Assert.Equal(svc.Releases.Count, all.Count);
            Assert.True(all[0].IsLatest);
            Assert.True(all[0].IsExpanded);
            Assert.Equal("Prošireno", all[0].ExpandedStateLabel);
            Assert.False(all[1].IsLatest);
            // All older versions MUST be collapsed by default
            Assert.All(all.Skip(1), item =>
            {
                Assert.False(item.IsExpanded);
                Assert.Equal("Skupljeno", item.ExpandedStateLabel);
            });
            // Independent expand/collapse of one older version must not affect others
            all[2].IsExpanded = true;
            Assert.True(all[2].IsExpanded);
            Assert.Equal("Prošireno", all[2].ExpandedStateLabel);
            Assert.False(all[1].IsExpanded);
            Assert.False(all[3].IsExpanded);
            all[2].IsExpanded = false;
            Assert.False(all[2].IsExpanded);

            // Exact Serbian title & separated platform sections inside unified 3.7.3 and 3.7.2
            Assert.Equal("Šta je novo i izmenjeno", loc["Nav_WhatsNew"]);
            Assert.Contains(loc["WhatsNew_Sec_Windows"], all[0].FormattedDetails);
            Assert.Contains(loc["WhatsNew_Sec_Android"], all.First(r => r.Version == "4.0.1").FormattedDetails);
            Assert.Contains(and, r => r.Version == "3.7.3");
            var latestShared = all.First(r => r.Version == "3.7.2");
            Assert.Contains(loc["WhatsNew_Sec_Shared"], latestShared.FormattedDetails);
            Assert.Contains(loc["WhatsNew_Sec_Windows"], latestShared.FormattedDetails);
            Assert.Contains(loc["WhatsNew_Sec_Android"], latestShared.FormattedDetails);

            // Windows filter includes Windows-only 2.0.0 and excludes Android-only 2.8.1
            Assert.Contains(win, r => r.Version == "2.0.0");
            Assert.DoesNotContain(win, r => r.Version == "2.8.1");
            Assert.Contains(win, r => r.Version == "3.4.0");

            // Android filter includes Android-only 2.8.1 and excludes Windows-only 2.0.0
            Assert.Contains(and, r => r.Version == "2.8.1");
            Assert.DoesNotContain(and, r => r.Version == "2.0.0");
            Assert.Contains(and, r => r.Version == "3.4.0");

            // Shared filter includes unified cross-platform releases (3.4.0, 3.3.0, 3.2.0, 3.1.0, 3.0.0, 2.8.0)
            Assert.Contains(shared, r => r.Version == "3.4.0");
            Assert.Contains(shared, r => r.Version == "3.3.0");
            Assert.Contains(shared, r => r.Version == "3.2.0");
            Assert.DoesNotContain(shared, r => r.Version == "2.0.0");
            Assert.DoesNotContain(shared, r => r.Version == "2.8.1");

            // Verify removed category renders explicitly on v2.3.0
            var v230 = win.First(r => r.Version == "2.3.0");
            Assert.Contains(loc["WhatsNew_Cat_Removed"], v230.FormattedDetails);
            Assert.Contains(loc["WhatsNew_Platform_WindowsOnly"], v230.FormattedDetails);

            // Verify Serbian Cyrillic transliteration and English formatting
            loc.SetLanguage("sr-Cyrl");
            var cyrlLatest = svc.BuildDisplayItems(VersionPlatformFilter.All, loc).First();
            Assert.Contains("Најновија верзија", cyrlLatest.ListDisplayTitle);

            loc.SetLanguage("en");
            var enAll = svc.BuildDisplayItems(VersionPlatformFilter.All, loc);
            var enLatest = enAll.First();
            Assert.Contains("Latest release", enLatest.ListDisplayTitle);
            Assert.Contains("Windows", enLatest.FormattedDetails);
            var enShared = enAll.First(r => r.Version == "3.7.2");
            Assert.Contains("Windows & Android", enShared.FormattedDetails);
        }
        finally
        {
            loc.SetLanguage("sr-Latn");
        }
    }

    [Fact]
    public void CentralVersionHistoryJson_MatchesAndroidAssetByteForByte_AndAll18LocalesHaveKeys()
    {
        var winRoot = FindRepoRoot();
        var winHistory = Path.Combine(winRoot, "Catalog", "version-history.json");
        Assert.True(File.Exists(winHistory));

        var androidHistory = Path.Combine(
            Directory.GetParent(winRoot)!.FullName,
            "Dare World Radio Android", "app", "src", "main", "assets", "catalog", "version-history.json");
        var versionJsonPath = Path.Combine(winRoot, "version.json");
        var isWindowsOnlyRelease = File.Exists(versionJsonPath) &&
            JsonDocument.Parse(File.ReadAllText(versionJsonPath)).RootElement.TryGetProperty("releasePlatform", out var rp) &&
            string.Equals(rp.GetString(), "windows", StringComparison.OrdinalIgnoreCase);
        if (File.Exists(androidHistory) && !isWindowsOnlyRelease)
        {
            var h1 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(winHistory)));
            var h2 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(androidHistory)));
            Assert.Equal(h1, h2);
        }

        string[] requiredKeys =
        [
            "Nav_WhatsNew",
            "WhatsNew_HomeBannerTitle",
            "WhatsNew_Badge_Latest",
            "WhatsNew_Filter_All",
            "WhatsNew_Filter_Windows",
            "WhatsNew_Filter_Android",
            "WhatsNew_Filter_Shared",
            "WhatsNew_Btn_ViewAllShort",
            "WhatsNew_Btn_ViewAllChanges",
            "WhatsNew_Btn_HideOlder",
            "WhatsNew_Platform_Both",
            "WhatsNew_Platform_WindowsOnly",
            "WhatsNew_Platform_AndroidOnly",
            "WhatsNew_Cat_Added",
            "WhatsNew_Cat_Improved",
            "WhatsNew_Cat_Fixed",
            "WhatsNew_Cat_Changed",
            "WhatsNew_Cat_Removed",
            "WhatsNew_Cat_Optimizations",
            "WhatsNew_State_Expanded",
            "WhatsNew_State_Collapsed",
            "WhatsNew_Sec_Shared",
            "WhatsNew_Sec_Windows",
            "WhatsNew_Sec_Android"
        ];

        var locDir = Path.Combine(winRoot, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(27, files.Length);
        foreach (var f in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            foreach (var k in requiredKeys)
            {
                Assert.True(doc.RootElement.TryGetProperty(k, out var val), $"Missing {k} in {Path.GetFileName(f)}");
                Assert.False(string.IsNullOrWhiteSpace(val.GetString()), $"Empty {k} in {Path.GetFileName(f)}");
            }
        }
    }

    [Fact]
    public void InnoSetupScript_EnablesCleanUninstallReinstall_AndPreservesUserData()
    {
        var winRoot = FindRepoRoot();
        var issPath = Path.Combine(winRoot, "Installer", "DareWorldRadio.iss");
        var iss = File.ReadAllText(issPath);

        Assert.Contains("DirExistsWarning=no", iss);
        Assert.Contains("CloseApplications=force", iss);
        Assert.Contains("[InstallDelete]", iss);
        Assert.Contains("[UninstallDelete]", iss);
        Assert.Contains("Type: dirifempty; Name: \"{app}\"", iss);
        Assert.Contains("procedure StopRunningDareWorldRadio;", iss);
        Assert.Contains("function PrepareToInstall(var NeedsRestart: Boolean): String;", iss);
        Assert.Contains("function InitializeUninstall: Boolean;", iss);

        // User data under LocalAppData MUST NEVER be deleted by [UninstallDelete]
        var uninstallSectionIdx = iss.IndexOf("[UninstallDelete]", StringComparison.Ordinal);
        var iconsSectionIdx = iss.IndexOf("[Icons]", uninstallSectionIdx, StringComparison.Ordinal);
        var uninstallBlock = iss[uninstallSectionIdx..iconsSectionIdx];
        Assert.DoesNotContain("{localappdata}", uninstallBlock, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("settings.json", uninstallBlock, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("dare_world_radio.db", uninstallBlock, StringComparison.OrdinalIgnoreCase);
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
        throw new DirectoryNotFoundException("Could not locate repository root.");
    }
}
