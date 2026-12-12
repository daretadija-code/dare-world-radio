// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version350Tests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(fn(request));
    }

    [Fact]
    public async Task UpdateService_NeverClaimsUpToDateWhenCheckFails_AndPicksHighestStableRelease()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_V350_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);

            // 1. All endpoints return 403/500 -> MUST return Success = false (NEVER "up to date")
            using var failHttp = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));
            using var failUpdater = new UpdateService(paths, log, failHttp);
            var failResult = await failUpdater.CheckForUpdatesAsync();
            Assert.False(failResult.Success);
            Assert.False(failResult.IsUpdateAvailable);
            Assert.False(string.IsNullOrWhiteSpace(failResult.ErrorKey));

            // 2. /releases/latest returns stale 3.7.0 while /releases list contains newer 3.8.0 -> MUST detect 3.8.0!
            var sha = new string('A', 64);
            var latest370 = "{\"tag_name\":\"v3.7.0\",\"name\":\"Dare World Radio 3.7.0\",\"html_url\":\"https://github.com/daretadija-code/dare-world-radio/releases/tag/v3.7.0\",\"assets\":[{\"name\":\"Dare.World.Radio.3.7.0.Setup.exe\",\"size\":180000000,\"browser_download_url\":\"https://github.com/daretadija-code/dare-world-radio/releases/download/v3.7.0/Dare.World.Radio.3.7.0.Setup.exe\",\"digest\":\"sha256:" + sha + "\"}]}";
            var release380 = "{\"tag_name\":\"v3.8.0\",\"prerelease\":false,\"draft\":false,\"name\":\"Dare World Radio 3.8.0\",\"html_url\":\"https://github.com/daretadija-code/dare-world-radio/releases/tag/v3.8.0\",\"assets\":[{\"name\":\"Dare.World.Radio.3.8.0.Setup.exe\",\"size\":180000000,\"browser_download_url\":\"https://github.com/daretadija-code/dare-world-radio/releases/download/v3.8.0/Dare.World.Radio.3.8.0.Setup.exe\",\"digest\":\"sha256:" + sha + "\"}]}";
            var listWith380 = "[{\"tag_name\":\"v3.9.0-beta.1\",\"prerelease\":true,\"draft\":false,\"assets\":[]}," + release380 + "," + latest370 + "]";

            using var smartHttp = new HttpClient(new StubHandler(req =>
            {
                var uri = req.RequestUri?.ToString() ?? string.Empty;
                var payload = uri.Contains("per_page=", StringComparison.OrdinalIgnoreCase) ? listWith380 : latest370;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
            }));
            using var smartUpdater = new UpdateService(paths, log, smartHttp);
            var okResult = await smartUpdater.CheckForUpdatesAsync();
            Assert.True(okResult.Success);
            Assert.True(okResult.IsUpdateAvailable);
            Assert.Equal("3.8.0", okResult.LatestRelease?.Version);
            Assert.StartsWith("https://github.com/daretadija-code/dare-world-radio", UpdateService.OfficialLatestReleasePageUrl);
            Assert.StartsWith("https://github.com/daretadija-code/dare-world-radio-android", UpdateService.OfficialAndroidLatestReleasePageUrl);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void StationShareService_RoundTripsDeepLink_AndFormatsCompleteShareMessage()
    {
        var paths = new AppPaths(FindRepoRoot());
        var log = new LogService(paths);
        var loc = new LocalizationService(paths, log);
        loc.SetLanguage("sr-Latn");

        var station = new RadioStation
        {
            StationUuid = "dwr-test-radio-s1",
            Name = "Radio S1 Beograd",
            Country = "Serbia",
            City = "Beograd",
            Url = "https://stream.radios.rs:9000/;stream.mp3",
            UrlResolved = "https://stream.radios.rs:9000/;stream.mp3"
        };

        var deepLink = StationShareService.BuildDeepLink(station);
        Assert.StartsWith("dareworldradio://station?", deepLink);

        var parsed = StationShareService.TryParseDeepLink(deepLink);
        Assert.NotNull(parsed);
        Assert.Equal(station.Name, parsed!.Name);
        Assert.Equal(StationShareService.GetEffectiveUrl(station), StationShareService.GetEffectiveUrl(parsed));
        Assert.Equal(station.Country, parsed.Country);
        Assert.Equal(station.City, parsed.City);
        Assert.Equal(station.StationUuid, parsed.StationUuid);

        // Reject unsafe schemes
        Assert.Null(StationShareService.TryParseDeepLink("dareworldradio://station?name=Bad&url=javascript:alert(1)"));
        Assert.Null(StationShareService.TryParseDeepLink("https://example.com/not-a-deep-link"));

        var message = StationShareService.BuildShareMessage(station, loc);
        Assert.Contains("Radio S1 Beograd", message);
        Assert.Contains("Serbia", message);
        Assert.Contains("https://stream.radios.rs:9000/;stream.mp3", message);
        Assert.Contains("dareworldradio://station?", message);
        Assert.Contains("Dare World Radio", message);
        Assert.Contains(UpdateService.OfficialAndroidLatestReleasePageUrl, message);
        Assert.Contains(UpdateService.OfficialLatestReleasePageUrl, message);
    }

    [Fact]
    public void LiveRegions_NeverSetStaticStatusObavestenjaAutomationName_AndAll18LocalesHaveShareKeys()
    {
        var root = FindRepoRoot();
        var viewsDir = Path.Combine(root, "Source", "DareWorldRadio", "Views");
        foreach (var xamlPath in Directory.GetFiles(viewsDir, "*.xaml"))
        {
            var xaml = File.ReadAllText(xamlPath);
            Assert.DoesNotContain("A11y_StatusLiveRegion", xaml);
            Assert.DoesNotContain("A11y_AlertLiveRegion", xaml);
        }

        string[] requiredKeys =
        [
            "Update_DirectLinksHeading",
            "Update_Btn_DirectWindows",
            "Update_Btn_DirectAndroid",
            "Btn_ShareStation",
            "Share_WindowTitle",
            "Share_OpenInAppLabel",
            "Share_Btn_CopyMessage",
            "Share_Btn_Telegram",
            "Share_Btn_WhatsApp",
            "Share_Btn_Email",
            "Share_Btn_CopyDeepLink",
            "Share_Msg_DeepLinkOpened"
        ];
        var locDir = Path.Combine(root, "Resources", "Localization");
        foreach (var f in Directory.GetFiles(locDir, "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            foreach (var k in requiredKeys)
            {
                Assert.True(doc.RootElement.TryGetProperty(k, out var v), $"Missing {k} in {Path.GetFileName(f)}");
                Assert.False(string.IsNullOrWhiteSpace(v.GetString()), $"Empty {k} in {Path.GetFileName(f)}");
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
        throw new DirectoryNotFoundException("Could not locate repository root.");
    }
}
