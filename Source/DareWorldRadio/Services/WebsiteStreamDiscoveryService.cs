// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace DareWorldRadio.Services;

public sealed record DiscoveredAudioStream(
    string Url,
    string FormatLabel,
    string SourceHint)
{
    public string DisplayLabel => $"{FormatLabel} — {Url}";
}

public sealed class WebsiteStreamDiscoveryResult
{
    public bool Success => Streams.Count > 0;
    public string WebsiteUrl { get; init; } = string.Empty;
    public string SuggestedStationName { get; init; } = string.Empty;
    public IReadOnlyList<DiscoveredAudioStream> Streams { get; init; } = Array.Empty<DiscoveredAudioStream>();
    public string? ErrorDetail { get; init; }
}

/// <summary>
/// Analyzes publicly accessible HTML pages of radio stations to extract direct audio stream URLs
/// (MP3, AAC, AAC+, OGG, OPUS, HLS .m3u8, PLS, M3U, Icecast, Shoutcast, FastCast4u, AzuraCast, Zeno, etc.).
/// Strictly respects DRM/login/protection boundaries — only inspects public HTML and public player iframes (1 level deep).
/// </summary>
public static partial class WebsiteStreamDiscoveryService
{
    private static readonly string[] IgnoredHosts =
    [
        "youtube.com", "youtu.be", "facebook.com", "instagram.com", "twitter.com", "x.com",
        "tiktok.com", "googletagmanager.com", "google-analytics.com", "doubleclick.net",
        "googlesyndication.com", "recaptcha.net", "gstatic.com", "googleapis.com",
        "w3.org", "schema.org", "wordpress.org", "gravatar.com", "cloudflare.com"
    ];

    private static readonly string[] IgnoredAssetExtensions =
    [
        ".js", ".css", ".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp", ".ico",
        ".woff", ".woff2", ".ttf", ".eot", ".pdf", ".xml", ".zip", ".rar", ".mp4", ".webm"
    ];

    private static readonly string[] KnownStreamingHostKeywords =
    [
        "fastcast4u.com", "shoutcast", "icecast", "zeno.fm", "azuracast", "radio.co",
        "streamguys", "streamtheworld", "streaming", "radiostream", "caster.fm",
        "radioking.com", "radionomy", "webtvstream", "listen2myradio", "myradiostream",
        "radiojar.com", "streamerr.co", "voscast.com", "centova"
    ];

