// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class SyncProgress
{
    public int DownloadedCount { get; init; }
    public int BatchNumber { get; init; }
    public string StatusMessage { get; init; } = string.Empty;
}

public sealed class StreamTestResult
{
    public bool Success { get; init; }
    public string ContentType { get; init; } = string.Empty;
    public string StationHeaderName { get; init; } = string.Empty;
    public int BitrateKbps { get; init; }
    public string ResolvedUrl { get; init; } = string.Empty;
    public string ErrorDetail { get; init; } = string.Empty;
}

public sealed class ApiCountryInfo
{
    public string Name { get; init; } = string.Empty;
    public string CountryCode { get; init; } = string.Empty;
    public int StationCount { get; init; }
}

public sealed class RadioBrowserApiService : IDisposable
{
    private static readonly string[] FallbackServers =
    [
        "https://de1.api.radio-browser.info",
        "https://de2.api.radio-browser.info",
        "https://fi1.api.radio-browser.info",
        "https://at1.api.radio-browser.info",
        "https://nl1.api.radio-browser.info"
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly HttpClient _http;
    private readonly LogService _log;
    private string? _activeBaseUrl;
    private List<ApiCountryInfo>? _cachedCountries;
    private DateTime _cachedCountriesUtc = DateTime.MinValue;

    public RadioBrowserApiService(LogService log)
    {
        _log = log;
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate | System.Net.DecompressionMethods.Brotli,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(10),
            MaxConnectionsPerServer = 8
        };
        _http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(60)
        };
        _http.DefaultRequestHeaders.UserAgent.Clear();
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", LicenseContentProvider.AppVersion));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<string> ResolveActiveServerAsync(CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_activeBaseUrl))
            return _activeBaseUrl;

