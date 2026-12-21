// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;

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
    private readonly HttpClient _hlsHttp;
    private readonly ConcurrentDictionary<string, ProxySession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _activeClients = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _startLock = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _serverCts;
    private int _port;
    private bool _disposed;

    public event EventHandler<string>? IcyMetadataReceived;

    private sealed record ProxySession(string UpstreamUrl, long PlaybackSessionId, bool IsHlsRelay, int PreRecordReplaySeconds = 0);

    /// <summary>
    /// Thread-safe circular pre-record ring buffer storing timestamped audio chunks for the active stream
    /// so starting a recording can genuinely include the preceding N seconds of audio.
    /// </summary>
    public sealed class PreRecordRingBuffer
    {
        private readonly object _lock = new();
        private readonly Queue<(DateTime Utc, byte[] Data)> _chunks = new();
        private readonly int _maxBytes;
        private readonly int _maxSeconds;
        private int _totalBytes;
        private string _streamKey = string.Empty;

        public PreRecordRingBuffer(int maxSeconds = 180, int maxBytes = 8 * 1024 * 1024)
        {
            _maxSeconds = Math.Clamp(maxSeconds, 5, 300);
            _maxBytes = Math.Max(65536, maxBytes);
        }

        public int TotalBytes { get { lock (_lock) return _totalBytes; } }

        public void Append(string streamKey, ReadOnlySpan<byte> data, DateTime? utcNow = null)
        {
            if (data.IsEmpty || string.IsNullOrWhiteSpace(streamKey)) return;
            var now = utcNow ?? DateTime.UtcNow;
            var copy = data.ToArray();
            lock (_lock)
            {
                if (!string.Equals(_streamKey, streamKey, StringComparison.OrdinalIgnoreCase))
                {
                    _chunks.Clear();
                    _totalBytes = 0;
                    _streamKey = streamKey;
                }
                _chunks.Enqueue((now, copy));
                _totalBytes += copy.Length;
                TrimUnlocked(now);
            }
        }

        public byte[] GetSnapshot(string streamKey, int seconds, DateTime? utcNow = null)
        {
            if (seconds <= 0 || string.IsNullOrWhiteSpace(streamKey)) return [];
            var now = utcNow ?? DateTime.UtcNow;
            var cutoff = now - TimeSpan.FromSeconds(Math.Clamp(seconds, 1, _maxSeconds));
            lock (_lock)
            {
                if (!string.Equals(_streamKey, streamKey, StringComparison.OrdinalIgnoreCase) || _chunks.Count == 0)
                    return [];
                TrimUnlocked(now);
                var selected = new List<byte[]>();
                var len = 0;
                foreach (var (ts, chunk) in _chunks)
                {
                    if (ts >= cutoff)
                    {
                        selected.Add(chunk);
                        len += chunk.Length;
                    }
                }
                if (len == 0) return [];
                var result = new byte[len];
                var offset = 0;
                foreach (var c in selected)
                {
                    Buffer.BlockCopy(c, 0, result, offset, c.Length);
                    offset += c.Length;
                }
                return result;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _chunks.Clear();
                _totalBytes = 0;
                _streamKey = string.Empty;
            }
        }

        private void TrimUnlocked(DateTime now)
        {
            var cutoff = now - TimeSpan.FromSeconds(_maxSeconds);
            while (_chunks.Count > 0 && (_totalBytes > _maxBytes || _chunks.Peek().Utc < cutoff))
            {
                var dropped = _chunks.Dequeue();
                _totalBytes -= dropped.Data.Length;
            }
        }
    }

    private readonly PreRecordRingBuffer _preRecordBuffer = new();
    public PreRecordRingBuffer PreRecordBuffer => _preRecordBuffer;

    public LocalStreamProxyService(LogService log)
    {
        _log = log;
        var hlsHandler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };
        _hlsHttp = new HttpClient(hlsHandler)
        {
            Timeout = TimeSpan.FromSeconds(14)
        };
        _hlsHttp.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
    }

    /// <summary>
    /// Performs an HTTP GET following up to 6 redirects including HTTPS-to-HTTP downgrades
    /// used by radio CDNs (e.g. RadioJar, StreamTheWorld, Shoutcast proxies).
    /// </summary>
    public static async Task<HttpResponseMessage> GetWithCrossProtocolRedirectsAsync(
        HttpClient client,
        string url,
        HttpCompletionOption completionOption,
        CancellationToken ct)
    {
        var currentUrl = url;
        for (var hop = 0; hop < 6; hop++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, currentUrl);
            var resp = await client.SendAsync(req, completionOption, ct);
            var code = (int)resp.StatusCode;
            if (code is 301 or 302 or 303 or 307 or 308 && resp.Headers.Location is not null)
            {
                var baseUri = resp.RequestMessage?.RequestUri ?? new Uri(currentUrl);
                var nextUri = resp.Headers.Location.IsAbsoluteUri
                    ? resp.Headers.Location
                    : new Uri(baseUri, resp.Headers.Location);
                resp.Dispose();
                if (nextUri.Scheme is not ("http" or "https"))
                    throw new IOException($"Unsupported redirect scheme: {nextUri.Scheme}");
                currentUrl = nextUri.ToString();
                continue;
            }
            return resp;
        }
        throw new IOException("Too many redirects while fetching radio stream.");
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
        return CreateSessionUrl(upstreamUrl, playbackSessionId, isHlsRelay: false, preRecordReplaySeconds: 0);
    }

    public string CreateBufferedRecordBridgeUrl(string upstreamUrl, long playbackSessionId, int bufferSeconds)
    {
        return CreateSessionUrl(upstreamUrl, playbackSessionId, isHlsRelay: false, preRecordReplaySeconds: Math.Clamp(bufferSeconds, 0, 180));
    }

    /// <summary>
    /// Creates a local loopback URL that relays an HLS (.m3u8) live radio playlist as a continuous
    /// elementary ADTS AAC / MP3 stream, eliminating MPEG-TS segment continuity-counter and PCR/PTS
    /// discontinuities that cause audible dropouts in LibVLC 3.0's adaptive+ts demuxers (e.g. RTS Radio Beograd 1).
    /// </summary>
    public string CreateHlsBridgeUrl(string upstreamHlsUrl, long playbackSessionId)
    {
        return CreateSessionUrl(upstreamHlsUrl, playbackSessionId, isHlsRelay: true, preRecordReplaySeconds: 0);
    }

    private string CreateSessionUrl(string upstreamUrl, long playbackSessionId, bool isHlsRelay, int preRecordReplaySeconds)
    {
        EnsureStarted();
        var token = Guid.NewGuid().ToString("N");
        _sessions[token] = new ProxySession(upstreamUrl.Trim(), playbackSessionId, isHlsRelay, preRecordReplaySeconds);

        // Keep dictionary bounded to most recent sessions
        if (_sessions.Count > 16)
        {
            foreach (var key in _sessions.Keys.Take(_sessions.Count - 8))
            {
                if (!string.Equals(key, token, StringComparison.OrdinalIgnoreCase))
                    _sessions.TryRemove(key, out _);
            }
        }

        var pathPrefix = isHlsRelay ? "hls" : "stream";
        return $"http://127.0.0.1:{_port}/{pathPrefix}/{token}";
    }

    public bool IsHlsBridgeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || _port <= 0) return false;
        return url.StartsWith($"http://127.0.0.1:{_port}/hls/", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsBridgeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || _port <= 0) return false;
        return url.StartsWith($"http://127.0.0.1:{_port}/stream/", StringComparison.OrdinalIgnoreCase) ||
               url.StartsWith($"http://127.0.0.1:{_port}/hls/", StringComparison.OrdinalIgnoreCase);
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

                // Expected: GET /stream/<token> HTTP/1.1  OR  GET /hls/<token> HTTP/1.1
                var parts = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string token;
                if (parts.Length >= 2 && parts[1].StartsWith("/stream/", StringComparison.OrdinalIgnoreCase))
                {
                    token = parts[1]["/stream/".Length..].Split('?')[0].Trim();
                }
                else if (parts.Length >= 2 && parts[1].StartsWith("/hls/", StringComparison.OrdinalIgnoreCase))
                {
                    token = parts[1]["/hls/".Length..].Split('?')[0].Trim();
                }
                else
                {
                    await WriteSimpleErrorAsync(clientStream, "404 Not Found", ct);
                    return;
                }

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

                if (session.IsHlsRelay)
                {
                    await HandleHlsRelayClientAsync(session.UpstreamUrl, clientStream, relayCt);
                    return;
                }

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

                var streamKey = RadioBrowserApiService.NormalizeStreamUrlKey(session.UpstreamUrl);
                if (session.PreRecordReplaySeconds > 0)
                {
                    var preBytes = _preRecordBuffer.GetSnapshot(streamKey, session.PreRecordReplaySeconds);
                    if (preBytes.Length > 0)
                    {
                        await clientStream.WriteAsync(preBytes, relayCt);
                        await clientStream.FlushAsync(relayCt);
                    }
                }

                var recordToPreBuffer = session.PreRecordReplaySeconds <= 0;
                var payloadReader = new UpstreamPayloadReader(upstream);
                if (upstream.IcyMetaInt > 0)
                {
                    await PumpIcyDemuxedAsync(payloadReader, upstream.IcyMetaInt, clientStream, recordToPreBuffer ? streamKey : null, relayCt);
                }
                else
                {
                    await PumpRawAsync(payloadReader, clientStream, recordToPreBuffer ? streamKey : null, relayCt);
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

    private async Task PumpRawAsync(UpstreamPayloadReader reader, Stream downstream, string? preBufferStreamKey, CancellationToken ct)
    {
        var buffer = new byte[16384];
        while (!ct.IsCancellationRequested)
        {
            var read = await reader.ReadPayloadAsync(buffer, 0, buffer.Length, ct);
            if (read <= 0) break;
            if (!string.IsNullOrEmpty(preBufferStreamKey))
            {
                _preRecordBuffer.Append(preBufferStreamKey, buffer.AsSpan(0, read));
            }
            await downstream.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }

    private async Task PumpIcyDemuxedAsync(UpstreamPayloadReader reader, int metaInt, Stream downstream, string? preBufferStreamKey, CancellationToken ct)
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

            if (!string.IsNullOrEmpty(preBufferStreamKey))
            {
                _preRecordBuffer.Append(preBufferStreamKey, readBuf.AsSpan(0, n));
            }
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
                    try
                    {
                        await ssl.AuthenticateAsClientAsync(sslOptions, connectCts.Token);
                        stream = ssl;
                    }
                    catch (AuthenticationException)
                    {
                        // Some community Icecast/SHOUTcast audio servers ship self-signed or expired TLS certificates.
                        // Retry ONLY for read-only audio stream relay on a fresh TCP socket while keeping API/update TLS strict.
                        try { ssl.Dispose(); } catch { }
                        try { tcp.Dispose(); } catch { }

                        tcp = new TcpClient
                        {
                            NoDelay = true,
                            ReceiveBufferSize = SocketBufferBytes,
                            SendBufferSize = SocketBufferBytes
                        };
                        await tcp.ConnectAsync(uri.Host, port, connectCts.Token);
                        var relaxedSsl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false, (_, _, _, _) => true);
                        await relaxedSsl.AuthenticateAsClientAsync(sslOptions, connectCts.Token);
                        stream = relaxedSsl;
                    }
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

    private static readonly Regex HlsAudioMediaUriRegex = new(
        @"#EXT-X-MEDIA:[^\r\n]*TYPE=AUDIO[^\r\n]*URI=""([^""]+)""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HlsBandwidthRegex = new(
        @"BANDWIDTH=(\d+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HlsTargetDurationRegex = new(
        @"#EXT-X-TARGETDURATION:(\d+(?:\.\d+)?)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Extracts continuous elementary audio PES payload (ADTS AAC or MP3 frames) from a 188-byte MPEG-TS segment,
    /// discarding MPEG-TS headers, continuity counters, and PCR/PTS timestamps that reset across live HLS segments.
    /// </summary>
    public static byte[] ExtractAudioFromTsSegment(ReadOnlySpan<byte> ts, out bool isMpegAudio)
    {
        isMpegAudio = false;
        if (ts.Length < 188) return [];

        using var ms = new MemoryStream(ts.Length);
        var audioPid = -1;
        var pos = 0;

        while (pos + 188 <= ts.Length)
        {
            if (ts[pos] != 0x47)
            {
                pos++;
                continue;
            }

            var pusi = (ts[pos + 1] & 0x40) != 0;
            var pid = ((ts[pos + 1] & 0x1F) << 8) | ts[pos + 2];
            if (pid is 0 or 17 or 0x1FFF)
            {
                pos += 188;
                continue;
            }

            var afc = (ts[pos + 3] >> 4) & 0x03;
            if ((afc & 0x01) == 0)
            {
                pos += 188;
                continue;
            }

            var offset = pos + 4;
            if ((afc & 0x02) != 0)
            {
                if (offset >= pos + 188)
                {
                    pos += 188;
                    continue;
                }
                var afLen = ts[offset];
                offset += 1 + afLen;
            }

            var end = pos + 188;
            if (offset < end)
            {
                if (pusi && offset + 9 <= end &&
                    ts[offset] == 0x00 && ts[offset + 1] == 0x00 && ts[offset + 2] == 0x01)
                {
                    var streamId = ts[offset + 3];
                    if (streamId is >= 0xC0 and <= 0xDF)
                    {
                        audioPid = pid;
                        var pesHdrDataLen = ts[offset + 8];
                        offset += 9 + pesHdrDataLen;
                    }
                    else
                    {
                        pos += 188;
                        continue;
                    }
                }

                if (pid == audioPid && offset < end)
                {
                    ms.Write(ts.Slice(offset, end - offset));
                }
            }

            pos += 188;
        }

        var result = ms.ToArray();
        // Detect ADTS AAC (0xFF 0xF0..0xF9 where layer bits == 00) vs MPEG-1/2 Layer 1-3 (layer bits != 00)
        if (result.Length >= 2 && result[0] == 0xFF && (result[1] & 0xE0) == 0xE0)
        {
            var layer = (result[1] >> 1) & 0x03;
            isMpegAudio = layer != 0;
        }
        return result;
    }

    private async Task HandleHlsRelayClientAsync(string initialPlaylistUrl, Stream clientStream, CancellationToken ct)
    {
        var (mediaPlaylistUrl, playlistText) = await ResolveHlsMediaPlaylistAsync(initialPlaylistUrl, ct);
        if (string.IsNullOrWhiteSpace(playlistText))
        {
            await WriteSimpleErrorAsync(clientStream, "502 Bad Gateway", ct);
            return;
        }

        // Encrypted HLS (#EXT-X-KEY with METHOD!=NONE) or fMP4 init segments (#EXT-X-MAP) are delegated back to LibVLC native adaptive demuxer
        if ((playlistText.Contains("#EXT-X-KEY:", StringComparison.OrdinalIgnoreCase) &&
             !playlistText.Contains("METHOD=NONE", StringComparison.OrdinalIgnoreCase)) ||
            playlistText.Contains("#EXT-X-MAP:", StringComparison.OrdinalIgnoreCase))
        {
            _log.Info($"HLS relay declining encrypted/fMP4 playlist for native LibVLC fallback: {mediaPlaylistUrl}");
            await WriteSimpleErrorAsync(clientStream, "501 Not Implemented", ct);
            return;
        }

        var initialSegments = ParseHlsSegmentUrls(mediaPlaylistUrl, playlistText);
        if (initialSegments.Count == 0)
        {
            await WriteSimpleErrorAsync(clientStream, "502 Bad Gateway", ct);
            return;
        }

        // Validate first segment format before committing HTTP 200 OK headers to LibVLC
        var startIdx = initialSegments.Count >= 3 ? initialSegments.Count - 2 : 0;
        var seenQueue = new Queue<string>(128);
        var seenSet = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < startIdx; i++)
        {
            TrackSeenSegment(seenQueue, seenSet, initialSegments[i]);
        }

        var firstSegUrl = initialSegments[startIdx];
        var firstBytes = await GetHlsBytesAsync(firstSegUrl, ct);
        if (!TryExtractContinuousAudioPayload(firstSegUrl, firstBytes, out var firstAudio, out var contentType))
        {
            _log.Info($"HLS relay segment format unsupported for elementary extraction (falling back to native LibVLC): {firstSegUrl}");
            await WriteSimpleErrorAsync(clientStream, "501 Not Implemented", ct);
            return;
        }

        TrackSeenSegment(seenQueue, seenSet, firstSegUrl);

        _log.Info($"Local HLS-to-audio bridge connected: url='{mediaPlaylistUrl}', contentType='{contentType}', initialSegments={initialSegments.Count}, startIdx={startIdx}");

        var respHeader =
            $"HTTP/1.0 200 OK\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Cache-Control: no-cache\r\n" +
            $"Connection: close\r\n\r\n";
        await clientStream.WriteAsync(Encoding.ASCII.GetBytes(respHeader), ct);
        await clientStream.WriteAsync(firstAudio, ct);
        await clientStream.FlushAsync(ct);

        // Emit remaining initial buffered segment(s) immediately so LibVLC fills its 3s buffer cleanly
        for (var i = startIdx + 1; i < initialSegments.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var segUrl = initialSegments[i];
            if (seenSet.Contains(segUrl)) continue;
            var segBytes = await GetHlsBytesAsync(segUrl, ct);
            TrackSeenSegment(seenQueue, seenSet, segUrl);
            if (TryExtractContinuousAudioPayload(segUrl, segBytes, out var segAudio, out _) && segAudio.Length > 0)
            {
                await clientStream.WriteAsync(segAudio, ct);
                await clientStream.FlushAsync(ct);
            }
        }

        var consecutiveFailures = 0;
        var targetDurationSec = ParseTargetDurationSeconds(playlistText);

        while (!ct.IsCancellationRequested)
        {
            var pollDelayMs = Math.Clamp((int)(targetDurationSec * 450), 1500, 4500);
            await Task.Delay(pollDelayMs, ct);

            string freshPlaylist;
            try
            {
                freshPlaylist = await GetHlsStringAsync(mediaPlaylistUrl, ct);
                consecutiveFailures = 0;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                if (consecutiveFailures >= 4)
                {
                    _log.Warn($"HLS relay stopped after {consecutiveFailures} playlist refresh failures: {ex.Message}");
                    break;
                }
                continue;
            }

            targetDurationSec = ParseTargetDurationSeconds(freshPlaylist);
            var segments = ParseHlsSegmentUrls(mediaPlaylistUrl, freshPlaylist);
            foreach (var segUrl in segments)
            {
                if (ct.IsCancellationRequested) break;
                if (seenSet.Contains(segUrl)) continue;
                try
                {
                    var segBytes = await GetHlsBytesAsync(segUrl, ct);
                    TrackSeenSegment(seenQueue, seenSet, segUrl);
                    if (TryExtractContinuousAudioPayload(segUrl, segBytes, out var segAudio, out _) && segAudio.Length > 0)
                    {
                        await clientStream.WriteAsync(segAudio, ct);
                        await clientStream.FlushAsync(ct);
                    }
                    consecutiveFailures = 0;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    consecutiveFailures++;
                    _log.Warn($"HLS relay transient segment error ({consecutiveFailures}/4) for '{segUrl}': {ex.Message}");
                    if (consecutiveFailures >= 4) return;
                }
            }
        }
    }

    private async Task<byte[]> GetHlsBytesAsync(string url, CancellationToken ct)
    {
        using var resp = await GetWithCrossProtocolRedirectsAsync(_hlsHttp, url, HttpCompletionOption.ResponseContentRead, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsByteArrayAsync(ct);
    }

    private async Task<string> GetHlsStringAsync(string url, CancellationToken ct)
    {
        using var resp = await GetWithCrossProtocolRedirectsAsync(_hlsHttp, url, HttpCompletionOption.ResponseContentRead, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct);
    }

    private async Task<(string MediaPlaylistUrl, string PlaylistText)> ResolveHlsMediaPlaylistAsync(string playlistUrl, CancellationToken ct)
    {
        var currentUrl = playlistUrl;
        for (var depth = 0; depth < 3; depth++)
        {
            using var resp = await GetWithCrossProtocolRedirectsAsync(_hlsHttp, currentUrl, HttpCompletionOption.ResponseContentRead, ct);
            if (!resp.IsSuccessStatusCode) return (currentUrl, string.Empty);
            var effectiveUrl = resp.RequestMessage?.RequestUri?.ToString() ?? currentUrl;
            var text = await resp.Content.ReadAsStringAsync(ct);
            if (!text.Contains("#EXT-X-STREAM-INF", StringComparison.OrdinalIgnoreCase))
            {
                return (effectiveUrl, text);
            }

            var baseUri = new Uri(effectiveUrl);

            // Prefer dedicated AUDIO rendition URI if present in master playlist
            var audioMatch = HlsAudioMediaUriRegex.Match(text);
            if (audioMatch.Success && !string.IsNullOrWhiteSpace(audioMatch.Groups[1].Value))
            {
                currentUrl = new Uri(baseUri, audioMatch.Groups[1].Value.Trim()).ToString();
                continue;
            }

            // Otherwise pick the highest-bandwidth variant playlist
            var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
            string? bestUri = null;
            long bestBw = -1;
            long pendingBw = 0;
            var expectVariantUrl = false;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (string.IsNullOrEmpty(line)) continue;
                if (line.StartsWith("#EXT-X-STREAM-INF", StringComparison.OrdinalIgnoreCase))
                {
                    var bm = HlsBandwidthRegex.Match(line);
                    pendingBw = bm.Success && long.TryParse(bm.Groups[1].Value, out var bw) ? bw : 0;
                    expectVariantUrl = true;
                }
                else if (expectVariantUrl && !line.StartsWith('#'))
                {
                    if (bestUri is null || pendingBw >= bestBw)
                    {
                        bestBw = pendingBw;
                        bestUri = line;
                    }
                    expectVariantUrl = false;
                }
            }

            if (string.IsNullOrWhiteSpace(bestUri)) return (effectiveUrl, text);
            currentUrl = new Uri(baseUri, bestUri).ToString();
        }

        return (currentUrl, string.Empty);
    }

    private static List<string> ParseHlsSegmentUrls(string mediaPlaylistUrl, string playlistText)
    {
        var baseUri = new Uri(mediaPlaylistUrl);
        var result = new List<string>();
        foreach (var raw in playlistText.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (Uri.TryCreate(baseUri, line, out var segUri))
            {
                result.Add(segUri.ToString());
            }
        }
        return result;
    }

    private static double ParseTargetDurationSeconds(string playlistText)
    {
        var m = HlsTargetDurationRegex.Match(playlistText);
        if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var val) && val > 0)
        {
            return Math.Clamp(val, 2.0, 20.0);
        }
        return 6.0;
    }

    private static bool TryExtractContinuousAudioPayload(string segmentUrl, byte[] segmentBytes, out byte[] audioBytes, out string contentType)
    {
        audioBytes = [];
        contentType = "audio/aac";
        if (segmentBytes.Length < 16) return false;

        var pathLower = segmentUrl.Split('?')[0].ToLowerInvariant();
        if (pathLower.EndsWith(".m4s") || pathLower.EndsWith(".mp4"))
        {
            return false;
        }

        // Raw AAC / MP3 HLS segments (e.g. .aac, .mp3, or ID3-prefixed ADTS)
        if (pathLower.EndsWith(".aac") || pathLower.EndsWith(".aacp"))
        {
            audioBytes = StripLeadingId3Tag(segmentBytes);
            contentType = "audio/aac";
            return audioBytes.Length > 0;
        }
        if (pathLower.EndsWith(".mp3"))
        {
            audioBytes = StripLeadingId3Tag(segmentBytes);
            contentType = "audio/mpeg";
            return audioBytes.Length > 0;
        }

        // MPEG-TS segment (sync byte 0x47 at byte 0 or within first 188 bytes)
        var looksLikeTs = pathLower.EndsWith(".ts") ||
                          segmentBytes[0] == 0x47 ||
                          (segmentBytes.Length >= 376 && segmentBytes[188] == 0x47);
        if (looksLikeTs)
        {
            var extracted = ExtractAudioFromTsSegment(segmentBytes, out var isMpeg);
            if (extracted.Length == 0) return false;
            audioBytes = extracted;
            contentType = isMpeg ? "audio/mpeg" : "audio/aac";
            return true;
        }

        // Fallback: check ADTS / MPEG syncword directly
        var stripped = StripLeadingId3Tag(segmentBytes);
        if (stripped.Length >= 2 && stripped[0] == 0xFF && (stripped[1] & 0xE0) == 0xE0)
        {
            var layer = (stripped[1] >> 1) & 0x03;
            audioBytes = stripped;
            contentType = layer != 0 ? "audio/mpeg" : "audio/aac";
            return true;
        }

        return false;
    }

    private static byte[] StripLeadingId3Tag(byte[] data)
    {
        if (data.Length < 10) return data;
        if (data[0] == (byte)'I' && data[1] == (byte)'D' && data[2] == (byte)'3')
        {
            var size = ((data[6] & 0x7F) << 21) | ((data[7] & 0x7F) << 14) | ((data[8] & 0x7F) << 7) | (data[9] & 0x7F);
            var total = 10 + size;
            if (total > 0 && total < data.Length)
            {
                var trimmed = new byte[data.Length - total];
                Buffer.BlockCopy(data, total, trimmed, 0, trimmed.Length);
                return trimmed;
            }
        }
        return data;
    }

    private static void TrackSeenSegment(Queue<string> queue, HashSet<string> set, string segUrl)
    {
        if (!set.Add(segUrl)) return;
        queue.Enqueue(segUrl);
        while (queue.Count > 128)
        {
            var oldest = queue.Dequeue();
            set.Remove(oldest);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelAllSessions();
        try { _serverCts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        try { _serverCts?.Dispose(); } catch { }
        try { _hlsHttp.Dispose(); } catch { }
        _sessions.Clear();
    }
}
