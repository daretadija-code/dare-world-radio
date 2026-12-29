// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version466Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Catalog")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root.");
    }

    [Fact]
    public void Version466_MetadataAndAll27LocalesAreSynchronized()
    {
        var root = FindRepoRoot();
        Assert.Equal("4.7.0", LicenseContentProvider.AppVersion);
        Assert.Equal("2026-12-29", LicenseContentProvider.ReleaseDateIso);

        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json"), Encoding.UTF8));
        Assert.Equal("4.7.0", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.0.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40700, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.7.0", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("daretadija-code/dare-world-radio-linux", vDoc.RootElement.GetProperty("linuxRepo").GetString());

        var requiredKeys = new[]
        {
            "WhatsNew_Filter_Linux",
            "WhatsNew_Platform_LinuxOnly",
            "WhatsNew_Platform_All3",
            "WhatsNew_Sec_Linux",
            "Stats_Section_Linux",
            "Stats_TotalLinuxLabel",
            "Stats_LinuxDebLabel",
            "Stats_LinuxAppImageLabel",
            "Stats_LinuxPortableLabel",
            "Stats_UpdatesLinuxDetail",
            "Update_Btn_DirectLinux",
            "Update_DirectLinuxUrlLabel",
            "Update_InstallGuidesHeading",
            "Update_InstallGuidesBody"
        };

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file, Encoding.UTF8));
            Assert.Equal("4.7.0", doc.RootElement.GetProperty("App_Version").GetString());
            foreach (var key in requiredKeys)
            {
                Assert.True(
                    doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }

    [Fact]
    public async Task DownloadStats_AggregatesWindowsAndroidAndLinuxUnified()
    {
        const string winJson = """
            [
              {
                "tag_name": "v4.6.7",
                "published_at": "2026-12-29T12:00:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare.World.Radio.4.6.7.Setup.exe", "download_count": 100, "size": 50000000 },
                  { "name": "Dare.World.Radio.4.6.7.Portable.zip", "download_count": 40, "size": 52000000 },
                  { "name": "Dare.World.Radio.4.6.7.Update.zip", "download_count": 25, "size": 27000000 },
                  { "name": "SHA256SUMS.txt", "download_count": 900, "size": 300 }
                ]
              }
            ]
            """;

        const string andJson = """
            [
              {
                "tag_name": "v4.6.7",
                "published_at": "2026-12-29T12:05:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare-World-Radio-4.6.7-Android.apk", "download_count": 220, "size": 26000000 },
                  { "name": "update-manifest.json", "download_count": 4000, "size": 900 }
                ]
              }
            ]
            """;

        const string linJson = """
            [
              {
                "tag_name": "v4.6.7",
                "published_at": "2026-12-29T12:10:00Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare-World-Radio-Linux-4.6.7-amd64.deb", "download_count": 30, "size": 55000000 },
                  { "name": "Dare-World-Radio-Linux-4.6.7-x86_64.AppImage", "download_count": 18, "size": 60000000 },
                  { "name": "Dare-World-Radio-Linux-4.6.7-Portable-linux-x64.tar.gz", "download_count": 12, "size": 63000000 },
                  { "name": "SHA256SUMS.txt", "download_count": 500, "size": 340 }
                ]
              },
              {
                "tag_name": "v4.6.5",
                "published_at": "2026-12-29T10:33:05Z",
                "draft": false,
                "prerelease": false,
                "assets": [
                  { "name": "Dare-World-Radio-Linux-4.6.5-amd64.deb", "download_count": 5, "size": 55000000 }
                ]
              }
            ]
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), $"dwr_stats466_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            using var http = new HttpClient(new StubHandler(req =>
            {
                var url = req.RequestUri!.AbsoluteUri;
                var payload = url.Contains("dare-world-radio-linux")
                    ? linJson
                    : url.Contains("dare-world-radio-android") ? andJson : winJson;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
            }));
            using var svc = new GitHubDownloadStatsService(paths, log, http);

            var res = await svc.LoadStatisticsAsync(forceRefresh: true);
            Assert.NotNull(res.Snapshot);
            var s = res.Snapshot!;

            Assert.Equal(2, s.SchemaVersion);
            Assert.Equal(165, s.TotalWindowsDownloads);
            Assert.Equal(220, s.TotalAndroidDownloads);
            Assert.Equal(65, s.TotalLinuxDownloads); // 30 + 18 + 12 + 5
            Assert.Equal(35, s.LinuxDebDownloads);
            Assert.Equal(18, s.LinuxAppImageDownloads);
            Assert.Equal(12, s.LinuxPortableDownloads);
            Assert.Equal(60, s.LinuxUpdateReleasesDownloads); // 4.6.7 excluding initial 4.6.5
            Assert.Equal("4.6.7", s.LatestLinuxVersion);
            Assert.Equal(60, s.LatestLinuxDownloads);
            Assert.Equal(450, s.TotalCombinedDownloads); // 165 + 220 + 65

            var row466 = Assert.Single(s.VersionComparisons, r => r.Version == "4.6.7");
            Assert.Equal(165, row466.WindowsDownloads);
            Assert.Equal(220, row466.AndroidDownloads);
            Assert.Equal(60, row466.LinuxDownloads);
            Assert.Equal(445, row466.CombinedDownloads);
            Assert.Contains("Windows", row466.AccessibleLabel);
            Assert.Contains("Android", row466.AccessibleLabel);
            Assert.Contains("Linux", row466.AccessibleLabel);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void VersionHistory_Includes466AndLinuxFilterWithFullHistory()
    {
        var root = FindRepoRoot();
        var tempDir = Path.Combine(Path.GetTempPath(), $"dwr_vh466_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var loc = new LocalizationService(paths, log);
            loc.SetLanguage("sr-Latn");

            var vh = new VersionHistoryService(log);
            Assert.NotNull(vh.LatestRelease);
            Assert.Equal("4.7.0", vh.LatestRelease!.Version);
            Assert.Contains("windows", vh.LatestRelease.Platforms);
            var rel467 = Assert.Single(vh.Releases, r => r.Version == "4.6.7");
            Assert.Contains("windows", rel467.Platforms);
            Assert.Contains("android", rel467.Platforms);
            Assert.Contains("linux", rel467.Platforms);
            Assert.True(vh.Releases.Count >= 50, "Complete release history must be preserved");

            var linuxItems = vh.BuildDisplayItems(VersionPlatformFilter.Linux, loc);
            Assert.True(linuxItems.Count >= 4);
            Assert.Equal("4.7.0", linuxItems[0].Version);
            Assert.Contains("Linux", linuxItems[0].FormattedDetails);

            var allItems = vh.BuildDisplayItems(VersionPlatformFilter.All, loc);
            Assert.Contains("Windows", allItems[0].FormattedDetails);
            var item467 = Assert.Single(allItems, i => i.Version == "4.6.7");
            Assert.Contains("Windows", item467.FormattedDetails);
            Assert.Contains("Android", item467.FormattedDetails);
            Assert.Contains("Linux", item467.FormattedDetails);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void SettingsWindowXaml_Preserves30TabsAnd14Of30_WithoutDuplicates()
    {
        var root = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"), Encoding.UTF8);

        var tabMatches = Regex.Matches(xaml, @"<TabItem\s+x:Name=""([^""]+)""");
        Assert.Equal(30, tabMatches.Count);
        var tabNames = tabMatches.Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(30, tabNames.Distinct(StringComparer.Ordinal).Count());

        // Tab 14 of 30 preserved verbatim for NVDA ("Izabrano 14 od 30")
        Assert.Contains("x:Name=\"TabDownloadStats\"", xaml);
        Assert.Contains("AutomationProperties.PositionInSet=\"14\"", xaml);
        Assert.Contains("AutomationProperties.SizeOfSet=\"30\"", xaml);
        Assert.Contains("StatsTotalLinuxDisplay", xaml);
        Assert.Contains("StatsLinuxDebDisplay", xaml);
        Assert.Contains("StatsLinuxAppImageDisplay", xaml);
        Assert.Contains("StatsLinuxPortableDisplay", xaml);

        // Tab 13 What's New includes Linux filter
        Assert.Contains("x:Name=\"TabWhatsNew\"", xaml);
        Assert.Contains("x:Name=\"WhatsNewFilterLinuxRadio\"", xaml);

        // Tab 8 Updates includes Windows, Android, Linux manual downloads + install procedures
        Assert.Contains("x:Name=\"TabUpdates\"", xaml);
        Assert.Contains("x:Name=\"SetDirectDownloadWindowsButton\"", xaml);
        Assert.Contains("x:Name=\"SetDirectDownloadAndroidButton\"", xaml);
        Assert.Contains("x:Name=\"SetDirectDownloadLinuxButton\"", xaml);
        Assert.Contains("x:Name=\"SetPlatformInstallGuidesBox\"", xaml);
        Assert.Equal("https://github.com/daretadija-code/dare-world-radio-linux/releases/latest", UpdateService.OfficialLinuxLatestReleasePageUrl);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
