// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DareWorldRadio.Services;

public enum ReleaseAssetKind
{
    SetupExe,
    PortableZip,
    UpdateZip,
    AndroidApk,
    LinuxDeb,
    LinuxRpm,
    LinuxAppImage,
    LinuxPortableTarGz,
    Auxiliary
}

public sealed class ReleaseAssetDownloadInfo
{
    public string FileName { get; set; } = string.Empty;
    public ReleaseAssetKind Kind { get; set; }
    public long DownloadCount { get; set; }
    public long SizeBytes { get; set; }

    [JsonIgnore]
    public string FileTypeLabel => Kind switch
    {
        ReleaseAssetKind.SetupExe => "Setup EXE",
        ReleaseAssetKind.PortableZip => "Portable ZIP",
        ReleaseAssetKind.UpdateZip => "Update ZIP",
        ReleaseAssetKind.AndroidApk => "Android APK",
        ReleaseAssetKind.LinuxDeb => "Linux DEB (amd64)",
        ReleaseAssetKind.LinuxRpm => "Linux RPM (x86_64)",
        ReleaseAssetKind.LinuxAppImage => "Linux AppImage (x86_64)",
        ReleaseAssetKind.LinuxPortableTarGz => "Linux Portable tar.gz",
        _ => "Ostalo"
    };
}

public sealed class ReleaseDownloadInfo
{
    public string Version { get; set; } = string.Empty;
    public string TagName { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty; // "Windows", "Android", or "Linux"
    public DateTime PublishedAtUtc { get; set; }
    public bool IsPrerelease { get; set; }
    public long SetupDownloads { get; set; }
    public long PortableDownloads { get; set; }
    public long UpdateZipDownloads { get; set; }
    public long ApkDownloads { get; set; }
    public long LinuxDebDownloads { get; set; }
    public long LinuxRpmDownloads { get; set; }
    public long LinuxAppImageDownloads { get; set; }
    public long LinuxPortableDownloads { get; set; }
    public long TotalPackageDownloads { get; set; }
    public List<ReleaseAssetDownloadInfo> Assets { get; set; } = [];

    [JsonIgnore]
    public string PublishedDateDisplay =>
        PublishedAtUtc == DateTime.MinValue
            ? "—"
            : PublishedAtUtc.ToLocalTime().ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture);

    [JsonIgnore]
    public string FileTypesSummary
    {
        get
        {
            var types = Assets
                .Where(a => a.Kind != ReleaseAssetKind.Auxiliary)
                .Select(a => $"{a.FileTypeLabel}: {a.DownloadCount:N0}")
                .ToList();
            return types.Count > 0 ? string.Join(" | ", types) : "—";
        }
    }

    [JsonIgnore]
    public string AccessibleLabel =>
        $"Verzija {Version}, {Platform}, objavljeno {PublishedDateDisplay}, preuzimanja: {TotalPackageDownloads:N0}. Datoteke: {FileTypesSummary}";
}

public sealed class VersionPlatformComparisonRow
{
    public string Version { get; set; } = string.Empty;
    public long WindowsDownloads { get; set; }
    public long AndroidDownloads { get; set; }
    public long LinuxDownloads { get; set; }
    public long CombinedDownloads => WindowsDownloads + AndroidDownloads + LinuxDownloads;
    public string WindowsDate { get; set; } = "—";
    public string AndroidDate { get; set; } = "—";
    public string LinuxDate { get; set; } = "—";

    [JsonIgnore]
    public string AccessibleLabel =>
        $"Verzija {Version}: Windows {WindowsDownloads:N0} ({WindowsDate}), Android {AndroidDownloads:N0} ({AndroidDate}), Linux {LinuxDownloads:N0} ({LinuxDate}), ukupno {CombinedDownloads:N0}";
}

public sealed class DownloadStatisticsSnapshot
{
    public int SchemaVersion { get; set; } = 2;
    public DateTime FetchedAtUtc { get; set; }
    public long TotalWindowsDownloads { get; set; }
    public long WindowsSetupDownloads { get; set; }
    public long WindowsPortableDownloads { get; set; }
    public long WindowsUpdateZipDownloads { get; set; }
    public long WindowsUpdateReleasesDownloads { get; set; }
    public string LatestWindowsVersion { get; set; } = string.Empty;
    public string LatestWindowsDate { get; set; } = "—";
    public long LatestWindowsDownloads { get; set; }

    public long TotalAndroidDownloads { get; set; }
    public long AndroidApkDownloads { get; set; }
    public long AndroidUpdateReleasesDownloads { get; set; }
    public string LatestAndroidVersion { get; set; } = string.Empty;
    public string LatestAndroidDate { get; set; } = "—";
    public long LatestAndroidDownloads { get; set; }

