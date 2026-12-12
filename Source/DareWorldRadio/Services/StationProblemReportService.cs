// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum StationProblemType
{
    Duplicate,
    Broken,
    Offline,
    WrongName,
    WrongCity,
    WrongCountry,
    WrongUrl,
    Other
}

public enum ProblemReportStatus
{
    Pending,
    Reviewing,
    Approved,
    Rejected,
    Resolved
}

public sealed class StationProblemReportDraft
{
    public string StationUuid { get; set; } = string.Empty;
    public string StationName { get; set; } = string.Empty;
    public string CurrentCountry { get; set; } = string.Empty;
    public string CurrentCity { get; set; } = string.Empty;
    public string CurrentStreamUrl { get; set; } = string.Empty;
    public StationProblemType ProblemType { get; set; } = StationProblemType.Broken;
    public string ProposedName { get; set; } = string.Empty;
    public string ProposedCity { get; set; } = string.Empty;
    public string ProposedCountry { get; set; } = string.Empty;
    public string ProposedStreamUrl { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Platform { get; set; } = "Windows";
}

public sealed record ProblemReportValidationResult(bool IsValid, string? ErrorKey);

public sealed record ProblemReportSubmitResult(
    bool Success,
    bool SavedDirectlyToCentralDb,
    bool OpenedBrowserForm,
    string ReportId,
    string Url,
    string MessageKey,
    string? ErrorDetail = null);

public sealed class StationProblemReportItem
{
    public int IssueNumber { get; init; }
    public string ReportId => $"DWR-REP-{IssueNumber}";
    public string Title { get; init; } = string.Empty;
    public string StationUuid { get; init; } = string.Empty;
    public string StationName { get; init; } = string.Empty;
    public string CurrentCountry { get; init; } = string.Empty;
    public string CurrentCity { get; init; } = string.Empty;
    public string CurrentStreamUrl { get; init; } = string.Empty;
    public StationProblemType ProblemType { get; init; } = StationProblemType.Other;
    public string ProblemTypeRaw { get; init; } = string.Empty;
    public string ProposedName { get; init; } = string.Empty;
    public string ProposedCity { get; init; } = string.Empty;
    public string ProposedCountry { get; init; } = string.Empty;
    public string ProposedStreamUrl { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Platform { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
    public string HtmlUrl { get; init; } = string.Empty;
    public string IssueState { get; init; } = "open";
    public List<string> Labels { get; init; } = [];
    public ProblemReportStatus Status { get; init; } = ProblemReportStatus.Pending;

    public string CreatedAtDisplay => CreatedAtUtc == DateTime.MinValue
        ? "-"
        : CreatedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");

    public string StatusLocalizationKey => Status switch
    {
        ProblemReportStatus.Reviewing => "Sub_Status_Reviewing",
        ProblemReportStatus.Approved => "Sub_Status_Approved",
        ProblemReportStatus.Rejected => "Sub_Status_Rejected",
        ProblemReportStatus.Resolved => "Rep_Status_Resolved",
        _ => "Sub_Status_Pending"
    };

    public string StatusDisplay => LocalizationService.Instance?[StatusLocalizationKey] ?? Status.ToString();
    public string ProblemTypeDisplay => StationProblemReportService.GetProblemTypeDisplay(ProblemType);

    public string AccessibleLabel =>
        $"{ReportId}, {StationName}, {ProblemTypeDisplay}, {StatusDisplay}, {CreatedAtDisplay}";

    public override string ToString() => AccessibleLabel;
}

public sealed class ProblemReportAuditEntry
{
    public string ReportId { get; init; } = string.Empty;
    public int IssueNumber { get; init; }
    public string StationUuid { get; init; } = string.Empty;
    public string StationName { get; init; } = string.Empty;
    public string ProblemType { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string ProcessedAtUtc { get; init; } = string.Empty;
    public string ProcessedBy { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;

    public string DisplayLine =>
        $"{ReportId} | {Action.ToUpperInvariant()} | {StationName} | {ProcessedBy} | {ProcessedAtUtc} — {Summary}";

    public override string ToString() => DisplayLine;
}

public sealed record AdminAuthResult(bool IsAuthenticated, string AdminLogin, string? ErrorDetail = null);
public sealed record ProblemReportsFetchResult(bool Success, List<StationProblemReportItem> Items, string? ErrorDetail = null);
public sealed record AdminActionResult(bool Success, string Message, string? ErrorDetail = null);

/// <summary>
/// Central station problem reporting & authenticated administrator review service (Dare World Radio 3.7.0).
/// Shared across Windows and Android via GitHub Issues (`station-problem-report`), GitHub Actions
/// (`station-problem-report-review.yml` + notifications to `dare.tadija@gmail.com`), and `Catalog/problem-reports-audit.json`.
///
/// Security guarantees:
/// - Zero embedded tokens, passwords, or SMTP secrets.
/// - Regular users can NEVER directly edit or delete stations in the public catalog.
/// - All admin actions verify repository owner permissions (`daretadija-code`) against GitHub API
///   and store any local admin session token strictly encrypted via Windows DPAPI (`CurrentUser`).
/// </summary>
public sealed class StationProblemReportService : IDisposable
{
    public const string RepoOwner = "daretadija-code";
    public const string RepoName = "dare-world-radio";
    public const string AdminContactEmail = "dare.tadija@gmail.com";
    public const string IssueTemplateFile = "station-problem-report.yml";
    public const string NewIssueBaseUrl = $"https://github.com/{RepoOwner}/{RepoName}/issues/new";
    public const string PublicReportsApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/issues?labels=station-problem-report&state=all&per_page=100";
    public const string AuditHistoryRawUrl = $"https://raw.githubusercontent.com/{RepoOwner}/{RepoName}/main/Catalog/problem-reports-audit.json";

    private static readonly string[] BlockedNonStreamHosts =
    [
        "youtube.com", "youtu.be", "facebook.com", "instagram.com",
        "tiktok.com", "twitter.com", "x.com", "google.com", "wikipedia.org"
    ];

    private readonly AppPaths? _paths;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private string? _verifiedAdminToken;
    private string? _verifiedAdminLogin;

    public bool IsAdminAuthenticated => !string.IsNullOrWhiteSpace(_verifiedAdminToken) && !string.IsNullOrWhiteSpace(_verifiedAdminLogin);
    public string VerifiedAdminLogin => _verifiedAdminLogin ?? string.Empty;

    public StationProblemReportService(LogService log, AppPaths? paths = null, HttpClient? httpClient = null)
    {
        _log = log;
        _paths = paths;
        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttp = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                ConnectTimeout = TimeSpan.FromSeconds(8)
            };
            _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
            _http.DefaultRequestHeaders.UserAgent.Clear();
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", LicenseContentProvider.AppVersion));
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            _ownsHttp = true;
        }
    }

    public static string GetProblemTypeCode(StationProblemType type) => type switch
    {
        StationProblemType.Duplicate => "duplicate",
        StationProblemType.Broken => "broken",
        StationProblemType.Offline => "offline",
        StationProblemType.WrongName => "wrong_name",
        StationProblemType.WrongCity => "wrong_city",
        StationProblemType.WrongCountry => "wrong_country",
        StationProblemType.WrongUrl => "wrong_url",
        _ => "other"
    };

    public static string GetProblemTypeLocalizationKey(StationProblemType type) => type switch
    {
        StationProblemType.Duplicate => "Rep_Type_Duplicate",
        StationProblemType.Broken => "Rep_Type_Broken",
        StationProblemType.Offline => "Rep_Type_Offline",
        StationProblemType.WrongName => "Rep_Type_WrongName",
        StationProblemType.WrongCity => "Rep_Type_WrongCity",
        StationProblemType.WrongCountry => "Rep_Type_WrongCountry",
        StationProblemType.WrongUrl => "Rep_Type_WrongUrl",
        _ => "Rep_Type_Other"
    };

    public static string GetProblemTypeDisplay(StationProblemType type, LocalizationService? loc = null)
    {
        var l = loc ?? LocalizationService.Instance;
        var key = GetProblemTypeLocalizationKey(type);
        var val = l?[key];
        return !string.IsNullOrWhiteSpace(val) && val != key ? val : type.ToString();
    }

    public static StationProblemType ParseProblemType(string raw)
    {
        var s = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (s.Contains("duplicate") || s.Contains("dupliran")) return StationProblemType.Duplicate;
        if (s.Contains("broken") || s.Contains("neispravn")) return StationProblemType.Broken;
        if (s.Contains("offline") || s.Contains("ne emituje")) return StationProblemType.Offline;
        if (s.Contains("wrong_name") || s.Contains("pogrešan naziv") || s.Contains("wrong name")) return StationProblemType.WrongName;
        if (s.Contains("wrong_city") || s.Contains("pogrešan grad") || s.Contains("wrong city")) return StationProblemType.WrongCity;
        if (s.Contains("wrong_country") || s.Contains("pogrešna država") || s.Contains("wrong country")) return StationProblemType.WrongCountry;
        if (s.Contains("wrong_url") || s.Contains("pogrešan url") || s.Contains("wrong url")) return StationProblemType.WrongUrl;
        return StationProblemType.Other;
    }

    public static ProblemReportValidationResult ValidateDraft(StationProblemReportDraft? draft)
    {
        if (draft is null)
            return new ProblemReportValidationResult(false, "Rep_Err_Incomplete");

        var stationName = (draft.StationName ?? string.Empty).Trim();
        if (stationName.Length < 2)
            return new ProblemReportValidationResult(false, "Rep_Err_StationRequired");

        var pName = (draft.ProposedName ?? string.Empty).Trim();
        var pCity = (draft.ProposedCity ?? string.Empty).Trim();
        var pCountry = (draft.ProposedCountry ?? string.Empty).Trim();
        var pUrl = (draft.ProposedStreamUrl ?? string.Empty).Trim();
        var desc = (draft.Description ?? string.Empty).Trim();

        if (!string.IsNullOrWhiteSpace(pUrl))
        {
            if (!RadioBrowserApiService.IsValidStreamUrl(pUrl))
                return new ProblemReportValidationResult(false, "Sub_Err_InvalidStreamUrl");

            if (Uri.TryCreate(pUrl, UriKind.Absolute, out var uri))
            {
                var host = uri.Host.ToLowerInvariant();
                if (BlockedNonStreamHosts.Any(b => host == b || host.EndsWith("." + b, StringComparison.Ordinal)))
                    return new ProblemReportValidationResult(false, "Sub_Err_NotAudioStream");
            }
        }

        // Require concrete detail for correction/other problem types so incomplete reports are rejected cleanly
        switch (draft.ProblemType)
        {
            case StationProblemType.WrongName when string.IsNullOrWhiteSpace(pName) && desc.Length < 4:
                return new ProblemReportValidationResult(false, "Rep_Err_ProposedOrDescriptionRequired");
            case StationProblemType.WrongCity when string.IsNullOrWhiteSpace(pCity) && desc.Length < 4:
                return new ProblemReportValidationResult(false, "Rep_Err_ProposedOrDescriptionRequired");
            case StationProblemType.WrongCountry when string.IsNullOrWhiteSpace(pCountry) && desc.Length < 4:
                return new ProblemReportValidationResult(false, "Rep_Err_ProposedOrDescriptionRequired");
            case StationProblemType.WrongUrl when string.IsNullOrWhiteSpace(pUrl) && desc.Length < 4:
                return new ProblemReportValidationResult(false, "Rep_Err_ProposedOrDescriptionRequired");
            case StationProblemType.Other when desc.Length < 4:
                return new ProblemReportValidationResult(false, "Rep_Err_DescriptionRequired");
        }

        return new ProblemReportValidationResult(true, null);
    }

    public static string BuildIssueMarkdownBody(StationProblemReportDraft draft)
    {
        static string OrEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? "_No response_" : s.Trim();
        return string.Join("\n", new[]
        {
            "### Vrsta problema / Problem type",
            GetProblemTypeCode(draft.ProblemType),
            "",
            "### ID radio-stanice (UUID)",
            OrEmpty(draft.StationUuid),
            "",
            "### Naziv radio-stanice / Station name",
            OrEmpty(draft.StationName),
            "",
            "### Trenutna država / Current country",
            OrEmpty(draft.CurrentCountry),
            "",
            "### Trenutni grad / Current city",
            OrEmpty(draft.CurrentCity),
            "",
            "### Trenutni URL strima / Current stream URL",
            OrEmpty(draft.CurrentStreamUrl),
            "",
            "### Predloženi naziv stanice (opciono) / Proposed station name",
            OrEmpty(draft.ProposedName),
            "",
            "### Predloženi grad (opciono) / Proposed city",
            OrEmpty(draft.ProposedCity),
            "",
            "### Predložena država (opciono) / Proposed country",
            OrEmpty(draft.ProposedCountry),
            "",
            "### Predloženi URL strima (opciono) / Proposed stream URL",
            OrEmpty(draft.ProposedStreamUrl),
            "",
            "### Opis problema / Problem description",
            OrEmpty(draft.Description),
            "",
            "### Platforma / Platform",
            string.IsNullOrWhiteSpace(draft.Platform) ? "Windows" : draft.Platform.Trim()
        });
    }

    public static string BuildPreFilledIssueFormUrl(StationProblemReportDraft draft)
    {
        var typeCode = GetProblemTypeCode(draft.ProblemType);
        var title = $"[Problem] {draft.StationName.Trim()} ({typeCode})";
        var query = new List<string>
        {
            $"template={Uri.EscapeDataString(IssueTemplateFile)}",
            $"labels={Uri.EscapeDataString("station-problem-report,pending")}",
            $"title={Uri.EscapeDataString(title)}",
            $"station_name={Uri.EscapeDataString(draft.StationName.Trim())}",
            $"platform={Uri.EscapeDataString(string.IsNullOrWhiteSpace(draft.Platform) ? "Windows" : draft.Platform.Trim())}"
        };

        void AddIfSet(string key, string? val)
        {
            if (!string.IsNullOrWhiteSpace(val))
                query.Add($"{key}={Uri.EscapeDataString(val.Trim())}");
        }

        AddIfSet("station_uuid", draft.StationUuid);
        AddIfSet("current_country", draft.CurrentCountry);
        AddIfSet("current_city", draft.CurrentCity);
        AddIfSet("current_url", draft.CurrentStreamUrl);
        AddIfSet("proposed_name", draft.ProposedName);
        AddIfSet("proposed_city", draft.ProposedCity);
        AddIfSet("proposed_country", draft.ProposedCountry);
        AddIfSet("proposed_url", draft.ProposedStreamUrl);
        AddIfSet("description", draft.Description);

        return $"{NewIssueBaseUrl}?{string.Join("&", query)}";
    }

    /// <summary>
    /// Submits a problem report to the central database.
    /// Never falsely claims success on offline state, network failure, or server rejection.
    /// </summary>
    public async Task<ProblemReportSubmitResult> SubmitReportAsync(
        StationProblemReportDraft draft,
        string? relayEndpointUrl = null,
        CancellationToken ct = default)
    {
        var validation = ValidateDraft(draft);
        if (!validation.IsValid)
        {
            return new ProblemReportSubmitResult(
                Success: false,
                SavedDirectlyToCentralDb: false,
                OpenedBrowserForm: false,
                ReportId: string.Empty,
                Url: string.Empty,
                MessageKey: validation.ErrorKey ?? "Rep_Err_Incomplete");
        }

        // 1. Direct serverless relay (if configured by administrator/user)
        if (!string.IsNullOrWhiteSpace(relayEndpointUrl) &&
            Uri.TryCreate(relayEndpointUrl.Trim(), UriKind.Absolute, out var relayUri) &&
            (relayUri.Scheme == Uri.UriSchemeHttps || relayUri.IsLoopback))
        {
            try
            {
                var payload = new
                {
                    problem_type = GetProblemTypeCode(draft.ProblemType),
                    station_uuid = draft.StationUuid.Trim(),
                    station_name = draft.StationName.Trim(),
                    current_country = draft.CurrentCountry.Trim(),
                    current_city = draft.CurrentCity.Trim(),
                    current_url = draft.CurrentStreamUrl.Trim(),
                    proposed_name = draft.ProposedName.Trim(),
                    proposed_city = draft.ProposedCity.Trim(),
                    proposed_country = draft.ProposedCountry.Trim(),
                    proposed_url = draft.ProposedStreamUrl.Trim(),
                    description = draft.Description.Trim(),
                    platform = string.IsNullOrWhiteSpace(draft.Platform) ? "Windows" : draft.Platform.Trim()
                };
                using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                using var resp = await _http.PostAsync(relayUri, content, ct);
                var body = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                {
                    return new ProblemReportSubmitResult(
                        false, false, false, string.Empty, string.Empty,
                        "Rep_Err_SubmitFailed", $"HTTP {(int)resp.StatusCode}: {body}");
                }

                using var doc = JsonDocument.Parse(body);
                var reportId = doc.RootElement.TryGetProperty("report_id", out var idEl) ? idEl.GetString() ?? "" : "";
                var htmlUrl = doc.RootElement.TryGetProperty("html_url", out var urlEl) ? urlEl.GetString() ?? "" : "";
                return new ProblemReportSubmitResult(
                    Success: true,
                    SavedDirectlyToCentralDb: true,
                    OpenedBrowserForm: false,
                    ReportId: reportId,
                    Url: htmlUrl,
                    MessageKey: "Rep_Msg_SubmittedDirect");
            }
            catch (Exception ex)
            {
                _log.Warn("Direct relay report submission failed.", ex);
                return new ProblemReportSubmitResult(
                    false, false, false, string.Empty, string.Empty,
                    "Rep_Err_SubmitFailed", ex.Message);
            }
        }

        // 2. Direct GitHub API if user/admin is authenticated locally
        if (IsAdminAuthenticated && !string.IsNullOrWhiteSpace(_verifiedAdminToken))
        {
            try
            {
                var issuePayload = new
                {
                    title = $"[Problem] {draft.StationName.Trim()} ({GetProblemTypeCode(draft.ProblemType)})",
                    body = BuildIssueMarkdownBody(draft),
                    labels = new[] { "station-problem-report", "pending" }
                };
                using var req = new HttpRequestMessage(HttpMethod.Post, $"https://api.github.com/repos/{RepoOwner}/{RepoName}/issues");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _verifiedAdminToken);
                req.Content = new StringContent(JsonSerializer.Serialize(issuePayload), Encoding.UTF8, "application/json");
                using var resp = await _http.SendAsync(req, ct);
                var respBody = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                {
                    return new ProblemReportSubmitResult(
                        false, false, false, string.Empty, string.Empty,
                        "Rep_Err_SubmitFailed", $"HTTP {(int)resp.StatusCode}");
                }
                using var doc = JsonDocument.Parse(respBody);
                var num = doc.RootElement.TryGetProperty("number", out var nEl) ? nEl.GetInt32() : 0;
                var html = doc.RootElement.TryGetProperty("html_url", out var hEl) ? hEl.GetString() ?? "" : "";
                return new ProblemReportSubmitResult(
                    Success: true,
                    SavedDirectlyToCentralDb: true,
                    OpenedBrowserForm: false,
                    ReportId: num > 0 ? $"DWR-REP-{num}" : "DWR-REP",
                    Url: html,
                    MessageKey: "Rep_Msg_SubmittedDirect");
            }
            catch (Exception ex)
            {
                _log.Warn("Authenticated GitHub report submission failed.", ex);
                return new ProblemReportSubmitResult(
                    false, false, false, string.Empty, string.Empty,
                    "Rep_Err_SubmitFailed", ex.Message);
            }
        }

        // 3. Serverless pre-filled GitHub Issue Form — verify server reachability first so we NEVER claim sent while offline!
        try
        {
            using var headReq = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{RepoOwner}/{RepoName}");
            using var headResp = await _http.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, ct);
            if ((int)headResp.StatusCode >= 500)
            {
                return new ProblemReportSubmitResult(
                    false, false, false, string.Empty, string.Empty,
                    "Rep_Err_ServerUnavailable", $"HTTP {(int)headResp.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Cannot reach central report intake server.", ex);
            return new ProblemReportSubmitResult(
                false, false, false, string.Empty, string.Empty,
                "Rep_Err_NoInternetOrServer", ex.Message);
        }

        var formUrl = BuildPreFilledIssueFormUrl(draft);
        return new ProblemReportSubmitResult(
            Success: true,
            SavedDirectlyToCentralDb: false,
            OpenedBrowserForm: true,
            ReportId: string.Empty,
            Url: formUrl,
            MessageKey: "Rep_Msg_FormOpened");
    }

    public async Task<ProblemReportsFetchResult> FetchReportsAsync(CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, PublicReportsApiUrl);
            if (!string.IsNullOrWhiteSpace(_verifiedAdminToken))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _verifiedAdminToken);
            using var resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return new ProblemReportsFetchResult(false, [], $"HTTP {(int)resp.StatusCode}");
            }
            var json = await resp.Content.ReadAsStringAsync(ct);
            return new ProblemReportsFetchResult(true, ParseIssuesJson(json));
        }
        catch (Exception ex)
        {
            _log.Warn("Failed to fetch central station problem reports.", ex);
            return new ProblemReportsFetchResult(false, [], ex.Message);
        }
    }

    public async Task<List<ProblemReportAuditEntry>> FetchAuditHistoryAsync(CancellationToken ct = default)
    {
        try
        {
            var json = await _http.GetStringAsync(AuditHistoryRawUrl, ct);
            var parsed = ParseAuditHistoryJson(json);
            if (parsed.Count > 0) return parsed;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not load remote audit history; checking local copy.", ex);
        }

        // Local bundled fallback
        try
        {
            var localCandidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "Resources", "Catalog", "problem-reports-audit.json"),
                Path.Combine(AppContext.BaseDirectory, "Catalog", "problem-reports-audit.json")
            };
            foreach (var c in localCandidates)
            {
                if (File.Exists(c))
                    return ParseAuditHistoryJson(await File.ReadAllTextAsync(c, ct));
            }
        }
        catch { }

        return [];
    }

    public static List<StationProblemReportItem> ParseIssuesJson(string json)
    {
        var items = new List<StationProblemReportItem>();
        if (string.IsNullOrWhiteSpace(json)) return items;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return items;

        foreach (var el in doc.RootElement.EnumerateArray())
        {
            if (el.TryGetProperty("pull_request", out _)) continue;
            var number = el.TryGetProperty("number", out var nEl) ? nEl.GetInt32() : 0;
            var title = el.TryGetProperty("title", out var tEl) ? tEl.GetString() ?? "" : "";
            var body = el.TryGetProperty("body", out var bEl) ? bEl.GetString() ?? "" : "";
            var html = el.TryGetProperty("html_url", out var hEl) ? hEl.GetString() ?? "" : "";
            var state = el.TryGetProperty("state", out var sEl) ? sEl.GetString() ?? "open" : "open";
            var created = DateTime.MinValue;
            if (el.TryGetProperty("created_at", out var cEl) && DateTime.TryParse(cEl.GetString(), out var dt))
                created = dt.ToUniversalTime();
            var updated = created;
            if (el.TryGetProperty("updated_at", out var uEl) && DateTime.TryParse(uEl.GetString(), out var udt))
                updated = udt.ToUniversalTime();

            var labels = new List<string>();
            if (el.TryGetProperty("labels", out var lArr) && lArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var l in lArr.EnumerateArray())
                {
                    if (l.TryGetProperty("name", out var ln) && !string.IsNullOrWhiteSpace(ln.GetString()))
                        labels.Add(ln.GetString()!);
                }
            }

            var status = ProblemReportStatus.Pending;
            if (labels.Any(l => l.Equals("resolved", StringComparison.OrdinalIgnoreCase))) status = ProblemReportStatus.Resolved;
            else if (labels.Any(l => l.Equals("approved", StringComparison.OrdinalIgnoreCase))) status = ProblemReportStatus.Approved;
            else if (labels.Any(l => l.Equals("rejected", StringComparison.OrdinalIgnoreCase))) status = ProblemReportStatus.Rejected;
            else if (labels.Any(l => l.Equals("reviewing", StringComparison.OrdinalIgnoreCase))) status = ProblemReportStatus.Reviewing;
            else if (state.Equals("closed", StringComparison.OrdinalIgnoreCase)) status = ProblemReportStatus.Resolved;

            var problemRaw = ExtractSection(body, "Vrsta problema / Problem type", "Vrsta problema", "Problem type");
            var stationName = ExtractSection(body, "Naziv radio-stanice / Station name", "Naziv radio-stanice", "Station name");
            if (string.IsNullOrWhiteSpace(stationName))
                stationName = Regex.Replace(title, @"^\[Problem\]\s*", "", RegexOptions.IgnoreCase).Trim();

            items.Add(new StationProblemReportItem
            {
                IssueNumber = number,
                Title = title,
                StationUuid = ExtractSection(body, "ID radio-stanice (UUID)", "Station UUID"),
                StationName = stationName,
                CurrentCountry = ExtractSection(body, "Trenutna država / Current country", "Trenutna država"),
                CurrentCity = ExtractSection(body, "Trenutni grad / Current city", "Trenutni grad"),
                CurrentStreamUrl = ExtractSection(body, "Trenutni URL strima / Current stream URL", "Trenutni URL strima"),
                ProblemType = ParseProblemType(problemRaw),
                ProblemTypeRaw = problemRaw,
                ProposedName = ExtractSection(body, "Predloženi naziv stanice (opciono) / Proposed station name", "Predloženi naziv stanice"),
                ProposedCity = ExtractSection(body, "Predloženi grad (opciono) / Proposed city", "Predloženi grad"),
                ProposedCountry = ExtractSection(body, "Predložena država (opciono) / Proposed country", "Predložena država"),
                ProposedStreamUrl = ExtractSection(body, "Predloženi URL strima (opciono) / Proposed stream URL", "Predloženi URL strima"),
                Description = ExtractSection(body, "Opis problema / Problem description", "Opis problema"),
                Platform = ExtractSection(body, "Platforma / Platform", "Platforma"),
                CreatedAtUtc = created,
                UpdatedAtUtc = updated,
                HtmlUrl = html,
                IssueState = state,
                Labels = labels,
                Status = status
            });
        }

        return items.OrderByDescending(x => x.CreatedAtUtc).ToList();
    }

    public static List<ProblemReportAuditEntry> ParseAuditHistoryJson(string json)
    {
        var list = new List<ProblemReportAuditEntry>();
        if (string.IsNullOrWhiteSpace(json)) return list;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("entries", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var e in arr.EnumerateArray())
        {
            list.Add(new ProblemReportAuditEntry
            {
                ReportId = e.TryGetProperty("report_id", out var r) ? r.GetString() ?? "" : "",
                IssueNumber = e.TryGetProperty("issue_number", out var n) ? n.GetInt32() : 0,
                StationUuid = e.TryGetProperty("station_uuid", out var u) ? u.GetString() ?? "" : "",
                StationName = e.TryGetProperty("station_name", out var sn) ? sn.GetString() ?? "" : "",
                ProblemType = e.TryGetProperty("problem_type", out var pt) ? pt.GetString() ?? "" : "",
                Action = e.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "",
                ProcessedAtUtc = e.TryGetProperty("processed_at_utc", out var p) ? p.GetString() ?? "" : "",
                ProcessedBy = e.TryGetProperty("processed_by", out var pb) ? pb.GetString() ?? "" : "",
                Summary = e.TryGetProperty("summary", out var sm) ? sm.GetString() ?? "" : ""
            });
        }
        return list;
    }

    /// <summary>
    /// Verifies that the supplied GitHub token belongs to the repository administrator (`daretadija-code`)
    /// with admin/push rights on `daretadija-code/dare-world-radio`.
    /// Regular users or unauthorized tokens are strictly denied.
    /// </summary>
    public async Task<AdminAuthResult> AuthenticateAdminAsync(string token, bool rememberLocally = true, CancellationToken ct = default)
    {
        var clean = (token ?? string.Empty).Trim();
        if (clean.Length < 12)
            return new AdminAuthResult(false, string.Empty, "Token je prekratak ili prazan.");

        try
        {
            using var userReq = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
            userReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clean);
            using var userResp = await _http.SendAsync(userReq, ct);
            if (!userResp.IsSuccessStatusCode)
                return new AdminAuthResult(false, string.Empty, $"Autentifikacija odbijena (HTTP {(int)userResp.StatusCode}).");

            using var userDoc = JsonDocument.Parse(await userResp.Content.ReadAsStringAsync(ct));
            var login = userDoc.RootElement.TryGetProperty("login", out var lEl) ? lEl.GetString() ?? "" : "";

            using var repoReq = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{RepoOwner}/{RepoName}");
            repoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clean);
            using var repoResp = await _http.SendAsync(repoReq, ct);
            if (!repoResp.IsSuccessStatusCode)
                return new AdminAuthResult(false, string.Empty, $"Provera administratorskih dozvola nije uspela (HTTP {(int)repoResp.StatusCode}).");

            using var repoDoc = JsonDocument.Parse(await repoResp.Content.ReadAsStringAsync(ct));
            bool hasAdminPerm = false;
            if (repoDoc.RootElement.TryGetProperty("permissions", out var perms))
            {
                var isAdmin = perms.TryGetProperty("admin", out var aEl) && aEl.GetBoolean();
                var isPush = perms.TryGetProperty("push", out var pEl) && pEl.GetBoolean();
                hasAdminPerm = isAdmin || isPush;
            }

            if (!string.Equals(login, RepoOwner, StringComparison.OrdinalIgnoreCase) || !hasAdminPerm)
            {
                SignOutAdmin();
                return new AdminAuthResult(false, string.Empty, "Pristup odbijen: nalog nema administratorske dozvole za Dare World Radio.");
            }

            _verifiedAdminToken = clean;
            _verifiedAdminLogin = login;
            if (rememberLocally) SaveEncryptedAdminToken(clean);
            return new AdminAuthResult(true, login);
        }
        catch (Exception ex)
        {
            _log.Warn("Admin authentication failed.", ex);
            return new AdminAuthResult(false, string.Empty, ex.Message);
        }
    }

    public async Task<bool> TryRestoreSavedAdminSessionAsync(CancellationToken ct = default)
    {
        var token = LoadEncryptedAdminToken();
        if (string.IsNullOrWhiteSpace(token)) return false;
        var res = await AuthenticateAdminAsync(token, rememberLocally: false, ct);
        if (!res.IsAuthenticated) SignOutAdmin();
        return res.IsAuthenticated;
    }

    public void SignOutAdmin()
    {
        _verifiedAdminToken = null;
        _verifiedAdminLogin = null;
        var p = GetAdminTokenFilePath();
        if (!string.IsNullOrEmpty(p) && File.Exists(p))
        {
            try { File.Delete(p); } catch { }
        }
    }

    public async Task<AdminActionResult> ProcessAdminDecisionAsync(
        StationProblemReportItem report,
        string action, // "edit" | "approved" | "rejected" | "resolved"
        StationProblemReportDraft? editedProposal = null,
        string? adminNote = null,
        CancellationToken ct = default)
    {
        if (!IsAdminAuthenticated || string.IsNullOrWhiteSpace(_verifiedAdminToken))
            return new AdminActionResult(false, "Administratorski pristup zahteva prijavu.", "Unauthorized");

        try
        {
            var baseUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/issues/{report.IssueNumber}";

            // 1. Update issue body if admin edited the proposal
            if (editedProposal is not null)
            {
                var body = BuildIssueMarkdownBody(editedProposal);
                using var patchReq = new HttpRequestMessage(HttpMethod.Patch, baseUrl);
                patchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _verifiedAdminToken);
                patchReq.Content = new StringContent(JsonSerializer.Serialize(new { body }), Encoding.UTF8, "application/json");
                using var patchResp = await _http.SendAsync(patchReq, ct);
                if (!patchResp.IsSuccessStatusCode)
                    return new AdminActionResult(false, "Izmena predloga nije uspela.", $"HTTP {(int)patchResp.StatusCode}");
            }

            if (string.Equals(action, "edit", StringComparison.OrdinalIgnoreCase))
            {
                return new AdminActionResult(true, $"{report.ReportId}: predlog je uspešno izmenjen.");
            }

            // 2. Post admin note comment if provided
            if (!string.IsNullOrWhiteSpace(adminNote))
            {
                using var cReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/comments");
                cReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _verifiedAdminToken);
                var comment = $"**Administratorska beleška ({_verifiedAdminLogin}):** {adminNote.Trim()}";
                cReq.Content = new StringContent(JsonSerializer.Serialize(new { body = comment }), Encoding.UTF8, "application/json");
                using var cResp = await _http.SendAsync(cReq, ct);
                if (!cResp.IsSuccessStatusCode)
                    return new AdminActionResult(false, "Upis napomene nije uspeo.", $"HTTP {(int)cResp.StatusCode}");
            }

            // 3. Apply status label (triggers GitHub Actions workflow to update catalog + audit log)
            var nextLabels = report.Labels
                .Where(l => !l.Equals("pending", StringComparison.OrdinalIgnoreCase) &&
                            !l.Equals("reviewing", StringComparison.OrdinalIgnoreCase) &&
                            !l.Equals("approved", StringComparison.OrdinalIgnoreCase) &&
                            !l.Equals("rejected", StringComparison.OrdinalIgnoreCase) &&
                            !l.Equals("resolved", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!nextLabels.Any(l => l.Equals("station-problem-report", StringComparison.OrdinalIgnoreCase)))
                nextLabels.Add("station-problem-report");
            nextLabels.Add(action.ToLowerInvariant());

            var nextState = action.Equals("reviewing", StringComparison.OrdinalIgnoreCase) ? "open" : "closed";
            using var updReq = new HttpRequestMessage(HttpMethod.Patch, baseUrl);
            updReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _verifiedAdminToken);
            updReq.Content = new StringContent(
                JsonSerializer.Serialize(new { labels = nextLabels, state = nextState }),
                Encoding.UTF8,
                "application/json");
            using var updResp = await _http.SendAsync(updReq, ct);
            if (!updResp.IsSuccessStatusCode)
                return new AdminActionResult(false, "Promena statusa prijave nije uspela.", $"HTTP {(int)updResp.StatusCode}");

            return new AdminActionResult(true, $"{report.ReportId}: status uspešno ažuriran na '{action}'.");
        }
        catch (Exception ex)
        {
            _log.Warn($"Admin decision '{action}' failed for {report.ReportId}.", ex);
            return new AdminActionResult(false, "Greška pri obradi administratorske akcije.", ex.Message);
        }
    }

    private string? GetAdminTokenFilePath()
        => _paths is null ? null : Path.Combine(_paths.DataDirectory, "admin_session.dpapi");

    private void SaveEncryptedAdminToken(string token)
    {
        var path = GetAdminTokenFilePath();
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var bytes = Encoding.UTF8.GetBytes(token);
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(path, encrypted);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not persist DPAPI admin session token.", ex);
        }
    }

    private string? LoadEncryptedAdminToken()
    {
        var path = GetAdminTokenFilePath();
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            var encrypted = File.ReadAllBytes(path);
            var bytes = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return null;
        }
    }

    private static string ExtractSection(string body, params string[] headings)
    {
        foreach (var h in headings)
        {
            var escaped = Regex.Escape(h);
            var m = Regex.Match(body ?? string.Empty, $@"###\s*{escaped}\s*\r?\n+([\s\S]*?)(?=\r?\n###\s|$)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var val = m.Groups[1].Value.Trim();
                if (!string.IsNullOrEmpty(val) && !val.Equals("_No response_", StringComparison.OrdinalIgnoreCase))
                    return val;
            }
        }
        return string.Empty;
    }

    public void Dispose()
    {
        if (_ownsHttp) _http.Dispose();
    }
}