        var candidates = new List<string>();
        try
        {
            using var resp = await _http.GetAsync("https://all.api.radio-browser.info/json/servers", ct);
            if (resp.IsSuccessStatusCode)
            {
                await using var stream = await resp.Content.ReadAsStreamAsync(ct);
                var servers = await JsonSerializer.DeserializeAsync<List<ServerDto>>(stream, JsonOptions, ct);
                if (servers is not null)
                {
                    var hosts = servers
                        .Select(s => s.Name?.Trim())
                        .Where(n => !string.IsNullOrWhiteSpace(n) && n!.EndsWith(".api.radio-browser.info", StringComparison.OrdinalIgnoreCase))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Select(n => $"https://{n}")
                        .OrderBy(_ => Random.Shared.Next())
                        .ToList();
                    candidates.AddRange(hosts);
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not query Radio Browser server list, falling back to known mirrors.", ex);
        }

        foreach (var fb in FallbackServers)
        {
            if (!candidates.Contains(fb, StringComparer.OrdinalIgnoreCase))
                candidates.Add(fb);
        }

        // Probe up to 3 candidate mirrors in parallel to pick the fastest healthy server immediately
        for (var i = 0; i < candidates.Count; i += 3)
        {
            ct.ThrowIfCancellationRequested();
            var batch = candidates.Skip(i).Take(3).ToList();
            using var batchCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            batchCts.CancelAfter(TimeSpan.FromSeconds(6));

            var probeTasks = batch.Select(async baseUrl =>
            {
                try
                {
                    using var probe = await _http.GetAsync($"{baseUrl}/json/stats", HttpCompletionOption.ResponseHeadersRead, batchCts.Token);
                    if (probe.IsSuccessStatusCode)
                        return baseUrl;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _log.Warn($"Radio Browser server probe failed for {baseUrl}.", ex);
                }
                return null;
            }).ToList();

            while (probeTasks.Count > 0)
            {
                var finished = await Task.WhenAny(probeTasks);
                probeTasks.Remove(finished);
                var winner = await finished;
                if (!string.IsNullOrWhiteSpace(winner))
                {
                    batchCts.Cancel();
                    _activeBaseUrl = winner;
                    _log.Info($"Selected Radio Browser API server: {winner}");
                    return winner;
                }
            }
        }

        throw new HttpRequestException("No Radio Browser API server is currently reachable.");
    }

    /// <summary>
    /// Fetches the complete list of available countries from Radio Browser API with in-memory TTL caching
    /// to avoid redundant network requests.
    /// </summary>
    public async Task<List<ApiCountryInfo>> FetchCountriesAsync(CancellationToken ct = default)
    {
        if (_cachedCountries is not null && (DateTime.UtcNow - _cachedCountriesUtc) < TimeSpan.FromMinutes(15))
        {
            return _cachedCountries.ToList();
        }

        var dtos = await GetJsonWithMirrorFailoverAsync<List<CountryDto>>(
            b => $"{b}/json/countries?hidebroken=true&order=stationcount&reverse=true",
            ct);

        if (dtos is null) return [];

        var list = dtos
            .Where(c => !string.IsNullOrWhiteSpace(c.Name) && c.StationCount > 0)
            .Select(c => new ApiCountryInfo
            {
                Name = CleanText(c.Name),
                CountryCode = CountryLocalizationService.NormalizeCountryCode(c.Iso31661, c.Name),
                StationCount = c.StationCount
            })
            .ToList();

        _cachedCountries = list;
        _cachedCountriesUtc = DateTime.UtcNow;
        return list.ToList();
    }

    /// <summary>
    /// Downloads all stations for a specific ISO country code using paginated batches (no artificial cap).
    /// </summary>
    public async Task<List<RadioStation>> FetchStationsByCountryAsync(
        string countryCode,
        IProgress<SyncProgress>? progress = null,
        Func<int, string>? statusFormatter = null,
        CancellationToken ct = default)
    {
        var normalizedCode = CountryLocalizationService.NormalizeCountryCode(countryCode, countryCode);
        if (string.IsNullOrWhiteSpace(normalizedCode)) return [];

        const int batchSize = 2000;
        var offset = 0;
        var batchNumber = 0;
        var dedupByUuid = new Dictionary<string, RadioStation>(StringComparer.OrdinalIgnoreCase);
        var dedupByUrl = new Dictionary<string, RadioStation>(StringComparer.OrdinalIgnoreCase);

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            batchNumber++;
            var currentOffset = offset;
            var dtos = await GetJsonWithMirrorFailoverAsync<List<StationDto>>(
                b => $"{b}/json/stations/bycountrycodeexact/{Uri.EscapeDataString(normalizedCode)}?hidebroken=true&order=clickcount&reverse=true&limit={batchSize}&offset={currentOffset}",
                ct);

            if (dtos is null || dtos.Count == 0)
                break;

            foreach (var dto in dtos)
            {
                var mapped = MapDto(dto);
                if (mapped is null || !mapped.LastCheckOk) continue;
                AddOrMergeBestStation(mapped, dedupByUuid, dedupByUrl);
            }

            progress?.Report(new SyncProgress
            {
                DownloadedCount = dedupByUuid.Count,
                BatchNumber = batchNumber,
                StatusMessage = statusFormatter is not null
                    ? statusFormatter(dedupByUuid.Count)
                    : $"Downloaded {dedupByUuid.Count:N0} stations..."
            });

            if (dtos.Count < batchSize)
                break;

            offset += batchSize;
        }

        _log.Info($"Fetched {dedupByUuid.Count} unique stations for country {normalizedCode}.");
        return dedupByUuid.Values.ToList();
    }

