// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DareWorldRadio.Services.Sources;

/// <summary>
/// Source 5: myTuner Radio (https://mytuner-radio.com/)
/// Direct stream URLs on myTuner are encrypted (formatPlaylist cipher) and metadata is served by a proprietary API.
/// Per project policy we NEVER decrypt or bypass access controls. This connector stays ready for an official partner API key.
/// </summary>
public sealed class MyTunerRadioConnector : IRadioSourceConnector
{
    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "mytuner",
        OrderIndex: 5,
        DisplayName: "myTuner Radio",
        RequestedUrl: "https://mytuner-radio.com/",
        CanonicalUrl: "https://mytuner-radio.com/",
        AccessMode: SourceAccessMode.PartnerApiKeyRequired,
        RequiresApiKey: true,
        RobotsPolicySummary: "Stream URLs are encrypted (formatPlaylist cipher) and served via proprietary metadata-api.mytuner.mobi. No bypass performed.",
        ApiDocumentationNote: "Requires an official myTuner Radio partner API key/license (https://mytuner-radio.com/partners/). Once provided, configure the API key in MultiSource settings.");

    public Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var note = string.IsNullOrWhiteSpace(apiKey)
            ? "Skipped stream extraction: myTuner encrypts playlist stream URLs. Official partner API key/authorization is required (no unauthorized decryption or bypass)."
            : "myTuner partner API key detected. Configure the authorized partner feed endpoint to activate live import.";

        return Task.FromResult(new SourceCollectionResult(
            Array.Empty<SourceStationCandidate>(), "", true, 0, note, SourceImportStateKind.RequiresApiKey));
    }
}

/// <summary>
/// Source 6: WebRadioGuide (https://www.webradioguide.com/en)
/// robots.txt explicitly disallows /stream/ and /api/. Publishes 26 station sitemaps across 197 countries.
/// This connector reads ONLY allowed sitemap metadata and documents that direct streams require API/permission.
/// </summary>
public sealed class WebRadioGuideConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "webradioguide",
        OrderIndex: 6,
        DisplayName: "WebRadioGuide",
        RequestedUrl: "https://www.webradioguide.com/en",
        CanonicalUrl: "https://www.webradioguide.com/en",
        AccessMode: SourceAccessMode.MetadataOnlyApiRequired,
        RequiresApiKey: true,
        RobotsPolicySummary: "Public sitemap metadata only. robots.txt explicitly disallows /stream/ and /api/ — strictly respected.",
        ApiDocumentationNote: "Direct stream resolution (/stream/{id}) is disallowed in robots.txt. Request WebRadioGuide API permission/key for direct streams.");

    public WebRadioGuideConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var smXml = await _http.GetStringAsync("https://www.webradioguide.com/sitemap.xml", ct);
        var stationSitemaps = Regex.Matches(smXml, @"sitemap-stations-\d+\.xml", RegexOptions.IgnoreCase).Count;
        var countriesXml = await _http.GetStringAsync("https://www.webradioguide.com/sitemap-countries.xml", ct);
        var countriesCount = Regex.Matches(countriesXml, @"<loc>[^<]+</loc>", RegexOptions.IgnoreCase).Count;
        var estimated = stationSitemaps * 2500;

        var note = $"Metadata-only check complete: {countriesCount} countries and {stationSitemaps} station sitemaps (~{estimated:N0} pages). Direct stream URLs are behind robots-disallowed /stream/ and /api/ and require official permission.";
        return new SourceCollectionResult(
            Array.Empty<SourceStationCandidate>(), "", true, estimated, note, SourceImportStateKind.MetadataOnly);
    }
}

