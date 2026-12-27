// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class UnifiedCatalogManifest
{
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 2;

    [JsonPropertyName("catalog_version")]
    public string CatalogVersion { get; set; } = string.Empty;

    [JsonPropertyName("generated_at_utc")]
    public string GeneratedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("updated_at_utc")]
    public string UpdatedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("station_count")]
    public int StationCount { get; set; }

    [JsonPropertyName("continent_count")]
    public int ContinentCount { get; set; }

    [JsonPropertyName("country_count")]
    public int CountryCount { get; set; }

    [JsonPropertyName("city_count")]
    public int CityCount { get; set; }

    [JsonPropertyName("json_size_bytes")]
    public long JsonSizeBytes { get; set; }

    [JsonPropertyName("json_gz_size_bytes")]
    public long JsonGzSizeBytes { get; set; }

    [JsonPropertyName("json_sha256")]
    public string JsonSha256 { get; set; } = string.Empty;

    [JsonPropertyName("json_gz_sha256")]
    public string JsonGzSha256 { get; set; } = string.Empty;

    [JsonPropertyName("json_url")]
    public string JsonUrl { get; set; } = string.Empty;

    [JsonPropertyName("json_fallback_url")]
    public string JsonFallbackUrl { get; set; } = string.Empty;

    [JsonPropertyName("download_url")]
    public string DownloadUrl { get; set; } = string.Empty;

    [JsonPropertyName("db_sha256")]
    public string DbSha256 { get; set; } = string.Empty;

    [JsonPropertyName("gzip_sha256")]
    public string GzipSha256 { get; set; } = string.Empty;
}

public sealed class UnifiedCatalogDocument
{
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 2;

    [JsonPropertyName("catalog_version")]
    public string CatalogVersion { get; set; } = string.Empty;

    [JsonPropertyName("updated_at_utc")]
    public string UpdatedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("station_count")]
    public int StationCount { get; set; }

    [JsonPropertyName("stations")]
    public List<CuratedStationEntry> Stations { get; set; } = [];
}

public sealed record UnifiedCatalogSyncResult(
    bool Checked,
    bool AppliedUpdate,
    string CatalogVersion,
    int TotalStationsSynced,
    int RemovedCount,
    int CuratedUpsertedCount,
    string? ErrorDetail = null);

public sealed class CuratedCatalogDocument
{
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("catalog_version")]
    public string CatalogVersion { get; set; } = string.Empty;

    [JsonPropertyName("updated_at_utc")]
    public string UpdatedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("upsert_stations")]
    public List<CuratedStationEntry> UpsertStations { get; set; } = [];

    [JsonPropertyName("remove_uuids")]
    public List<string> RemoveUuids { get; set; } = [];

    [JsonPropertyName("archived_stations")]
    public List<ArchivedStationEntry> ArchivedStations { get; set; } = [];
}

public sealed class ArchivedStationEntry
{
    [JsonPropertyName("station_uuid")]
    public string StationUuid { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("url_resolved")]
    public string UrlResolved { get; set; } = string.Empty;

    [JsonPropertyName("backup_url_1")]
    public string BackupUrl1 { get; set; } = string.Empty;

    [JsonPropertyName("backup_url_2")]
    public string BackupUrl2 { get; set; } = string.Empty;

    [JsonPropertyName("sample_rate")]
    public int SampleRate { get; set; }

    [JsonPropertyName("channels")]
    public int Channels { get; set; }

    [JsonPropertyName("stream_health_category")]
    public string StreamHealthCategory { get; set; } = string.Empty;

    [JsonPropertyName("homepage")]
    public string Homepage { get; set; } = string.Empty;

    [JsonPropertyName("country")]
    public string Country { get; set; } = string.Empty;

    [JsonPropertyName("country_code")]
    public string CountryCode { get; set; } = string.Empty;