    public static async Task<WebsiteStreamDiscoveryResult> DiscoverAsync(
        string rawInputUrl,
        HttpClient? customHttpClient = null,
        CancellationToken ct = default)
    {
        var normalizedUrl = NormalizeWebsiteInput(rawInputUrl);
        if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var pageUri) ||
            pageUri.Scheme is not ("http" or "https"))
        {
            return new WebsiteStreamDiscoveryResult
            {
                WebsiteUrl = rawInputUrl?.Trim() ?? string.Empty,
                ErrorDetail = "Invalid website URL."
            };
        }

        // If user already pasted a direct stream/playlist URL, return it immediately
        var directFormat = DetectFormatLabel(normalizedUrl);
        if (directFormat is "HLS" or "MP3" or "AAC" or "AAC+" or "OGG" or "OPUS" or "PLS" or "M3U")
        {
            return new WebsiteStreamDiscoveryResult
            {
                WebsiteUrl = normalizedUrl,
                Streams = [new DiscoveredAudioStream(normalizedUrl, directFormat, "Direct URL")]
            };
        }

        HttpClient? ownedClient = null;
        var http = customHttpClient;
        if (http is null)
        {
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 6,
                AutomaticDecompression = DecompressionMethods.All,
                ConnectTimeout = TimeSpan.FromSeconds(8)
            };
            ownedClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
            http = ownedClient;
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, pageUri);
            req.Headers.TryAddWithoutValidation("User-Agent", RadioPlayerService.StreamUserAgent);
            req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");

            using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return new WebsiteStreamDiscoveryResult
                {
                    WebsiteUrl = normalizedUrl,
                    ErrorDetail = $"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})"
                };
            }

            var finalUri = resp.RequestMessage?.RequestUri ?? pageUri;
            var contentType = resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? string.Empty;

            // If the URL itself turned out to be an audio stream!
            if (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("scpls", StringComparison.OrdinalIgnoreCase))
            {
                var fmt = DetectFormatFromContentType(contentType, finalUri.ToString());
                var icyName = resp.Headers.TryGetValues("icy-name", out var names)
                    ? NowPlayingMetadataParser.RepairMojibake(names.FirstOrDefault())
                    : string.Empty;
                return new WebsiteStreamDiscoveryResult
                {
                    WebsiteUrl = finalUri.ToString(),
                    SuggestedStationName = icyName,
                    Streams = [new DiscoveredAudioStream(finalUri.ToString(), fmt, "Audio response")]
                };
            }

            var html = await ReadBoundedTextAsync(resp.Content, maxBytes: 512 * 1024, ct);
            var suggestedName = ExtractSuggestedTitle(html);
            var found = ExtractStreamsFromHtml(html, finalUri);

            // Inspect up to 2 public embedded player iframes (1 level deep, ignoring ad/social embeds)
            if (found.Count < 3)
            {
                var iframeUrls = ExtractCandidateIframes(html, finalUri).Take(2).ToList();
                foreach (var iframeUrl in iframeUrls)
                {
                    try
                    {
                        using var iframeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        iframeCts.CancelAfter(TimeSpan.FromSeconds(5));
                        using var iReq = new HttpRequestMessage(HttpMethod.Get, iframeUrl);
                        iReq.Headers.TryAddWithoutValidation("User-Agent", RadioPlayerService.StreamUserAgent);
                        iReq.Headers.TryAddWithoutValidation("Referer", finalUri.ToString());
                        using var iResp = await http.SendAsync(iReq, HttpCompletionOption.ResponseHeadersRead, iframeCts.Token);
                        if (!iResp.IsSuccessStatusCode) continue;
                        var iframeHtml = await ReadBoundedTextAsync(iResp.Content, maxBytes: 256 * 1024, iframeCts.Token);
                        var iframeFinal = iResp.RequestMessage?.RequestUri ?? iframeUrl;
                        var iframeStreams = ExtractStreamsFromHtml(iframeHtml, iframeFinal);
                        foreach (var st in iframeStreams)
                        {
                            if (!found.Any(existing => existing.Url.Equals(st.Url, StringComparison.OrdinalIgnoreCase)))
                            {
                                found.Add(st with { SourceHint = "Embedded player" });
                            }
                        }
                    }
                    catch
                    {
                        // Ignore unreachable iframe embeds
                    }
                }
            }

            var ranked = RankAndDeduplicate(found);
            return new WebsiteStreamDiscoveryResult
            {
                WebsiteUrl = finalUri.ToString(),
                SuggestedStationName = suggestedName,
                Streams = ranked,
                ErrorDetail = ranked.Count == 0 ? "No public audio streams found on this page." : null
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return new WebsiteStreamDiscoveryResult
            {
                WebsiteUrl = normalizedUrl,
                ErrorDetail = ex.Message
            };
        }
        finally
        {
            ownedClient?.Dispose();
        }
    }

    public static List<DiscoveredAudioStream> ExtractStreamsFromHtml(string html, Uri baseUri)
    {
        var results = new List<DiscoveredAudioStream>();
        if (string.IsNullOrWhiteSpace(html)) return results;

        var unescaped = html.Replace(@"\/", "/").Replace("&amp;", "&");

        // 1. <audio src="..."> and <source src="...">
        foreach (Match m in AudioSourceTagRegex().Matches(unescaped))
        {
            var raw = m.Groups[1].Value.Trim();
            TryAddCandidate(results, raw, baseUri, "HTML audio tag", allowUnknownExtension: true);
        }

        // 2. Explicit audio/playlist URLs anywhere in HTML / JS / JSON
        foreach (Match m in ExplicitAudioUrlRegex().Matches(unescaped))
        {
            TryAddCandidate(results, m.Value.Trim(), baseUri, "Page media URL", allowUnknownExtension: false);
        }

        // 3. Known radio streaming server URLs (Icecast/Shoutcast/FastCast4u/Zeno/AzuraCast/port-based streams)
        foreach (Match m in GenericHttpUrlRegex().Matches(unescaped))
        {
            var candidate = m.Value.Trim().TrimEnd(',', ';', ')', ']', '}', '"', '\'');
            if (LooksLikeRadioStreamUrl(candidate))
            {
                TryAddCandidate(results, candidate, baseUri, "Streaming server", allowUnknownExtension: true);
            }
        }

        return RankAndDeduplicate(results);
    }

    public static string ExtractSuggestedTitle(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;

        var ogMatch = OgTitleRegex().Match(html);
        var raw = ogMatch.Success ? ogMatch.Groups[1].Value : string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            var titleMatch = HtmlTitleRegex().Match(html);
            if (titleMatch.Success) raw = titleMatch.Groups[1].Value;
        }
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        var decoded = WebUtility.HtmlDecode(raw).Trim();
        decoded = Regex.Replace(decoded, @"\s+", " ");
        // Strip common site tagline suffixes
        var sepIdx = decoded.IndexOf(" | ", StringComparison.Ordinal);
        if (sepIdx > 3) decoded = decoded[..sepIdx].Trim();
        return decoded.Length > 80 ? decoded[..80].Trim() : decoded;
    }

    private static IEnumerable<Uri> ExtractCandidateIframes(string html, Uri baseUri)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in IframeSrcRegex().Matches(html))
        {
            var raw = WebUtility.HtmlDecode(m.Groups[1].Value.Trim());
            if (!Uri.TryCreate(baseUri, raw, out var uri)) continue;
            if (uri.Scheme is not ("http" or "https")) continue;
            if (IsIgnoredHost(uri.Host)) continue;
            if (seen.Add(uri.ToString()))
                yield return uri;
        }
    }

    private static void TryAddCandidate(
        List<DiscoveredAudioStream> list,
        string rawUrl,
        Uri baseUri,
        string sourceHint,
        bool allowUnknownExtension)
    {
        var cleaned = WebUtility.HtmlDecode(rawUrl).Trim().Trim('"', '\'', ' ');
        if (string.IsNullOrWhiteSpace(cleaned)) return;
        if (!Uri.TryCreate(baseUri, cleaned, out var resolved)) return;
        if (resolved.Scheme is not ("http" or "https")) return;
        if (IsIgnoredHost(resolved.Host)) return;

        var abs = resolved.ToString();
        var pathLower = resolved.AbsolutePath.ToLowerInvariant();
        if (Array.Exists(IgnoredAssetExtensions, ext => pathLower.EndsWith(ext, StringComparison.Ordinal)))
            return;

        var format = DetectFormatLabel(abs);
        if (!allowUnknownExtension && format == "Stream" && !LooksLikeRadioStreamUrl(abs))
            return;

        if (!list.Any(x => x.Url.Equals(abs, StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(new DiscoveredAudioStream(abs, format, sourceHint));
        }
    }

    private static List<DiscoveredAudioStream> RankAndDeduplicate(List<DiscoveredAudioStream> items)
    {
        static int Score(DiscoveredAudioStream s) => s.FormatLabel switch
        {
            "AAC+" or "AAC" => 100,
            "MP3" => 95,
            "HLS" => 90,
            "OGG" or "OPUS" => 85,
            "Stream" => 70,
            "PLS" or "M3U" => 60,
            _ => 50
        } + (s.SourceHint == "HTML audio tag" ? 20 : 0);

        return items
            .GroupBy(x => x.Url, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderByDescending(Score)
            .Take(12)
            .ToList();
    }

    private static bool LooksLikeRadioStreamUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (IsIgnoredHost(uri.Host)) return false;
        var pathLower = uri.AbsolutePath.ToLowerInvariant();
        if (Array.Exists(IgnoredAssetExtensions, ext => pathLower.EndsWith(ext, StringComparison.Ordinal)))
            return false;

        var fullLower = url.ToLowerInvariant();
        if (Array.Exists(KnownStreamingHostKeywords, kw => fullLower.Contains(kw, StringComparison.Ordinal)))
            return true;

        if (fullLower.Contains("/proxy/", StringComparison.Ordinal) ||
            fullLower.Contains("?mp=/", StringComparison.Ordinal) ||
            pathLower.EndsWith("/;", StringComparison.Ordinal) ||
            pathLower.EndsWith("/stream", StringComparison.Ordinal) ||
            pathLower.EndsWith("/listen", StringComparison.Ordinal) ||
            pathLower.EndsWith("/live", StringComparison.Ordinal) ||
            pathLower.Contains("/stream/", StringComparison.Ordinal) ||
            pathLower.Contains("/radio/", StringComparison.Ordinal) && !uri.IsDefaultPort)
        {
            return true;
        }

        // Non-standard audio streaming port (e.g. :8000, :8080, :9002) with short mount path
        if (!uri.IsDefaultPort && uri.Port >= 1024 && uri.Port <= 65535 && pathLower.Length <= 40)
            return true;

        return false;
    }

    public static string DetectFormatLabel(string url)
    {
        var lower = url.Split('?')[0].ToLowerInvariant();
        if (lower.EndsWith(".m3u8")) return "HLS";
        if (lower.EndsWith(".mp3")) return "MP3";
        if (lower.EndsWith(".aacp")) return "AAC+";
        if (lower.EndsWith(".aac")) return "AAC";
        if (lower.EndsWith(".ogg") || lower.EndsWith(".oga")) return "OGG";
        if (lower.EndsWith(".opus")) return "OPUS";
        if (lower.EndsWith(".pls")) return "PLS";
        if (lower.EndsWith(".m3u")) return "M3U";
        if (url.Contains("aac", StringComparison.OrdinalIgnoreCase)) return "AAC";
        if (url.Contains("mp3", StringComparison.OrdinalIgnoreCase)) return "MP3";
        return "Stream";
    }

    private static string DetectFormatFromContentType(string contentType, string url)
    {
        if (contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase)) return "HLS";
        if (contentType.Contains("aacp", StringComparison.OrdinalIgnoreCase)) return "AAC+";
        if (contentType.Contains("aac", StringComparison.OrdinalIgnoreCase)) return "AAC";
        if (contentType.Contains("mpeg", StringComparison.OrdinalIgnoreCase)) return "MP3";
        if (contentType.Contains("ogg", StringComparison.OrdinalIgnoreCase)) return "OGG";
        if (contentType.Contains("opus", StringComparison.OrdinalIgnoreCase)) return "OPUS";
        if (contentType.Contains("scpls", StringComparison.OrdinalIgnoreCase)) return "PLS";
        return DetectFormatLabel(url);
    }

    private static bool IsIgnoredHost(string host)
    {
        var lower = host.ToLowerInvariant();
        return Array.Exists(IgnoredHosts, h => lower == h || lower.EndsWith("." + h, StringComparison.Ordinal));
    }

    private static string NormalizeWebsiteInput(string? raw)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed)) return string.Empty;
        if (!trimmed.Contains("://", StringComparison.Ordinal))
            return "https://" + trimmed;
        return trimmed;
    }

    private static async Task<string> ReadBoundedTextAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct);
        var buffer = new byte[Math.Min(maxBytes, 65536)];
        using var ms = new System.IO.MemoryStream();
        var total = 0;
        while (total < maxBytes)
        {
            var toRead = Math.Min(buffer.Length, maxBytes - total);
            var n = await stream.ReadAsync(buffer.AsMemory(0, toRead), ct);
            if (n <= 0) break;
            ms.Write(buffer, 0, n);
            total += n;
        }
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    [GeneratedRegex(@"<(?:audio|source)\b[^>]*?\bsrc\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex AudioSourceTagRegex();

    [GeneratedRegex(@"https?://[^\s""'<>\\]+?\.(?:m3u8|mp3|aacp|aac|ogg|oga|opus|pls|m3u)(?:\?[^\s""'<>\\]*)?", RegexOptions.IgnoreCase)]
    private static partial Regex ExplicitAudioUrlRegex();

    [GeneratedRegex(@"https?://[^\s""'<>\\]{8,300}", RegexOptions.IgnoreCase)]
    private static partial Regex GenericHttpUrlRegex();

    [GeneratedRegex(@"<iframe\b[^>]*?\bsrc\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex IframeSrcRegex();

    [GeneratedRegex(@"<meta\b[^>]*?(?:property|name)\s*=\s*[""']og:title[""'][^>]*?\bcontent\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex OgTitleRegex();

    [GeneratedRegex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HtmlTitleRegex();
}
