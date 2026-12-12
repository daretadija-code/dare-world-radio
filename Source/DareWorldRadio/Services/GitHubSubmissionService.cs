// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum SubmissionStatus
{
    Pending,
    Reviewing,
    Approved,
    Rejected
}

public sealed class StationSubmissionDraft
{
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string Platform { get; set; } = "Windows";
}

public sealed record SubmissionValidationResult(bool IsValid, string? ErrorKey);

public sealed class StationSubmissionItem
{
    public int IssueNumber { get; init; }
    public string Title { get; init; } = string.Empty;
    public string StationName { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string StreamUrl { get; init; } = string.Empty;
    public string Genre { get; init; } = string.Empty;
    public string Website { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public string Platform { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
    public string HtmlUrl { get; init; } = string.Empty;
    public string IssueState { get; init; } = "open";
    public List<string> Labels { get; init; } = [];
    public SubmissionStatus Status { get; init; } = SubmissionStatus.Pending;

    public string CreatedAtDisplay => CreatedAtUtc == DateTime.MinValue
        ? "-"
        : CreatedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");

    public string LocationDisplay =>
        !string.IsNullOrWhiteSpace(City) && !string.IsNullOrWhiteSpace(Country)
            ? $"{City}, {Country}"
            : (!string.IsNullOrWhiteSpace(Country) ? Country : City);

    public string StatusLocalizationKey => Status switch
    {
        SubmissionStatus.Reviewing => "Sub_Status_Reviewing",
        SubmissionStatus.Approved => "Sub_Status_Approved",
        SubmissionStatus.Rejected => "Sub_Status_Rejected",
        _ => "Sub_Status_Pending"
    };

    public string StatusDisplay => LocalizationService.Instance?[StatusLocalizationKey] ?? Status.ToString();

    public string AccessibleLabel =>
        $"#{IssueNumber}, {StationName}, {LocationDisplay}, {StatusDisplay}, {CreatedAtDisplay}";

    public override string ToString() => AccessibleLabel;
}

public sealed record SubmissionFetchResult(
    bool Success,
    List<StationSubmissionItem> Items,
    string? ErrorDetail = null);

public sealed record SubmissionDuplicateCheckResult(
    bool HasDuplicate,
    bool SameStreamUrl,
    bool SameNameAndCountry,
    RadioStation? ExistingStation);

/// <summary>
/// Serverless GitHub Issues intake & public status reader shared identically by Windows and Android.
/// Zero embedded GitHub tokens or administrator secrets: users submit via pre-filled GitHub Issue Forms,
/// and all privileged admin actions (approve/reject/label) happen securely via GitHub authentication in the browser.
/// </summary>
public sealed class GitHubSubmissionService : IDisposable
{
    public const string RepoOwner = "daretadija-code";
    public const string RepoName = "dare-world-radio";
    public const string IssueFormTemplate = "station-submission.yml";
    public const string NewIssueBaseUrl = $"https://github.com/{RepoOwner}/{RepoName}/issues/new";
    public const string PublicIssuesApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/issues?labels=station-submission&state=all&per_page=100";

    private static readonly string[] BlockedNonStreamHosts =
    [
        "youtube.com", "youtu.be", "facebook.com", "instagram.com",
        "tiktok.com", "twitter.com", "x.com", "google.com", "wikipedia.org"
    ];

    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;

    public GitHubSubmissionService(LogService log, HttpClient? httpClient = null)
    {
        _log = log;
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
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            _ownsHttp = true;
        }
    }

    public static SubmissionValidationResult ValidateDraft(StationSubmissionDraft draft)
    {
        if (draft is null)
            return new SubmissionValidationResult(false, "Sub_Err_RequiredFields");

        var name = (draft.Name ?? string.Empty).Trim();
        var country = (draft.Country ?? string.Empty).Trim();
        var city = (draft.City ?? string.Empty).Trim();
        var url = (draft.StreamUrl ?? string.Empty).Trim();
        var genre = (draft.Genre ?? string.Empty).Trim();
        var website = (draft.Website ?? string.Empty).Trim();

        if (name.Length < 2 || country.Length < 2 || city.Length < 2 || genre.Length < 2 || string.IsNullOrWhiteSpace(url))
            return new SubmissionValidationResult(false, "Sub_Err_RequiredFields");

        if (!HasMeaningfulText(name) || !HasMeaningfulText(country) || !HasMeaningfulText(city) || !HasMeaningfulText(genre))
            return new SubmissionValidationResult(false, "Sub_Err_MeaninglessData");

        if (!RadioBrowserApiService.IsValidStreamUrl(url))
            return new SubmissionValidationResult(false, "Sub_Err_InvalidStreamUrl");

        if (Uri.TryCreate(url, UriKind.Absolute, out var streamUri))
        {
            var host = streamUri.Host.ToLowerInvariant();
            if (BlockedNonStreamHosts.Any(b => host == b || host.EndsWith("." + b, StringComparison.Ordinal)))
                return new SubmissionValidationResult(false, "Sub_Err_NotAudioStream");
        }

        if (!string.IsNullOrWhiteSpace(website) &&
            (!Uri.TryCreate(website, UriKind.Absolute, out var webUri) ||
             (webUri.Scheme != Uri.UriSchemeHttp && webUri.Scheme != Uri.UriSchemeHttps)))
        {
            return new SubmissionValidationResult(false, "Sub_Err_InvalidWebsite");
        }

        return new SubmissionValidationResult(true, null);
    }

    private static bool HasMeaningfulText(string value)
    {
        if (value.Length < 2) return false;
        var letters = value.Count(char.IsLetter);
        if (letters < 2) return false;
        // Reject repeated single-character junk like "aaaaaa" or "111111"
        var distinct = value.ToLowerInvariant().Where(char.IsLetterOrDigit).Distinct().Count();
        return distinct >= 2;
    }

    /// <summary>
    /// Builds a pre-filled GitHub Issue Form URL so the user can submit directly via GitHub
    /// without storing any secret token inside the application.
    /// </summary>
    public static string BuildPreFilledIssueFormUrl(StationSubmissionDraft draft)
    {
        var cleanName = (draft.Name ?? string.Empty).Trim();
        var title = $"[Station] {cleanName}";
        var query = new List<string>
        {
            $"template={Uri.EscapeDataString(IssueFormTemplate)}",
            $"labels={Uri.EscapeDataString("station-submission,pending")}",
            $"title={Uri.EscapeDataString(title)}",
            $"station_name={Uri.EscapeDataString(cleanName)}",
            $"country={Uri.EscapeDataString((draft.Country ?? string.Empty).Trim())}",
            $"city={Uri.EscapeDataString((draft.City ?? string.Empty).Trim())}",
            $"stream_url={Uri.EscapeDataString((draft.StreamUrl ?? string.Empty).Trim())}",
            $"genre={Uri.EscapeDataString((draft.Genre ?? string.Empty).Trim())}",
            $"platform={Uri.EscapeDataString(string.IsNullOrWhiteSpace(draft.Platform) ? "Windows" : draft.Platform.Trim())}"
        };

        if (!string.IsNullOrWhiteSpace(draft.Website))
            query.Add($"website={Uri.EscapeDataString(draft.Website.Trim())}");
        if (!string.IsNullOrWhiteSpace(draft.Notes))
            query.Add($"notes={Uri.EscapeDataString(draft.Notes.Trim())}");

        return $"{NewIssueBaseUrl}?{string.Join("&", query)}";
    }

    public async Task<SubmissionFetchResult> FetchSubmissionsAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync(PublicIssuesApiUrl, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return new SubmissionFetchResult(false, [], $"GitHub HTTP {(int)resp.StatusCode}");
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var items = ParseIssuesJson(json);
            return new SubmissionFetchResult(true, items);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not fetch GitHub station submissions: {ex.Message}");
            return new SubmissionFetchResult(false, [], ex.Message);
        }
    }

    public static List<StationSubmissionItem> ParseIssuesJson(string json)
    {
        var list = new List<StationSubmissionItem>();
        if (string.IsNullOrWhiteSpace(json)) return list;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;

        foreach (var el in doc.RootElement.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object) continue;
            // Skip pull requests returned by /issues endpoint
            if (el.TryGetProperty("pull_request", out _)) continue;

            var number = el.TryGetProperty("number", out var nEl) && nEl.TryGetInt32(out var num) ? num : 0;
            var title = el.TryGetProperty("title", out var tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
            var body = el.TryGetProperty("body", out var bEl) ? bEl.GetString() ?? string.Empty : string.Empty;
            var htmlUrl = el.TryGetProperty("html_url", out var uEl) ? uEl.GetString() ?? string.Empty : string.Empty;
            var state = el.TryGetProperty("state", out var sEl) ? sEl.GetString() ?? "open" : "open";
            var createdAt = DateTime.MinValue;
            if (el.TryGetProperty("created_at", out var cEl) &&
                DateTime.TryParse(cEl.GetString(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
            {
                createdAt = dt;
            }

            var labels = new List<string>();
            if (el.TryGetProperty("labels", out var lblArr) && lblArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var l in lblArr.EnumerateArray())
                {
                    if (l.ValueKind == JsonValueKind.Object && l.TryGetProperty("name", out var lnEl))
                    {
                        var ln = lnEl.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(ln)) labels.Add(ln);
                    }
                }
            }

            var status = ResolveStatus(labels);
            var stationName = ExtractMarkdownField(body, "Naziv radio-stanice", "Station name");
            if (string.IsNullOrWhiteSpace(stationName))
            {
                stationName = Regex.Replace(title, @"^\s*\[Station\]\s*", string.Empty, RegexOptions.IgnoreCase).Trim();
            }

            list.Add(new StationSubmissionItem
            {
                IssueNumber = number,
                Title = title,
                StationName = stationName,
                Country = ExtractMarkdownField(body, "Država", "Country"),
                City = ExtractMarkdownField(body, "Grad", "City"),
                StreamUrl = ExtractMarkdownField(body, "Direktna stream adresa (URL)", "Stream URL"),
                Genre = ExtractMarkdownField(body, "Muzički žanr ili vrsta programa", "Genre"),
                Website = ExtractMarkdownField(body, "Zvanični sajt (opciono)", "Official website"),
                Notes = ExtractMarkdownField(body, "Dodatna napomena (opciono)", "Notes"),
                Platform = ExtractMarkdownField(body, "Platforma", "Platform") is { Length: > 0 } p ? p : "GitHub",
                CreatedAtUtc = createdAt,
                HtmlUrl = htmlUrl,
                IssueState = state,
                Labels = labels,
                Status = status
            });
        }

        return list;
    }

    public static SubmissionStatus ResolveStatus(IEnumerable<string> labels)
    {
        var set = new HashSet<string>(labels, StringComparer.OrdinalIgnoreCase);
        if (set.Contains("approved")) return SubmissionStatus.Approved;
        if (set.Contains("rejected")) return SubmissionStatus.Rejected;
        if (set.Contains("reviewing")) return SubmissionStatus.Reviewing;
        return SubmissionStatus.Pending;
    }

    public static string ExtractMarkdownField(string body, params string[] headings)
    {
        if (string.IsNullOrWhiteSpace(body)) return string.Empty;
        foreach (var h in headings)
        {
            var pattern = $@"###\s*{Regex.Escape(h)}\s*\r?\n+([\s\S]*?)(?=\r?\n###\s|$)";
            var m = Regex.Match(body, pattern, RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var val = m.Groups[1].Value.Trim();
                if (!string.IsNullOrWhiteSpace(val) && !val.Equals("_No response_", StringComparison.OrdinalIgnoreCase))
                    return val;
            }
        }
        return string.Empty;
    }

    public static async Task<SubmissionDuplicateCheckResult> CheckDuplicateAsync(
        DatabaseService db,
        StationSubmissionItem item,
        CancellationToken ct = default)
    {
        var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(item.StreamUrl);
        if (!string.IsNullOrWhiteSpace(normUrl))
        {
            var byUrl = await db.FindStationByNormalizedUrlAsync(normUrl, ct);
            if (byUrl is not null)
                return new SubmissionDuplicateCheckResult(true, true, false, byUrl);
        }

        if (!string.IsNullOrWhiteSpace(item.StationName))
        {
            var matches = await db.QueryStationsAsync(new StationQuery
            {
                SearchText = item.StationName,
                SearchField = SearchField.Name,
                Page = 1,
                PageSize = 15,
                OnlyWorking = false
            }, ct);
            var exact = matches.Items.FirstOrDefault(s =>
                string.Equals(s.Name.Trim(), item.StationName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
                return new SubmissionDuplicateCheckResult(true, false, true, exact);
        }

        return new SubmissionDuplicateCheckResult(false, false, false, null);
    }

    public void Dispose()
    {
        if (_ownsHttp)
        {
            try { _http.Dispose(); } catch { }
        }
    }
}
