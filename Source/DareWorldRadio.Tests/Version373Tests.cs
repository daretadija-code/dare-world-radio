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

public sealed class Version373Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Resources", "Localization")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root.");
    }

    [Fact]
    public void LibVlcInitOptions_373_OptimizeResamplerPrefetchClockAndDiagnostics()
    {
        var opts = RadioPlayerService.BuildLibVlcInitOptions();
        Assert.Contains("--aout=mmdevice", opts);
        Assert.Contains("--audio-resampler=speex_resampler", opts);
        Assert.Contains("--speex-resampler-quality=5", opts);
        Assert.DoesNotContain("--speex-resampler-quality=10", opts);
        // Guard against --http-continuous / oversized prefetch-read-size regressions that caused timing drift & lost audio buffers
        Assert.DoesNotContain("--http-continuous", opts);
        Assert.DoesNotContain("--prefetch-read-size=65536", opts);
        Assert.Contains("--no-audio-time-stretch", opts);
        Assert.Contains("--stereo-mode=1", opts);
        Assert.Contains("--verbose=1", opts);
    }

    [Fact]
    public void RecommendedCachingMs_SelectsOptimalPerFormatCachingWithoutBlindInflation()
    {
        // Standard MP3 / OGG stays crisp at 2500 ms
        Assert.Equal(2500, RadioPlayerService.GetRecommendedCachingMs("https://stream.example.rs/live.mp3", "MP3"));
        Assert.Equal(2500, RadioPlayerService.GetRecommendedCachingMs("https://stream.example.rs/stream.ogg", "OGG"));
        // AAC / AAC+ / HE-AAC gets 3000 ms for bursty ADTS / SBR headers
        Assert.Equal(3000, RadioPlayerService.GetRecommendedCachingMs("https://stream.example.rs/live", "AAC+"));
        Assert.Equal(3000, RadioPlayerService.GetRecommendedCachingMs("https://stream.example.rs/live.aac", "MP3"));
        // HLS (.m3u8) gets 4000 ms for segmented playlists
        Assert.Equal(4000, RadioPlayerService.GetRecommendedCachingMs("https://cdn.example.rs/live/index.m3u8", "AAC"));
    }

    [Fact]
    public void AudioEqualizerEngine_RequiresPostPlayApply_IsFalseForDefaultFlatStereo()
    {
        var flat = new EqualizerSettings();
        Assert.False(AudioEqualizerEngine.RequiresPostPlayApply(flat));
        Assert.False(AudioEqualizerEngine.RequiresPostPlayApply(null));

        var eqEnabled = new EqualizerSettings { Enabled = true };
        Assert.True(AudioEqualizerEngine.RequiresPostPlayApply(eqEnabled));

        var balanced = new EqualizerSettings { Enabled = false, Balance = -25 };
        Assert.True(AudioEqualizerEngine.RequiresPostPlayApply(balanced));
    }

    [Fact]
    public async Task LocalStreamProxyService_DecodesChunkedTransferEncoding_AndDispatchesIcyMetadataAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v373_chunked_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            using var proxy = new LocalStreamProxyService(log);

            using var mockServer = new TcpListener(IPAddress.Loopback, 0);
            mockServer.Start();
            var mockPort = ((IPEndPoint)mockServer.LocalEndpoint).Port;

            var serverTask = Task.Run(async () =>
            {
                using var client = await mockServer.AcceptTcpClientAsync();
                await using var stream = client.GetStream();
                var reqBuf = new byte[1024];
                _ = await stream.ReadAsync(reqBuf);

                var headers =
                    "HTTP/1.1 200 OK\r\n" +
                    "Content-Type: audio/aacp\r\n" +
                    "Transfer-Encoding: chunked\r\n" +
                    "icy-name:Mock Chunked AAC+\r\n" +
                    "icy-br:64\r\n" +
                    "icy-metaint:16\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(headers));

                // Assemble logical ICY stream: 16 bytes 0x33 + metadata block + 16 bytes 0x77
                var metaText = "StreamTitle='Zdravko Colic - April u Beogradu';";
                var metaBytes = Encoding.UTF8.GetBytes(metaText);
                var blocks = (metaBytes.Length + 15) / 16;
                var paddedMeta = new byte[blocks * 16];
                Buffer.BlockCopy(metaBytes, 0, paddedMeta, 0, metaBytes.Length);

                using var logical = new MemoryStream();
                logical.Write(Enumerable.Repeat((byte)0x33, 16).ToArray());
                logical.WriteByte((byte)blocks);
                logical.Write(paddedMeta);
                logical.Write(Enumerable.Repeat((byte)0x77, 16).ToArray());
                var rawPayload = logical.ToArray();

                // Split logical stream across 3 uneven HTTP/1.1 chunks (including a chunk extension)
                async Task WriteChunkAsync(ReadOnlyMemory<byte> slice, string ext = "")
                {
                    var sizeHeader = Encoding.ASCII.GetBytes($"{slice.Length:X}{ext}\r\n");
                    await stream.WriteAsync(sizeHeader);
                    await stream.WriteAsync(slice);
                    await stream.WriteAsync(Encoding.ASCII.GetBytes("\r\n"));
                }

                await WriteChunkAsync(rawPayload.AsMemory(0, 10), ";ext=1");
                await WriteChunkAsync(rawPayload.AsMemory(10, 25));
                await WriteChunkAsync(rawPayload.AsMemory(35));
                await stream.WriteAsync(Encoding.ASCII.GetBytes("0\r\n\r\n"));
                await stream.FlushAsync();
            });

            var receivedMeta = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            proxy.IcyMetadataReceived += (_, title) => receivedMeta.TrySetResult(title);

            var bridgeUrl = proxy.CreateBridgeUrl($"http://127.0.0.1:{mockPort}/live.aacp", 10);
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5) };
            var resp = await http.GetAsync(bridgeUrl);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

            var audioBytes = await resp.Content.ReadAsByteArrayAsync();
            Assert.Equal(32, audioBytes.Length);
            Assert.All(audioBytes.Take(16), b => Assert.Equal((byte)0x33, b));
            Assert.All(audioBytes.Skip(16), b => Assert.Equal((byte)0x77, b));

            var title = await receivedMeta.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal("Zdravko Colic - April u Beogradu", title);

            await serverTask.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task LocalStreamProxyService_RecoversFromShoutcastHtmlStatusPageTrap_ViaSemicolonRetry()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v373_sc_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            using var proxy = new LocalStreamProxyService(log);

            using var mockServer = new TcpListener(IPAddress.Loopback, 0);
            mockServer.Start();
            var mockPort = ((IPEndPoint)mockServer.LocalEndpoint).Port;
            var requestLines = new List<string>();

            var serverTask = Task.Run(async () =>
            {
                for (var connIdx = 0; connIdx < 2; connIdx++)
                {
                    using var client = await mockServer.AcceptTcpClientAsync();
                    await using var stream = client.GetStream();
                    var reqBuf = new byte[2048];
                    var n = await stream.ReadAsync(reqBuf);
                    var reqText = Encoding.ASCII.GetString(reqBuf, 0, n);
                    var firstLine = reqText.Split("\r\n")[0];
                    requestLines.Add(firstLine);

                    if (firstLine.StartsWith("GET / ", StringComparison.Ordinal))
                    {
                        var htmlResp =
                            "HTTP/1.0 200 OK\r\n" +
                            "Content-Type: text/html\r\n\r\n" +
                            "<html><body>SHOUTcast Server Status</body></html>";
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(htmlResp));
                    }
                    else
                    {
                        var audioResp =
                            "ICY 200 OK\r\n" +
                            "content-type:audio/mpeg\r\n" +
                            "icy-name:Klik FM Kula Mock\r\n" +
                            "icy-br:128\r\n\r\n";
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(audioResp));
                        await stream.WriteAsync(Enumerable.Repeat((byte)0xAB, 64).ToArray());
                    }
                    await stream.FlushAsync();
                }
            });

            var bridgeUrl = proxy.CreateBridgeUrl($"http://127.0.0.1:{mockPort}/", 20);
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5) };
            var resp = await http.GetAsync(bridgeUrl);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

            var audioBytes = await resp.Content.ReadAsByteArrayAsync();
            Assert.Equal(64, audioBytes.Length);
            Assert.All(audioBytes, b => Assert.Equal((byte)0xAB, b));
            Assert.Equal(2, requestLines.Count);
            Assert.Contains("GET /;", requestLines[1]);

            await serverTask.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void RadioPlayerService_DiagnosticsSnapshot_ReturnsSafeDefaultsWhenIdle()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v373_diag_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            var db = new DatabaseService(paths, log);
            using var player = new RadioPlayerService(log, db, settings);

            var diag = player.GetPlaybackDiagnostics();
            Assert.Equal(string.Empty, diag.StationName);
            Assert.Equal(0, diag.PlayedAudioBuffers);
            Assert.Equal(0, diag.LostAudioBuffers);
            Assert.Equal(0, diag.MidStreamRebufferCount);
            Assert.Equal(0, diag.LibVlcAudioWarningCount);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}
