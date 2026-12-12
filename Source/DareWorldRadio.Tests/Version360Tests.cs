// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version360Tests
{
    [Fact]
    public void LibVlcInitOptions_DisableTimeStretch_EnableHighQualityResampler_AndUseBrowserUserAgent()
    {
        var opts = RadioPlayerService.BuildLibVlcInitOptions();
        Assert.Contains("--no-audio-time-stretch", opts);
        Assert.Contains("--aout=mmdevice", opts);
        Assert.Contains("--audio-resampler=speex_resampler", opts);
        Assert.Contains(opts, o => o.StartsWith("--speex-resampler-quality=", StringComparison.Ordinal));
        Assert.Contains("--stereo-mode=1", opts);
        Assert.Contains("--audio-replay-gain-mode=none", opts);
        Assert.Contains("--no-volume-save", opts);
        Assert.Contains(opts, o => o.StartsWith("--http-user-agent=Mozilla/5.0", StringComparison.Ordinal));
    }

    [Fact]
    public void AudioEqualizerEngine_MapsUiOctaveBandsAccuratelyOntoLibVlcIsoFrequencies()
    {
        // Boost ONLY 62 Hz (index 1) and 1 kHz (index 5)
        var uiBands = new float[] { 0f, 10f, 0f, 0f, 0f, 8f, 0f, 0f, 0f, 0f };
        var mapped = AudioEqualizerEngine.MapUiBandsToLibVlcIsoBands(uiBands);

        Assert.Equal(10, mapped.Length);
        // LibVLC band 0 is 60 Hz (very close to 62 Hz -> should get nearly full +10 dB!)
        Assert.True(mapped[0] > 9.0f, $"Expected LibVLC 60 Hz band > 9 dB, got {mapped[0]}");
        // LibVLC band 4 is 1000 Hz (exact match -> +8 dB)
        Assert.Equal(8.0f, mapped[4], precision: 2);
        // LibVLC band 2 (310 Hz) should stay flat (not muddied by 62 Hz bass boost!)
        Assert.Equal(0f, mapped[2], precision: 2);
    }

    [Fact]
    public void NowPlayingMetadataParser_SplitsArtistTitle_RepairsMojibake_AndFiltersStationNoise()
    {
        var parsed = NowPlayingMetadataParser.Parse("Zdravko Čolić - Ti si mi u krvi", stationName: "Radio Beograd 1");
        Assert.True(parsed.HasTrackInfo);
        Assert.Equal("Zdravko Čolić", parsed.Artist);
        Assert.Equal("Ti si mi u krvi", parsed.Title);
        Assert.Equal("Zdravko Čolić - Ti si mi u krvi", parsed.DisplayText);

        // Mojibake UTF-8 decoded as Latin-1 ("ÄŒoliÄ‡" -> "Čolić")
        var mojibake = NowPlayingMetadataParser.Parse("Zdravko \u00C4\u008Coli\u00C4\u0087 - Pjesma");
        Assert.Equal("Zdravko Čolić", mojibake.Artist);
        Assert.Equal("Pjesma", mojibake.Title);

        // Station name alone or URL should be filtered out cleanly
        var dupStation = NowPlayingMetadataParser.Parse("Radio Beograd 1", stationName: "Radio Beograd 1");
        Assert.False(dupStation.HasTrackInfo);
        var urlNoise = NowPlayingMetadataParser.Parse("https://example.com/stream.mp3", stationName: "Radio Test");
        Assert.False(urlNoise.HasTrackInfo);
        var filenameNoise = NowPlayingMetadataParser.Parse("bh_radio1.m3u8", stationName: "BH Radio 1");
        Assert.False(filenameNoise.HasTrackInfo);
        var tokenNoise = NowPlayingMetadataParser.Parse("ab4712e10c5f4fbd98a33c2a28d8adf6", stationName: "Radio Test");
        Assert.False(tokenNoise.HasTrackInfo);

        // ICY StreamTitle extraction
        var extracted = NowPlayingMetadataParser.ExtractStreamTitleFromIcyPayload("StreamTitle='Dino Merlin - Bosnom behar probeharao';StreamUrl='';");
        Assert.Equal("Dino Merlin - Bosnom behar probeharao", extracted);
    }

    [Fact]
    public async Task LocalStreamProxyService_TranslatesIcy200Ok_AndExtractsLiveIcyMetadata()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v360_proxy_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            using var proxy = new LocalStreamProxyService(log);

            // Spin up a local mock SHOUTcast v1 server that returns "ICY 200 OK" with icy-metaint=16
            using var mockServer = new TcpListener(IPAddress.Loopback, 0);
            mockServer.Start();
            var mockPort = ((IPEndPoint)mockServer.LocalEndpoint).Port;

            var serverTask = Task.Run(async () =>
            {
                using var client = await mockServer.AcceptTcpClientAsync();
                await using var stream = client.GetStream();
                var reqBuf = new byte[1024];
                _ = await stream.ReadAsync(reqBuf);

                var icyHeaders =
                    "ICY 200 OK\r\n" +
                    "icy-name:Mock Romano Ilo\r\n" +
                    "content-type:audio/mpeg\r\n" +
                    "icy-br:128\r\n" +
                    "icy-metaint:16\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(icyHeaders));

                // 16 bytes of dummy MP3 audio
                var audio1 = Enumerable.Repeat((byte)0x55, 16).ToArray();
                await stream.WriteAsync(audio1);

                // ICY metadata block (length byte * 16)
                var metaText = "StreamTitle='Saban Saulic - Dodji da ostarimo zajedno';";
                var metaBytes = Encoding.UTF8.GetBytes(metaText);
                var blocks = (metaBytes.Length + 15) / 16;
                var padded = new byte[blocks * 16];
                Buffer.BlockCopy(metaBytes, 0, padded, 0, metaBytes.Length);
                await stream.WriteAsync(new[] { (byte)blocks });
                await stream.WriteAsync(padded);

                // Another 16 bytes of dummy audio
                var audio2 = Enumerable.Repeat((byte)0xAA, 16).ToArray();
                await stream.WriteAsync(audio2);
                await stream.FlushAsync();
            });

            var receivedMeta = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            proxy.IcyMetadataReceived += (_, title) => receivedMeta.TrySetResult(title);

            var bridgeUrl = proxy.CreateBridgeUrl($"http://127.0.0.1:{mockPort}/proxy/test?mp=/;radio", 1);
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5) };
            var resp = await http.GetAsync(bridgeUrl);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

            var audioBytes = await resp.Content.ReadAsByteArrayAsync();
            Assert.Equal(32, audioBytes.Length);
            Assert.All(audioBytes.Take(16), b => Assert.Equal((byte)0x55, b));
            Assert.All(audioBytes.Skip(16), b => Assert.Equal((byte)0xAA, b));

            var title = await receivedMeta.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("Saban Saulic - Dodji da ostarimo zajedno", title);

            await serverTask.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void WebsiteStreamDiscoveryService_ExtractsHtmlAudioHlsAndShoutcastStreams()
    {
        var html = """
            <html>
              <head>
                <title>Radio Primer Beograd | Uzivo</title>
              </head>
              <body>
                <audio controls src="https://stream.radioprimer.rs/live.aac"></audio>
                <script>
                  const hlsUrl = "https://cdn.radioprimer.rs/hls/radio1.m3u8";
                  const shoutcast = "https://eu6.fastcast4u.com/proxy/demo123?mp=/;radio";
                  const ignored = "https://www.youtube.com/embed/12345";
                </script>
              </body>
            </html>
            """;

        var streams = WebsiteStreamDiscoveryService.ExtractStreamsFromHtml(html, new Uri("https://radioprimer.rs/"));
        Assert.Equal(3, streams.Count);
        Assert.Contains(streams, s => s.Url == "https://stream.radioprimer.rs/live.aac" && s.FormatLabel == "AAC");
        Assert.Contains(streams, s => s.Url == "https://cdn.radioprimer.rs/hls/radio1.m3u8" && s.FormatLabel == "HLS");
        Assert.Contains(streams, s => s.Url == "https://eu6.fastcast4u.com/proxy/demo123?mp=/;radio");
        Assert.DoesNotContain(streams, s => s.Url.Contains("youtube.com", StringComparison.OrdinalIgnoreCase));

        var title = WebsiteStreamDiscoveryService.ExtractSuggestedTitle(html);
        Assert.Equal("Radio Primer Beograd", title);
    }

    [Fact]
    public void All18LocalizationFiles_ContainAllVersion360Keys_AndMatchVersion360()
    {
        var repoRoot = FindRepoRoot();
        var locDir = Path.Combine(repoRoot, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(18, files.Length);

        string[] requiredKeys =
        [
            "Btn_MoveToTop",
            "Btn_MoveToBottom",
            "Player_Artist",
            "Player_Song",
            "Btn_DiscoverFromWebsite",
            "WebDiscovery_Searching",
            "WebDiscovery_FoundSingle",
            "WebDiscovery_FoundMultiple",
            "WebDiscovery_NotFound",
            "WebDiscovery_SelectStream",
            "Update_Err_GitHubRateLimit",
            "Update_Err_ServerUnavailable",
            "Update_Err_Timeout",
            "Update_Err_Tls",
            "Update_Err_ManifestInvalid"
        ];

        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var root = doc.RootElement;
            foreach (var key in requiredKeys)
            {
                Assert.True(root.TryGetProperty(key, out var prop) && !string.IsNullOrWhiteSpace(prop.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
            Assert.Contains(LicenseContentProvider.AppVersion, root.GetProperty("App_Version").GetString() ?? string.Empty);
        }
    }

    private sealed class FuncHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }

    [Fact]
    public async Task UpdateService_DistinguishesRealOffline_FromGitHubRateLimit_ServerDown_Timeout_AndTls()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_UpdClassify_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);

            // 1. Internet OK, GitHub returns HTTP 403 rate limit -> MUST report GitHubRateLimited, NOT NoNetwork!
            using (var http403 = new HttpClient(new FuncHttpHandler((_, _) =>
                       Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden)))))
            using (var updater = new UpdateService(paths, log, http403, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdatesAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.GitHubRateLimited, res.ErrorKind);
                Assert.Equal("Update_Err_GitHubRateLimit", res.ErrorKey);
                Assert.NotEqual("Update_Err_NoNetwork", res.ErrorKey);
            }

            // 2. Internet OK, GitHub connection throws HttpRequestException -> MUST report GitHubUnavailable, NOT NoNetwork!
            using (var httpDown = new HttpClient(new FuncHttpHandler((_, _) =>
                       Task.FromException<HttpResponseMessage>(new HttpRequestException("api.github.com unreachable")))))
            using (var updater = new UpdateService(paths, log, httpDown, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdatesAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.GitHubUnavailable, res.ErrorKind);
                Assert.Equal("Update_Err_ServerUnavailable", res.ErrorKey);
                Assert.NotEqual("Update_Err_NoNetwork", res.ErrorKey);
            }

            // 3. Device truly offline (probe returns false) -> MUST report NoInternet / Update_Err_NoNetwork
            using (var httpOffline = new HttpClient(new FuncHttpHandler((_, _) =>
                       Task.FromException<HttpResponseMessage>(new HttpRequestException("No such host is known")))))
            using (var updater = new UpdateService(paths, log, httpOffline, _ => Task.FromResult(false)))
            {
                var res = await updater.CheckForUpdatesAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.NoInternet, res.ErrorKind);
                Assert.Equal("Update_Err_NoNetwork", res.ErrorKey);
            }

            // 4. TLS error -> MUST report TlsError, NOT NoNetwork!
            using (var httpTls = new HttpClient(new FuncHttpHandler((_, _) =>
                       Task.FromException<HttpResponseMessage>(new HttpRequestException("SSL/TLS handshake failed", new System.Security.Authentication.AuthenticationException("Certificate invalid"))))))
            using (var updater = new UpdateService(paths, log, httpTls, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdatesAsync();
                Assert.False(res.Success);
                Assert.Equal(UpdateErrorKind.TlsError, res.ErrorKind);
                Assert.Equal("Update_Err_Tls", res.ErrorKey);
            }

            // 5. Direct update-manifest.json succeeds even when GitHub API returns 403 rate limit!
            var sha = new string('B', 64);
            var manifestJson = """
                {
                  "schema_version": 1,
                  "platform": "windows",
                  "version": "3.8.0",
                  "tag_name": "v3.8.0",
                  "published_at_utc": "2026-12-11T16:00:00Z",
                  "prerelease": false,
                  "setup_file": "Dare.World.Radio.3.8.0.Setup.exe",
                  "setup_sha256": "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB",
                  "setup_size_bytes": 190000000,
                  "portable_file": "Dare.World.Radio.3.8.0.Portable.zip",
                  "portable_sha256": "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB",
                  "portable_size_bytes": 240000000
                }
                """;
            using (var httpManifestOnly = new HttpClient(new FuncHttpHandler((req, _) =>
                   {
                       var url = req.RequestUri?.ToString() ?? string.Empty;
                       if (url.Contains("update-manifest.json", StringComparison.OrdinalIgnoreCase))
                       {
                           return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                           {
                               Content = new StringContent(manifestJson, Encoding.UTF8, "application/json")
                           });
                       }
                       return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden));
                   })))
            using (var updater = new UpdateService(paths, log, httpManifestOnly, _ => Task.FromResult(true)))
            {
                var res = await updater.CheckForUpdatesAsync();
                Assert.True(res.Success);
                Assert.True(res.IsUpdateAvailable);
                Assert.Equal("3.8.0", res.LatestRelease?.Version);
                Assert.Equal(sha, res.LatestRelease?.ExpectedSha256);
            }

            // 6. Version skip matrix (old versions -> 3.6.0, same version -> not newer)
            Assert.True(UpdateService.IsNewerVersion("2.1.0", "3.6.0"));
            Assert.True(UpdateService.IsNewerVersion("2.8.0", "3.6.0"));
            Assert.True(UpdateService.IsNewerVersion("3.5.0", "3.6.0"));
            Assert.False(UpdateService.IsNewerVersion("3.6.0", "3.6.0"));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task UpdateService_DownloadResumesViaRangeAfterInterruption_AndVerifiesSha256()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_UpdResume_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);

            // Build a valid minimal PE header payload ("MZ" + 4096 bytes)
            var fullPayload = new byte[4096];
            fullPayload[0] = (byte)'M';
            fullPayload[1] = (byte)'Z';
            for (var i = 2; i < fullPayload.Length; i++) fullPayload[i] = (byte)(i % 251);
            var expectedSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fullPayload));

            // Pre-seed a partial .download file simulating an interrupted previous download
            Directory.CreateDirectory(paths.UpdatesDirectory);
            var partialPath = Path.Combine(paths.UpdatesDirectory, "Dare.World.Radio.3.6.0.Setup.exe.download");
            await File.WriteAllBytesAsync(partialPath, fullPayload[..1024]);

            var sawRangeHeader = false;
            using var http = new HttpClient(new FuncHttpHandler((req, _) =>
            {
                var range = req.Headers.Range?.Ranges.FirstOrDefault();
                if (range?.From == 1024)
                {
                    sawRangeHeader = true;
                    var resp = new HttpResponseMessage(System.Net.HttpStatusCode.PartialContent)
                    {
                        Content = new ByteArrayContent(fullPayload[1024..])
                    };
                    resp.Content.Headers.ContentLength = fullPayload.Length - 1024;
                    return Task.FromResult(resp);
                }
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(fullPayload)
                });
            }));

            using var updater = new UpdateService(paths, log, http, _ => Task.FromResult(true));
            var release = new UpdateReleaseInfo
            {
                TagName = "v3.6.0",
                Version = "3.6.0",
                PackageFileName = "Dare.World.Radio.3.6.0.Setup.exe",
                PackageDownloadUrl = "https://github.com/daretadija-code/dare-world-radio/releases/download/v3.6.0/Dare.World.Radio.3.6.0.Setup.exe",
                PackageSizeBytes = fullPayload.Length,
                ExpectedSha256 = expectedSha,
                DeliveryMode = UpdateDeliveryMode.SilentInstaller
            };

            var dl = await updater.DownloadAndVerifyPackageAsync(release);
            Assert.True(dl.Success, dl.ErrorDetail);
            Assert.True(sawRangeHeader, "Updater must send HTTP Range header to resume partial download.");
            Assert.True(dl.ChecksumVerified);
            Assert.Equal(expectedSha, dl.ComputedSha256);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Resources", "Localization")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repo root.");
    }
}