    /// <summary>
    /// Downloads the complete working Radio Browser catalog using paginated batches (no artificial cap),
    /// plus dedicated country queries for Serbia and all former Yugoslav countries to ensure complete regional coverage.
    /// Deduplicates by both StationUuid and normalized stream URL.
    /// </summary>
    public async Task<List<RadioStation>> FetchAllStationsAsync(
        IProgress<SyncProgress>? progress = null,
        CancellationToken ct = default,
        Func<int, string>? statusFormatter = null)
    {
        await ResolveActiveServerAsync(ct);

        const int batchSize = 5000;
        var offset = 0;
        var batchNumber = 0;
        var dedupByUuid = new Dictionary<string, RadioStation>(45000, StringComparer.OrdinalIgnoreCase);
        var dedupByUrl = new Dictionary<string, RadioStation>(45000, StringComparer.OrdinalIgnoreCase);

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            batchNumber++;
            var currentOffset = offset;

            List<StationDto>? dtos = null;
            Exception? lastEx = null;
            try
            {
                dtos = await GetJsonWithMirrorFailoverAsync<List<StationDto>>(
                    b => $"{b}/json/stations/search?hidebroken=true&order=clickcount&reverse=true&limit={batchSize}&offset={currentOffset}",
                    ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                lastEx = ex;
            }

            if (dtos is null)
            {
                if (dedupByUuid.Count > 0)
                {
                    _log.Warn($"Stopped global sync after {dedupByUuid.Count} stations due to transient error on batch {batchNumber}.", lastEx);
                    break;
                }
                throw lastEx ?? new HttpRequestException("Failed to fetch stations from Radio Browser API.");
            }

            if (dtos.Count == 0)
                break;

            foreach (var dto in dtos)
            {
                var mapped = MapDto(dto);
                if (mapped is not null && mapped.LastCheckOk)
                {
                    AddOrMergeBestStation(mapped, dedupByUuid, dedupByUrl);
                }
            }

            progress?.Report(new SyncProgress
            {
                DownloadedCount = dedupByUuid.Count,
                BatchNumber = batchNumber,
                StatusMessage = statusFormatter is not null
                    ? statusFormatter(dedupByUuid.Count)
                    : $"Downloaded {dedupByUuid.Count:N0} stations..."
            });

            if (dtos.Count < batchSize)
                break;

            offset += batchSize;
        }

        // Dedicated supplemental pass for Serbia, all former Yugoslav countries, and priority worldwide markets
        // with bounded parallelism (4 concurrent requests) for fast, non-redundant completion.
        var codesToFetch = new List<string>();
        foreach (var priorityCode in CountryLocalizationService.PriorityWorldCountryCodes)
        {
            var existingCount = dedupByUuid.Values.Count(s => s.CountryCode.Equals(priorityCode, StringComparison.OrdinalIgnoreCase));
            var isExYu = CountryLocalizationService.ExYuCountryCodes.Contains(priorityCode, StringComparer.OrdinalIgnoreCase);
            if (!isExYu && existingCount >= 250)
                continue;
            codesToFetch.Add(priorityCode);
        }

        if (codesToFetch.Count > 0)
        {
            using var gate = new SemaphoreSlim(4, 4);
            var mergeLock = new object();
            var tasks = codesToFetch.Select(async priorityCode =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    var countryStations = await FetchStationsByCountryAsync(priorityCode, null, null, ct);
                    lock (mergeLock)
                    {
                        foreach (var st in countryStations)
                        {
                            AddOrMergeBestStation(st, dedupByUuid, dedupByUrl);
                        }
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _log.Warn($"Supplemental fetch for {priorityCode} skipped due to transient error.", ex);
                }
                finally
                {
                    gate.Release();
                }
            });
            await Task.WhenAll(tasks);
        }

        progress?.Report(new SyncProgress
        {
            DownloadedCount = dedupByUuid.Count,
            BatchNumber = batchNumber + 1,
            StatusMessage = statusFormatter is not null
                ? statusFormatter(dedupByUuid.Count)
                : $"Downloaded {dedupByUuid.Count:N0} stations..."
        });

