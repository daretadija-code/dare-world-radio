// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DareWorldRadio.Services.Sources;

/// <summary>
/// Source 1: Radioko (https://radioko.com/)
/// robots.txt explicitly allows crawling ("Allow: /", "Content-Signal: search=yes, ai-input=yes, ai-train=yes")
/// and publishes 58 country sitemaps covering 28,000+ stations with direct stream URLs on station pages.
/// </summary>
public sealed class RadiokoConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "radioko",
        OrderIndex: 1,
        DisplayName: "Radioko",
        RequestedUrl: "https://radioko.com/",
        CanonicalUrl: "https://radioko.com/",
        AccessMode: SourceAccessMode.PublicHtmlDirectory,
        RequiresApiKey: false,
        RobotsPolicySummary: "Allowed (Allow: /, Content-Signal: search=yes, ai-input=yes, ai-train=yes). 58 country sitemaps (~28,423 stations).",
        ApiDocumentationNote: "No API key required. Uses published sitemap-index.xml country sitemaps and public station pages.");

    public RadiokoConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var idxXml = await _http.GetStringAsync("https://radioko.com/sitemap-index.xml", ct);
        var sitemaps = Regex.Matches(idxXml, @"<loc>(https://radioko\.com/sitemap-([a-z]{2})-stations\.xml)</loc>", RegexOptions.IgnoreCase)
            .Select(m => (Url: m.Groups[1].Value, Code: m.Groups[2].Value.ToUpperInvariant()))
            .ToList();

        var startCountry = 0;
        var startStation = 0;
        if (!string.IsNullOrWhiteSpace(resumeCursor))
        {
            var parts = resumeCursor.Split(':');
            if (parts.Length >= 2)
            {
                int.TryParse(parts[0], out startCountry);
                int.TryParse(parts[1], out startStation);
            }
        }

        var candidates = new List<SourceStationCandidate>();
        var discovered = 0;
        var nextCursor = string.Empty;
        var complete = true;

        for (var ci = startCountry; ci < sitemaps.Count; ci++)
        {
            ct.ThrowIfCancellationRequested();
            var (smUrl, cc) = sitemaps[ci];
            string smXml;
            try { smXml = await _http.GetStringAsync(smUrl, ct); }
            catch { continue; }

            var pageUrls = Regex.Matches(smXml, @"<loc>(https://radioko\.com/[^<]+)</loc>", RegexOptions.IgnoreCase)
                .Select(m => m.Groups[1].Value).ToList();
            discovered += pageUrls.Count;

            var sStart = (ci == startCountry) ? startStation : 0;
            for (var si = sStart; si < pageUrls.Count; si++)
            {
                if (candidates.Count >= maxItems)
                {
                    nextCursor = $"{ci}:{si}";
                    complete = false;
                    break;
                }
                ct.ThrowIfCancellationRequested();
                try
                {
                    var html = await _http.GetStringAsync(pageUrls[si], ct);
                    var cand = ParseStationPage(html, pageUrls[si], cc);
                    if (cand is not null) candidates.Add(cand);
                }
                catch { }
                if (candidates.Count % 25 == 0)
                {
                    progress?.Report(new SourceImportProgress
                    {
                        SourceId = Descriptor.SourceId,
                        SourceName = Descriptor.DisplayName,
                        Discovered = discovered,
                        Processed = candidates.Count,
                        ResumeCursor = $"{ci}:{si}",
                        StatusMessage = $"Radioko: {cc} ({candidates.Count}/{maxItems})"
                    });
                }
            }
            if (!complete) break;
        }

        return new SourceCollectionResult(
            candidates, nextCursor, complete, discovered,
            $"Radioko collected {candidates.Count} candidate streams across {sitemaps.Count} country sitemaps.",
            complete ? SourceImportStateKind.Completed : SourceImportStateKind.Paused);
    }

    public static SourceStationCandidate? ParseStationPage(string html, string pageUrl, string countryCode)
    {
        var unescaped = WebUtility.HtmlDecode(html);
        var streamMatch = Regex.Match(unescaped, @"""stream""\s*:\s*""(https?://[^""]+)""", RegexOptions.IgnoreCase);
        if (!streamMatch.Success) return null;
        var streamUrl = streamMatch.Groups[1].Value.Trim();

        var titleMatch = Regex.Match(unescaped, @"<h1[^>]*>(.*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var name = titleMatch.Success ? Regex.Replace(titleMatch.Groups[1].Value, "<[^>]+>", "").Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            var t2 = Regex.Match(unescaped, @"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            name = t2.Success ? t2.Groups[1].Value.Split('|', '-', '—')[0].Trim() : string.Empty;
        }
        if (string.IsNullOrWhiteSpace(name)) return null;

        var hlsMatch = Regex.Match(unescaped, @"""hls""\s*:\s*1", RegexOptions.IgnoreCase);
        var logoMatch = Regex.Match(unescaped, @"""logo""\s*:\s*""([^""]+)""", RegexOptions.IgnoreCase);
        var logo = logoMatch.Success
            ? (logoMatch.Groups[1].Value.StartsWith("/") ? "https://radioko.com" + logoMatch.Groups[1].Value : logoMatch.Groups[1].Value)
            : string.Empty;
        var codecMatch = Regex.Match(unescaped, @"""f""\s*:\s*""([a-z0-9]+)""", RegexOptions.IgnoreCase);
        var rawCode = (countryCode ?? string.Empty).Trim().ToUpperInvariant();
        var normCode = rawCode == "UK" ? "GB" : rawCode;

        return new SourceStationCandidate(
            SourceId: "radioko",
            SourceName: "Radioko",
            ExternalId: pageUrl.TrimEnd('/').Split('/').LastOrDefault() ?? "",
            Name: name,
            StreamUrl: streamUrl,
            Homepage: "",
            Favicon: logo,
            Tags: "",
            Country: CountryLocalizationService.GetLocalizedCountryName(normCode, normCode),
            CountryCode: normCode,
            Continent: ContinentMapper.ResolveContinent(normCode),
            City: "",
            Language: "",
            Codec: codecMatch.Success ? codecMatch.Groups[1].Value.ToUpperInvariant() : "",
            Bitrate: 0,
            IsHls: hlsMatch.Success || streamUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
            SourcePageUrl: pageUrl);
    }
}

/// <summary>
/// Source 2: Streamitter (requested: https://roulette.streamitter.com/, canonical: https://streamitter.com/)
/// NOTE: roulette.streamitter.com currently returns a TLS certificate hostname mismatch.
/// We never bypass TLS certificate validation; instead we connect strictly to canonical https://streamitter.com/
/// and read its published sitemap-stations.xml (16,777+ stations).
/// </summary>
public sealed class StreamitterConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "streamitter",
        OrderIndex: 2,
        DisplayName: "Streamitter",
        RequestedUrl: "https://roulette.streamitter.com/",
        CanonicalUrl: "https://streamitter.com/",
        AccessMode: SourceAccessMode.PublicHtmlDirectory,
        RequiresApiKey: false,
        RobotsPolicySummary: "Uses canonical https://streamitter.com/ (roulette subdomain has TLS hostname mismatch). Avoids disallowed /search?, /*?, /ajax/, /radio/.",
        ApiDocumentationNote: "No API key required. TLS verification stays strictly enabled; canonical streamitter.com domain is used.");

    public StreamitterConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var smXml = await _http.GetStringAsync("https://streamitter.com/sitemap-stations.xml", ct);
        var urls = Regex.Matches(smXml, @"<loc>(https://streamitter\.com/station/[^<]+)</loc>", RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value).ToList();

        var start = 0;
        if (!string.IsNullOrWhiteSpace(resumeCursor)) int.TryParse(resumeCursor, out start);

        var candidates = new List<SourceStationCandidate>();
        var idx = start;
        for (; idx < urls.Count && candidates.Count < maxItems; idx++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var html = await _http.GetStringAsync(urls[idx], ct);
                var cand = ParseStationPage(html, urls[idx]);
                if (cand is not null) candidates.Add(cand);
            }
            catch { }
            if (candidates.Count % 25 == 0)
            {
                progress?.Report(new SourceImportProgress
                {
                    SourceId = Descriptor.SourceId,
                    SourceName = Descriptor.DisplayName,
                    Discovered = urls.Count,
                    Processed = idx + 1,
                    ResumeCursor = (idx + 1).ToString(),
                    StatusMessage = $"Streamitter: {idx + 1}/{urls.Count}"
                });
            }
        }

        var done = idx >= urls.Count;
        return new SourceCollectionResult(
            candidates, done ? "" : idx.ToString(), done, urls.Count,
            $"Streamitter processed {idx - start} pages ({candidates.Count} direct streams extracted) from {urls.Count} sitemap entries.",
            done ? SourceImportStateKind.Completed : SourceImportStateKind.Paused);
    }

    public static SourceStationCandidate? ParseStationPage(string html, string pageUrl)
    {
        var unescaped = WebUtility.HtmlDecode(html);
        // Extract direct audio stream URL (skipping streamitter.com self links & social/analytics)
        var matches = Regex.Matches(unescaped, @"https?://[^\s""'<>\\]+(?:\.mp3|\.aac|\.m3u8|\.ogg|\.opus|:\d{4,5}/[^""'\s<>\\]*|/proxy/[^""'\s<>\\]+|/stream[^""'\s<>\\]*)", RegexOptions.IgnoreCase);
        string? streamUrl = null;
        foreach (Match m in matches)
        {
            var u = m.Value.TrimEnd('"', '\'', ',');
            if (u.Contains("streamitter.com", StringComparison.OrdinalIgnoreCase) ||
                u.Contains("googletagmanager", StringComparison.OrdinalIgnoreCase) ||
                u.Contains("googlesyndication", StringComparison.OrdinalIgnoreCase) ||
                u.Contains("facebook.com", StringComparison.OrdinalIgnoreCase) ||
                u.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ||
                u.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                u.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                continue;
            streamUrl = u;
            break;
        }
        if (string.IsNullOrWhiteSpace(streamUrl)) return null;

        var h1 = Regex.Match(unescaped, @"<h1[^>]*>(.*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var name = h1.Success ? Regex.Replace(h1.Groups[1].Value, "<[^>]+>", "").Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(name)) return null;

        var countryM = Regex.Match(unescaped, @"/country/([a-z-]+)""[^>]*>([^<]+)</a>", RegexOptions.IgnoreCase);
        var country = countryM.Success ? countryM.Groups[2].Value.Trim() : "";

        return new SourceStationCandidate(
            SourceId: "streamitter",
            SourceName: "Streamitter",
            ExternalId: pageUrl.TrimEnd('/').Split('/').LastOrDefault() ?? "",
            Name: name,
            StreamUrl: streamUrl,
            Homepage: "",
            Favicon: "",
            Tags: "",
            Country: country,
            CountryCode: "",
            Continent: "Other",
            City: "",
            Language: "",
            Codec: "",
            Bitrate: 0,
            IsHls: streamUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
            SourcePageUrl: pageUrl);
    }
}

/// <summary>
/// Source 3: OpenRadio (https://openradio.world/radio/)
/// robots.txt explicitly allows directory browsing but disallows /listen and /api/.
/// This connector reads ONLY public sitemap-radio.xml metadata and documents the API requirement for direct streams.
/// </summary>
public sealed class OpenRadioConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "openradio",
        OrderIndex: 3,
        DisplayName: "OpenRadio",
        RequestedUrl: "https://openradio.world/radio/",
        CanonicalUrl: "https://openradio.world/radio/",
        AccessMode: SourceAccessMode.MetadataOnlyApiRequired,
        RequiresApiKey: true,
        RobotsPolicySummary: "Public directory metadata only. robots.txt disallows /listen and /api/ — strictly respected.",
        ApiDocumentationNote: "Direct stream URLs require OpenRadio partner API authorization/key. Provide API key in MultiSource settings when approved.");

    public OpenRadioConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var smXml = await _http.GetStringAsync("https://openradio.world/sitemap-radio.xml", ct);
        var count = Regex.Matches(smXml, @"<loc>https://openradio\.world/radio/[^<]+</loc>", RegexOptions.IgnoreCase).Count;
        var hasKey = !string.IsNullOrWhiteSpace(apiKey);
        var note = hasKey
            ? $"OpenRadio API key configured, but no public API endpoint schema has been provisioned yet. Discovered {count} public directory pages."
            : $"Metadata-only check complete: {count} public country/city directory pages indexed in sitemap-radio.xml. Direct stream URLs are behind robots-disallowed /listen and /api/ and require official OpenRadio permission/API key.";

        return new SourceCollectionResult(
            Array.Empty<SourceStationCandidate>(), "", true, count, note,
            SourceImportStateKind.MetadataOnly);
    }
}

/// <summary>
/// Source 4: Online Radio Box (https://onlineradiobox.com/)
/// Public country listing pages embed direct stream="..." attributes.
/// Strictly respects robots.txt (never accesses /ping*, /*/*/player/*, /json/*, /search*, /*?*ajax=1*).
/// </summary>
public sealed class OnlineRadioBoxConnector : IRadioSourceConnector
{
    private readonly HttpClient _http;
    private static readonly string[] PriorityCountries = ["rs", "ba", "hr", "me", "mk", "si", "xk", "al", "bg", "ro", "gr", "hu", "at", "de", "uk", "us", "fr", "it", "es"];

    public RadioSourceDescriptor Descriptor { get; } = new(
        SourceId: "onlineradiobox",
        OrderIndex: 4,
        DisplayName: "Online Radio Box",
        RequestedUrl: "https://onlineradiobox.com/",
        CanonicalUrl: "https://onlineradiobox.com/",
        AccessMode: SourceAccessMode.PublicHtmlDirectory,
        RequiresApiKey: false,
        RobotsPolicySummary: "Public country directory HTML pages allowed. Strictly avoids /ping*, /*/*/player/*, /json/*, /search*, /*?*ajax=1*.",
        ApiDocumentationNote: "No API key required for public listing pages; direct streams are parsed from listing attributes.");

    public OnlineRadioBoxConnector(HttpClient http) => _http = http;

    public async Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor, string? apiKey, int maxItems,
        IProgress<SourceImportProgress>? progress = null, CancellationToken ct = default)
    {
        var startIdx = 0;
        if (!string.IsNullOrWhiteSpace(resumeCursor)) int.TryParse(resumeCursor, out startIdx);

        var candidates = new List<SourceStationCandidate>();
        var idx = startIdx;
        for (; idx < PriorityCountries.Length && candidates.Count < maxItems; idx++)
        {
            ct.ThrowIfCancellationRequested();
            var cc = PriorityCountries[idx];
            try
            {
                var html = await _http.GetStringAsync($"https://onlineradiobox.com/{cc}/", ct);
                candidates.AddRange(ParseListingPage(html, cc));
                progress?.Report(new SourceImportProgress
                {
                    SourceId = Descriptor.SourceId,
                    SourceName = Descriptor.DisplayName,
                    Discovered = candidates.Count,
                    Processed = idx + 1,
                    ResumeCursor = (idx + 1).ToString(),
                    StatusMessage = $"Online Radio Box: {cc.ToUpperInvariant()} ({candidates.Count})"
                });
            }
            catch { }
        }

        var done = idx >= PriorityCountries.Length;
        return new SourceCollectionResult(
            candidates, done ? "" : idx.ToString(), done, candidates.Count,
            $"Online Radio Box extracted {candidates.Count} candidate streams across {idx - startIdx} country directories.",
            done ? SourceImportStateKind.Completed : SourceImportStateKind.Paused);
    }

    public static IReadOnlyList<SourceStationCandidate> ParseListingPage(string html, string cc)
    {
        var list = new List<SourceStationCandidate>();
        var normCode = cc.Equals("uk", StringComparison.OrdinalIgnoreCase) ? "GB" : cc.ToUpperInvariant();
        var country = CountryLocalizationService.GetLocalizedCountryName(normCode, normCode);
        var continent = ContinentMapper.ResolveContinent(normCode);

        foreach (Match m in Regex.Matches(html, @"<li[^>]*class=""[^""]*stations__station[^""]*""[^>]*>(.*?)</li>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var block = m.Groups[1].Value;
            var sm = Regex.Match(block, @"stream=""([^""]+)""", RegexOptions.IgnoreCase);
            if (!sm.Success) continue;
            var stream = WebUtility.HtmlDecode(sm.Groups[1].Value).Trim();
            if (!stream.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !stream.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;

            var nm = Regex.Match(block, @"class=""station__title__name""[^>]*>(.*?)</", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var name = nm.Success ? WebUtility.HtmlDecode(Regex.Replace(nm.Groups[1].Value, "<[^>]+>", "")).Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            var logoM = Regex.Match(block, @"class=""station__title__logo""[^>]*src=""([^""]+)""", RegexOptions.IgnoreCase);
            var logo = logoM.Success ? WebUtility.HtmlDecode(logoM.Groups[1].Value).Trim() : string.Empty;
            if (logo.StartsWith("//")) logo = "https:" + logo;

            var tags = Regex.Matches(block, @"/genre/[^""]+""[^>]*>([^<]+)</a>", RegexOptions.IgnoreCase)
                .Select(t => WebUtility.HtmlDecode(t.Groups[1].Value).Trim()).Take(5);

            var hrefM = Regex.Match(block, @"href=""(/[a-z]{2}/[^""]+/)""", RegexOptions.IgnoreCase);
            var pageUrl = hrefM.Success ? "https://onlineradiobox.com" + hrefM.Groups[1].Value : $"https://onlineradiobox.com/{cc}/";

            list.Add(new SourceStationCandidate(
                SourceId: "onlineradiobox",
                SourceName: "Online Radio Box",
                ExternalId: hrefM.Success ? hrefM.Groups[1].Value.Trim('/') : "",
                Name: name,
                StreamUrl: stream,
                Homepage: "",
                Favicon: logo,
                Tags: string.Join(", ", tags),
                Country: country,
                CountryCode: normCode,
                Continent: continent,
                City: "",
                Language: "",
                Codec: "",
                Bitrate: 0,
                IsHls: stream.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
                SourcePageUrl: pageUrl));
        }
        return list;
    }
}
