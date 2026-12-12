// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;

namespace DareWorldRadio.Services;

public sealed class StreamProbeResponse
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public bool IsIcyProtocol { get; init; }
    public string ContentType { get; init; } = string.Empty;
    public string IcyName { get; init; } = string.Empty;
    public int BitrateKbps { get; init; }
    public string FinalUrl { get; init; } = string.Empty;
    public string ErrorDetail { get; init; } = string.Empty;
}

/// <summary>
/// General-purpose local loopback HTTP/ICY bridge for Windows LibVLC stream compatibility.
/// Uses Windows Schannel (.NET TcpClient + SslStream) so streams that return SHOUTcast v1 "ICY 200 OK"
/// over HTTPS/TLS, use strict CDN User-Agent rules, or have GnuTLS certificate/cipher incompatibilities
/// are transparently normalized to clean HTTP/1.0 200 OK audio for LibVLC while extracting ICY track metadata live.
/// </summary>
public sealed class LocalStreamProxyService : IDisposable
{
    public const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private readonly LogService _log;
    private readonly ConcurrentDictionary<string, ProxySession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _startLock = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _serverCts;
    private int _port;
    private bool _disposed;

    public event EventHandler<string>? IcyMetadataReceived;

    private sealed record ProxySession(string UpstreamUrl, long PlaybackSessionId);

    public LocalStreamProxyService(LogService log)
    {
        _log = log;
    }

    public int ListeningPort => _port;

    public string CreateBridgeUrl(string upstreamUrl, long playbackSessionId)
    {
        EnsureStarted();
        var token = Guid.NewGuid().ToString("N");
        _sessions[token] = new ProxySession(upstreamUrl.Trim(), playbackSessionId);

        // Keep dictionary bounded to most recent sessions
        if (_sessions.Count > 16)
        {
            foreach (var key in _sessions.Keys.Take(_sessions.Count - 8))
            {
                if (!string.Equals(key, token, StringComparison.OrdinalIgnoreCase))
                    _sessions.TryRemove(key, out _);
            }
        }

        return $"http://127.0.0.1:{_port}/stream/{token}";
    }