    [JsonPropertyName("continent")]
    public string Continent { get; set; } = "Europe";

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("city")]
    public string City { get; set; } = string.Empty;

    [JsonPropertyName("tags")]
    public string Tags { get; set; } = string.Empty;

    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;

    [JsonPropertyName("codec")]
    public string Codec { get; set; } = "MP3";

    [JsonPropertyName("bitrate")]
    public int Bitrate { get; set; } = 128;

    [JsonPropertyName("votes")]
    public int Votes { get; set; } = 50;

    [JsonPropertyName("click_count")]
    public int ClickCount { get; set; }

    [JsonPropertyName("favicon")]
    public string Favicon { get; set; } = string.Empty;

    [JsonPropertyName("frequency")]
    public string Frequency { get; set; } = string.Empty;

    [JsonPropertyName("health_status")]
    public string HealthStatus { get; set; } = string.Empty;

    [JsonPropertyName("added_at_utc")]
    public string AddedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("is_hls")]
    public bool IsHls { get; set; }

    [JsonPropertyName("categories")]
    public string Categories { get; set; } = string.Empty;

    [JsonPropertyName("deleted_by")]
    public string DeletedBy { get; set; } = string.Empty;

    [JsonPropertyName("deleted_at_utc")]
    public string DeletedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;

    public CuratedStationEntry ToCuratedStationEntry() => new()
    {
        StationUuid = StationUuid,
        Name = Name,
        Url = Url,
        UrlResolved = string.IsNullOrWhiteSpace(UrlResolved) ? Url : UrlResolved,
        Homepage = Homepage,
        Country = Country,
        CountryCode = CountryCode,
        Continent = string.IsNullOrWhiteSpace(Continent) ? "Europe" : Continent,
        State = State,
        City = City,
        Tags = Tags,
        Language = Language,
        Codec = string.IsNullOrWhiteSpace(Codec) ? "MP3" : Codec,
        Bitrate = Bitrate,
        Votes = Math.Max(50, Votes),
        IsHls = IsHls,
        Categories = Categories,
        Source = "dare-curated"
    };

    public string AccessibleLabel =>
        $"{Name} ({City}, {Country}) — obrisao {DeletedBy} ({DeletedAtUtc})";

    public override string ToString() => AccessibleLabel;
}

public sealed class CuratedStationEntry
{
    [JsonPropertyName("station_uuid")]
    public string StationUuid { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("url_resolved")]
    public string UrlResolved { get; set; } = string.Empty;

    [JsonPropertyName("backup_url_1")]
    public string BackupUrl1 { get; set; } = string.Empty;

    [JsonPropertyName("backup_url_2")]
    public string BackupUrl2 { get; set; } = string.Empty;

    [JsonPropertyName("sample_rate")]
    public int SampleRate { get; set; }

    [JsonPropertyName("channels")]
    public int Channels { get; set; }

    [JsonPropertyName("stream_health_category")]
    public string StreamHealthCategory { get; set; } = string.Empty;

    [JsonPropertyName("homepage")]
    public string Homepage { get; set; } = string.Empty;

    [JsonPropertyName("country")]
    public string Country { get; set; } = string.Empty;

    [JsonPropertyName("country_code")]
    public string CountryCode { get; set; } = string.Empty;

