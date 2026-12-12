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

    private const int SocketBufferBytes = 131072;
    private static readonly TimeSpan UpstreamReadTimeout = TimeSpan.FromSeconds(30);

    private readonly LogService _log;
    private readonly ConcurrentDictionary<string, ProxySession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _activeClients = new(StringComparer.OrdinalIgnoreCase);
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

    /// <summary>
    /// Immediately cancels any active upstream bridge relay belonging to an older playback session
    /// so station switching, pausing, or stopping never leaves stale sockets consuming bandwidth.
    /// </summary>
    public void CancelSessionsExcept(long activePlaybackSessionId)
    {
        foreach (var kv in _sessions.ToArray())
        {
            if (kv.Value.PlaybackSessionId == activePlaybackSessionId) continue;
            _sessions.TryRemove(kv.Key, out _);
            if (_activeClients.TryRemove(kv.Key, out var clientCts))
            {
                try { clientCts.Cancel(); } catch { }
                try { clientCts.Dispose(); } catch { }
            }
        }
    }

    /// <summary>
    /// Immediately cancels all active upstream bridge connections.
    /// </summary>
    public void CancelAllSessions()
    {
        _sessions.Clear();
        foreach (var kv in _activeClients.ToArray())
        {
            if (_activeClients.TryRemove(kv.Key, out var clientCts))
            {
                try { clientCts.Cancel(); } catch { }
                try { clientCts.Dispose(); } catch { }
            }
        }
    }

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
        string? registeredToken = null;
        CancellationTokenSource? sessionCts = null;
        using (client)
        {
            try
            {
                client.NoDelay = true;
                client.SendBufferSize = SocketBufferBytes;
                client.ReceiveBufferSize = SocketBufferBytes;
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

                sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                registeredToken = token;
                if (_activeClients.TryGetValue(token, out var prevCts))
                {
                    try { prevCts.Cancel(); } catch { }
                    try { prevCts.Dispose(); } catch { }
                }
                _activeClients[token] = sessionCts;
                var relayCt = sessionCts.Token;

                using var upstream = await OpenUpstreamAsync(session.UpstreamUrl, requestIcyMeta: true, relayCt);
                if (upstream.StatusCode is < 200 or >= 300)
                {
                    await WriteSimpleErrorAsync(clientStream, $"{upstream.StatusCode} Upstream Error", relayCt);
                    return;
                }

                _log.Info($"Local stream bridge connected: url='{upstream.FinalUrl}', status={upstream.StatusCode}, icy={upstream.IsIcyStatusLine}, chunked={upstream.IsChunked}, contentType='{upstream.ContentType}', metaInt={upstream.IcyMetaInt}, br={upstream.BitrateKbps}");

                // Emit clean HTTP/1.0 200 OK headers to LibVLC (translating ICY 200 OK -> HTTP/1.0 200 OK
                // and stripping Transfer-Encoding: chunked so LibVLC receives a pure continuous audio stream).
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
                await clientStream.WriteAsync(headerBytes, relayCt);
                await clientStream.FlushAsync(relayCt);

                var payloadReader = new UpstreamPayloadReader(upstream);
                if (upstream.IcyMetaInt > 0)
                {
                    await PumpIcyDemuxedAsync(payloadReader, upstream.IcyMetaInt, clientStream, relayCt);
                }
                else
                {
                    await PumpRawAsync(payloadReader, clientStream, relayCt);
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (SocketException) { }
            catch (Exception ex)
            {
                _log.Warn($"Local stream bridge session ended: {ex.Message}");
            }
            finally
            {
                if (registeredToken is not null && sessionCts is not null)
                {
                    if (_activeClients.TryGetValue(registeredToken, out var current) && ReferenceEquals(current, sessionCts))
                    {
                        _activeClients.TryRemove(registeredToken, out _);
                    }
                    try { sessionCts.Dispose(); } catch { }
                }
            }
        }
    }

    private void DispatchIcyMetadataAsync(string streamTitle)
    {
        var handler = IcyMetadataReceived;
        if (handler is null || _disposed) return;
        // Dispatch off the audio pumping loop so UI/ViewModel/Recording handlers can never stall stream delivery.
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { handler.Invoke(this, streamTitle); } catch { }
        });
    }

    private static async Task PumpRawAsync(UpstreamPayloadReader reader, Stream downstream, CancellationToken ct)
    {
        var buffer = new byte[16384];
        while (!ct.IsCancellationRequested)
        {
            var read = await reader.ReadPayloadAsync(buffer, 0, buffer.Length, ct);
            if (read <= 0) break;
            await downstream.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }

    private async Task PumpIcyDemuxedAsync(UpstreamPayloadReader reader, int metaInt, Stream downstream, CancellationToken ct)
    {
        var audioRemaining = metaInt;
        var readBuf = new byte[16384];
        var metaBuf = new byte[4096];
        var lenByte = new byte[1];

        while (!ct.IsCancellationRequested)
        {
            var toRead = Math.Min(readBuf.Length, audioRemaining);
            var n = await reader.ReadPayloadAsync(readBuf, 0, toRead, ct);
            if (n <= 0) break;

            await downstream.WriteAsync(readBuf.AsMemory(0, n), ct);
            audioRemaining -= n;

            if (audioRemaining == 0)
            {
                if (!await reader.ReadExactPayloadAsync(lenByte, 1, ct)) break;
                var metaLen = lenByte[0] * 16;
                if (metaLen > 0)
                {
                    if (metaLen > metaBuf.Length) metaBuf = new byte[metaLen];
                    if (!await reader.ReadExactPayloadAsync(metaBuf, metaLen, ct)) break;

                    var payload = NowPlayingMetadataParser.DecodeIcyBytes(metaBuf, 0, metaLen);
                    var streamTitle = NowPlayingMetadataParser.ExtractStreamTitleFromIcyPayload(payload);
                    if (!string.IsNullOrWhiteSpace(streamTitle))
                    {
                        DispatchIcyMetadataAsync(streamTitle);
                    }
                }
                audioRemaining = metaInt;
            }
        }
    }

    /// <summary>
    /// Reads decoded body payload bytes from an upstream HTTP/ICY connection, transparently
    /// unwrapping initial pre-read bytes and HTTP/1.1 Transfer-Encoding: chunked framing so
    /// raw chunk-size markers never corrupt MP3/AAC audio decoders.
    /// </summary>
    private sealed class UpstreamPayloadReader
    {
        private readonly UpstreamConnection _upstream;
        private readonly bool _isChunked;
        private readonly byte[] _rawBuf = new byte[16384];
        private int _rawOffset;
        private int _rawCount;
        private int _chunkRemaining;
        private bool _chunkFinished;
        private bool _hasReadFirstChunk;

        public UpstreamPayloadReader(UpstreamConnection upstream)
        {
            _upstream = upstream;
            _isChunked = upstream.IsChunked;
            if (upstream.InitialBodyCount > 0)
            {
                var copyLen = Math.Min(upstream.InitialBodyCount, _rawBuf.Length);
                Buffer.BlockCopy(upstream.InitialBodyBuffer, 0, _rawBuf, 0, copyLen);
                _rawOffset = 0;
                _rawCount = copyLen;
            }
        }

        public async ValueTask<int> ReadPayloadAsync(byte[] dst, int off, int maxLen, CancellationToken ct)
        {
            if (!_isChunked)
            {
                if (_rawOffset < _rawCount)
                {
                    var take = Math.Min(maxLen, _rawCount - _rawOffset);
                    Buffer.BlockCopy(_rawBuf, _rawOffset, dst, off, take);
                    _rawOffset += take;
                    return take;
                }
                return await ReadUpstreamWithTimeoutAsync(_upstream.Stream, dst, off, maxLen, ct);
            }

            if (_chunkFinished) return 0;

            while (_chunkRemaining == 0)
            {
                if (_hasReadFirstChunk)
                {
                    // Consume trailing CRLF after the previous chunk payload
                    await ConsumeChunkTerminatorAsync(ct);
                }

                var sizeLine = await ReadRawLineAsync(ct);
                if (sizeLine is null)
                {
                    _chunkFinished = true;
                    return 0;
                }

                var semi = sizeLine.IndexOf(';');
                var hexPart = (semi >= 0 ? sizeLine[..semi] : sizeLine).Trim();
                if (!int.TryParse(hexPart, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var chunkSize) || chunkSize <= 0)
                {
                    _chunkFinished = true;
                    return 0;
                }

                _hasReadFirstChunk = true;
                _chunkRemaining = chunkSize;
            }

            var toRead = Math.Min(maxLen, _chunkRemaining);
            var n = await ReadBufferedRawAsync(dst, off, toRead, ct);
            if (n <= 0)
            {
                _chunkFinished = true;
                return 0;
            }

            _chunkRemaining -= n;
            return n;
        }

        public async ValueTask<bool> ReadExactPayloadAsync(byte[] dst, int length, CancellationToken ct)
        {
            var got = 0;
            while (got < length)
            {
                var n = await ReadPayloadAsync(dst, got, length - got, ct);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        private async ValueTask<int> ReadBufferedRawAsync(byte[] dst, int off, int maxLen, CancellationToken ct)
        {
            if (_rawOffset < _rawCount)
            {
                var take = Math.Min(maxLen, _rawCount - _rawOffset);
                Buffer.BlockCopy(_rawBuf, _rawOffset, dst, off, take);
                _rawOffset += take;
                return take;
            }

            if (maxLen >= _rawBuf.Length / 2)
            {
                return await ReadUpstreamWithTimeoutAsync(_upstream.Stream, dst, off, maxLen, ct);
            }

            var filled = await ReadUpstreamWithTimeoutAsync(_upstream.Stream, _rawBuf, 0, _rawBuf.Length, ct);
            if (filled <= 0) return 0;
            _rawOffset = 0;
            _rawCount = filled;
            var takeNow = Math.Min(maxLen, _rawCount);
            Buffer.BlockCopy(_rawBuf, 0, dst, off, takeNow);
            _rawOffset = takeNow;
            return takeNow;
        }

        private async ValueTask<int> ReadByteAsync(CancellationToken ct)
        {
            if (_rawOffset >= _rawCount)
            {
                var filled = await ReadUpstreamWithTimeoutAsync(_upstream.Stream, _rawBuf, 0, _rawBuf.Length, ct);
                if (filled <= 0) return -1;
                _rawOffset = 0;
                _rawCount = filled;
            }
            return _rawBuf[_rawOffset++];
        }

        private async ValueTask ConsumeChunkTerminatorAsync(CancellationToken ct)
        {
            var b = await ReadByteAsync(ct);
            if (b == '\r')
            {
                _ = await ReadByteAsync(ct);
            }
        }

        private async ValueTask<string?> ReadRawLineAsync(CancellationToken ct)
        {
            var sb = new StringBuilder(32);
            while (sb.Length < 1024)
            {
                var b = await ReadByteAsync(ct);
                if (b < 0) return sb.Length == 0 ? null : sb.ToString();
                if (b == '\n') break;
                if (b != '\r') sb.Append((char)b);
            }
            return sb.ToString();
        }

        private static async ValueTask<int> ReadUpstreamWithTimeoutAsync(Stream stream, byte[] dst, int off, int len, CancellationToken ct)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(UpstreamReadTimeout);
            try
            {
                return await stream.ReadAsync(dst.AsMemory(off, len), timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new IOException($"Upstream radio stream stalled for more than {(int)UpstreamReadTimeout.TotalSeconds}s.");
            }
        }
    }

    private sealed class UpstreamConnection : IDisposable
    {
        public required TcpClient TcpClient { get; init; }
        public required Stream Stream { get; init; }
        public required int StatusCode { get; init; }
        public required bool IsIcyStatusLine { get; init; }
        public required bool IsChunked { get; init; }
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
        var useAudioPlayerUa = false;
        var triedShoutcastSemicolon = false;

        for (var hop = 0; hop < 8; hop++)
        {
            if (!Uri.TryCreate(currentUrl, UriKind.Absolute, out var uri))
                throw new InvalidOperationException($"Invalid stream URL: {currentUrl}");

            var isHttps = uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase);
            var port = uri.IsDefaultPort ? (isHttps ? 443 : 80) : uri.Port;
            var tcp = new TcpClient
            {
                NoDelay = true,
                ReceiveBufferSize = SocketBufferBytes,
                SendBufferSize = SocketBufferBytes
            };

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
                var userAgent = useAudioPlayerUa
                    ? $"DareWorldRadio/{LicenseContentProvider.AppVersion}"
                    : BrowserUserAgent;
                var reqBuilder = new StringBuilder();
                reqBuilder.Append($"GET {pathAndQuery} HTTP/1.1\r\n");
                reqBuilder.Append($"Host: {hostHeader}\r\n");
                reqBuilder.Append($"User-Agent: {userAgent}\r\n");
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

                headers.TryGetValue("content-type", out var contentType);

                // Legacy SHOUTcast v1/v2 servers return an HTML status page (or redirect to /index.html?sid=1)
                // when requested with a Mozilla/5.0 User-Agent at root "/".
                // Automatically retry once against the original startUrl with "/;" and an audio-player User-Agent.
                if (statusCode is >= 200 and < 300 &&
                    !isIcy &&
                    !triedShoutcastSemicolon &&
                    !string.IsNullOrWhiteSpace(contentType) &&
                    contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
                {
                    stream.Dispose();
                    tcp.Dispose();
                    triedShoutcastSemicolon = true;
                    useAudioPlayerUa = true;
                    var baseStart = startUrl.Trim();
                    currentUrl = baseStart.Contains(';', StringComparison.Ordinal)
                        ? baseStart
                        : (baseStart.EndsWith('/') ? baseStart + ";" : baseStart + "/;");
                    continue;
                }

                var bodyStart = headerEnd + sepLen;
                var bodyCount = Math.Max(0, total - bodyStart);
                var initialBody = new byte[bodyCount];
                if (bodyCount > 0)
                {
                    Buffer.BlockCopy(raw, bodyStart, initialBody, 0, bodyCount);
                }

                headers.TryGetValue("icy-name", out var icyName);
                var isChunked = headers.TryGetValue("transfer-encoding", out var te) &&
                                te.Contains("chunked", StringComparison.OrdinalIgnoreCase);
                var bitrate = headers.TryGetValue("icy-br", out var brStr) && int.TryParse(brStr, out var br) ? br : 0;
                var metaInt = headers.TryGetValue("icy-metaint", out var miStr) && int.TryParse(miStr, out var mi) && mi > 0 ? mi : 0;

                return new UpstreamConnection
                {
                    TcpClient = tcp,
                    Stream = stream,
                    StatusCode = statusCode,
                    IsIcyStatusLine = isIcy,
                    IsChunked = isChunked,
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
        CancelAllSessions();
        try { _serverCts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        try { _serverCts?.Dispose(); } catch { }
        _sessions.Clear();
    }
}