/// <summary>
/// Source 7: RadaRadio (https://radaradio.com/)
/// robots.txt explicitly disallows /api/ and /go/, advertises llms.txt and 30 station sitemaps (50,000+ stations).
/// Public pages expose rich JSON-LD RadioStation metadata and official websites (sameAs), without direct streams.
/// </summary>
public sealed class RadaRadioConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "radaradio",
        OrderIndex: 7,
        DisplayName: "RadaRadio",
        RequestedUrl: "https://radaradio.com/",
        CanonicalUrl: "https://radaradio.com/",
        AccessMode: SourceAccessMode.MetadataOnlyApiRequired,
        RequiresApiKey: true,
        RobotsPolicySummary: "Public JSON-LD & sitemap metadata only. robots.txt disallows /api/ and /go/ — strictly respected.",
        ApiDocumentationNote: "Direct stream access requires RadaRadio API/permission (contact info@radaradio.com). Public sitemaps and JSON-LD provide station names, cities, genres, and official websites.");

    public RadaRadioConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var smXml = await _http.GetStringAsync("https://radaradio.com/sitemap.xml", ct);
        var radioMaps = Regex.Matches(smXml, @"sitemap/radios-\d+\.xml", RegexOptions.IgnoreCase).Count;
        var note = $"Metadata-only check complete: {radioMaps} radio sitemap shards discovered (RadaRadio lists 50,000+ stations with JSON-LD metadata & official websites). Direct stream URLs require API permission (robots.txt disallows /api/ and /go/).";

        return new SourceCollectionResult(
            Array.Empty<SourceStationCandidate>(), "", true, radioMaps * 2000, note, SourceImportStateKind.MetadataOnly);
    }
}

/// <summary>
/// Source 8: Balkan Radio 24 (https://balkanradio24.com/)
/// Reads active Balkan radio stations from the public read-only catalog endpoint used by balkanradio24.com.
/// Covers Serbia, Croatia, Bosnia & Herzegovina, Slovenia, Montenegro, North Macedonia, Albania, Kosovo, Bulgaria, Romania.
/// </summary>
public sealed class BalkanRadio24Connector : IRadioSourceConnector
{
    private const string PublicCatalogBaseUrl = "https://kzllmtnvxjurhsllxcpc.supabase.co/rest/v1/stations";
    private const string PublicReadOnlyAnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6Imt6bGxtdG52eGp1cmhzbGx4Y3BjIiwicm9sZSI6ImFub24iLCJpYXQiOjE3NjY2NTUwMDMsImV4cCI6MjA4MjIzMTAwM30.h4X0v9Ms3-jS71kZXHYFQv2a655ts6-tvVRJCsdZVgs";

    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "balkanradio24",
        OrderIndex: 8,
        DisplayName: "Balkan Radio 24",
        RequestedUrl: "https://balkanradio24.com/",
        CanonicalUrl: "https://balkanradio24.com/",
        AccessMode: SourceAccessMode.DirectPublicCatalog,
        RequiresApiKey: false,
        RobotsPolicySummary: "Public read-only Balkan catalog API (active stations across RS, HR, BA, SI, ME, MK, AL, XK, BG, RO).",
        ApiDocumentationNote: "Uses the public read-only catalog endpoint exposed by balkanradio24.com. Optional custom key may override the default anonymous read-only token.");

    public BalkanRadio24Connector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var token = string.IsNullOrWhiteSpace(apiKey) ? PublicReadOnlyAnonKey : apiKey.Trim();
        var limit = Math.Clamp(maxItems, 1, 2000);
        var offset = 0;
        if (!string.IsNullOrWhiteSpace(resumeCursor)) int.TryParse(resumeCursor, out offset);

        var url = $"{PublicCatalogBaseUrl}?select=id,name,country,city,stream_url,website,logo_url,genre,is_active&is_active=eq.true&order=name.asc&limit={limit}&offset={offset}";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("apikey", token);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);

        using var doc = JsonDocument.Parse(json);
        var list = new List<SourceStationCandidate>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            var name = el.TryGetProperty("name", out var n) ? n.GetString()?.Trim() ?? "" : "";
            var stream = el.TryGetProperty("stream_url", out var s) ? s.GetString()?.Trim() ?? "" : "";
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(stream)) continue;

            var rawCountry = el.TryGetProperty("country", out var c) ? c.GetString()?.Trim().ToLowerInvariant() ?? "" : "";
            var (cname, ccode) = MapBalkanCountry(rawCountry);
            var city = el.TryGetProperty("city", out var ctEl) && ctEl.ValueKind == JsonValueKind.String ? ctEl.GetString()?.Trim() ?? "" : "";
            var website = el.TryGetProperty("website", out var w) && w.ValueKind == JsonValueKind.String ? w.GetString()?.Trim() ?? "" : "";
            var logo = el.TryGetProperty("logo_url", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString()?.Trim() ?? "" : "";
            var genre = el.TryGetProperty("genre", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString()?.Trim() ?? "" : "";
            if (genre.Equals("mix", StringComparison.OrdinalIgnoreCase) || genre.Equals("other", StringComparison.OrdinalIgnoreCase))
                genre = "";

            list.Add(new SourceStationCandidate(
                SourceId: "balkanradio24",
                SourceName: "Balkan Radio 24",
                ExternalId: el.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "",
                Name: name,
                StreamUrl: stream,
                Homepage: website,
                Favicon: logo,
                Tags: genre,
                Country: cname,
                CountryCode: ccode,
                Continent: "Europe",
                City: city,
                Language: "",
                Codec: "",
                Bitrate: 0,
                IsHls: stream.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
                SourcePageUrl: "https://balkanradio24.com/"));
        }

        var done = list.Count < limit;
        progress?.Report(new SourceImportProgress
        {
            SourceId = Descriptor.SourceId,
            SourceName = Descriptor.DisplayName,
            Discovered = offset + list.Count,
            Processed = offset + list.Count,
            ResumeCursor = done ? "" : (offset + list.Count).ToString(),
            StatusMessage = $"Balkan Radio 24: {list.Count} active Balkan stations loaded"
        });

        return new SourceCollectionResult(
            list, done ? "" : (offset + list.Count).ToString(), done, offset + list.Count,
            $"Balkan Radio 24 returned {list.Count} active Balkan stations from public catalog.",
            done ? SourceImportStateKind.Completed : SourceImportStateKind.Paused);
    }

    private static (string Name, string Code) MapBalkanCountry(string raw) => raw switch
    {
        "serbia" => ("Serbia", "RS"),
        "croatia" => ("Croatia", "HR"),
        "bosnia" or "bosnia and herzegovina" => ("Bosnia and Herzegovina", "BA"),
        "slovenia" => ("Slovenia", "SI"),
        "montenegro" => ("Montenegro", "ME"),
        "north_macedonia" or "north macedonia" => ("North Macedonia", "MK"),
        "albania" => ("Albania", "AL"),
        "kosovo" => ("Kosovo", "XK"),
        "bulgaria" => ("Bulgaria", "BG"),
        "romania" => ("Romania", "RO"),
        _ => (raw, raw.Length >= 2 ? raw[..2].ToUpperInvariant() : "")
    };
}