    public long TotalLinuxDownloads { get; set; }
    public long LinuxDebDownloads { get; set; }
    public long LinuxRpmDownloads { get; set; }
    public long LinuxAppImageDownloads { get; set; }
    public long LinuxPortableDownloads { get; set; }
    public long LinuxUpdateReleasesDownloads { get; set; }
    public string LatestLinuxVersion { get; set; } = string.Empty;
    public string LatestLinuxDate { get; set; } = "—";
    public long LatestLinuxDownloads { get; set; }

    public long TotalCombinedDownloads { get; set; }
    public List<ReleaseDownloadInfo> WindowsReleases { get; set; } = [];
    public List<ReleaseDownloadInfo> AndroidReleases { get; set; } = [];
    public List<ReleaseDownloadInfo> LinuxReleases { get; set; } = [];
    public List<ReleaseDownloadInfo> AllReleasesHistory { get; set; } = [];
    public List<VersionPlatformComparisonRow> VersionComparisons { get; set; } = [];
}

public sealed class DownloadStatsLoadResult
{
    public DownloadStatisticsSnapshot? Snapshot { get; init; }
    public bool FromCache { get; init; }
    public bool GitHubUnavailableFallback { get; init; }
    public string? WarningMessage { get; init; }
}

/// <summary>
/// Fetches, aggregates, and caches complete GitHub release download statistics for both
/// Dare World Radio Windows and Dare World Radio Android repositories (all releases from v1.0 onward).
/// Counts ONLY real application package downloads (.exe, Portable/Update .zip, .apk) — excluding
/// auxiliary metadata files (update-manifest.json, SHA256SUMS.txt, catalog.db.gz) so automatic
/// update checks never distort download totals.
/// </summary>
public sealed class GitHubDownloadStatsService : IDisposable
{
    public const string WindowsReleasesApiTemplate =
        "https://api.github.com/repos/daretadija-code/dare-world-radio/releases?per_page=100&page={0}";
    public const string AndroidReleasesApiTemplate =
        "https://api.github.com/repos/daretadija-code/dare-world-radio-android/releases?per_page=100&page={0}";
    public const string LinuxReleasesApiTemplate =
        "https://api.github.com/repos/daretadija-code/dare-world-radio-linux/releases?per_page=100&page={0}";

    public static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromHours(6);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _cacheFilePath;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private bool _disposed;

