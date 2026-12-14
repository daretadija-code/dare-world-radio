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
            ClickCount = Math.Max(0, Votes),
            LastCheckOk = true,
            IsHls = IsHls || effUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
            IsCustom = false,
            Categories = cats,
            Source = string.IsNullOrWhiteSpace(Source) ? "dare-curated" : Source.Trim(),
            AddedAtUtc = fallbackAddedAtUtc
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

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly DatabaseService _db;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly string _curatedUrl;

    public CentralCatalogSyncService(
        DatabaseService db,
        LogService log,
        HttpClient? httpClient = null,
        string? curatedUrlOverride = null)
    {
        _db = db;
        _log = log;
        _curatedUrl = string.IsNullOrWhiteSpace(curatedUrlOverride) ? OfficialCuratedCatalogUrl : curatedUrlOverride;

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
                ConnectTimeout = TimeSpan.FromSeconds(8)
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(15)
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
