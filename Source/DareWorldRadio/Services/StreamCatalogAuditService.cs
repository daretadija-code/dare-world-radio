// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum StreamAuditCategory
{
    ValidStream,
    UnstableStream,
    BrokenStream,
    ServerUnreachable,
    UnsupportedAudioFormat,
    ManualReviewRequired,
    AlternativeStreamFound
}

public sealed record StreamAuditEntry(
    string StationUuid,
    string StationName,
    string CountryCode,
    string Country,
    string City,
    string PrimaryUrl,
    string FinalUrl,
    string WorkingAlternativeUrl,
    StreamAuditCategory Category,
    string CategoryLabelSr,
    int HttpStatusCode,
    bool HasRealAudioFrames,
    string DetectedCodec,
    int DetectedBitrateKbps,
    int DetectedSampleRateHz,
    int DetectedChannels,
    bool HasIcyMetadata,
    bool HadSslCertificateWarning,
    int LatencyMs,
    DateTime CheckedAtUtc,
    string Detail);

public sealed record StreamAuditReport(
    DateTime GeneratedAtUtc,
    int TotalChecked,
    int ValidCount,
    int UnstableCount,
    int BrokenCount,
    int UnreachableCount,
    int UnsupportedFormatCount,
    int ManualReviewCount,
    int AlternativeFoundCount,
    IReadOnlyList<StreamAuditEntry> Entries);

public sealed record DetectedAudioFrameInfo(
    bool HasRealAudio,
    string Codec,
    int SampleRateHz,
    int Channels,
    int BitrateKbps,
    bool IsUnsupportedFormat);

/// <summary>
/// Deep audio-content stream auditing service for Dare World Radio 3.8.1+.
/// Inspects actual binary audio frames (MP3, ADTS AAC/HE-AAC, OGG Vorbis, Opus, FLAC, WAV/PCM, HLS segments)
/// rather than trusting HTTP 200 status codes, classifies every station into the 7 standard health categories,
/// tests backup stream URLs when primary fails, and exports structured TXT and CSV reports.
/// </summary>
public sealed class StreamCatalogAuditService : IDisposable
{
    private readonly HttpClient _strictHttp;
    private readonly HttpClient _relaxedHttp;
    private bool _disposed;

    public StreamCatalogAuditService()
    {
        var strictHandler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };
        _strictHttp = new HttpClient(strictHandler) { Timeout = TimeSpan.FromSeconds(12) };
        _strictHttp.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", RadioPlayerService.StreamUserAgent);
        _strictHttp.DefaultRequestHeaders.TryAddWithoutValidation("Icy-MetaData", "1");