    public GitHubDownloadStatsService(AppPaths paths, LogService log, HttpClient? httpClient = null)
    {
        _log = log;
        paths.EnsureDirectoriesExist();
        _cacheFilePath = Path.Combine(paths.DataDirectory, "download_stats_cache.json");

        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttp = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                ConnectTimeout = TimeSpan.FromSeconds(10)
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(18)
            };
            _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");
            _ownsHttp = true;
        }
    }

    public DownloadStatisticsSnapshot? TryLoadCachedSnapshot()
    {
        try
        {
            if (!File.Exists(_cacheFilePath)) return null;
            var json = File.ReadAllText(_cacheFilePath, Encoding.UTF8);
            var snap = JsonSerializer.Deserialize<DownloadStatisticsSnapshot>(json, JsonOpts);
            return snap is not null && snap.SchemaVersion >= 2 && snap.FetchedAtUtc != DateTime.MinValue ? snap : null;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not read cached GitHub download statistics.", ex);
            return null;
        }
    }

    public Task<DownloadStatsLoadResult> LoadStatisticsAsync(bool forceRefresh = false, CancellationToken ct = default)
        => LoadStatisticsAsync(forceRefresh, includePrereleases: false, ct);

    public async Task<DownloadStatsLoadResult> LoadStatisticsAsync(
        bool forceRefresh,
        bool includePrereleases,
        CancellationToken ct = default)
    {
        var cached = TryLoadCachedSnapshot();
        if (!forceRefresh && cached is not null && (DateTime.UtcNow - cached.FetchedAtUtc) < DefaultCacheTtl)
        {
            return new DownloadStatsLoadResult
            {
                Snapshot = cached,
                FromCache = true,
                GitHubUnavailableFallback = false
            };
        }

        try
        {
            var winTask = FetchAllPlatformReleasesAsync(WindowsReleasesApiTemplate, "Windows", includePrereleases, ct);
            var andTask = FetchAllPlatformReleasesAsync(AndroidReleasesApiTemplate, "Android", includePrereleases, ct);
            var linTask = FetchAllPlatformReleasesAsync(LinuxReleasesApiTemplate, "Linux", includePrereleases, ct);
            await Task.WhenAll(winTask, andTask, linTask);

            var snapshot = BuildSnapshot(await winTask, await andTask, await linTask, DateTime.UtcNow);
            SaveCacheSafe(snapshot);
            return new DownloadStatsLoadResult
            {
                Snapshot = snapshot,
                FromCache = false,
                GitHubUnavailableFallback = false
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _log.Warn($"GitHub download statistics refresh failed: {ex.Message}");
            if (cached is not null)
            {
                return new DownloadStatsLoadResult
                {
                    Snapshot = cached,
                    FromCache = true,
                    GitHubUnavailableFallback = true,
                    WarningMessage = ex.Message
                };
            }
            return new DownloadStatsLoadResult
            {
                Snapshot = null,
                FromCache = false,
                GitHubUnavailableFallback = true,
                WarningMessage = ex.Message
            };
        }
    }

    private async Task<List<ReleaseDownloadInfo>> FetchAllPlatformReleasesAsync(
        string urlTemplate,
        string platform,
        bool includePrereleases,
        CancellationToken ct)
    {
        var releases = new List<ReleaseDownloadInfo>();
        for (var page = 1; page <= 15; page++)
        {
            var url = string.Format(CultureInfo.InvariantCulture, urlTemplate, page);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            req.Headers.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");

            using var resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"GitHub API returned HTTP {(int)resp.StatusCode} for {platform} releases.");
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var pageItems = ParseReleasesPageJson(json, platform, includePrereleases);
            releases.AddRange(pageItems);

            // GitHub returns fewer than 100 items on the last page
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() < 100)
                break;
        }
        return releases;
    }

    public static List<ReleaseDownloadInfo> ParseReleasesPageJson(string json, string platform, bool includePrereleases = true)
    {
        var list = new List<ReleaseDownloadInfo>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;

        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            if (rel.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
                continue;

            var isPrerelease = rel.TryGetProperty("prerelease", out var pp) && pp.ValueKind == JsonValueKind.True;
            if (isPrerelease && !includePrereleases)
                continue;

            var tag = rel.TryGetProperty("tag_name", out var tp) ? (tp.GetString() ?? string.Empty).Trim() : string.Empty;
            var version = NormalizeVersionTag(tag);
            if (string.IsNullOrWhiteSpace(version)) continue;

            var pubStr = rel.TryGetProperty("published_at", out var pubP) ? pubP.GetString() : null;
            DateTime.TryParse(pubStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var publishedAt);

            var info = new ReleaseDownloadInfo
            {
                Version = version,
                TagName = tag,
                Platform = platform,
                PublishedAtUtc = publishedAt,
                IsPrerelease = isPrerelease
            };

            if (rel.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assetsProp.EnumerateArray())
                {
                    var name = a.TryGetProperty("name", out var np) ? (np.GetString() ?? string.Empty).Trim() : string.Empty;
                    var count = a.TryGetProperty("download_count", out var dp) && dp.TryGetInt64(out var c) ? c : 0;
                    var size = a.TryGetProperty("size", out var sp) && sp.TryGetInt64(out var s) ? s : 0;
                    var kind = ClassifyAsset(name, platform);

                    info.Assets.Add(new ReleaseAssetDownloadInfo
                    {
                        FileName = name,
                        Kind = kind,
                        DownloadCount = count,
                        SizeBytes = size
                    });

                    switch (kind)
                    {
                        case ReleaseAssetKind.SetupExe:
                            info.SetupDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.PortableZip:
                            info.PortableDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.UpdateZip:
                            info.UpdateZipDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.AndroidApk:
                            info.ApkDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.LinuxDeb:
                            info.LinuxDebDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.LinuxRpm:
                            info.LinuxRpmDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.LinuxAppImage:
                            info.LinuxAppImageDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                        case ReleaseAssetKind.LinuxPortableTarGz:
                            info.LinuxPortableDownloads += count;
                            info.TotalPackageDownloads += count;
                            break;
                    }
                }
            }

            list.Add(info);
        }

        return list;
    }

    public static ReleaseAssetKind ClassifyAsset(string fileName, string platform)
    {
        var lower = (fileName ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(lower)) return ReleaseAssetKind.Auxiliary;

        if (lower.EndsWith(".json", StringComparison.Ordinal) ||
            lower.EndsWith(".txt", StringComparison.Ordinal) ||
            lower.Contains("sha256", StringComparison.Ordinal) ||
            lower.Contains("catalog", StringComparison.Ordinal) ||
            lower.EndsWith(".sig", StringComparison.Ordinal) ||
            lower.EndsWith(".asc", StringComparison.Ordinal))
        {
            return ReleaseAssetKind.Auxiliary;
        }

        if (platform.Equals("Android", StringComparison.OrdinalIgnoreCase) &&
            lower.EndsWith(".apk", StringComparison.Ordinal))
            return ReleaseAssetKind.AndroidApk;

        if (platform.Equals("Linux", StringComparison.OrdinalIgnoreCase))
        {
            if (lower.EndsWith(".deb", StringComparison.Ordinal))
                return ReleaseAssetKind.LinuxDeb;
            if (lower.EndsWith(".rpm", StringComparison.Ordinal))
                return ReleaseAssetKind.LinuxRpm;
            if (lower.EndsWith(".appimage", StringComparison.Ordinal))
                return ReleaseAssetKind.LinuxAppImage;
            if (lower.EndsWith(".tar.gz", StringComparison.Ordinal) || lower.EndsWith(".tgz", StringComparison.Ordinal))
                return ReleaseAssetKind.LinuxPortableTarGz;
            return ReleaseAssetKind.Auxiliary;
        }

        if (platform.Equals("Windows", StringComparison.OrdinalIgnoreCase))
        {
            if (lower.EndsWith(".exe", StringComparison.Ordinal))
                return ReleaseAssetKind.SetupExe;
            if (lower.EndsWith(".zip", StringComparison.Ordinal))
            {
                if (lower.Contains("update", StringComparison.Ordinal))
                    return ReleaseAssetKind.UpdateZip;
                return ReleaseAssetKind.PortableZip;
            }
        }

        return ReleaseAssetKind.Auxiliary;
    }

    public static DownloadStatisticsSnapshot BuildSnapshot(
        IReadOnlyList<ReleaseDownloadInfo> windowsReleases,
        IReadOnlyList<ReleaseDownloadInfo> androidReleases,
        DateTime fetchedAtUtc)
        => BuildSnapshot(windowsReleases, androidReleases, [], fetchedAtUtc);

    public static DownloadStatisticsSnapshot BuildSnapshot(
        IReadOnlyList<ReleaseDownloadInfo> windowsReleases,
        IReadOnlyList<ReleaseDownloadInfo> androidReleases,
        IReadOnlyList<ReleaseDownloadInfo> linuxReleases,
        DateTime fetchedAtUtc)
    {
        var winSorted = windowsReleases
            .OrderByDescending(r => ParseVersionTuple(r.Version))
            .ThenByDescending(r => r.PublishedAtUtc)
            .ToList();
        var andSorted = androidReleases
            .OrderByDescending(r => ParseVersionTuple(r.Version))
            .ThenByDescending(r => r.PublishedAtUtc)
            .ToList();
        var linSorted = linuxReleases
            .OrderByDescending(r => ParseVersionTuple(r.Version))
            .ThenByDescending(r => r.PublishedAtUtc)
            .ToList();

        var winTotal = winSorted.Sum(r => r.TotalPackageDownloads);
        var winSetup = winSorted.Sum(r => r.SetupDownloads);
        var winPortable = winSorted.Sum(r => r.PortableDownloads);
        var winUpdateZip = winSorted.Sum(r => r.UpdateZipDownloads);
        var winUpdateReleases = winSorted.Count > 1
            ? winSorted.Take(winSorted.Count - 1).Sum(r => r.TotalPackageDownloads)
            : 0;

        var andTotal = andSorted.Sum(r => r.TotalPackageDownloads);
        var andApk = andSorted.Sum(r => r.ApkDownloads);
        var andUpdateReleases = andSorted.Count > 1
            ? andSorted.Take(andSorted.Count - 1).Sum(r => r.TotalPackageDownloads)
            : 0;

        var linTotal = linSorted.Sum(r => r.TotalPackageDownloads);
        var linDeb = linSorted.Sum(r => r.LinuxDebDownloads);
        var linRpm = linSorted.Sum(r => r.LinuxRpmDownloads);
        var linAppImage = linSorted.Sum(r => r.LinuxAppImageDownloads);
        var linPortable = linSorted.Sum(r => r.LinuxPortableDownloads);
        var linUpdateReleases = linSorted.Count > 1
            ? linSorted.Take(linSorted.Count - 1).Sum(r => r.TotalPackageDownloads)
            : 0;

        var latestWin = winSorted.FirstOrDefault();
        var latestAnd = andSorted.FirstOrDefault();
        var latestLin = linSorted.FirstOrDefault();

        var allHistory = winSorted
            .Concat(andSorted)
            .Concat(linSorted)
            .OrderByDescending(r => ParseVersionTuple(r.Version))
            .ThenByDescending(r => r.PublishedAtUtc)
            .ThenBy(r => r.Platform, StringComparer.Ordinal)
            .ToList();

        var winByVer = winSorted
            .GroupBy(r => r.Version, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var andByVer = andSorted
            .GroupBy(r => r.Version, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var linByVer = linSorted
            .GroupBy(r => r.Version, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var allVersions = winByVer.Keys
            .Union(andByVer.Keys, StringComparer.OrdinalIgnoreCase)
            .Union(linByVer.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(ParseVersionTuple)
            .ToList();

        var comparisons = allVersions.Select(v =>
        {
            winByVer.TryGetValue(v, out var wr);
            andByVer.TryGetValue(v, out var ar);
            linByVer.TryGetValue(v, out var lr);
            return new VersionPlatformComparisonRow
            {
                Version = v,
                WindowsDownloads = wr?.TotalPackageDownloads ?? 0,
                AndroidDownloads = ar?.TotalPackageDownloads ?? 0,
                LinuxDownloads = lr?.TotalPackageDownloads ?? 0,
                WindowsDate = wr?.PublishedDateDisplay ?? "—",
                AndroidDate = ar?.PublishedDateDisplay ?? "—",
                LinuxDate = lr?.PublishedDateDisplay ?? "—"
            };
        }).ToList();

        return new DownloadStatisticsSnapshot
        {
            SchemaVersion = 2,
            FetchedAtUtc = fetchedAtUtc,
            TotalWindowsDownloads = winTotal,
            WindowsSetupDownloads = winSetup,
            WindowsPortableDownloads = winPortable,
            WindowsUpdateZipDownloads = winUpdateZip,
            WindowsUpdateReleasesDownloads = winUpdateReleases,
            LatestWindowsVersion = latestWin?.Version ?? LicenseContentProvider.AppVersion,
            LatestWindowsDate = latestWin?.PublishedDateDisplay ?? "—",
            LatestWindowsDownloads = latestWin?.TotalPackageDownloads ?? 0,
            TotalAndroidDownloads = andTotal,
            AndroidApkDownloads = andApk,
            AndroidUpdateReleasesDownloads = andUpdateReleases,
            LatestAndroidVersion = latestAnd?.Version ?? LicenseContentProvider.AppVersion,
            LatestAndroidDate = latestAnd?.PublishedDateDisplay ?? "—",
            LatestAndroidDownloads = latestAnd?.TotalPackageDownloads ?? 0,
            TotalLinuxDownloads = linTotal,
            LinuxDebDownloads = linDeb,
            LinuxRpmDownloads = linRpm,
            LinuxAppImageDownloads = linAppImage,
            LinuxPortableDownloads = linPortable,
            LinuxUpdateReleasesDownloads = linUpdateReleases,
            LatestLinuxVersion = latestLin?.Version ?? LicenseContentProvider.AppVersion,
            LatestLinuxDate = latestLin?.PublishedDateDisplay ?? "—",
            LatestLinuxDownloads = latestLin?.TotalPackageDownloads ?? 0,
            TotalCombinedDownloads = winTotal + andTotal + linTotal,
            WindowsReleases = winSorted,
            AndroidReleases = andSorted,
            LinuxReleases = linSorted,
            AllReleasesHistory = allHistory,
            VersionComparisons = comparisons
        };
    }

    public static string NormalizeVersionTag(string tag)
    {
        var s = (tag ?? string.Empty).Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            s = s[1..];
        return s.Trim();
    }

    public static (int Major, int Minor, int Patch) ParseVersionTuple(string version)
    {
        var clean = NormalizeVersionTag(version).Split('-')[0];
        var parts = clean.Split('.');
        int p0 = parts.Length > 0 && int.TryParse(parts[0], out var v0) ? v0 : 0;
        int p1 = parts.Length > 1 && int.TryParse(parts[1], out var v1) ? v1 : 0;
        int p2 = parts.Length > 2 && int.TryParse(parts[2], out var v2) ? v2 : 0;
        return (p0, p1, p2);
    }

    private void SaveCacheSafe(DownloadStatisticsSnapshot snapshot)
    {
        try
        {
            var json = JsonSerializer.Serialize(snapshot, JsonOpts);
            File.WriteAllText(_cacheFilePath, json, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            _log.Warn("Could not persist GitHub download statistics cache.", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_ownsHttp)
        {
            try { _http.Dispose(); } catch { }
        }
    }
}