    [JsonPropertyName("continent")]
    public string Continent { get; set; } = "Europe";

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("city")]
    public string City { get; set; } = string.Empty;

    [JsonPropertyName("tags")]
    public string Tags { get; set; } = string.Empty;

    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;

    [JsonPropertyName("codec")]
    public string Codec { get; set; } = string.Empty;

    [JsonPropertyName("bitrate")]
    public int Bitrate { get; set; }

    [JsonPropertyName("votes")]
    public int Votes { get; set; }

    [JsonPropertyName("click_count")]
    public int ClickCount { get; set; }

    [JsonPropertyName("favicon")]
    public string Favicon { get; set; } = string.Empty;

    [JsonPropertyName("frequency")]
    public string Frequency { get; set; } = string.Empty;

    [JsonPropertyName("health_status")]
    public string HealthStatus { get; set; } = string.Empty;

    [JsonPropertyName("added_at_utc")]
    public string AddedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("is_hls")]
    public bool IsHls { get; set; }

    [JsonPropertyName("categories")]
    public string Categories { get; set; } = string.Empty;

    [JsonPropertyName("source")]
    public string Source { get; set; } = "dare-curated";

    public RadioStation ToRadioStation(string fallbackAddedAtUtc)
    {
        var effUrl = !string.IsNullOrWhiteSpace(UrlResolved) ? UrlResolved.Trim() : Url.Trim();
        var primaryUrl = !string.IsNullOrWhiteSpace(Url) ? Url.Trim() : effUrl;
        var cc = CountryLocalizationService.NormalizeCountryCode(CountryCode, Country);
        var cont = string.IsNullOrWhiteSpace(Continent) ? ContinentMapper.ResolveContinent(cc, Country) : Continent.Trim();
        var cats = string.IsNullOrWhiteSpace(Categories)
            ? StationCategoryClassifier.Classify(Name, Tags, City, cc)
            : Categories.Trim();

        return new RadioStation
        {
            StationUuid = StationUuid.Trim(),
            Name = Name.Trim(),
            Url = primaryUrl,
            UrlResolved = effUrl,
            BackupUrl1 = BackupUrl1?.Trim() ?? string.Empty,
            BackupUrl2 = BackupUrl2?.Trim() ?? string.Empty,
            SampleRate = Math.Max(0, SampleRate),
            Channels = Math.Max(0, Channels),
            StreamHealthCategory = StreamHealthCategory?.Trim() ?? string.Empty,
            Homepage = Homepage?.Trim() ?? string.Empty,
            Favicon = Favicon?.Trim() ?? string.Empty,
            Tags = Tags?.Trim() ?? string.Empty,
            Country = Country?.Trim() ?? string.Empty,
            CountryCode = cc,
            Continent = cont,
            State = State?.Trim() ?? string.Empty,
            City = City?.Trim() ?? string.Empty,
            Language = Language?.Trim() ?? string.Empty,
            Codec = (Codec ?? string.Empty).Trim().ToUpperInvariant(),
            Bitrate = Math.Max(0, Bitrate),
            Votes = Math.Max(0, Votes),
            ClickCount = Math.Max(0, ClickCount > 0 ? ClickCount : Votes),
            LastCheckOk = true,
            IsHls = IsHls || effUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
            IsCustom = false,
            Categories = cats,
            Frequency = Frequency?.Trim() ?? string.Empty,
            HealthStatus = string.IsNullOrWhiteSpace(HealthStatus) ? "working" : HealthStatus.Trim(),
            Source = string.IsNullOrWhiteSpace(Source) ? "dare-curated" : Source.Trim(),
            AddedAtUtc = string.IsNullOrWhiteSpace(AddedAtUtc) ? fallbackAddedAtUtc : AddedAtUtc.Trim()
        };
    }
}

public sealed record CentralCatalogSyncResult(
    bool Checked,
    bool AppliedUpdate,
    string CatalogVersion,
    int UpsertedCount,
    int RemovedCount,
    string? ErrorDetail = null);

/// <summary>
/// Synchronizes Dare World Radio's central GitHub-hosted curated station database
/// (<c>Catalog/curated_stations.json</c>) shared identically across Windows and Android.
/// Adding a station, fixing a stream URL, or removing duplicates once on GitHub
/// automatically propagates to both platforms while preserving all user favorites and custom stations.
/// </summary>
public sealed class CentralCatalogSyncService : IDisposable
{
    public const string OfficialCuratedCatalogUrl =
        "https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/curated_stations.json";

    public const string OfficialCatalogManifestUrl =
        "https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/catalog-manifest.json";

    public const string OfficialUnifiedCatalogJsonUrl =
        "https://github.com/daretadija-code/dare-world-radio/releases/latest/download/stations_catalog.json.gz";

    public const string OfficialUnifiedCatalogJsonFallbackUrl =
        "https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/stations_catalog.json.gz";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly DatabaseService _db;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly string _curatedUrl;
    private readonly string _manifestUrl;