    public bool IsBridgeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || _port <= 0) return false;
        return url.StartsWith($"http://127.0.0.1:{_port}/stream/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Probes an HTTP/HTTPS audio stream using raw sockets + Windows Schannel TLS,
    /// supporting both standard HTTP/1.x 200 OK and legacy SHOUTcast "ICY 200 OK" over HTTPS/HTTP.
    /// </summary>
    public static async Task<StreamProbeResponse> ProbeRawStreamAsync(string url, CancellationToken ct = default)
    {
        try
        {
            using var upstream = await OpenUpstreamAsync(url, requestIcyMeta: true, ct);
            return new StreamProbeResponse
            {
                Success = upstream.StatusCode is >= 200 and < 300,
                StatusCode = upstream.StatusCode,
                IsIcyProtocol = upstream.IsIcyStatusLine,
                ContentType = upstream.ContentType,
                IcyName = upstream.IcyName,
                BitrateKbps = upstream.BitrateKbps,
                FinalUrl = upstream.FinalUrl
            };
        }
        catch (Exception ex)
        {
            return new StreamProbeResponse
            {
                Success = false,
                FinalUrl = url,
                ErrorDetail = ex.Message
            };
        }
    }

    private void EnsureStarted()
    {
        if (_listener is not null) return;
        lock (_startLock)
        {
            if (_listener is not null || _disposed) return;
            _serverCts = new CancellationTokenSource();
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            _port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _listener = listener;
            _log.Info($"Local HTTP/ICY stream bridge listening on 127.0.0.1:{_port}.");
            _ = Task.Run(() => AcceptLoopAsync(listener, _serverCts.Token));
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && !_disposed)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.Warn($"Local stream bridge accept error: {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                await using var clientStream = client.GetStream();

                var requestLine = await ReadAsciiLineAsync(clientStream, ct);
                if (string.IsNullOrWhiteSpace(requestLine)) return;

                // Drain remaining request headers from LibVLC
                while (true)
                {
                    var line = await ReadAsciiLineAsync(clientStream, ct);
                    if (string.IsNullOrEmpty(line)) break;
                }

                // Expected: GET /stream/<token> HTTP/1.1
                var parts = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || !parts[1].StartsWith("/stream/", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteSimpleErrorAsync(clientStream, "404 Not Found", ct);
                    return;
                }

                var token = parts[1]["/stream/".Length..].Split('?')[0].Trim();
                if (!_sessions.TryGetValue(token, out var session))
                {
                    await WriteSimpleErrorAsync(clientStream, "404 Not Found", ct);
                    return;
                }

                using var upstream = await OpenUpstreamAsync(session.UpstreamUrl, requestIcyMeta: true, ct);
                if (upstream.StatusCode is < 200 or >= 300)
                {
                    await WriteSimpleErrorAsync(clientStream, $"{upstream.StatusCode} Upstream Error", ct);
                    return;
                }

                // Emit clean HTTP/1.0 200 OK headers to LibVLC (translating ICY 200 OK -> HTTP/1.0 200 OK)
                var respHeader = new StringBuilder();
                respHeader.Append("HTTP/1.0 200 OK\r\n");
                respHeader.Append($"Content-Type: {(string.IsNullOrWhiteSpace(upstream.ContentType) ? "audio/mpeg" : upstream.ContentType)}\r\n");
                if (!string.IsNullOrWhiteSpace(upstream.IcyName))
                    respHeader.Append($"icy-name: {upstream.IcyName}\r\n");
                if (upstream.BitrateKbps > 0)
                    respHeader.Append($"icy-br: {upstream.BitrateKbps}\r\n");
                respHeader.Append("Cache-Control: no-cache\r\n");
                respHeader.Append("Connection: close\r\n\r\n");

                var headerBytes = Encoding.ASCII.GetBytes(respHeader.ToString());
                await clientStream.WriteAsync(headerBytes, ct);
                await clientStream.FlushAsync(ct);

                if (upstream.IcyMetaInt > 0)
                {
                    await PumpIcyDemuxedAsync(upstream, clientStream, ct);
                }
                else
                {
                    await PumpRawAsync(upstream, clientStream, ct);
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (SocketException) { }
            catch (Exception ex)
            {
                _log.Warn($"Local stream bridge session ended: {ex.Message}");
            }
        }
    }

    private async Task PumpRawAsync(UpstreamConnection upstream, Stream downstream, CancellationToken ct)
    {
        if (upstream.InitialBodyCount > 0)
        {
            await downstream.WriteAsync(upstream.InitialBodyBuffer.AsMemory(0, upstream.InitialBodyCount), ct);
        }

        var buffer = new byte[16384];
        while (!ct.IsCancellationRequested)
        {
            var read = await upstream.Stream.ReadAsync(buffer, ct);
            if (read <= 0) break;
            await downstream.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }

    private async Task PumpIcyDemuxedAsync(UpstreamConnection upstream, Stream downstream, CancellationToken ct)
    {
        var metaInt = upstream.IcyMetaInt;
        var audioRemaining = metaInt;
        var readBuf = new byte[16384];
        var metaBuf = new byte[4096];

        // Wrap initial buffered bytes + live stream in a simple reader
        var initialOffset = 0;
        var initialCount = upstream.InitialBodyCount;

        async ValueTask<int> ReadNextAsync(byte[] dst, int off, int maxLen)
        {
            if (initialOffset < initialCount)
            {
                var take = Math.Min(maxLen, initialCount - initialOffset);
                Buffer.BlockCopy(upstream.InitialBodyBuffer, initialOffset, dst, off, take);
                initialOffset += take;
                return take;
            }
            return await upstream.Stream.ReadAsync(dst.AsMemory(off, maxLen), ct);
        }

        async ValueTask<bool> ReadExactAsync(byte[] dst, int length)
        {
            var got = 0;
            while (got < length)
            {
                var n = await ReadNextAsync(dst, got, length - got);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        var lenByte = new byte[1];
        while (!ct.IsCancellationRequested)
        {
            var toRead = Math.Min(readBuf.Length, audioRemaining);
            var n = await ReadNextAsync(readBuf, 0, toRead);
            if (n <= 0) break;

            await downstream.WriteAsync(readBuf.AsMemory(0, n), ct);
            audioRemaining -= n;

            if (audioRemaining == 0)
            {
                if (!await ReadExactAsync(lenByte, 1)) break;
                var metaLen = lenByte[0] * 16;
                if (metaLen > 0)
                {
                    if (metaLen > metaBuf.Length) metaBuf = new byte[metaLen];
                    if (!await ReadExactAsync(metaBuf, metaLen)) break;

                    var payload = NowPlayingMetadataParser.DecodeIcyBytes(metaBuf, 0, metaLen);
                    var streamTitle = NowPlayingMetadataParser.ExtractStreamTitleFromIcyPayload(payload);
                    if (!string.IsNullOrWhiteSpace(streamTitle))
                    {
                        IcyMetadataReceived?.Invoke(this, streamTitle);
                    }
                }
                audioRemaining = metaInt;
            }
        }
    }

    private sealed class UpstreamConnection : IDisposable
    {
        public required TcpClient TcpClient { get; init; }
        public required Stream Stream { get; init; }
        public required int StatusCode { get; init; }
        public required bool IsIcyStatusLine { get; init; }
        public required string ContentType { get; init; }
        public required string IcyName { get; init; }
        public required int BitrateKbps { get; init; }
        public required int IcyMetaInt { get; init; }
        public required string FinalUrl { get; init; }
        public required byte[] InitialBodyBuffer { get; init; }
        public required int InitialBodyCount { get; init; }

        public void Dispose()
        {
            try { Stream.Dispose(); } catch { }
            try { TcpClient.Dispose(); } catch { }
        }
    }

    private static async Task<UpstreamConnection> OpenUpstreamAsync(string startUrl, bool requestIcyMeta, CancellationToken ct)
    {
        var currentUrl = startUrl;
        for (var hop = 0; hop < 6; hop++)
        {
            if (!Uri.TryCreate(currentUrl, UriKind.Absolute, out var uri))
                throw new InvalidOperationException($"Invalid stream URL: {currentUrl}");

            var isHttps = uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase);
            var port = uri.IsDefaultPort ? (isHttps ? 443 : 80) : uri.Port;
            var tcp = new TcpClient { NoDelay = true };

            try
            {
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                connectCts.CancelAfter(TimeSpan.FromSeconds(10));
                await tcp.ConnectAsync(uri.Host, port, connectCts.Token);

                Stream stream = tcp.GetStream();
                if (isHttps)
                {
                    var ssl = new SslStream(stream, leaveInnerStreamOpen: false);
                    var sslOptions = new SslClientAuthenticationOptions
                    {
                        TargetHost = uri.Host,
                        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
                    };
                    await ssl.AuthenticateAsClientAsync(sslOptions, connectCts.Token);
                    stream = ssl;
                }

                var pathAndQuery = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;
                var hostHeader = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{port}";
                var reqBuilder = new StringBuilder();
                reqBuilder.Append($"GET {pathAndQuery} HTTP/1.1\r\n");
                reqBuilder.Append($"Host: {hostHeader}\r\n");
                reqBuilder.Append($"User-Agent: {BrowserUserAgent}\r\n");
                reqBuilder.Append("Accept: */*\r\n");
                if (requestIcyMeta)
                    reqBuilder.Append("Icy-MetaData: 1\r\n");
                reqBuilder.Append("Connection: close\r\n\r\n");

                var reqBytes = Encoding.ASCII.GetBytes(reqBuilder.ToString());
                await stream.WriteAsync(reqBytes, connectCts.Token);
                await stream.FlushAsync(connectCts.Token);

                // Read header block up to \r\n\r\n (or \n\n)
                var raw = new byte[16384];
                var total = 0;
                var headerEnd = -1;
                var sepLen = 4;
                while (total < raw.Length)
                {
                    var n = await stream.ReadAsync(raw.AsMemory(total, raw.Length - total), connectCts.Token);
                    if (n <= 0) break;
                    total += n;

                    headerEnd = FindHeaderTerminator(raw, total, out sepLen);
                    if (headerEnd >= 0) break;
                }

                if (headerEnd < 0)
                {
                    throw new IOException("Upstream server did not return valid HTTP/ICY headers.");
                }

                var headerText = Encoding.Latin1.GetString(raw, 0, headerEnd);
                var lines = headerText.Split(["\r\n", "\n"], StringSplitOptions.None);
                var statusLine = lines.Length > 0 ? lines[0].Trim() : string.Empty;

                var isIcy = statusLine.StartsWith("ICY ", StringComparison.OrdinalIgnoreCase);
                var statusCode = ParseStatusCode(statusLine);

                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 1; i < lines.Length; i++)
                {
                    var colon = lines[i].IndexOf(':');
                    if (colon <= 0) continue;
                    var key = lines[i][..colon].Trim();
                    var val = lines[i][(colon + 1)..].Trim();
                    headers[key] = val;
                }

                if (statusCode is 301 or 302 or 303 or 307 or 308 &&
                    headers.TryGetValue("Location", out var location) &&
                    !string.IsNullOrWhiteSpace(location))
                {
                    stream.Dispose();
                    tcp.Dispose();
                    currentUrl = new Uri(uri, location).ToString();
                    continue;
                }

                var bodyStart = headerEnd + sepLen;
                var bodyCount = Math.Max(0, total - bodyStart);
                var initialBody = new byte[bodyCount];
                if (bodyCount > 0)
                {
                    Buffer.BlockCopy(raw, bodyStart, initialBody, 0, bodyCount);
                }

                headers.TryGetValue("content-type", out var contentType);
                headers.TryGetValue("icy-name", out var icyName);
                var bitrate = headers.TryGetValue("icy-br", out var brStr) && int.TryParse(brStr, out var br) ? br : 0;
                var metaInt = headers.TryGetValue("icy-metaint", out var miStr) && int.TryParse(miStr, out var mi) && mi > 0 ? mi : 0;

                return new UpstreamConnection
                {
                    TcpClient = tcp,
                    Stream = stream,
                    StatusCode = statusCode,
                    IsIcyStatusLine = isIcy,
                    ContentType = contentType ?? string.Empty,
                    IcyName = NowPlayingMetadataParser.RepairMojibake(icyName),
                    BitrateKbps = bitrate,
                    IcyMetaInt = metaInt,
                    FinalUrl = currentUrl,
                    InitialBodyBuffer = initialBody,
                    InitialBodyCount = bodyCount
                };
            }
            catch
            {
                tcp.Dispose();
                throw;
            }
        }

        throw new IOException("Too many redirects while connecting to radio stream.");
    }

    private static int FindHeaderTerminator(byte[] buf, int length, out int separatorLength)
    {
        for (var i = 0; i <= length - 4; i++)
        {
            if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
            {
                separatorLength = 4;
                return i;
            }
        }
        for (var i = 0; i <= length - 2; i++)
        {
            if (buf[i] == '\n' && buf[i + 1] == '\n')
            {
                separatorLength = 2;
                return i;
            }
        }
        separatorLength = 0;
        return -1;
    }

    private static int ParseStatusCode(string statusLine)
    {
        var parts = statusLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && int.TryParse(parts[1], out var code))
            return code;
        return 0;
    }

    private static async Task<string> ReadAsciiLineAsync(Stream stream, CancellationToken ct)
    {
        var bytes = new List<byte>(128);
        var b = new byte[1];
        while (bytes.Count < 4096)
        {
            var n = await stream.ReadAsync(b, ct);
            if (n <= 0) break;
            if (b[0] == '\n') break;
            if (b[0] != '\r') bytes.Add(b[0]);
        }
        return Encoding.ASCII.GetString(bytes.ToArray());
    }

    private static async Task WriteSimpleErrorAsync(Stream stream, string status, CancellationToken ct)
    {
        var msg = Encoding.ASCII.GetBytes($"HTTP/1.0 {status}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(msg, ct);
        await stream.FlushAsync(ct);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _serverCts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        try { _serverCts?.Dispose(); } catch { }
        _sessions.Clear();
    }
}