        var result = dedupByUuid.Values.ToList();
        _log.Info($"Fetched {result.Count} valid unique stations from Radio Browser API.");
        return result;
    }

    /// <summary>
    /// Quickly fetches newly added and recently updated active stations from Radio Browser API
    /// without requiring a full catalog download or a new application release.
    /// </summary>
    public async Task<List<RadioStation>> FetchNewStationsAsync(
        int limit = 2500,
        IProgress<SyncProgress>? progress = null,
        Func<int, string>? statusFormatter = null,
        CancellationToken ct = default)
    {
        await ResolveActiveServerAsync(ct);

        var dedupByUuid = new Dictionary<string, RadioStation>(limit, StringComparer.OrdinalIgnoreCase);
        var dedupByUrl = new Dictionary<string, RadioStation>(limit, StringComparer.OrdinalIgnoreCase);
        var clamped = Math.Clamp(limit, 100, 5000);

        var dtos = await GetJsonWithMirrorFailoverAsync<List<StationDto>>(
            b => $"{b}/json/stations/search?hidebroken=true&order=changetime&reverse=true&limit={clamped}",
            ct);

        if (dtos is not null)
        {
            foreach (var dto in dtos)
            {
                var mapped = MapDto(dto);
                if (mapped is not null && mapped.LastCheckOk)
                {
                    AddOrMergeBestStation(mapped, dedupByUuid, dedupByUrl);
                }
            }
        }

        progress?.Report(new SyncProgress
        {
            DownloadedCount = dedupByUuid.Count,
            BatchNumber = 1,
            StatusMessage = statusFormatter is not null
                ? statusFormatter(dedupByUuid.Count)
                : $"Loaded {dedupByUuid.Count:N0} new stations..."
        });

        _log.Info($"Fetched {dedupByUuid.Count} newly updated active stations from Radio Browser API.");
        return dedupByUuid.Values.ToList();
    }

    private async Task<T?> GetJsonWithMirrorFailoverAsync<T>(Func<string, string> urlBuilder, CancellationToken ct)
    {
        var baseUrl = await ResolveActiveServerAsync(ct);
        Exception? lastEx = null;

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            var endpoint = urlBuilder(baseUrl);
            try
            {
                using var resp = await _http.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();
                await using var stream = await resp.Content.ReadAsStreamAsync(ct);
                return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && attempt < 3)
            {
                lastEx = ex;
                _log.Warn($"API request attempt {attempt} failed on {baseUrl}, switching mirror.", ex);
                _activeBaseUrl = null;
                baseUrl = await ResolveActiveServerAsync(ct);
            }
            catch (Exception ex)
            {
                lastEx = ex;
                break;
            }
        }

        if (lastEx is not null) throw lastEx;
        return default;
    }

    private static void AddOrMergeBestStation(
        RadioStation candidate,
        Dictionary<string, RadioStation> byUuid,
        Dictionary<string, RadioStation> byUrl)
    {
        if (byUuid.TryGetValue(candidate.StationUuid, out var existingByUuid))
        {
            if (IsBetterStationRecord(candidate, existingByUuid))
            {
                byUuid[candidate.StationUuid] = candidate;
                var urlKey = NormalizeStreamUrlKey(candidate.EffectiveStreamUrl);
                if (!string.IsNullOrEmpty(urlKey)) byUrl[urlKey] = candidate;
            }
            return;
        }

        var normalizedUrl = NormalizeStreamUrlKey(candidate.EffectiveStreamUrl);
        if (!string.IsNullOrEmpty(normalizedUrl) && byUrl.TryGetValue(normalizedUrl, out var existingByUrl))
        {
            if (IsBetterStationRecord(candidate, existingByUrl))
            {
                byUuid.Remove(existingByUrl.StationUuid);
                byUuid[candidate.StationUuid] = candidate;
                byUrl[normalizedUrl] = candidate;
            }
            return;
        }

        byUuid[candidate.StationUuid] = candidate;
        if (!string.IsNullOrEmpty(normalizedUrl))
            byUrl[normalizedUrl] = candidate;
    }

    private static bool IsBetterStationRecord(RadioStation candidate, RadioStation existing)
    {
        if (candidate.LastCheckOk != existing.LastCheckOk)
            return candidate.LastCheckOk;
        if (candidate.ClickCount != existing.ClickCount)
            return candidate.ClickCount > existing.ClickCount;
        if (candidate.Votes != existing.Votes)
            return candidate.Votes > existing.Votes;
        if (candidate.Bitrate != existing.Bitrate)
            return candidate.Bitrate > existing.Bitrate;
        return !string.IsNullOrWhiteSpace(candidate.City) && string.IsNullOrWhiteSpace(existing.City);
    }

    public static string NormalizeStreamUrlKey(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        var trimmed = url.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return trimmed.ToLowerInvariant().TrimEnd('/');

        var host = uri.Host.ToLowerInvariant();
        var path = uri.AbsolutePath.Trim();

        // Canonicalize Zeno.fm / Surfernetwork rotating edge nodes & expiring JWT tokens to a single stream key
        if (host.EndsWith(".zeno.fm", StringComparison.Ordinal) ||
            host == "zeno.fm" ||
            host.EndsWith(".surfernetwork.com", StringComparison.Ordinal))
        {
            var seg = path.Trim('/').Split('/')[0].ToLowerInvariant();
            if (seg.EndsWith(".mp3", StringComparison.Ordinal))
                seg = seg[..^4];
            if (seg.Length >= 6)
                return $"zeno:{seg}";
        }

        var port = uri.Port;
        if ((uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) && port == 80) ||
            (uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) && port == 443))
        {
            port = -1;
        }

        var normPath = path.ToLowerInvariant();
        normPath = System.Text.RegularExpressions.Regex.Replace(normPath, @"/;(\*\.mp3|stream\.mp3|stream\.nsv|stream)?$", "");
        normPath = normPath.TrimEnd('/');
        if (port > 0 && normPath is "/stream" or "/index.html" or "/listen.pls" or "/;" or ";")
        {
            normPath = string.Empty;
        }
        if (normPath.EndsWith("/radio.mp3", StringComparison.Ordinal))
        {
            normPath = normPath[..^4];
        }

        var keptParams = new List<string>();
        if (!string.IsNullOrEmpty(uri.Query) && uri.Query.Length > 1)
        {
            foreach (var part in uri.Query[1..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = part.IndexOf('=');
                if (eq < 0)
                {
                    if (System.Text.RegularExpressions.Regex.IsMatch(part, @"^\d+$")) continue;
                    keptParams.Add(part.ToLowerInvariant());
                }
                else
                {
                    var key = part[..eq].ToLowerInvariant();
                    if (key is "_" or "t" or "ts" or "nocache" or "cb" or "rnd" or "rand" or "zt" or "zs" or "type" or "ref" or "utm_source" or "aw_0_req.gdpr")
                        continue;
                    keptParams.Add(part.ToLowerInvariant());
                }
            }
        }

        var portStr = port > 0 ? $":{port}" : string.Empty;
        var queryStr = keptParams.Count > 0 ? "?" + string.Join("&", keptParams) : string.Empty;
        return $"{host}{portStr}{normPath}{queryStr}";
    }

    /// <summary>
    /// Registers a play click with Radio Browser API as recommended by radio-browser.info guidelines.
    /// </summary>
    public async Task RegisterStationClickAsync(string stationUuid, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(stationUuid) || stationUuid.StartsWith("custom-", StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var baseUrl = await ResolveActiveServerAsync(ct);
            using var resp = await _http.GetAsync($"{baseUrl}/json/url/{Uri.EscapeDataString(stationUuid)}", ct);
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not register Radio Browser click for {stationUuid}.", ex);
        }
    }

    /// <summary>
    /// Reports a broken station check or votes via Radio Browser API.
    /// </summary>
    public async Task<bool> ReportBrokenStationAsync(string stationUuid, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(stationUuid) || stationUuid.StartsWith("custom-", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            var baseUrl = await ResolveActiveServerAsync(ct);
            using var resp = await _http.GetAsync($"{baseUrl}/json/checks/{Uri.EscapeDataString(stationUuid)}?limit=1", ct);
            _log.Info($"Checked/reported station status with Radio Browser for UUID {stationUuid}: HTTP {(int)resp.StatusCode}");
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not report station {stationUuid}.", ex);
            return false;
        }
    }

    public async Task<bool> VoteStationAsync(string stationUuid, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(stationUuid) || stationUuid.StartsWith("custom-", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            var baseUrl = await ResolveActiveServerAsync(ct);
            using var resp = await _http.GetAsync($"{baseUrl}/json/vote/{Uri.EscapeDataString(stationUuid)}", ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not vote for station {stationUuid}.", ex);
            return false;
        }
    }

    /// <summary>
    /// Tests whether a user-entered stream URL is reachable and resolves M3U/PLS playlists if needed.
    /// </summary>
    public async Task<StreamTestResult> TestStreamAsync(string url, CancellationToken ct = default)
    {
        if (!IsValidStreamUrl(url))
        {
            return new StreamTestResult
            {
                Success = false,
                ErrorDetail = "Invalid URL format."
            };
        }

        try
        {
            var targetUrl = url.Trim();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));

            using var req = new HttpRequestMessage(HttpMethod.Get, targetUrl);
            req.Headers.TryAddWithoutValidation("User-Agent", RadioPlayerService.StreamUserAgent);
            req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");

            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                return new StreamTestResult
                {
                    Success = false,
                    ErrorDetail = $"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})"
                };
            }

            var contentType = resp.Content.Headers.ContentType?.MediaType ?? string.Empty;
            var resolved = resp.RequestMessage?.RequestUri?.ToString() ?? targetUrl;

            // If it's an M3U or PLS playlist (not HLS .m3u8), parse first playable stream URL inside it
            if (!targetUrl.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase) &&
                (targetUrl.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ||
                 targetUrl.EndsWith(".pls", StringComparison.OrdinalIgnoreCase) ||
                 (contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) && !contentType.Contains("apple", StringComparison.OrdinalIgnoreCase)) ||
                 contentType.Contains("scpls", StringComparison.OrdinalIgnoreCase)))
            {
                var body = await resp.Content.ReadAsStringAsync(cts.Token);
                var extracted = ExtractFirstStreamFromPlaylist(body);
                if (!string.IsNullOrWhiteSpace(extracted))
                {
                    resolved = extracted;
                }
            }

            var icyName = resp.Headers.TryGetValues("icy-name", out var names) ? names.FirstOrDefault() ?? string.Empty : string.Empty;
            var bitrate = 0;
            if (resp.Headers.TryGetValues("icy-br", out var brs) && int.TryParse(brs.FirstOrDefault(), out var parsedBr))
            {
                bitrate = parsedBr;
            }

            return new StreamTestResult
            {
                Success = true,
                ContentType = contentType,
                StationHeaderName = NowPlayingMetadataParser.RepairMojibake(icyName),
                BitrateKbps = bitrate,
                ResolvedUrl = resolved
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Fallback for SHOUTcast v1 "ICY 200 OK" streams over HTTPS/HTTP that HttpClient rejects as invalid HTTP status line
            var rawProbe = await LocalStreamProxyService.ProbeRawStreamAsync(url.Trim(), ct);
            if (rawProbe.Success)
            {
                return new StreamTestResult
                {
                    Success = true,
                    ContentType = rawProbe.ContentType,
                    StationHeaderName = rawProbe.IcyName,
                    BitrateKbps = rawProbe.BitrateKbps,
                    ResolvedUrl = rawProbe.FinalUrl
                };
            }

            _log.Warn($"Stream test failed for {url}.", ex);
            return new StreamTestResult
            {
                Success = false,
                ErrorDetail = ex.Message
            };
        }
    }

    public static bool IsValidStreamUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        return uri.Scheme is "http" or "https" or "mms" or "rtsp" or "rtmp";
    }

    public static string? ExtractFirstStreamFromPlaylist(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;

        // Support ASX (<ref href="..."/>) and XSPF (<location>...</location>) XML playlists
        if (content.Contains("<asx", StringComparison.OrdinalIgnoreCase) ||
            content.Contains("<ref", StringComparison.OrdinalIgnoreCase))
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                content,
                @"href\s*=\s*[""']([^""']+)[""']",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success && IsValidStreamUrl(match.Groups[1].Value))
                return match.Groups[1].Value.Trim();
        }

        if (content.Contains("<location>", StringComparison.OrdinalIgnoreCase))
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                content,
                @"<location>\s*([^<\s]+)\s*</location>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success && IsValidStreamUrl(match.Groups[1].Value))
                return match.Groups[1].Value.Trim();
        }

        foreach (var rawLine in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (rawLine.StartsWith('#')) continue;
            if (rawLine.StartsWith("File", StringComparison.OrdinalIgnoreCase) && rawLine.Contains('='))
            {
                var candidate = rawLine[(rawLine.IndexOf('=') + 1)..].Trim();
                if (IsValidStreamUrl(candidate)) return candidate;
            }
            else if (IsValidStreamUrl(rawLine))
            {
                return rawLine;
            }
        }
        return null;
    }

    private static RadioStation? MapDto(StationDto dto)
    {
        var uuid = dto.StationUuid?.Trim();
        var name = NormalizeName(dto.Name);
        var url = dto.Url?.Trim() ?? string.Empty;
        var urlResolved = dto.UrlResolved?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(uuid) || string.IsNullOrWhiteSpace(name))
            return null;

        var primaryUrl = IsValidStreamUrl(urlResolved) ? urlResolved : (IsValidStreamUrl(url) ? url : string.Empty);
        if (string.IsNullOrWhiteSpace(primaryUrl))
            return null;

        var country = CleanText(dto.Country);
        var countryCode = CountryLocalizationService.NormalizeCountryCode(dto.CountryCode, country);
        if (string.IsNullOrWhiteSpace(country) && !string.IsNullOrWhiteSpace(countryCode))
        {
            country = CountryLocalizationService.GetLocalizedCountryName(countryCode, string.Empty, "en");
        }
        var state = CleanText(dto.State);
        var tags = NormalizeCommaList(dto.Tags);
        var city = CountryLocalizationService.ExtractCity(state, name, tags, countryCode, country);
        var continent = ContinentMapper.ResolveContinent(countryCode, country);
        var categories = StationCategoryClassifier.Classify(name, tags, city, countryCode);

        return new RadioStation
        {
            StationUuid = uuid,
            Name = name,
            Url = IsValidStreamUrl(url) ? url : primaryUrl,
            UrlResolved = primaryUrl,
            Homepage = dto.Homepage?.Trim() ?? string.Empty,
            Favicon = dto.Favicon?.Trim() ?? string.Empty,
            Tags = tags,
            Country = country,
            CountryCode = countryCode,
            Continent = continent,
            State = state,
            City = city,
            Language = NormalizeCommaList(dto.Language),
            Categories = categories,
            Codec = CleanText(dto.Codec).ToUpperInvariant(),
            Bitrate = Math.Max(0, dto.Bitrate),
            Votes = Math.Max(0, dto.Votes),
            ClickCount = Math.Max(0, dto.ClickCount),
            ClickTrend = dto.ClickTrend,
            LastCheckOk = dto.LastCheckOk == 1,
            LastChangeTime = dto.LastChangeTimeIso8601?.Trim() ?? dto.LastChangeTime?.Trim() ?? string.Empty,
            IsHls = dto.Hls == 1 || primaryUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
            IsCustom = false
        };
    }

    private static string NormalizeName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var cleaned = raw.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        while (cleaned.Contains("  ", StringComparison.Ordinal))
            cleaned = cleaned.Replace("  ", " ", StringComparison.Ordinal);
        return cleaned.TrimStart('-', '_', '.', ' ');
    }

    private static string CleanText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return raw.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    private static string NormalizeCity(string state, string country)
    {
        if (string.IsNullOrWhiteSpace(state)) return string.Empty;
        if (state.Equals(country, StringComparison.OrdinalIgnoreCase)) return string.Empty;
        // Take primary city/region name if comma-separated
        var first = state.Split(',')[0].Trim();
        return first.Length <= 60 ? first : first[..60].Trim();
    }

    private static string NormalizeCommaList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var parts = raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length >= 2 && p.Length <= 40)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8);
        return string.Join(", ", parts);
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    private sealed class ServerDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    private sealed class CountryDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("iso_3166_1")]
        public string? Iso31661 { get; set; }

        [JsonPropertyName("stationcount")]
        public int StationCount { get; set; }
    }

    private sealed class StationDto
    {
        [JsonPropertyName("stationuuid")]
        public string? StationUuid { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("url_resolved")]
        public string? UrlResolved { get; set; }

        [JsonPropertyName("homepage")]
        public string? Homepage { get; set; }

        [JsonPropertyName("favicon")]
        public string? Favicon { get; set; }

        [JsonPropertyName("tags")]
        public string? Tags { get; set; }

        [JsonPropertyName("country")]
        public string? Country { get; set; }

        [JsonPropertyName("countrycode")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("state")]
        public string? State { get; set; }

        [JsonPropertyName("language")]
        public string? Language { get; set; }

        [JsonPropertyName("codec")]
        public string? Codec { get; set; }

        [JsonPropertyName("bitrate")]
        public int Bitrate { get; set; }

        [JsonPropertyName("votes")]
        public int Votes { get; set; }

        [JsonPropertyName("clickcount")]
        public int ClickCount { get; set; }

        [JsonPropertyName("clicktrend")]
        public int ClickTrend { get; set; }

        [JsonPropertyName("lastcheckok")]
        public int LastCheckOk { get; set; }

        [JsonPropertyName("lastchangetime")]
        public string? LastChangeTime { get; set; }

        [JsonPropertyName("lastchangetime_iso8601")]
        public string? LastChangeTimeIso8601 { get; set; }

        [JsonPropertyName("hls")]
        public int Hls { get; set; }
    }
}