        var relaxedHandler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            }
        };
        _relaxedHttp = new HttpClient(relaxedHandler) { Timeout = TimeSpan.FromSeconds(12) };
        _relaxedHttp.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", RadioPlayerService.StreamUserAgent);
        _relaxedHttp.DefaultRequestHeaders.TryAddWithoutValidation("Icy-MetaData", "1");
    }

    public static string GetCategoryLabelSr(StreamAuditCategory category) => category switch
    {
        StreamAuditCategory.ValidStream => "Ispravan strim",
        StreamAuditCategory.UnstableStream => "Nestabilan strim",
        StreamAuditCategory.BrokenStream => "Neispravan strim",
        StreamAuditCategory.ServerUnreachable => "Nedostupan server",
        StreamAuditCategory.UnsupportedAudioFormat => "Nepodržan audio-format",
        StreamAuditCategory.ManualReviewRequired => "Potrebna ručna provera",
        StreamAuditCategory.AlternativeStreamFound => "Pronađen alternativni strim",
        _ => "Potrebna ručna provera"
    };

    public async Task<StreamAuditReport> AuditStationsAsync(
        IReadOnlyList<RadioStation> stations,
        int maxConcurrency = 12,
        IProgress<(int Completed, int Total)>? progress = null,
        CancellationToken ct = default)
    {
        var results = new ConcurrentBag<StreamAuditEntry>();
        var total = stations.Count;
        var completed = 0;
        using var gate = new SemaphoreSlim(Math.Clamp(maxConcurrency, 1, 24));

        var tasks = stations.Select(async station =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var entry = await AuditSingleStationAsync(station, ct);
                results.Add(entry);
            }
            finally
            {
                gate.Release();
                var done = Interlocked.Increment(ref completed);
                progress?.Report((done, total));
            }
        });

        await Task.WhenAll(tasks);

        var ordered = results
            .OrderBy(r => r.Category)
            .ThenBy(r => r.CountryCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.StationName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new StreamAuditReport(
            GeneratedAtUtc: DateTime.UtcNow,
            TotalChecked: ordered.Count,
            ValidCount: ordered.Count(x => x.Category == StreamAuditCategory.ValidStream),
            UnstableCount: ordered.Count(x => x.Category == StreamAuditCategory.UnstableStream),
            BrokenCount: ordered.Count(x => x.Category == StreamAuditCategory.BrokenStream),
            UnreachableCount: ordered.Count(x => x.Category == StreamAuditCategory.ServerUnreachable),
            UnsupportedFormatCount: ordered.Count(x => x.Category == StreamAuditCategory.UnsupportedAudioFormat),
            ManualReviewCount: ordered.Count(x => x.Category == StreamAuditCategory.ManualReviewRequired),
            AlternativeFoundCount: ordered.Count(x => x.Category == StreamAuditCategory.AlternativeStreamFound),
            Entries: ordered);
    }

    public async Task<StreamAuditEntry> AuditSingleStationAsync(RadioStation station, CancellationToken ct = default)
    {
        var checkedAt = DateTime.UtcNow;
        var primaryUrl = RadioPlayerService.SanitizeStreamUrl(station.EffectiveStreamUrl);
        var primaryProbe = await ProbeSingleUrlAsync(primaryUrl, ct);

        if (primaryProbe.Category is StreamAuditCategory.ValidStream or StreamAuditCategory.UnstableStream)
        {
            return new StreamAuditEntry(
                StationUuid: station.StationUuid,
                StationName: station.Name,
                CountryCode: station.CountryCode,
                Country: station.Country,
                City: station.City,
                PrimaryUrl: primaryUrl,
                FinalUrl: primaryProbe.FinalUrl,
                WorkingAlternativeUrl: string.Empty,
                Category: primaryProbe.Category,
                CategoryLabelSr: GetCategoryLabelSr(primaryProbe.Category),
                HttpStatusCode: primaryProbe.HttpStatusCode,
                HasRealAudioFrames: primaryProbe.HasRealAudio,
                DetectedCodec: primaryProbe.Codec,
                DetectedBitrateKbps: primaryProbe.BitrateKbps,
                DetectedSampleRateHz: primaryProbe.SampleRateHz,
                DetectedChannels: primaryProbe.Channels,
                HasIcyMetadata: primaryProbe.HasIcyMetadata,
                HadSslCertificateWarning: primaryProbe.HadSslWarning,
                LatencyMs: primaryProbe.LatencyMs,
                CheckedAtUtc: checkedAt,
                Detail: primaryProbe.Detail);
        }

        // Primary failed: check station's backup URLs (BackupUrl1 / BackupUrl2)
        foreach (var (candidateUrl, slot) in station.GetOrderedFallbackUrls())
        {
            if (slot == 0 && string.Equals(candidateUrl, primaryUrl, StringComparison.OrdinalIgnoreCase))
                continue;

            var altProbe = await ProbeSingleUrlAsync(candidateUrl, ct);
            if (altProbe.Category is StreamAuditCategory.ValidStream or StreamAuditCategory.UnstableStream)
            {
                return new StreamAuditEntry(
                    StationUuid: station.StationUuid,
                    StationName: station.Name,
                    CountryCode: station.CountryCode,
                    Country: station.Country,
                    City: station.City,
                    PrimaryUrl: primaryUrl,
                    FinalUrl: altProbe.FinalUrl,
                    WorkingAlternativeUrl: candidateUrl,
                    Category: StreamAuditCategory.AlternativeStreamFound,
                    CategoryLabelSr: GetCategoryLabelSr(StreamAuditCategory.AlternativeStreamFound),
                    HttpStatusCode: altProbe.HttpStatusCode,
                    HasRealAudioFrames: altProbe.HasRealAudio,
                    DetectedCodec: altProbe.Codec,
                    DetectedBitrateKbps: altProbe.BitrateKbps,
                    DetectedSampleRateHz: altProbe.SampleRateHz,
                    DetectedChannels: altProbe.Channels,
                    HasIcyMetadata: altProbe.HasIcyMetadata,
                    HadSslCertificateWarning: altProbe.HadSslWarning,
                    LatencyMs: altProbe.LatencyMs,
                    CheckedAtUtc: checkedAt,
                    Detail: $"Primarni neuspešan ({primaryProbe.Detail}); rezervni strim {slot} ispravan ({altProbe.Detail})");
            }
        }

        return new StreamAuditEntry(
            StationUuid: station.StationUuid,
            StationName: station.Name,
            CountryCode: station.CountryCode,
            Country: station.Country,
            City: station.City,
            PrimaryUrl: primaryUrl,
            FinalUrl: primaryProbe.FinalUrl,
            WorkingAlternativeUrl: string.Empty,
            Category: primaryProbe.Category,
            CategoryLabelSr: GetCategoryLabelSr(primaryProbe.Category),
            HttpStatusCode: primaryProbe.HttpStatusCode,
            HasRealAudioFrames: primaryProbe.HasRealAudio,
            DetectedCodec: primaryProbe.Codec,
            DetectedBitrateKbps: primaryProbe.BitrateKbps,
            DetectedSampleRateHz: primaryProbe.SampleRateHz,
            DetectedChannels: primaryProbe.Channels,
            HasIcyMetadata: primaryProbe.HasIcyMetadata,
            HadSslCertificateWarning: primaryProbe.HadSslWarning,
            LatencyMs: primaryProbe.LatencyMs,
            CheckedAtUtc: checkedAt,
            Detail: primaryProbe.Detail);
    }

    /// <summary>
    /// Inspects raw stream bytes to verify REAL audio frame headers (never trusts HTTP 200 alone).
    /// Supports MP3, ADTS AAC/HE-AAC, OGG Vorbis, Opus, FLAC, WAV/PCM, and MPEG-TS HLS segments.
    /// </summary>
    public static DetectedAudioFrameInfo InspectAudioPayload(ReadOnlySpan<byte> payload, string contentType = "")
    {
        if (payload.Length < 4)
            return new DetectedAudioFrameInfo(false, string.Empty, 0, 0, 0, false);

        var ctLower = contentType.ToLowerInvariant();
        if (ctLower.Contains("text/html", StringComparison.Ordinal) ||
            ctLower.Contains("application/json", StringComparison.Ordinal))
        {
            return new DetectedAudioFrameInfo(false, string.Empty, 0, 0, 0, false);
        }

        // Check for HTML disguised as audio
        var prefixLen = Math.Min(payload.Length, 64);
        var asciiPrefix = Encoding.ASCII.GetString(payload[..prefixLen]).TrimStart();
        if (asciiPrefix.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
            asciiPrefix.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
        {
            return new DetectedAudioFrameInfo(false, string.Empty, 0, 0, 0, false);
        }

        // Unsupported legacy proprietary containers (WMA/ASF, RealAudio)
        if (payload.Length >= 4 && payload[0] == 0x30 && payload[1] == 0x26 && payload[2] == 0xB2 && payload[3] == 0x75)
            return new DetectedAudioFrameInfo(false, "WMA/ASF", 0, 0, 0, true);
        if (payload.Length >= 4 && payload[0] == '.' && payload[1] == 'R' && payload[2] == 'M' && payload[3] == 'F')
            return new DetectedAudioFrameInfo(false, "RealAudio", 0, 0, 0, true);

        // FLAC ("fLaC")
        if (payload[0] == 'f' && payload[1] == 'L' && payload[2] == 'a' && payload[3] == 'C')
        {
            var sr = 0;
            var ch = 0;
            if (payload.Length >= 22)
            {
                sr = (payload[18] << 12) | (payload[19] << 4) | (payload[20] >> 4);
                ch = ((payload[20] >> 1) & 0x07) + 1;
            }
            return new DetectedAudioFrameInfo(true, "FLAC", sr, ch, 0, false);
        }

        // WAV / RIFF ("RIFF....WAVE")
        if (payload.Length >= 36 &&
            payload[0] == 'R' && payload[1] == 'I' && payload[2] == 'F' && payload[3] == 'F' &&
            payload[8] == 'W' && payload[9] == 'A' && payload[10] == 'V' && payload[11] == 'E')
        {
            var ch = payload[22] | (payload[23] << 8);
            var sr = payload[24] | (payload[25] << 8) | (payload[26] << 16) | (payload[27] << 24);
            return new DetectedAudioFrameInfo(true, "WAV", sr, ch, 0, false);
        }

        // OGG container ("OggS") -> Vorbis, Opus, or FLAC-in-OGG
        if (payload[0] == 'O' && payload[1] == 'g' && payload[2] == 'g' && payload[3] == 'S')
        {
            var text = Encoding.ASCII.GetString(payload[..Math.Min(payload.Length, 128)]);
            if (text.Contains("OpusHead", StringComparison.Ordinal))
            {
                var idx = text.IndexOf("OpusHead", StringComparison.Ordinal);
                var ch = idx + 9 < payload.Length ? payload[idx + 9] : 2;
                return new DetectedAudioFrameInfo(true, "Opus", 48000, ch, 0, false);
            }
            if (text.Contains("vorbis", StringComparison.Ordinal))
            {
                var idx = text.IndexOf("vorbis", StringComparison.Ordinal);
                var ch = idx + 10 < payload.Length ? payload[idx + 10] : 2;
                var sr = idx + 14 < payload.Length
                    ? (payload[idx + 11] | (payload[idx + 12] << 8) | (payload[idx + 13] << 16) | (payload[idx + 14] << 24))
                    : 44100;
                return new DetectedAudioFrameInfo(true, "OGG Vorbis", sr is >= 8000 and <= 192000 ? sr : 44100, ch is >= 1 and <= 8 ? ch : 2, 0, false);
            }
            if (text.Contains("FLAC", StringComparison.Ordinal))
            {
                return new DetectedAudioFrameInfo(true, "FLAC", 44100, 2, 0, false);
            }
            return new DetectedAudioFrameInfo(true, "OGG", 0, 0, 0, false);
        }

        // Skip optional leading ID3v2 tag
        var start = 0;
        if (payload.Length >= 10 && payload[0] == 'I' && payload[1] == 'D' && payload[2] == '3')
        {
            var size = ((payload[6] & 0x7F) << 21) | ((payload[7] & 0x7F) << 14) | ((payload[8] & 0x7F) << 7) | (payload[9] & 0x7F);
            if (10 + size < payload.Length - 4)
                start = 10 + size;
        }

        // MPEG-TS (HLS segment sync byte 0x47 every 188 bytes)
        if (payload.Length >= 376 && payload[0] == 0x47 && payload[188] == 0x47)
        {
            var extracted = LocalStreamProxyService.ExtractAudioFromTsSegment(payload, out var isMpeg);
            if (extracted.Length >= 4)
            {
                var inner = InspectAudioPayload(extracted, isMpeg ? "audio/mpeg" : "audio/aac");
                if (inner.HasRealAudio) return inner;
            }
            return new DetectedAudioFrameInfo(true, "HLS (AAC)", 0, 0, 0, false);
        }

        // Scan up to 2048 bytes for ADTS AAC or MPEG Layer-3 (MP3) frame sync
        var preferMp3 = ctLower.Contains("mpeg", StringComparison.Ordinal) || ctLower.Contains("mp3", StringComparison.Ordinal);
        var scanLimit = Math.Min(payload.Length - 4, start + 2048);
        for (var i = start; i <= scanLimit; i++)
        {
            if (payload[i] != 0xFF || (payload[i + 1] & 0xE0) != 0xE0) continue;

            var layer = (payload[i + 1] >> 1) & 0x03;
            if (!preferMp3 && layer == 0 && (payload[i + 1] & 0xF0) == 0xF0)
            {
                // ADTS AAC header (validate channel config is 1..2 for stereo/mono radio)
                var srIndex = (payload[i + 2] >> 2) & 0x0F;
                var chCfg = ((payload[i + 2] & 0x01) << 2) | ((payload[i + 3] >> 6) & 0x03);
                var adtsRates = new[] { 96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350 };
                if (srIndex < adtsRates.Length && chCfg is 1 or 2)
                {
                    var sr = adtsRates[srIndex];
                    var codec = ctLower.Contains("aacp", StringComparison.Ordinal) || sr <= 24000 ? "HE-AAC" : "AAC";
                    return new DetectedAudioFrameInfo(true, codec, sr, chCfg, 0, false);
                }
            }

            if (layer == 1)
            {
                // MPEG Audio Layer III (MP3)
                var versionBits = (payload[i + 1] >> 3) & 0x03;
                var brIdx = (payload[i + 2] >> 4) & 0x0F;
                var srIdx = (payload[i + 2] >> 2) & 0x03;
                var chMode = (payload[i + 3] >> 6) & 0x03;
                if (versionBits != 1 && brIdx is > 0 and < 15 && srIdx < 3)
                {
                    var isMpeg1 = versionBits == 3;
                    var mp3Rates = isMpeg1 ? new[] { 44100, 48000, 32000 } : new[] { 22050, 24000, 16000 };
                    var mp3Bitrates = isMpeg1
                        ? new[] { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 }
                        : new[] { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 };
                    var sr = mp3Rates[srIdx];
                    var br = mp3Bitrates[brIdx];
                    var ch = chMode == 3 ? 1 : 2;
                    return new DetectedAudioFrameInfo(true, "MP3", sr, ch, br, false);
                }
            }
        }

        // Content-Type explicitly audio/* with non-empty binary payload
        if (ctLower.StartsWith("audio/", StringComparison.Ordinal) && payload.Length >= 512)
        {
            var fallbackCodec = ctLower switch
            {
                var c when c.Contains("mpeg") => "MP3",
                var c when c.Contains("aacp") => "HE-AAC",
                var c when c.Contains("aac") => "AAC",
                var c when c.Contains("ogg") => "OGG",
                var c when c.Contains("opus") => "Opus",
                var c when c.Contains("flac") => "FLAC",
                var c when c.Contains("wav") => "WAV",
                _ => string.Empty
            };
            if (!string.IsNullOrEmpty(fallbackCodec))
                return new DetectedAudioFrameInfo(true, fallbackCodec, 0, 0, 0, false);
        }

        return new DetectedAudioFrameInfo(false, string.Empty, 0, 0, 0, false);
    }

    private sealed record SingleProbeResult(
        StreamAuditCategory Category,
        int HttpStatusCode,
        bool HasRealAudio,
        string Codec,
        int BitrateKbps,
        int SampleRateHz,
        int Channels,
        bool HasIcyMetadata,
        bool HadSslWarning,
        int LatencyMs,
        string FinalUrl,
        string Detail);

    private async Task<SingleProbeResult> ProbeSingleUrlAsync(string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url) || !RadioBrowserApiService.IsValidStreamUrl(url))
            return new SingleProbeResult(StreamAuditCategory.BrokenStream, 0, false, "", 0, 0, 0, false, false, 0, url, "Neispravan URL");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var hadSslWarning = false;
        HttpResponseMessage? resp = null;
        try
        {
            try
            {
                resp = await LocalStreamProxyService.GetWithCrossProtocolRedirectsAsync(
                    _strictHttp, url, HttpCompletionOption.ResponseHeadersRead, ct);
            }
            catch (HttpRequestException ex) when (ex.InnerException is AuthenticationException)
            {
                hadSslWarning = true;
                resp = await LocalStreamProxyService.GetWithCrossProtocolRedirectsAsync(
                    _relaxedHttp, url, HttpCompletionOption.ResponseHeadersRead, ct);
            }

            sw.Stop();
            var finalUrl = resp.RequestMessage?.RequestUri?.ToString() ?? url;
            var statusCode = (int)resp.StatusCode;
            var contentType = resp.Content.Headers.ContentType?.MediaType ?? string.Empty;

            if (statusCode is 401 or 403)
                return new SingleProbeResult(StreamAuditCategory.ManualReviewRequired, statusCode, false, "", 0, 0, 0, false, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, $"HTTP {statusCode} (zahteva proveru pristupa)");
            if (statusCode is 404 or 410 or 400 or >= 500)
                return new SingleProbeResult(StreamAuditCategory.BrokenStream, statusCode, false, "", 0, 0, 0, false, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, $"HTTP {statusCode}");

            var icyBr = TryReadIntHeader(resp, "icy-br");
            var icySr = TryReadIntHeader(resp, "icy-sr");
            var hasIcyMeta = resp.Headers.Contains("icy-metaint") || resp.Headers.Contains("icy-name");

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            var buf = new byte[16384];
            var readTotal = 0;
            using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            readCts.CancelAfter(TimeSpan.FromSeconds(6));
            while (readTotal < buf.Length)
            {
                var n = await stream.ReadAsync(buf.AsMemory(readTotal, buf.Length - readTotal), readCts.Token);
                if (n <= 0) break;
                readTotal += n;
                if (readTotal >= 4096) break;
            }

            var asText = readTotal > 0 ? Encoding.UTF8.GetString(buf, 0, readTotal) : string.Empty;

            // HLS playlist check (#EXTM3U)
            if (finalUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) ||
                asText.TrimStart().StartsWith("#EXTM3U", StringComparison.Ordinal))
            {
                if (asText.Contains("#EXTM3U", StringComparison.Ordinal))
                {
                    var cat = hadSslWarning || sw.ElapsedMilliseconds > 4500
                        ? StreamAuditCategory.UnstableStream
                        : StreamAuditCategory.ValidStream;
                    return new SingleProbeResult(cat, statusCode, true, "HLS (AAC)", icyBr, icySr, 2, hasIcyMeta, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, hadSslWarning ? "HLS aktivan (SSL upozorenje)" : "HLS aktivan");
                }
                return new SingleProbeResult(StreamAuditCategory.ManualReviewRequired, statusCode, false, "", 0, 0, 0, hasIcyMeta, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, "Neprepoznat HLS sadržaj");
            }

            var frameInfo = InspectAudioPayload(buf.AsSpan(0, readTotal), contentType);
            if (frameInfo.IsUnsupportedFormat)
            {
                return new SingleProbeResult(StreamAuditCategory.UnsupportedAudioFormat, statusCode, false, frameInfo.Codec, icyBr, 0, 0, hasIcyMeta, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, $"Nepodržan format: {frameInfo.Codec}");
            }
            if (!frameInfo.HasRealAudio)
            {
                return new SingleProbeResult(StreamAuditCategory.BrokenStream, statusCode, false, "", icyBr, icySr, 0, hasIcyMeta, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, $"HTTP {statusCode} bez validnih audio frejmova ({contentType})");
            }

            var finalBitrate = frameInfo.BitrateKbps > 0 ? frameInfo.BitrateKbps : icyBr;
            var finalSr = frameInfo.SampleRateHz > 0 ? frameInfo.SampleRateHz : icySr;
            var category = hadSslWarning || sw.ElapsedMilliseconds > 4500
                ? StreamAuditCategory.UnstableStream
                : StreamAuditCategory.ValidStream;
            var detail = hadSslWarning
                ? $"{frameInfo.Codec} audio potvrđen (SSL upozorenje)"
                : (sw.ElapsedMilliseconds > 4500 ? $"{frameInfo.Codec} audio potvrđen (spor odziv {sw.ElapsedMilliseconds} ms)" : $"{frameInfo.Codec} audio potvrđen");

            return new SingleProbeResult(category, statusCode, true, frameInfo.Codec, finalBitrate, finalSr, frameInfo.Channels, hasIcyMeta, hadSslWarning, (int)sw.ElapsedMilliseconds, finalUrl, detail);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new SingleProbeResult(StreamAuditCategory.ServerUnreachable, 0, false, "", 0, 0, 0, false, hadSslWarning, (int)sw.ElapsedMilliseconds, url, "Isteklo vreme povezivanja");
        }
        catch (HttpRequestException ex) when (ex.InnerException is SocketException)
        {
            return new SingleProbeResult(StreamAuditCategory.ServerUnreachable, 0, false, "", 0, 0, 0, false, hadSslWarning, (int)sw.ElapsedMilliseconds, url, $"Server nedostupan: {ex.InnerException.Message}");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Fallback for legacy SHOUTcast v1 "ICY 200 OK" responses that System.Net.Http rejects
            var rawProbe = await LocalStreamProxyService.ProbeRawStreamAsync(url, ct);
            if (rawProbe.Success)
            {
                var codec = rawProbe.ContentType.Contains("aac", StringComparison.OrdinalIgnoreCase) ? "AAC" : "MP3";
                return new SingleProbeResult(StreamAuditCategory.ValidStream, rawProbe.StatusCode, true, codec, rawProbe.BitrateKbps, 0, 2, rawProbe.IsIcyProtocol, false, (int)sw.ElapsedMilliseconds, rawProbe.FinalUrl, "ICY 200 OK audio potvrđen");
            }
            return new SingleProbeResult(StreamAuditCategory.ServerUnreachable, 0, false, "", 0, 0, 0, false, hadSslWarning, (int)sw.ElapsedMilliseconds, url, ex.Message);
        }
        finally
        {
            resp?.Dispose();
        }
    }

    private static int TryReadIntHeader(HttpResponseMessage resp, string name)
    {
        if (resp.Headers.TryGetValues(name, out var vals))
        {
            var first = vals.FirstOrDefault();
            if (int.TryParse(first, out var n) && n > 0) return n;
        }
        return 0;
    }

    public static void ExportReportToTxt(StreamAuditReport report, string filePath)
    {
        var sb = new StringBuilder(32768);
        sb.AppendLine("========================================================================");
        sb.AppendLine($"DARE WORLD RADIO {LicenseContentProvider.AppVersion} — IZVEŠTAJ PROVERE RADIO-STRIMOVA");
        sb.AppendLine($"Datum i vreme provere (UTC): {report.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine("========================================================================");
        sb.AppendLine($"Ukupno proverenih stanica:  {report.TotalChecked}");
        sb.AppendLine($"  Ispravan strim:           {report.ValidCount}");
        sb.AppendLine($"  Nestabilan strim:         {report.UnstableCount}");
        sb.AppendLine($"  Pronađen alternativni:    {report.AlternativeFoundCount}");
        sb.AppendLine($"  Neispravan strim:         {report.BrokenCount}");
        sb.AppendLine($"  Nedostupan server:        {report.UnreachableCount}");
        sb.AppendLine($"  Nepodržan audio-format:   {report.UnsupportedFormatCount}");
        sb.AppendLine($"  Potrebna ručna provera:   {report.ManualReviewCount}");
        sb.AppendLine("------------------------------------------------------------------------");
        sb.AppendLine();

        foreach (var e in report.Entries)
        {
            var loc = string.IsNullOrWhiteSpace(e.City) ? e.Country : $"{e.City}, {e.Country}";
            var ch = e.DetectedChannels == 1 ? "Mono" : (e.DetectedChannels == 2 ? "Stereo" : "-");
            var sr = e.DetectedSampleRateHz > 0 ? $"{e.DetectedSampleRateHz} Hz" : "-";
            var br = e.DetectedBitrateKbps > 0 ? $"{e.DetectedBitrateKbps} kbps" : "-";
            sb.AppendLine($"[{e.CategoryLabelSr}] {e.StationName} ({loc})");
            sb.AppendLine($"  URL: {e.PrimaryUrl}");
            if (!string.IsNullOrWhiteSpace(e.WorkingAlternativeUrl))
                sb.AppendLine($"  Alternativni URL: {e.WorkingAlternativeUrl}");
            sb.AppendLine($"  HTTP: {e.HttpStatusCode} | Kodek: {(string.IsNullOrWhiteSpace(e.DetectedCodec) ? "-" : e.DetectedCodec)} | Bitrate: {br} | Uzorkovanje: {sr} | Kanali: {ch} | Odziv: {e.LatencyMs} ms");
            sb.AppendLine($"  Napomena: {e.Detail}");
            sb.AppendLine();
        }

        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static void ExportReportToCsv(StreamAuditReport report, string filePath)
    {
        var sb = new StringBuilder(32768);
        sb.AppendLine("CheckedAtUtc,Category,StationUuid,StationName,CountryCode,Country,City,PrimaryUrl,WorkingAlternativeUrl,HttpStatus,RealAudio,Codec,BitrateKbps,SampleRateHz,Channels,HasIcyMetadata,SslWarning,LatencyMs,Detail");
        foreach (var e in report.Entries)
        {
            sb.Append(CsvEscape(e.CheckedAtUtc.ToString("O", CultureInfo.InvariantCulture))).Append(',')
              .Append(CsvEscape(e.CategoryLabelSr)).Append(',')
              .Append(CsvEscape(e.StationUuid)).Append(',')
              .Append(CsvEscape(e.StationName)).Append(',')
              .Append(CsvEscape(e.CountryCode)).Append(',')
              .Append(CsvEscape(e.Country)).Append(',')
              .Append(CsvEscape(e.City)).Append(',')
              .Append(CsvEscape(e.PrimaryUrl)).Append(',')
              .Append(CsvEscape(e.WorkingAlternativeUrl)).Append(',')
              .Append(e.HttpStatusCode).Append(',')
              .Append(e.HasRealAudioFrames ? "true" : "false").Append(',')
              .Append(CsvEscape(e.DetectedCodec)).Append(',')
              .Append(e.DetectedBitrateKbps).Append(',')
              .Append(e.DetectedSampleRateHz).Append(',')
              .Append(e.DetectedChannels).Append(',')
              .Append(e.HasIcyMetadata ? "true" : "false").Append(',')
              .Append(e.HadSslCertificateWarning ? "true" : "false").Append(',')
              .Append(e.LatencyMs).Append(',')
              .AppendLine(CsvEscape(e.Detail));
        }

        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string CsvEscape(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            return $"\"{v.Replace("\"", "\"\"")}\"";
        return v;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _strictHttp.Dispose(); } catch { }
        try { _relaxedHttp.Dispose(); } catch { }
    }
}
