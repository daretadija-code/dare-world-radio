// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DareWorldRadio.Services;

public enum VersionPlatformFilter
{
    All,
    Windows,
    Android,
    Linux,
    Shared
}

public sealed class VersionChangeItem
{
    public string Category { get; init; } = "added";
    public string Platform { get; init; } = "both";
    public string Sr { get; init; } = string.Empty;
    public string En { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> Translations { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

public sealed class VersionReleaseRecord
{
    public string Version { get; init; } = string.Empty;
    public string ReleaseDate { get; init; } = string.Empty;
    public IReadOnlyList<string> Platforms { get; init; } = Array.Empty<string>();
    public string TitleSr { get; init; } = string.Empty;
    public string TitleEn { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> TitleByLang { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public string SummarySr { get; init; } = string.Empty;
    public string SummaryEn { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> SummaryByLang { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<VersionChangeItem> Entries { get; init; } = Array.Empty<VersionChangeItem>();
}

public sealed class VersionReleaseSectionItem
{
    public string Version { get; init; } = string.Empty;
    public string ReleaseDate { get; init; } = string.Empty;
    public string SectionKey { get; init; } = string.Empty;
    public string Heading { get; init; } = string.Empty;
    public string BodyText { get; init; } = string.Empty;
    public string CopyText { get; init; } = string.Empty;
    public string CopyButtonText { get; init; } = "Kopiraj";
    public string CopyButtonAccessibleName { get; init; } = string.Empty;
    public string SectionAccessibleName { get; init; } = string.Empty;
    public string CopiedAnnouncement { get; init; } = string.Empty;
}

public sealed partial class VersionReleaseDisplayItem : ObservableObject
{
    public string Version { get; init; } = string.Empty;
    public string ReleaseDate { get; init; } = string.Empty;
    public bool IsLatest { get; init; }
    public string PlatformBadge { get; init; } = string.Empty;
    public string LatestBadge { get; init; } = string.Empty;
    public string StateExpandedText { get; init; } = "Prošireno";
    public string StateCollapsedText { get; init; } = "Skupljeno";
    public string Title { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);
    public string FormattedDetails { get; init; } = string.Empty;
    public string CopyableText { get; init; } = string.Empty;
    public string CopyVersionAccessibleName { get; init; } = string.Empty;
    public string CopyAddedSectionText { get; init; } = string.Empty;
    public string CopyFixedSectionText { get; init; } = string.Empty;
    public string CopyChangedSectionText { get; init; } = string.Empty;
    public string CopyRemovedSectionText { get; init; } = string.Empty;
    public bool HasAddedSection => !string.IsNullOrWhiteSpace(CopyAddedSectionText);
    public bool HasFixedSection => !string.IsNullOrWhiteSpace(CopyFixedSectionText);
    public bool HasChangedSection => !string.IsNullOrWhiteSpace(CopyChangedSectionText);
    public bool HasRemovedSection => !string.IsNullOrWhiteSpace(CopyRemovedSectionText);
    public IReadOnlyList<VersionReleaseSectionItem> Sections { get; init; } = Array.Empty<VersionReleaseSectionItem>();

    [ObservableProperty]
    private bool _isExpanded;

    public string ExpandedStateLabel => IsExpanded ? StateExpandedText : StateCollapsedText;

    public string ListDisplayTitle => IsLatest
        ? $"Dare World Radio {Version} ({ReleaseDate}) — {LatestBadge} [{PlatformBadge}]"
        : $"Dare World Radio {Version} ({ReleaseDate}) [{PlatformBadge}]";

    public string AccessibleLabel => $"{ListDisplayTitle}. {Title}";

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(ExpandedStateLabel));
    }

    public override string ToString() => AccessibleLabel;
}

/// <summary>
/// Loads the centralized Windows + Android release history (Catalog/version-history.json),
/// filters by platform without altering original data, and formats accessible categorized release notes.
/// </summary>
public sealed class VersionHistoryService
{
    public const string RemoteHistoryUrl =
        "https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/Catalog/version-history.json";

    private static readonly string[] CategoryOrder =
    [
        "added",
        "improved",
        "fixed",
        "changed",
        "removed",
        "optimizations"
    ];

    private readonly LogService? _log;
    private IReadOnlyList<VersionReleaseRecord> _releases = Array.Empty<VersionReleaseRecord>();

    public IReadOnlyList<VersionReleaseRecord> Releases => _releases;
    public VersionReleaseRecord? LatestRelease => _releases.Count > 0 ? _releases[0] : null;

    public VersionHistoryService(LogService? log = null)
    {
        _log = log;
        LoadBundled();
    }

    public void LoadBundled()
    {
        var json = TryReadLocalFile() ?? TryReadEmbeddedResource();
        if (!string.IsNullOrWhiteSpace(json))
        {
            var parsed = ParseJson(json);
            if (parsed.Count > 0)
            {
                _releases = parsed;
            }
        }
    }

    public async Task<bool> TryRefreshFromRemoteAsync(HttpClient? client = null, CancellationToken ct = default)
    {
        try
        {
            using var owned = client is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(10) } : null;
            var http = client ?? owned!;
            var json = await http.GetStringAsync(RemoteHistoryUrl, ct);
            var parsed = ParseJson(json);
            if (parsed.Count > 0)
            {
                _releases = parsed;
                return true;
            }
        }
        catch (Exception ex)
        {
            _log?.Warn("Could not refresh remote version-history.json; using local bundled copy.", ex);
        }
        return false;
    }

    public static string ResolveLocalizedText(
        IReadOnlyDictionary<string, string>? translations,
        string srFallback,
        string enFallback,
        string languageCode)
    {
        var lang = (languageCode ?? "en").Trim();
        var useCyrillic = string.Equals(lang, "sr-Cyrl", StringComparison.OrdinalIgnoreCase);

        if (translations is not null && translations.Count > 0)
        {
            if (translations.TryGetValue(lang, out var exact) && !string.IsNullOrWhiteSpace(exact))
                return exact;
            var baseLang = lang.Split('-', '_')[0];
            if (!string.IsNullOrWhiteSpace(baseLang) && translations.TryGetValue(baseLang, out var byBase) && !string.IsNullOrWhiteSpace(byBase))
                return useCyrillic && baseLang.Equals("sr", StringComparison.OrdinalIgnoreCase) ? LatinToCyrillic(byBase) : byBase;
        }

        var useSerbian = IsRegionalSerbianLanguage(lang);
        var raw = useSerbian && !string.IsNullOrWhiteSpace(srFallback)
            ? srFallback
            : (!string.IsNullOrWhiteSpace(enFallback) ? enFallback : srFallback);
        return useCyrillic ? LatinToCyrillic(raw) : raw;
    }

    public IReadOnlyList<VersionReleaseDisplayItem> BuildDisplayItems(
        VersionPlatformFilter filter,
        LocalizationService loc)
    {
        var langCode = loc.CurrentLanguageCode;
        var latestVersion = _releases.FirstOrDefault()?.Version;
        var list = new List<VersionReleaseDisplayItem>(_releases.Count);

        foreach (var rel in _releases)
        {
            var filteredEntries = FilterEntries(rel.Entries, filter);
            if (filteredEntries.Count == 0)
            {
                if (!MatchesReleasePlatform(rel, filter))
                    continue;
            }

            var isLatest = string.Equals(rel.Version, latestVersion, StringComparison.OrdinalIgnoreCase);
            var title = ResolveLocalizedText(rel.TitleByLang, rel.TitleSr, rel.TitleEn, langCode);
            var summary = ResolveLocalizedText(rel.SummaryByLang, rel.SummarySr, rel.SummaryEn, langCode);

            var platformBadge = FormatReleasePlatformBadge(rel.Platforms, loc);
            var latestBadge = isLatest ? loc["WhatsNew_Badge_Latest"] : string.Empty;
            var stateExpanded = loc["WhatsNew_State_Expanded"];
            var stateCollapsed = loc["WhatsNew_State_Collapsed"];
            var details = FormatReleaseDetails(rel, title, summary, platformBadge, latestBadge, filteredEntries, langCode, loc);
            var copyText = FormatSingleVersionForCopy(rel, filter, loc);
            var sections = BuildReleaseSections(rel, filteredEntries, filter, langCode, loc);

            list.Add(new VersionReleaseDisplayItem
            {
                Version = rel.Version,
                ReleaseDate = rel.ReleaseDate,
                IsLatest = isLatest,
                IsExpanded = isLatest,
                PlatformBadge = platformBadge,
                LatestBadge = latestBadge,
                StateExpandedText = stateExpanded,
                StateCollapsedText = stateCollapsed,
                Title = title,
                Summary = summary,
                FormattedDetails = details,
                CopyableText = copyText,
                CopyVersionAccessibleName = $"{loc["WhatsNew_Btn_CopyCurrent"]} — Dare World Radio {rel.Version}",
                CopyAddedSectionText = FormatSectionForCopy(rel, "added", filter, loc),
                CopyFixedSectionText = FormatSectionForCopy(rel, "fixed", filter, loc),
                CopyChangedSectionText = FormatSectionForCopy(rel, "changed", filter, loc),
                CopyRemovedSectionText = FormatSectionForCopy(rel, "removed", filter, loc),
                Sections = sections
            });
        }

        return list;
    }

    public static IReadOnlyList<VersionChangeItem> FilterEntries(
        IReadOnlyList<VersionChangeItem> entries,
        VersionPlatformFilter filter)
    {
        if (filter == VersionPlatformFilter.All)
            return entries;

        return entries.Where(e => filter switch
        {
            VersionPlatformFilter.Windows => e.Platform is "both" or "all" or "windows",
            VersionPlatformFilter.Android => e.Platform is "both" or "all" or "android",
            VersionPlatformFilter.Linux => e.Platform is "all" or "linux",
            VersionPlatformFilter.Shared => e.Platform is "both" or "all",
            _ => true
        }).ToList();
    }

    private static bool MatchesReleasePlatform(VersionReleaseRecord rel, VersionPlatformFilter filter) => filter switch
    {
        VersionPlatformFilter.All => true,
        VersionPlatformFilter.Windows => rel.Platforms.Contains("windows", StringComparer.OrdinalIgnoreCase),
        VersionPlatformFilter.Android => rel.Platforms.Contains("android", StringComparer.OrdinalIgnoreCase),
        VersionPlatformFilter.Linux => rel.Platforms.Contains("linux", StringComparer.OrdinalIgnoreCase),
        VersionPlatformFilter.Shared => rel.Platforms.Count >= 2,
        _ => true
    };

    private static string FormatReleasePlatformBadge(IReadOnlyList<string> platforms, LocalizationService loc)
    {
        var hasWin = platforms.Contains("windows", StringComparer.OrdinalIgnoreCase);
        var hasAnd = platforms.Contains("android", StringComparer.OrdinalIgnoreCase);
        var hasLin = platforms.Contains("linux", StringComparer.OrdinalIgnoreCase);
        if (hasWin && hasAnd && hasLin) return loc["WhatsNew_Platform_All3"];
        if (hasWin && hasAnd) return loc["WhatsNew_Platform_Both"];
        if (hasWin && hasLin) return "Windows + Linux";
        if (hasAnd && hasLin) return "Android + Linux";
        if (hasWin) return loc["WhatsNew_Platform_WindowsOnly"];
        if (hasAnd) return loc["WhatsNew_Platform_AndroidOnly"];
        if (hasLin) return loc["WhatsNew_Platform_LinuxOnly"];
        return loc["WhatsNew_Platform_All3"];
    }

    private static string FormatItemPlatformBadge(string platform, LocalizationService loc) => platform switch
    {
        "windows" => loc["WhatsNew_Platform_WindowsOnly"],
        "android" => loc["WhatsNew_Platform_AndroidOnly"],
        "linux" => loc["WhatsNew_Platform_LinuxOnly"],
        "all" => loc["WhatsNew_Platform_All3"],
        _ => loc["WhatsNew_Platform_Both"]
    };

    private static string FormatCategoryHeading(string category, LocalizationService loc) => category switch
    {
        "added" => loc["WhatsNew_Cat_Added"],
        "improved" => loc["WhatsNew_Cat_Improved"],
        "fixed" => loc["WhatsNew_Cat_Fixed"],
        "changed" => loc["WhatsNew_Cat_Changed"],
        "removed" => loc["WhatsNew_Cat_Removed"],
        "optimizations" => loc["WhatsNew_Cat_Optimizations"],
        _ => loc["WhatsNew_Cat_Optimizations"]
    };

    private static string FormatReleaseDetails(
        VersionReleaseRecord rel,
        string title,
        string summary,
        string platformBadge,
        string latestBadge,
        IReadOnlyList<VersionChangeItem> entries,
        string langCode,
        LocalizationService loc)
    {
        var sb = new StringBuilder();
        sb.Append($"Dare World Radio {rel.Version} — {rel.ReleaseDate}");
        if (!string.IsNullOrWhiteSpace(latestBadge))
            sb.Append($" ({latestBadge})");
        sb.AppendLine($" [{platformBadge}]");
        if (!string.IsNullOrWhiteSpace(title))
            sb.AppendLine(title);
        if (!string.IsNullOrWhiteSpace(summary))
        {
            sb.AppendLine();
            sb.AppendLine(summary);
        }

        (Func<VersionChangeItem, bool> Predicate, string HeadingKey)[] platformGroups =
        [
            (e => string.Equals(e.Platform, "all", StringComparison.OrdinalIgnoreCase) || string.Equals(e.Platform, "both", StringComparison.OrdinalIgnoreCase), "WhatsNew_Sec_Shared"),
            (e => string.Equals(e.Platform, "windows", StringComparison.OrdinalIgnoreCase), "WhatsNew_Sec_Windows"),
            (e => string.Equals(e.Platform, "android", StringComparison.OrdinalIgnoreCase), "WhatsNew_Sec_Android"),
            (e => string.Equals(e.Platform, "linux", StringComparison.OrdinalIgnoreCase), "WhatsNew_Sec_Linux")
        ];

        foreach (var (predicate, headingKey) in platformGroups)
        {
            var groupEntries = entries
                .Where(predicate)
                .ToList();
            if (groupEntries.Count == 0) continue;

            sb.AppendLine();
            sb.AppendLine($"=== {loc[headingKey]} ===");

            foreach (var cat in CategoryOrder)
            {
                var catItems = groupEntries
                    .Where(e => string.Equals(e.Category, cat, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (catItems.Count == 0) continue;

                sb.AppendLine($"  [{FormatCategoryHeading(cat, loc)}]");
                foreach (var item in catItems)
                {
                    var text = ResolveLocalizedText(item.Translations, item.Sr, item.En, langCode);
                    var badge = FormatItemPlatformBadge(item.Platform, loc);
                    sb.AppendLine($"  • [{badge}] {text}");
                }
            }
        }

        return sb.ToString().TrimEnd();
    }

    public static string NormalizeToFourSectionBucket(string category) => (category ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "added" => "added",
        "fixed" => "fixed",
        "removed" => "removed",
        _ => "changed" // improved, changed, optimizations -> Šta je izmenjeno
    };

    private static string GetFourSectionHeading(string bucket, LocalizationService loc) => bucket switch
    {
        "added" => loc["WhatsNew_Sec4_New"],
        "fixed" => loc["WhatsNew_Sec4_Fixed"],
        "removed" => loc["WhatsNew_Sec4_Removed"],
        _ => loc["WhatsNew_Sec4_Changed"]
    };

    /// <summary>
    /// Formats a single version cleanly for Telegram, email, and screen readers (without technical clutter),
    /// organized into the 4 standard sections: Šta je novo, Šta je popravljeno, Šta je izmenjeno, Šta je uklonjeno.
    /// </summary>
    public string FormatSingleVersionForCopy(
        VersionReleaseRecord rel,
        VersionPlatformFilter filter,
        LocalizationService loc)
    {
        var langCode = loc.CurrentLanguageCode;
        var entries = FilterEntries(rel.Entries, filter);
        var title = ResolveLocalizedText(rel.TitleByLang, rel.TitleSr, rel.TitleEn, langCode);
        var summary = ResolveLocalizedText(rel.SummaryByLang, rel.SummarySr, rel.SummaryEn, langCode);

        var sb = new StringBuilder();
        sb.AppendLine($"Dare World Radio {rel.Version} ({rel.ReleaseDate})");
        if (!string.IsNullOrWhiteSpace(title))
            sb.AppendLine(title);
        if (!string.IsNullOrWhiteSpace(summary))
        {
            sb.AppendLine();
            sb.AppendLine(summary);
        }

        string[] buckets = ["added", "fixed", "changed", "removed"];
        foreach (var bucket in buckets)
        {
            var bucketItems = entries.Where(e => NormalizeToFourSectionBucket(e.Category) == bucket).ToList();
            if (bucketItems.Count == 0) continue;

            sb.AppendLine();
            sb.AppendLine($"{GetFourSectionHeading(bucket, loc)}:");
            foreach (var item in bucketItems)
            {
                var text = ResolveLocalizedText(item.Translations, item.Sr, item.En, langCode);
                var badge = FormatItemPlatformBadge(item.Platform, loc);
                sb.AppendLine($"- [{badge}] {text}");
            }
        }

        return sb.ToString().Trim();
    }

    public string FormatSectionForCopy(
        VersionReleaseRecord rel,
        string sectionBucket,
        VersionPlatformFilter filter,
        LocalizationService loc)
    {
        var langCode = loc.CurrentLanguageCode;
        var bucket = NormalizeToFourSectionBucket(sectionBucket);
        var entries = FilterEntries(rel.Entries, filter)
            .Where(e => NormalizeToFourSectionBucket(e.Category) == bucket)
            .ToList();
        if (entries.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        sb.AppendLine($"Dare World Radio {rel.Version} ({rel.ReleaseDate}) — {GetFourSectionHeading(bucket, loc)}:");
        foreach (var item in entries)
        {
            var text = ResolveLocalizedText(item.Translations, item.Sr, item.En, langCode);
            var badge = FormatItemPlatformBadge(item.Platform, loc);
            sb.AppendLine($"- [{badge}] {text}");
        }
        return sb.ToString().Trim();
    }

    private IReadOnlyList<VersionReleaseSectionItem> BuildReleaseSections(
        VersionReleaseRecord rel,
        IReadOnlyList<VersionChangeItem> filteredEntries,
        VersionPlatformFilter filter,
        string langCode,
        LocalizationService loc)
    {
        var copyLabel = loc["WhatsNew_Btn_Copy"];
        if (string.IsNullOrWhiteSpace(copyLabel) || copyLabel == "WhatsNew_Btn_Copy")
            copyLabel = "Kopiraj";

        var result = new List<VersionReleaseSectionItem>(4);
        string[] buckets = ["added", "fixed", "changed", "removed"];
        foreach (var bucket in buckets)
        {
            var items = filteredEntries
                .Where(e => NormalizeToFourSectionBucket(e.Category) == bucket)
                .ToList();
            if (items.Count == 0) continue;

            var heading = GetFourSectionHeading(bucket, loc);
            var bodySb = new StringBuilder();
            foreach (var item in items)
            {
                var text = ResolveLocalizedText(item.Translations, item.Sr, item.En, langCode);
                var badge = FormatItemPlatformBadge(item.Platform, loc);
                bodySb.AppendLine($"• [{badge}] {text}");
            }

            var copyText = FormatSectionForCopy(rel, bucket, filter, loc);
            var copiedAnnouncement = loc.Format("WhatsNew_Msg_SectionCopied", heading, rel.Version);
            if (string.IsNullOrWhiteSpace(copiedAnnouncement) || copiedAnnouncement == "WhatsNew_Msg_SectionCopied")
                copiedAnnouncement = loc["WhatsNew_Msg_Copied"];

            result.Add(new VersionReleaseSectionItem
            {
                Version = rel.Version,
                ReleaseDate = rel.ReleaseDate,
                SectionKey = bucket,
                Heading = heading,
                BodyText = bodySb.ToString().TrimEnd(),
                CopyText = copyText,
                CopyButtonText = copyLabel,
                CopyButtonAccessibleName = $"{copyLabel}: {heading} — Dare World Radio {rel.Version}",
                SectionAccessibleName = $"{heading} — Dare World Radio {rel.Version}",
                CopiedAnnouncement = copiedAnnouncement
            });
        }

        return result;
    }

    /// <summary>
    /// Formats the complete history of all versions cleanly separated by version headers,
    /// ready to paste into Telegram, email, or notes.
    /// </summary>
    public string FormatAllVersionsForCopy(VersionPlatformFilter filter, LocalizationService loc)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Dare World Radio — {loc["WhatsNew_AllVersionsHeading"]}");
        sb.AppendLine(new string('=', 48));

        foreach (var rel in _releases)
        {
            var entries = FilterEntries(rel.Entries, filter);
            if (entries.Count == 0 && !MatchesReleasePlatform(rel, filter))
                continue;

            sb.AppendLine();
            sb.AppendLine(FormatSingleVersionForCopy(rel, filter, loc));
            sb.AppendLine();
            sb.AppendLine(new string('-', 40));
        }

        return sb.ToString().Trim();
    }

    public static IReadOnlyList<VersionReleaseRecord> ParseJson(string json)
    {
        var result = new List<VersionReleaseRecord>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("releases", out var releasesEl) ||
            releasesEl.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var r in releasesEl.EnumerateArray())
        {
            var version = r.TryGetProperty("version", out var vEl) ? vEl.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(version)) continue;

            var date = r.TryGetProperty("releaseDate", out var dEl) ? dEl.GetString() ?? "" : "";
            var platforms = new List<string>();
            if (r.TryGetProperty("platforms", out var pEl) && pEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in pEl.EnumerateArray())
                {
                    var pv = p.GetString();
                    if (!string.IsNullOrWhiteSpace(pv)) platforms.Add(pv.Trim().ToLowerInvariant());
                }
            }

            var titleMap = ReadLocalizedMap(r, "title");
            var summaryMap = ReadLocalizedMap(r, "summary");
            var titleSr = titleMap.GetValueOrDefault("sr", string.Empty);
            var titleEn = titleMap.GetValueOrDefault("en", string.Empty);
            var summarySr = summaryMap.GetValueOrDefault("sr", string.Empty);
            var summaryEn = summaryMap.GetValueOrDefault("en", string.Empty);
            var entries = new List<VersionChangeItem>();
            if (r.TryGetProperty("entries", out var eArr) && eArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in eArr.EnumerateArray())
                {
                    var cat = e.TryGetProperty("category", out var cEl) ? cEl.GetString() ?? "added" : "added";
                    var plat = e.TryGetProperty("platform", out var plEl) ? plEl.GetString() ?? "both" : "both";
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in e.EnumerateObject())
                    {
                        if (prop.Name.Equals("category", StringComparison.OrdinalIgnoreCase) ||
                            prop.Name.Equals("platform", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (prop.Value.ValueKind == JsonValueKind.String)
                        {
                            var val = prop.Value.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(val)) map[prop.Name] = val;
                        }
                    }
                    var sr = map.GetValueOrDefault("sr", string.Empty);
                    var en = map.GetValueOrDefault("en", string.Empty);
                    if (map.Count == 0) continue;
                    entries.Add(new VersionChangeItem
                    {
                        Category = cat.Trim().ToLowerInvariant(),
                        Platform = plat.Trim().ToLowerInvariant(),
                        Sr = sr,
                        En = en,
                        Translations = map
                    });
                }
            }

            result.Add(new VersionReleaseRecord
            {
                Version = version.Trim(),
                ReleaseDate = date.Trim(),
                Platforms = platforms,
                TitleSr = titleSr,
                TitleEn = titleEn,
                TitleByLang = titleMap,
                SummarySr = summarySr,
                SummaryEn = summaryEn,
                SummaryByLang = summaryMap,
                Entries = entries
            });
        }

        return result;
    }

    private static Dictionary<string, string> ReadLocalizedMap(JsonElement parent, string propName)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!parent.TryGetProperty(propName, out var obj) || obj.ValueKind != JsonValueKind.Object)
            return map;
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.String)
            {
                var val = prop.Value.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(val)) map[prop.Name] = val;
            }
        }
        return map;
    }

    private static string? TryReadLocalFile()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "Resources", "Catalog", "version-history.json"),
            Path.Combine(AppContext.BaseDirectory, "Catalog", "version-history.json")
        ];
        foreach (var path in candidates)
        {
            try
            {
                if (File.Exists(path))
                    return File.ReadAllText(path, Encoding.UTF8);
            }
            catch { }
        }
        return null;
    }

    private static string? TryReadEmbeddedResource()
    {
        try
        {
            var asm = typeof(VersionHistoryService).Assembly;
            using var stream = asm.GetManifestResourceStream("DareWorldRadio.Catalog.version-history.json");
            if (stream is null) return null;
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch
        {
            return null;
        }
    }

    private static bool IsRegionalSerbianLanguage(string? langCode)
    {
        var norm = LocalizationService.NormalizeLanguageCode(langCode);
        return norm is "sr-Latn" or "sr-Cyrl" or "hr" or "bs" or "sl" or "mk";
    }

    private static string LatinToCyrillic(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        // Preserve technical English tokens inside Serbian Cyrillic cleanly
        var sb = new StringBuilder(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            if (i + 1 < input.Length)
            {
                var pair = input.Substring(i, 2);
                string? mappedPair = pair switch
                {
                    "LJ" => "Љ", "Lj" => "Љ", "lj" => "љ",
                    "NJ" => "Њ", "Nj" => "Њ", "nj" => "њ",
                    "DŽ" => "Џ", "Dž" => "Џ", "dž" => "џ",
                    _ => null
                };
                if (mappedPair is not null)
                {
                    sb.Append(mappedPair);
                    i += 2;
                    continue;
                }
            }
            sb.Append(input[i] switch
            {
                'A' => 'А', 'B' => 'Б', 'V' => 'В', 'G' => 'Г', 'D' => 'Д', 'Đ' => 'Ђ',
                'E' => 'Е', 'Ž' => 'Ж', 'Z' => 'З', 'I' => 'И', 'J' => 'Ј', 'K' => 'К',
                'L' => 'Л', 'M' => 'М', 'N' => 'Н', 'O' => 'О', 'P' => 'П', 'R' => 'Р',
                'S' => 'С', 'T' => 'Т', 'Ć' => 'Ћ', 'U' => 'У', 'F' => 'Ф', 'H' => 'Х',
                'C' => 'Ц', 'Č' => 'Ч', 'Š' => 'Ш',
                'a' => 'а', 'b' => 'б', 'v' => 'в', 'g' => 'г', 'd' => 'д', 'đ' => 'ђ',
                'e' => 'е', 'ž' => 'ж', 'z' => 'з', 'i' => 'и', 'j' => 'ј', 'k' => 'к',
                'l' => 'л', 'm' => 'м', 'n' => 'н', 'o' => 'о', 'p' => 'п', 'r' => 'р',
                's' => 'с', 't' => 'т', 'ć' => 'ћ', 'u' => 'у', 'f' => 'ф', 'h' => 'х',
                'c' => 'ц', 'č' => 'ч', 'š' => 'ш',
                var ch => ch
            });
            i++;
        }
        return sb.ToString();
    }
}