    public CentralCatalogSyncService(
        DatabaseService db,
        LogService log,
        HttpClient? httpClient = null,
        string? curatedUrlOverride = null,
        string? manifestUrlOverride = null)
    {
        _db = db;
        _log = log;
        _curatedUrl = string.IsNullOrWhiteSpace(curatedUrlOverride) ? OfficialCuratedCatalogUrl : curatedUrlOverride;
        _manifestUrl = string.IsNullOrWhiteSpace(manifestUrlOverride) ? OfficialCatalogManifestUrl : manifestUrlOverride;

        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttp = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
                ConnectTimeout = TimeSpan.FromSeconds(10)
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };
            _http.DefaultRequestHeaders.UserAgent.Clear();
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", LicenseContentProvider.AppVersion));
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            _ownsHttp = true;
        }
    }

    public static CuratedCatalogDocument? ParseCuratedCatalogJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        return JsonSerializer.Deserialize<CuratedCatalogDocument>(json, JsonOptions);
    }

    public static UnifiedCatalogManifest? ParseCatalogManifestJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        return JsonSerializer.Deserialize<UnifiedCatalogManifest>(json, JsonOptions);
    }

    public static async Task<(List<RadioStation> Stations, string CatalogVersion, string UpdatedAtUtc)> ParseUnifiedCatalogJsonStreamAsync(
        Stream jsonStream,
        CancellationToken ct = default)
    {
        var doc = await JsonSerializer.DeserializeAsync<UnifiedCatalogDocument>(jsonStream, JsonOptions, ct);
        if (doc is null || doc.Stations is null || doc.Stations.Count == 0)
        {
            return ([], string.Empty, string.Empty);
        }

        var fallbackUtc = string.IsNullOrWhiteSpace(doc.UpdatedAtUtc)
            ? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            : doc.UpdatedAtUtc.Trim();

        var stations = new List<RadioStation>(doc.Stations.Count);
        var seenUuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in doc.Stations)
        {
            ct.ThrowIfCancellationRequested();
            if (entry is null || string.IsNullOrWhiteSpace(entry.StationUuid) || string.IsNullOrWhiteSpace(entry.Name))
                continue;
            var url = !string.IsNullOrWhiteSpace(entry.UrlResolved) ? entry.UrlResolved : entry.Url;
            if (!RadioBrowserApiService.IsValidStreamUrl(url))
                continue;
            if (!seenUuids.Add(entry.StationUuid.Trim()))
                continue;
            stations.Add(entry.ToRadioStation(fallbackUtc));
        }

        return (stations, doc.CatalogVersion?.Trim() ?? string.Empty, fallbackUtc);
    }

    /// <summary>
    /// Synchronizes Windows with the single unified JSON radio catalog (<c>stations_catalog.json.gz</c>)
    /// shared identically with Android via <c>Catalog/catalog-manifest.json</c> (SHA-256 verified),
    /// followed by any incremental <c>Catalog/curated_stations.json</c> hotfixes.
    /// Does not call Radio Browser API.
    /// </summary>
    public async Task<UnifiedCatalogSyncResult> SyncUnifiedCatalogAsync(
        bool forceApply = false,
        IProgress<SyncProgress>? progress = null,
        CancellationToken ct = default)
    {
        try
        {
            using var manifestResp = await _http.GetAsync(_manifestUrl, ct);
            if (!manifestResp.IsSuccessStatusCode)
            {
                var fallbackCurated = await CheckAndApplyUpdateAsync(forceApply: forceApply, ct: ct);
                return new UnifiedCatalogSyncResult(
                    fallbackCurated.Checked,
                    fallbackCurated.AppliedUpdate,
                    fallbackCurated.CatalogVersion,
                    fallbackCurated.UpsertedCount,
                    fallbackCurated.RemovedCount,
                    fallbackCurated.UpsertedCount,
                    fallbackCurated.Checked ? null : $"Manifest HTTP {(int)manifestResp.StatusCode}");
            }

            var manifestJson = await manifestResp.Content.ReadAsStringAsync(ct);
            var manifest = ParseCatalogManifestJson(manifestJson);
            if (manifest is null)
            {
                return new UnifiedCatalogSyncResult(false, false, string.Empty, 0, 0, 0, "Invalid catalog manifest JSON.");
            }

            var localJsonSha = await _db.GetMetadataValueAsync("unified_catalog_json_sha256", ct);
            var alreadyUpToDate = !forceApply &&
                !string.IsNullOrWhiteSpace(manifest.JsonSha256) &&
                string.Equals(localJsonSha, manifest.JsonSha256, StringComparison.OrdinalIgnoreCase);

            var syncedTotal = 0;
            var removedTotal = 0;
            var appliedFull = false;

            if (!alreadyUpToDate && (!string.IsNullOrWhiteSpace(manifest.JsonUrl) || !string.IsNullOrWhiteSpace(manifest.JsonFallbackUrl)))
            {
                var urls = new List<string>();
                if (!string.IsNullOrWhiteSpace(manifest.JsonUrl)) urls.Add(manifest.JsonUrl.Trim());
                if (!string.IsNullOrWhiteSpace(manifest.JsonFallbackUrl)) urls.Add(manifest.JsonFallbackUrl.Trim());
                if (urls.Count == 0)
                {
                    urls.Add(OfficialUnifiedCatalogJsonUrl);
                    urls.Add(OfficialUnifiedCatalogJsonFallbackUrl);
                }

                byte[]? rawPayload = null;
                string? lastErr = null;
                foreach (var url in urls.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        using var dlResp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                        if (!dlResp.IsSuccessStatusCode)
                        {
                            lastErr = $"HTTP {(int)dlResp.StatusCode}";
                            continue;
                        }
                        rawPayload = await dlResp.Content.ReadAsByteArrayAsync(ct);
                        break;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        lastErr = ex.Message;
                    }
                }

                if (rawPayload is null || rawPayload.Length == 0)
                {
                    return new UnifiedCatalogSyncResult(false, false, manifest.CatalogVersion, 0, 0, 0, lastErr ?? "Failed to download unified JSON catalog.");
                }

                var isGzip = rawPayload.Length >= 2 && rawPayload[0] == 0x1F && rawPayload[1] == 0x8B;
                if (isGzip && !string.IsNullOrWhiteSpace(manifest.JsonGzSha256))
                {
                    var actualGzSha = Convert.ToHexString(SHA256.HashData(rawPayload)).ToLowerInvariant();
                    if (!string.Equals(actualGzSha, manifest.JsonGzSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return new UnifiedCatalogSyncResult(false, false, manifest.CatalogVersion, 0, 0, 0, "Unified JSON catalog GZip SHA-256 verification failed.");
                    }
                }

                byte[] jsonBytes;
                if (isGzip)
                {
                    using var msIn = new MemoryStream(rawPayload, writable: false);
                    using var gz = new GZipStream(msIn, CompressionMode.Decompress);
                    using var msOut = new MemoryStream();
                    await gz.CopyToAsync(msOut, ct);
                    jsonBytes = msOut.ToArray();
                }
                else
                {
                    jsonBytes = rawPayload;
                }

                if (!string.IsNullOrWhiteSpace(manifest.JsonSha256))
                {
                    var actualJsonSha = Convert.ToHexString(SHA256.HashData(jsonBytes)).ToLowerInvariant();
                    if (!string.Equals(actualJsonSha, manifest.JsonSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return new UnifiedCatalogSyncResult(false, false, manifest.CatalogVersion, 0, 0, 0, "Unified JSON catalog SHA-256 verification failed.");
                    }
                }

                using var jsonMs = new MemoryStream(jsonBytes, writable: false);
                var (stations, docVer, docUpdated) = await ParseUnifiedCatalogJsonStreamAsync(jsonMs, ct);
                if (stations.Count == 0)
                {
                    return new UnifiedCatalogSyncResult(false, false, manifest.CatalogVersion, 0, 0, 0, "Unified JSON catalog contained no valid stations.");
                }

                progress?.Report(new SyncProgress
                {
                    DownloadedCount = stations.Count,
                    StatusMessage = $"{stations.Count:N0}"
                });

                var effectiveVer = !string.IsNullOrWhiteSpace(manifest.CatalogVersion) ? manifest.CatalogVersion.Trim() : docVer;
                var effectiveUpdated = !string.IsNullOrWhiteSpace(manifest.UpdatedAtUtc) ? manifest.UpdatedAtUtc.Trim() : docUpdated;
                var effectiveSha = !string.IsNullOrWhiteSpace(manifest.JsonSha256)
                    ? manifest.JsonSha256.Trim().ToLowerInvariant()
                    : Convert.ToHexString(SHA256.HashData(jsonBytes)).ToLowerInvariant();
                var effectiveGzSha = isGzip
                    ? Convert.ToHexString(SHA256.HashData(rawPayload)).ToLowerInvariant()
                    : (manifest.JsonGzSha256?.Trim().ToLowerInvariant() ?? string.Empty);

                var (upserted, removed) = await _db.SyncUnifiedCatalogStationsAsync(
                    stations,
                    effectiveVer,
                    effectiveSha,
                    effectiveGzSha,
                    effectiveUpdated,
                    ct);

                syncedTotal = upserted;
                removedTotal = removed;
                appliedFull = true;
                _log.Info($"Synchronized unified JSON catalog v{effectiveVer}: {upserted} stations synced, {removed} stale removed.");
            }

            var curatedRes = await CheckAndApplyUpdateAsync(forceApply: forceApply || appliedFull, ct: ct);
            var finalApplied = appliedFull || curatedRes.AppliedUpdate;
            var finalVersion = !string.IsNullOrWhiteSpace(manifest.CatalogVersion)
                ? manifest.CatalogVersion.Trim()
                : curatedRes.CatalogVersion;

            return new UnifiedCatalogSyncResult(
                Checked: true,
                AppliedUpdate: finalApplied,
                CatalogVersion: finalVersion,
                TotalStationsSynced: syncedTotal > 0 ? syncedTotal : curatedRes.UpsertedCount,
                RemovedCount: removedTotal + curatedRes.RemovedCount,
                CuratedUpsertedCount: curatedRes.UpsertedCount);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Warn($"Unified catalog sync skipped: {ex.Message}");
            return new UnifiedCatalogSyncResult(false, false, string.Empty, 0, 0, 0, ex.Message);
        }
    }

    public async Task<CentralCatalogSyncResult> CheckAndApplyUpdateAsync(bool forceApply = false, CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync(_curatedUrl, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return new CentralCatalogSyncResult(false, false, string.Empty, 0, 0, $"HTTP {(int)resp.StatusCode}");
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var doc = ParseCuratedCatalogJson(json);
            if (doc is null)
            {
                return new CentralCatalogSyncResult(false, false, string.Empty, 0, 0, "Invalid curated catalog JSON.");
            }

            var remoteVersion = doc.CatalogVersion?.Trim() ?? string.Empty;
            var remoteUpdated = doc.UpdatedAtUtc?.Trim() ?? string.Empty;
            var remoteToken = $"{remoteVersion}|{remoteUpdated}";

            var currentToken = await _db.GetMetadataValueAsync("central_curated_token", ct);
            if (!forceApply &&
                !string.IsNullOrWhiteSpace(remoteToken) &&
                string.Equals(currentToken, remoteToken, StringComparison.Ordinal))
            {
                return new CentralCatalogSyncResult(true, false, remoteVersion, 0, 0);
            }

            var nowUtc = string.IsNullOrWhiteSpace(remoteUpdated) ? DateTime.UtcNow.ToString("O") : remoteUpdated;
            var stations = doc.UpsertStations
                .Where(s => !string.IsNullOrWhiteSpace(s.StationUuid) &&
                            !string.IsNullOrWhiteSpace(s.Name) &&
                            RadioBrowserApiService.IsValidStreamUrl(!string.IsNullOrWhiteSpace(s.UrlResolved) ? s.UrlResolved : s.Url))
                .Select(s => s.ToRadioStation(nowUtc))
                .ToList();

            var (upserted, removed) = await _db.ApplyCuratedCatalogPatchAsync(
                stations,
                doc.RemoveUuids ?? [],
                remoteVersion,
                remoteToken,
                ct);

            _log.Info($"Applied central curated catalog v{remoteVersion} ({upserted} upserted, {removed} removed).");
            return new CentralCatalogSyncResult(true, true, remoteVersion, upserted, removed);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Warn($"Central curated catalog sync skipped: {ex.Message}");
            return new CentralCatalogSyncResult(false, false, string.Empty, 0, 0, ex.Message);
        }
    }

    public void Dispose()
    {
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }
}