/// <summary>
/// Source 9: Radio Balkan Uživo (https://www.radiobalkanuzivo.com/)
/// robots.txt allows HTML directory pages and sitemap.xml (424+ URLs) but disallows /*.php*$ query endpoints.
/// Strictly respects Disallow: /*.php*$ and documents permission/API requirement for direct stream resolution.
/// </summary>
public sealed class RadioBalkanUzivoConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "radiobalkanuzivo",
        OrderIndex: 9,
        DisplayName: "Radio Balkan Uživo",
        RequestedUrl: "https://www.radiobalkanuzivo.com/",
        CanonicalUrl: "https://www.radiobalkanuzivo.com/",
        AccessMode: SourceAccessMode.MetadataOnlyApiRequired,
        RequiresApiKey: true,
        RobotsPolicySummary: "Public HTML directory & sitemap.xml allowed (424+ URLs). Strictly respects robots.txt Disallow: /*.php*$ and /pretrazi-radio?q=*.",
        ApiDocumentationNote: "Direct stream JSON endpoint (/api/stanica.php?id=...) matches robots.txt Disallow: /*.php*$. Request official permission/feed from radiobalkanuzivo.com before automated stream polling.");

    public RadioBalkanUzivoConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var smXml = await _http.GetStringAsync("https://www.radiobalkanuzivo.com/sitemap.xml", ct);
        var totalUrls = Regex.Matches(smXml, @"<loc>https://www\.radiobalkanuzivo\.com/[^<]+</loc>", RegexOptions.IgnoreCase).Count;
        var note = $"Metadata-only check complete: {totalUrls} regional/city directory pages indexed in sitemap.xml (HR, RS, BA, SI, ME, AL, MK, Diaspora). Direct stream API calls (/api/stanica.php?id=...) are skipped to respect robots.txt Disallow: /*.php*$.";

        return new SourceCollectionResult(
            Array.Empty<SourceStationCandidate>(), "", true, totalUrls, note, SourceImportStateKind.MetadataOnly);
    }
}
