// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DareWorldRadio.Services;

public enum UpdateKind
{
    SmallUpdate,
    MajorUpdate
}

public enum UpdateDeliveryMode
{
    SilentInstaller,
    SmallPatchZip,
    PortableZip
}

public enum UpdateErrorKind
{
    None,
    NoInternet,
    GitHubRateLimited,
    GitHubUnavailable,
    Timeout,
    TlsError,
    ManifestInvalid,
    ChecksumInvalid,
    DownloadFailed,
    Cancelled,
    AlreadyRunning,
    Other
}

public sealed record UpdateProgressReport(double Percent, string StageKey);

public sealed class UpdateReleaseInfo
{
    public string TagName { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string ReleaseName { get; init; } = string.Empty;
    public string ReleaseNotes { get; init; } = string.Empty;
    public string HtmlUrl { get; init; } = string.Empty;
    public DateTime? PublishedAtUtc { get; init; }
    public string PackageFileName { get; init; } = string.Empty;
    public string PackageDownloadUrl { get; init; } = string.Empty;
    public long PackageSizeBytes { get; init; }
    public string ExpectedSha256 { get; init; } = string.Empty;
    public bool IsPortablePackage { get; init; }
    public UpdateKind UpdateKind { get; init; } = UpdateKind.SmallUpdate;
    public UpdateDeliveryMode DeliveryMode { get; init; } = UpdateDeliveryMode.SilentInstaller;
}

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = string.Empty;
    public UpdateReleaseInfo? LatestRelease { get; init; }
    public UpdateErrorKind ErrorKind { get; init; } = UpdateErrorKind.None;
    public string? ErrorKey { get; init; }
    public string? ErrorDetail { get; init; }
}

public sealed class UpdateDownloadResult
{
    public bool Success { get; init; }
    public string DownloadedFilePath { get; init; } = string.Empty;
    public string ComputedSha256 { get; init; } = string.Empty;
    public bool ChecksumVerified { get; init; }
    public UpdateErrorKind ErrorKind { get; init; } = UpdateErrorKind.None;
    public string? ErrorKey { get; init; }
    public string? ErrorDetail { get; init; }
}

public sealed class UpdateInstallResult
{
    public bool Success { get; init; }
    public bool ShouldExitApplication { get; init; }
    public string? ErrorKey { get; init; }
    public string? ErrorDetail { get; init; }
}

public sealed class UpdateFailureRecord
{
    public string TargetVersion { get; set; } = string.Empty;
    public string PreviousVersion { get; set; } = string.Empty;
    public string ErrorDetail { get; set; } = string.Empty;
    public bool RolledBack { get; set; }
    public DateTime TimestampUtc { get; set; }
}

public sealed class UpdateCompletedRecord
{
    public string PreviousVersion { get; set; } = string.Empty;
    public string TargetVersion { get; set; } = string.Empty;
    public string DownloadedPackagePath { get; set; } = string.Empty;
    public string AppBackupDir { get; set; } = string.Empty;
    public string UserBackupDir { get; set; } = string.Empty;
    public string InstallerScriptPath { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
}

public sealed class PostUpdateVerificationResult
{
    public bool HasPostUpdateEvent { get; init; }
    public bool IsSuccess { get; init; }
    public string PreviousVersion { get; init; } = string.Empty;
    public string RunningVersion { get; init; } = string.Empty;
    public string TargetVersion { get; init; } = string.Empty;
    public bool RolledBack { get; init; }
    public string ErrorDetail { get; init; } = string.Empty;
    public int CleanedArtifactCount { get; init; }
}

public sealed class UpdateService : IDisposable
{
    public const string RepoOwner = "daretadija-code";
    public const string RepoName = "dare-world-radio";
    public const string OfficialRepoUrl = "https://github.com/daretadija-code/dare-world-radio";
    public const string OfficialLatestReleasePageUrl = "https://github.com/daretadija-code/dare-world-radio/releases/latest";
    public const string OfficialAndroidLatestReleasePageUrl = "https://github.com/daretadija-code/dare-world-radio-android/releases/latest";
    public const string OfficialLinuxRepoUrl = "https://github.com/daretadija-code/dare-world-radio-linux";
    public const string OfficialLinuxLatestReleasePageUrl = "https://github.com/daretadija-code/dare-world-radio-linux/releases/latest";
    public const string OfficialLatestReleaseApiUrl = "https://api.github.com/repos/daretadija-code/dare-world-radio/releases/latest";
    public const string OfficialReleasesListApiUrl = "https://api.github.com/repos/daretadija-code/dare-world-radio/releases?per_page=15";
    public const string OfficialDirectManifestUrl = "https://github.com/daretadija-code/dare-world-radio/releases/latest/download/update-manifest.json";
    public const string ConnectivityProbeUrl = "https://www.msftconnecttest.com/connecttest.txt";
    public const string ActiveUpdateMutexName = @"Local\DareWorldRadio_Updater_Active_Lock";
    public const string InnoAppId = "{8D6B4A31-5E10-4D2B-A9A5-1F7C20260100}";

    private static readonly Regex Sha256HexRegex = new(@"\b[0-9a-fA-F]{64}\b", RegexOptions.Compiled);

    private static readonly HashSet<string> ProtectedPortableTopEntries = new(StringComparer.OrdinalIgnoreCase)
    {
        "Data",
        "Database",
        "Logs",
        "Recordings",
        "Updates",
        "_update_backup",
        "_update_staging",
        "settings.json",
        "portable.flag",
        "navigation_state.json"
    };

    private readonly AppPaths _paths;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly Func<CancellationToken, Task<bool>>? _connectivityProbeOverride;
    private int _isBusyFlag;

    public bool IsBusy => Volatile.Read(ref _isBusyFlag) != 0;
    public string CurrentVersion => LicenseContentProvider.AppVersion;
    public bool IsPortableMode => _paths.IsPortableMode;
    public string UpdateLockFilePath => Path.Combine(_paths.UpdatesDirectory, "update_in_progress.lock");
    public string UpdateFailureMarkerPath => Path.Combine(_paths.UpdatesDirectory, "update_failed.json");
    public string UpdateCompletedMarkerPath => Path.Combine(_paths.UpdatesDirectory, "update_completed.json");

    public UpdateService(
        AppPaths paths,
        LogService log,
        HttpClient? httpClient = null,
        Func<CancellationToken, Task<bool>>? connectivityProbeOverride = null)
    {
        _paths = paths;
        _log = log;
        _connectivityProbeOverride = connectivityProbeOverride;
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
                MaxAutomaticRedirections = 10,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(10),
                SslOptions = new SslClientAuthenticationOptions
                {
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
                }
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            _http.DefaultRequestHeaders.UserAgent.Clear();
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", CurrentVersion));
            _ownsHttp = true;
        }
    }

    public static bool IsTrustedOfficialDownloadUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;

        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedPrefix = $"/{RepoOwner}/{RepoName}/releases/download/";
        return uri.AbsolutePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryParseVersion(string? raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var cleaned = raw.Trim();
        if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned[1..];

        var dashIdx = cleaned.IndexOfAny(['-', '+']);
        if (dashIdx > 0)
            cleaned = cleaned[..dashIdx];

        var parts = cleaned.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2) cleaned += ".0";

        if (Version.TryParse(cleaned, out var parsed) && parsed is not null)
        {
            var major = Math.Max(0, parsed.Major);
            var minor = Math.Max(0, parsed.Minor);
            var build = Math.Max(0, parsed.Build);
            version = new Version(major, minor, build);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns true if latestVersion is strictly newer than currentVersion.
    /// </summary>
    public static bool IsNewerVersion(string currentVersion, string latestVersion)
    {
        if (!TryParseVersion(currentVersion, out var cur)) return false;
        if (!TryParseVersion(latestVersion, out var lat)) return false;
        return lat > cur;
    }

    /// <summary>
    /// Classifies an update as a MajorUpdate (major version bump, e.g. 2.x -> 3.0)
    /// or SmallUpdate (minor/patch update, e.g. 2.3.0 -> 2.3.1 or 2.4.0).
    /// </summary>
    public static UpdateKind ClassifyUpdateKind(string currentVersion, string latestVersion)
    {
        if (TryParseVersion(currentVersion, out var cur) && TryParseVersion(latestVersion, out var lat))
        {
            return lat.Major > cur.Major ? UpdateKind.MajorUpdate : UpdateKind.SmallUpdate;
        }
        return UpdateKind.SmallUpdate;
    }

    /// <summary>
    /// Maps Dare World Radio's saved UI language code to the corresponding Inno Setup language identifier
    /// so automatic updates never prompt the user to re-select a language.
    /// </summary>
    public static string MapLanguageCodeToInnoLang(string? languageCode)
    {
        var code = (languageCode ?? "en").Trim().ToLowerInvariant();
        return code switch
        {
            "sr-latn" => "serbian_latin",
            "sr-cyrl" => "serbian_cyrillic",
            "en" => "english",
            "de" => "german",
            "fr" => "french",
            "es" => "spanish",
            "it" => "italian",
            "ru" => "russian",
            "hr" => "croatian",
            "bs" => "bosnian",
            "sl" => "slovenian",
            "mk" => "macedonian",
            "zh-cn" or "zh-hans" or "zh" => "chinese_simplified",
            "ar" => "arabic",
            "ja" => "japanese",
            "pt" or "pt-br" or "pt-pt" => "portuguese",
            "pl" => "polish",
            "tr" => "turkish",
            _ => "english"
        };
    }

    /// <summary>
    /// Builds 100% wizard-free, silent Inno Setup command-line arguments that preserve the user's
    /// existing installation directory and saved language without displaying any setup prompts.
    /// </summary>
    public static string BuildSilentInstallerArguments(string installDir, string? languageCode, string logFilePath, bool requiresElevation = false)
    {
        var innoLang = MapLanguageCodeToInnoLang(languageCode);
        var cleanDir = installDir.TrimEnd('\\');
        var scopeArg = requiresElevation ? "/ALLUSERS" : "/CURRENTUSER";
        return $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS {scopeArg} /DIR=\"{cleanDir}\" /LANG={innoLang} /AUTOUPDATE=1 /LOG=\"{logFilePath}\"";
    }

    /// <summary>
    /// Checks whether an update installation is currently active in another process so the application
    /// never starts before installation operations are completely finished.
    /// </summary>
    public static bool IsUpdateInProgress(AppPaths paths)
    {
        // 1. Check cross-process named mutex held by active updater supervisor
        try
        {
            if (Mutex.TryOpenExisting(ActiveUpdateMutexName, out var existing))
            {
                using (existing)
                {
                    var acquired = false;
                    try
                    {
                        acquired = existing.WaitOne(0);
                        if (!acquired)
                            return true;
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }
                    finally
                    {
                        if (acquired)
                        {
                            try { existing.ReleaseMutex(); } catch { }
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore mutex probe errors
        }

        // 2. Check lock file with PID validation (auto-cleans stale locks from dead processes)
        var lockFile = Path.Combine(paths.UpdatesDirectory, "update_in_progress.lock");
        if (!File.Exists(lockFile))
            return false;

        try
        {
            var text = File.ReadAllText(lockFile).Trim();
            if (int.TryParse(text, out var pid) && pid > 0)
            {
                try
                {
                    using var proc = Process.GetProcessById(pid);
                    if (!proc.HasExited)
                        return true;
                }
                catch (ArgumentException)
                {
                    // Process already exited — lock is stale
                }
            }

            // Stale lock file -> clean up
            File.Delete(lockFile);
        }
        catch
        {
            // If file is exclusively locked by the running updater, update IS in progress
            return true;
        }

        return false;
    }

    public UpdateFailureRecord? ConsumeUpdateFailureMarker()
    {
        try
        {
            if (!File.Exists(UpdateFailureMarkerPath))
                return null;

            var json = File.ReadAllText(UpdateFailureMarkerPath);
            try { File.Delete(UpdateFailureMarkerPath); } catch { }
            return JsonSerializer.Deserialize<UpdateFailureRecord>(json);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not read update failure marker.", ex);
            try { File.Delete(UpdateFailureMarkerPath); } catch { }
            return null;
        }
    }

    public UpdateCompletedRecord? ReadUpdateCompletedMarker()
    {
        try
        {
            if (!File.Exists(UpdateCompletedMarkerPath))
                return null;

            var json = File.ReadAllText(UpdateCompletedMarkerPath);
            return JsonSerializer.Deserialize<UpdateCompletedRecord>(json);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not read update completed marker.", ex);
            return null;
        }
    }

    /// <summary>
    /// Confirms whether a pending update truly succeeded after the new version launched,
    /// cleans up old auto-downloaded installer packages ONLY after confirmation,
    /// or reports failure/rollback cleanly without ever falsely showing a success message.
    /// </summary>
    public PostUpdateVerificationResult VerifyAndFinalizePostUpdate(
        string? updatedFromArg = null,
        string? updatedToArg = null,
        string? runningVersionOverride = null)
    {
        var runningVersion = string.IsNullOrWhiteSpace(runningVersionOverride)
            ? CurrentVersion
            : runningVersionOverride.Trim();

        // 1. Always check failure marker first — never display success if update failed
        var failure = ConsumeUpdateFailureMarker();
        if (failure is not null)
        {
            try { if (File.Exists(UpdateCompletedMarkerPath)) File.Delete(UpdateCompletedMarkerPath); } catch { }
            _log.Warn($"Post-update verification detected failure: target={failure.TargetVersion}, prev={failure.PreviousVersion}, rolledBack={failure.RolledBack}, detail={failure.ErrorDetail}");
            return new PostUpdateVerificationResult
            {
                HasPostUpdateEvent = true,
                IsSuccess = false,
                PreviousVersion = failure.PreviousVersion,
                TargetVersion = failure.TargetVersion,
                RunningVersion = runningVersion,
                RolledBack = failure.RolledBack,
                ErrorDetail = failure.ErrorDetail
            };
        }

        // 2. Check update_completed.json marker and/or --updated-from launch parameter
        var completed = ReadUpdateCompletedMarker();
        var prevVer = !string.IsNullOrWhiteSpace(completed?.PreviousVersion)
            ? completed!.PreviousVersion
            : updatedFromArg?.Trim() ?? string.Empty;
        var targetVer = !string.IsNullOrWhiteSpace(completed?.TargetVersion)
            ? completed!.TargetVersion
            : updatedToArg?.Trim() ?? string.Empty;

        if (completed is null && string.IsNullOrWhiteSpace(prevVer))
        {
            return new PostUpdateVerificationResult
            {
                HasPostUpdateEvent = false,
                RunningVersion = runningVersion
            };
        }

        // 3. Strictly verify that the running application really is the updated version
        var versionConfirmed = false;
        if (!string.IsNullOrWhiteSpace(targetVer) &&
            TryParseVersion(targetVer, out var parsedTarget) &&
            TryParseVersion(runningVersion, out var parsedRunning))
        {
            versionConfirmed = parsedRunning >= parsedTarget;
        }
        else if (!string.IsNullOrWhiteSpace(prevVer))
        {
            versionConfirmed = IsNewerVersion(prevVer, runningVersion);
        }

        if (!versionConfirmed)
        {
            _log.Warn($"Post-update version verification FAILED: expected target='{targetVer}' (from '{prevVer}'), actual running='{runningVersion}'. Keeping backups intact.");
            try { if (File.Exists(UpdateCompletedMarkerPath)) File.Delete(UpdateCompletedMarkerPath); } catch { }
            return new PostUpdateVerificationResult
            {
                HasPostUpdateEvent = true,
                IsSuccess = false,
                PreviousVersion = prevVer,
                TargetVersion = targetVer,
                RunningVersion = runningVersion,
                RolledBack = true,
                ErrorDetail = $"Expected version {targetVer}, running {runningVersion}."
            };
        }

        // 4. New version is verified running! Safely remove old auto-downloaded installer packages & temp update artifacts
        var cleaned = CleanupOldUpdateArtifacts(completed);
        _log.Info($"Post-update verified successfully ({prevVer} -> {runningVersion}). Cleaned {cleaned} temporary/old installer artifact(s) in Updates directory.");

        return new PostUpdateVerificationResult
        {
            HasPostUpdateEvent = true,
            IsSuccess = true,
            PreviousVersion = prevVer,
            TargetVersion = string.IsNullOrWhiteSpace(targetVer) ? runningVersion : targetVer,
            RunningVersion = runningVersion,
            CleanedArtifactCount = cleaned
        };
    }

    /// <summary>
    /// Removes previously downloaded update installer packages (.exe / .zip) and temporary staging/backup/script
    /// artifacts strictly inside the application's Updates directory AFTER a successful update is confirmed.
    /// NEVER deletes settings, favorites, database, recordings, or user-downloaded files outside UpdatesDirectory.
    /// </summary>
    public int CleanupOldUpdateArtifacts(UpdateCompletedRecord? completedRecord = null)
    {
        var cleanedCount = 0;
        if (!Directory.Exists(_paths.UpdatesDirectory))
            return 0;

        var updatesRootFull = Path.GetFullPath(_paths.UpdatesDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        bool IsStrictlyInsideUpdatesDir(string candidatePath)
        {
            if (string.IsNullOrWhiteSpace(candidatePath)) return false;
            try
            {
                var full = Path.GetFullPath(candidatePath);
                return full.StartsWith(updatesRootFull, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        // Remove marker file first
        try
        {
            if (File.Exists(UpdateCompletedMarkerPath))
            {
                File.Delete(UpdateCompletedMarkerPath);
                cleanedCount++;
            }
        }
        catch { }

        // Remove specific downloaded package and backup directories recorded for this update (only if inside UpdatesDirectory)
        if (completedRecord is not null)
        {
            if (IsStrictlyInsideUpdatesDir(completedRecord.DownloadedPackagePath) && File.Exists(completedRecord.DownloadedPackagePath))
            {
                try { File.Delete(completedRecord.DownloadedPackagePath); cleanedCount++; } catch { }
            }
            if (IsStrictlyInsideUpdatesDir(completedRecord.InstallerScriptPath) && File.Exists(completedRecord.InstallerScriptPath))
            {
                try { File.Delete(completedRecord.InstallerScriptPath); cleanedCount++; } catch { }
            }
            if (IsStrictlyInsideUpdatesDir(completedRecord.AppBackupDir) && Directory.Exists(completedRecord.AppBackupDir))
            {
                TryDeleteDirectory(completedRecord.AppBackupDir);
                if (!Directory.Exists(completedRecord.AppBackupDir)) cleanedCount++;
            }
            if (IsStrictlyInsideUpdatesDir(completedRecord.UserBackupDir) && Directory.Exists(completedRecord.UserBackupDir))
            {
                TryDeleteDirectory(completedRecord.UserBackupDir);
                if (!Directory.Exists(completedRecord.UserBackupDir)) cleanedCount++;
            }
        }

        // Remove any remaining old auto-downloaded installer packages and temporary update files inside UpdatesDirectory
        try
        {
            foreach (var file in Directory.GetFiles(_paths.UpdatesDirectory))
            {
                var ext = Path.GetExtension(file);
                var name = Path.GetFileName(file);
                if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".zip", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".download", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("update_completed.json", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        File.Delete(file);
                        cleanedCount++;
                    }
                    catch (Exception ex)
                    {
                        _log.Warn($"Could not delete old update file '{file}'.", ex);
                    }
                }
            }

            foreach (var dir in Directory.GetDirectories(_paths.UpdatesDirectory))
            {
                var name = Path.GetFileName(dir);
                if (name.StartsWith("Staging_", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("AppBackup_", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("UserDataBackup_", StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteDirectory(dir);
                    if (!Directory.Exists(dir)) cleanedCount++;
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Non-fatal error while cleaning old update artifacts.", ex);
        }

        return cleanedCount;
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        if (Interlocked.CompareExchange(ref _isBusyFlag, 1, 0) != 0)
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = CurrentVersion,
                ErrorKind = UpdateErrorKind.AlreadyRunning,
                ErrorKey = "Update_Status_AlreadyRunning"
            };
        }

        try
        {
            _log.Info($"Checking GitHub Releases for updates (current={CurrentVersion}, portable={IsPortableMode})...");

            UpdateReleaseInfo? bestRelease = null;
            Exception? lastException = null;
            HttpStatusCode? lastFailureStatus = null;
            bool sawRateLimit = false;
            bool sawInvalidManifest = false;

            // 1. Primary rate-limit-free source: direct update-manifest.json on latest release (zero GitHub API quota)
            try
            {
                var (manifestJson, status, ex) = await FetchTextWithRetryAsync(
                    OfficialDirectManifestUrl,
                    acceptGitHubApi: false,
                    perAttemptTimeout: TimeSpan.FromSeconds(10),
                    maxAttempts: 2,
                    ct: ct);

                if (!string.IsNullOrWhiteSpace(manifestJson))
                {
                    var fromManifest = ParseWindowsManifest(manifestJson, IsPortableMode, CurrentVersion);
                    if (fromManifest is not null)
                    {
                        bestRelease = fromManifest;
                    }
                }
                else
                {
                    if (status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) sawRateLimit = true;
                    if (status is not null && status != HttpStatusCode.NotFound) lastFailureStatus ??= status;
                    if (ex is not null) lastException ??= ex;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (JsonException jex)
            {
                sawInvalidManifest = true;
                lastException ??= jex;
                _log.Warn("Direct Windows update-manifest.json could not be parsed; falling back to GitHub API.", jex);
            }
            catch (Exception ex)
            {
                lastException ??= ex;
                _log.Warn("Direct Windows update-manifest.json check failed; falling back to GitHub API.", ex);
            }

            // 2. GitHub Releases /releases/latest API (enrich release notes or primary source on older releases without manifest)
            if (bestRelease is null)
            {
                var (latestJson, status, ex) = await FetchTextWithRetryAsync(
                    OfficialLatestReleaseApiUrl,
                    acceptGitHubApi: true,
                    perAttemptTimeout: TimeSpan.FromSeconds(12),
                    maxAttempts: 2,
                    ct: ct);

                if (!string.IsNullOrWhiteSpace(latestJson))
                {
                    try
                    {
                        using var parseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        parseCts.CancelAfter(TimeSpan.FromSeconds(10));
                        var candidate = await ParseReleaseJsonAsync(latestJson, IsPortableMode, CurrentVersion, allowSmallPatchZip: false, parseCts.Token);
                        if (candidate is not null)
                            bestRelease = candidate;
                        else
                            sawInvalidManifest = true;
                    }
                    catch (JsonException jex)
                    {
                        sawInvalidManifest = true;
                        lastException = jex;
                        _log.Warn("GitHub /releases/latest JSON was invalid.", jex);
                    }
                }
                else
                {
                    if (status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) sawRateLimit = true;
                    if (status is not null) lastFailureStatus = status;
                    if (ex is not null) lastException = ex;
                    _log.Warn($"GitHub /releases/latest check failed (status={status}, err={ex?.Message}).");
                }
            }

            // 3. Cross-check recent releases list so if 'latest' lags or a newer stable tag exists we never miss it (also enriches release notes)
            {
                var (listJson, status, ex) = await FetchTextWithRetryAsync(
                    OfficialReleasesListApiUrl,
                    acceptGitHubApi: true,
                    perAttemptTimeout: TimeSpan.FromSeconds(bestRelease is null ? 12 : 7),
                    maxAttempts: bestRelease is null ? 2 : 1,
                    ct: ct);

                if (!string.IsNullOrWhiteSpace(listJson))
                {
                    try
                    {
                        using var parseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        parseCts.CancelAfter(TimeSpan.FromSeconds(10));
                        var fromList = await ParseHighestStableReleaseFromListAsync(listJson, IsPortableMode, CurrentVersion, parseCts.Token);
                        if (fromList is not null)
                        {
                            if (bestRelease is null || IsNewerVersion(bestRelease.Version, fromList.Version))
                            {
                                bestRelease = fromList;
                            }
                            else if (string.IsNullOrWhiteSpace(bestRelease.ReleaseNotes) &&
                                     !string.IsNullOrWhiteSpace(fromList.ReleaseNotes) &&
                                     bestRelease.Version.Equals(fromList.Version, StringComparison.OrdinalIgnoreCase))
                            {
                                bestRelease = new UpdateReleaseInfo
                                {
                                    TagName = bestRelease.TagName,
                                    Version = bestRelease.Version,
                                    ReleaseName = string.IsNullOrWhiteSpace(bestRelease.ReleaseName) ? fromList.ReleaseName : bestRelease.ReleaseName,
                                    ReleaseNotes = fromList.ReleaseNotes,
                                    HtmlUrl = string.IsNullOrWhiteSpace(bestRelease.HtmlUrl) ? fromList.HtmlUrl : bestRelease.HtmlUrl,
                                    PublishedAtUtc = bestRelease.PublishedAtUtc ?? fromList.PublishedAtUtc,
                                    PackageFileName = bestRelease.PackageFileName,
                                    PackageDownloadUrl = bestRelease.PackageDownloadUrl,
                                    PackageSizeBytes = bestRelease.PackageSizeBytes > 0 ? bestRelease.PackageSizeBytes : fromList.PackageSizeBytes,
                                    ExpectedSha256 = !string.IsNullOrWhiteSpace(bestRelease.ExpectedSha256) ? bestRelease.ExpectedSha256 : fromList.ExpectedSha256,
                                    IsPortablePackage = bestRelease.IsPortablePackage,
                                    UpdateKind = bestRelease.UpdateKind,
                                    DeliveryMode = bestRelease.DeliveryMode
                                };
                            }
                        }
                    }
                    catch (JsonException jex)
                    {
                        if (bestRelease is null)
                        {
                            sawInvalidManifest = true;
                            lastException ??= jex;
                        }
                    }
                }
                else if (bestRelease is null)
                {
                    if (status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) sawRateLimit = true;
                    if (status is not null) lastFailureStatus ??= status;
                    if (ex is not null) lastException ??= ex;
                }
            }

            // 4. Rate-limit-free fallback via github.com/.../releases/latest redirect (zero API quota)
            if (bestRelease is null)
            {
                using var redirectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                redirectCts.CancelAfter(TimeSpan.FromSeconds(12));
                bestRelease = await TryResolveReleaseFromLatestRedirectAsync(IsPortableMode, CurrentVersion, redirectCts.Token);
            }

            if (bestRelease is null)
            {
                var (errorKind, errorKey, detail) = await ClassifyFailureAsync(
                    lastException,
                    sawRateLimit ? HttpStatusCode.Forbidden : lastFailureStatus,
                    sawInvalidManifest,
                    ct);

                _log.Warn($"Update check failed across all sources: kind={errorKind}, key={errorKey}, detail={detail}");
                return new UpdateCheckResult
                {
                    Success = false,
                    IsUpdateAvailable = false,
                    CurrentVersion = CurrentVersion,
                    ErrorKind = errorKind,
                    ErrorKey = errorKey,
                    ErrorDetail = detail
                };
            }

            var isNewer = IsNewerVersion(CurrentVersion, bestRelease.Version);
            _log.Info($"Update check complete: current={CurrentVersion}, latest={bestRelease.Version}, kind={bestRelease.UpdateKind}, mode={bestRelease.DeliveryMode}, updateAvailable={isNewer}");

            return new UpdateCheckResult
            {
                Success = true,
                IsUpdateAvailable = isNewer,
                CurrentVersion = CurrentVersion,
                LatestRelease = bestRelease,
                ErrorKind = UpdateErrorKind.None
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new UpdateCheckResult
            {
                Success = false,
                IsUpdateAvailable = false,
                CurrentVersion = CurrentVersion,
                ErrorKind = UpdateErrorKind.Cancelled,
                ErrorKey = "Update_Err_Cancelled"
            };
        }
        catch (Exception ex)
        {
            var (errorKind, errorKey, detail) = await ClassifyFailureAsync(ex, null, false, ct);
            _log.Warn($"Update check failed ({errorKind}): {detail}", ex);
            return new UpdateCheckResult
            {
                Success = false,
                IsUpdateAvailable = false,
                CurrentVersion = CurrentVersion,
                ErrorKind = errorKind,
                ErrorKey = errorKey,
                ErrorDetail = detail
            };
        }
        finally
        {
            Interlocked.Exchange(ref _isBusyFlag, 0);
        }
    }

    private async Task<(string? Body, HttpStatusCode? Status, Exception? Error)> FetchTextWithRetryAsync(
        string url,
        bool acceptGitHubApi,
        TimeSpan perAttemptTimeout,
        int maxAttempts,
        CancellationToken ct)
    {
        HttpStatusCode? lastStatus = null;
        Exception? lastError = null;

        for (var attempt = 1; attempt <= Math.Max(1, maxAttempts); attempt++)
        {
            ct.ThrowIfCancellationRequested();
            using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            attemptCts.CancelAfter(perAttemptTimeout);

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
                req.Headers.Accept.Clear();
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(
                    acceptGitHubApi ? "application/vnd.github+json" : "application/json"));

                using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, attemptCts.Token);
                if (resp.IsSuccessStatusCode)
                {
                    var text = await resp.Content.ReadAsStringAsync(attemptCts.Token);
                    return (text, resp.StatusCode, null);
                }

                lastStatus = resp.StatusCode;
                // Do not retry deterministic 4xx (except 408/429)
                var code = (int)resp.StatusCode;
                if (code >= 400 && code < 500 && resp.StatusCode != HttpStatusCode.RequestTimeout && resp.StatusCode != HttpStatusCode.TooManyRequests)
                {
                    return (null, resp.StatusCode, null);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException ex)
            {
                lastError = new TimeoutException($"Request timed out after {perAttemptTimeout.TotalSeconds:0}s: {url}", ex);
            }
            catch (Exception ex)
            {
                lastError = ex;
                if (IsTlsException(ex))
                {
                    return (null, lastStatus, ex);
                }
            }

            if (attempt < maxAttempts)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
            }
        }

        return (null, lastStatus, lastError);
    }

    public static UpdateReleaseInfo? ParseWindowsManifest(string json, bool isPortableMode, string currentVersion)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
        var root = doc.RootElement;

        // Require explicit manifest fields so GitHub Release API JSON is never mistaken for a Windows manifest
        if (!root.TryGetProperty("schema_version", out _)) return null;
        if (root.TryGetProperty("prerelease", out var preEl) && preEl.ValueKind == JsonValueKind.True) return null;

        var rawVersion = root.TryGetProperty("version", out var vEl) ? vEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(rawVersion) && root.TryGetProperty("tag_name", out var tEl))
            rawVersion = tEl.GetString();
        if (!TryParseVersion(rawVersion, out var parsedVer)) return null;

        var versionStr = $"{parsedVer.Major}.{parsedVer.Minor}.{parsedVer.Build}";
        var tagName = root.TryGetProperty("tag_name", out var tagEl) && !string.IsNullOrWhiteSpace(tagEl.GetString())
            ? tagEl.GetString()!.Trim()
            : $"v{versionStr}";

        var pkgFile = isPortableMode
            ? (root.TryGetProperty("portable_file", out var pf) ? pf.GetString() : null)
            : (root.TryGetProperty("setup_file", out var sf) ? sf.GetString() : null);
        var pkgSha = isPortableMode
            ? (root.TryGetProperty("portable_sha256", out var ps) ? ps.GetString() : null)
            : (root.TryGetProperty("setup_sha256", out var ss) ? ss.GetString() : null);
        var pkgSize = isPortableMode
            ? (root.TryGetProperty("portable_size_bytes", out var psz) && psz.TryGetInt64(out var pBytes) ? pBytes : 0L)
            : (root.TryGetProperty("setup_size_bytes", out var ssz) && ssz.TryGetInt64(out var sBytes) ? sBytes : 0L);

        if (string.IsNullOrWhiteSpace(pkgFile)) return null;

        var githubAssetName = pkgFile.Trim().Replace(' ', '.');
        var downloadUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases/download/{tagName}/{githubAssetName}";
        if (!IsTrustedOfficialDownloadUrl(downloadUrl)) return null;

        DateTime? publishedAt = null;
        if (root.TryGetProperty("published_at_utc", out var pubEl) &&
            DateTime.TryParse(pubEl.GetString(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
        {
            publishedAt = dt;
        }

        var releaseNotes = root.TryGetProperty("release_notes", out var rnEl) ? rnEl.GetString() ?? string.Empty : string.Empty;

        return new UpdateReleaseInfo
        {
            TagName = tagName,
            Version = versionStr,
            ReleaseName = $"Dare World Radio {versionStr}",
            ReleaseNotes = releaseNotes,
            HtmlUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases/tag/{tagName}",
            PublishedAtUtc = publishedAt,
            PackageFileName = githubAssetName,
            PackageDownloadUrl = downloadUrl,
            PackageSizeBytes = pkgSize,
            ExpectedSha256 = (pkgSha ?? string.Empty).Trim().ToUpperInvariant(),
            IsPortablePackage = isPortableMode,
            UpdateKind = ClassifyUpdateKind(currentVersion, versionStr),
            DeliveryMode = isPortableMode ? UpdateDeliveryMode.PortableZip : UpdateDeliveryMode.SilentInstaller
        };
    }

    private async Task<(UpdateErrorKind Kind, string ErrorKey, string Detail)> ClassifyFailureAsync(
        Exception? ex,
        HttpStatusCode? status,
        bool invalidManifest,
        CancellationToken ct)
    {
        if (status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
        {
            return (UpdateErrorKind.GitHubRateLimited, "Update_Err_GitHubRateLimit", $"HTTP {(int)status}");
        }

        if (ex is not null && IsTlsException(ex))
        {
            return (UpdateErrorKind.TlsError, "Update_Err_Tls", ex.Message);
        }

        if (ex is TimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return (UpdateErrorKind.Timeout, "Update_Err_Timeout", ex.Message);
        }

        if (status is not null)
        {
            return (UpdateErrorKind.GitHubUnavailable, "Update_Err_ServerUnavailable", $"HTTP {(int)status}");
        }

        if (invalidManifest || ex is JsonException)
        {
            return (UpdateErrorKind.ManifestInvalid, "Update_Err_ManifestInvalid", ex?.Message ?? "Invalid release manifest");
        }

        if (ex is HttpRequestException || ex is SocketException || ex is IOException)
        {
            var hasInternet = await IsGeneralInternetReachableAsync(ct);
            if (!hasInternet)
            {
                return (UpdateErrorKind.NoInternet, "Update_Err_NoNetwork", ex.Message);
            }

            // Internet works, so GitHub/update endpoint specifically failed — NEVER falsely report "No internet"!
            return (UpdateErrorKind.GitHubUnavailable, "Update_Err_ServerUnavailable", ex.Message);
        }

        return (UpdateErrorKind.Other, "Update_Err_CheckFailed", ex?.Message ?? "Update check failed");
    }

    private async Task<bool> IsGeneralInternetReachableAsync(CancellationToken ct)
    {
        if (_connectivityProbeOverride is not null)
        {
            try
            {
                return await _connectivityProbeOverride(ct);
            }
            catch
            {
                return false;
            }
        }

        try
        {
            if (!NetworkInterface.GetIsNetworkAvailable())
                return false;
        }
        catch
        {
            // Continue with probe if OS network interface query fails
        }

        if (!_ownsHttp)
        {
            // When using an injected test HttpClient without a custom probe, trust OS interface state
            return true;
        }

        try
        {
            using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            probeCts.CancelAfter(TimeSpan.FromSeconds(4));
            using var req = new HttpRequestMessage(HttpMethod.Head, ConnectivityProbeUrl);
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, probeCts.Token);
            return (int)resp.StatusCode is >= 200 and < 500;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsTlsException(Exception ex)
    {
        for (Exception? cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is AuthenticationException)
                return true;
            var msg = cur.Message ?? string.Empty;
            if (msg.Contains("SSL", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("TLS", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("certificate", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public async Task<UpdateReleaseInfo?> ParseHighestStableReleaseFromListAsync(
        string jsonArray,
        bool isPortableMode,
        string currentVersion,
        CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(jsonArray);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return null;

        UpdateReleaseInfo? highest = null;
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("draft", out var dEl) && dEl.ValueKind == JsonValueKind.True) continue;
            if (item.TryGetProperty("prerelease", out var pEl) && pEl.ValueKind == JsonValueKind.True) continue;
            var tag = item.TryGetProperty("tag_name", out var tEl) ? tEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(tag) || tag.Contains('-')) continue;

            var candidate = await ParseReleaseJsonAsync(item.GetRawText(), isPortableMode, currentVersion, allowSmallPatchZip: false, ct);
            if (candidate is null) continue;
            if (highest is null || IsNewerVersion(highest.Version, candidate.Version))
                highest = candidate;
        }
        return highest;
    }

    private async Task<UpdateReleaseInfo?> TryResolveReleaseFromLatestRedirectAsync(
        bool isPortableMode,
        string currentVersion,
        CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, OfficialLatestReleasePageUrl);
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            var finalUri = resp.RequestMessage?.RequestUri;
            if (!resp.IsSuccessStatusCode || finalUri is null)
                return null;

            const string marker = "/releases/tag/";
            var path = finalUri.AbsolutePath;
            var idx = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;

            var tagName = path[(idx + marker.Length)..].Trim('/');
            if (!TryParseVersion(tagName, out var parsedVer))
                return null;

            var versionStr = $"{parsedVer.Major}.{parsedVer.Minor}.{parsedVer.Build}";
            var fileName = isPortableMode
                ? $"Dare.World.Radio.{versionStr}.Portable.zip"
                : $"Dare.World.Radio.{versionStr}.Setup.exe";
            var downloadUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases/download/{tagName}/{fileName}";
            var shaUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases/download/{tagName}/SHA256SUMS.txt";

            var expectedSha = string.Empty;
            try
            {
                var sums = await _http.GetStringAsync(shaUrl, ct);
                expectedSha = ExtractSha256FromText(sums, fileName) ?? string.Empty;
            }
            catch { }

            return new UpdateReleaseInfo
            {
                TagName = tagName,
                Version = versionStr,
                ReleaseName = $"Dare World Radio {versionStr}",
                ReleaseNotes = string.Empty,
                HtmlUrl = finalUri.ToString(),
                UpdateKind = ClassifyUpdateKind(currentVersion, versionStr),
                DeliveryMode = isPortableMode ? UpdateDeliveryMode.PortableZip : UpdateDeliveryMode.SilentInstaller,
                PackageFileName = fileName,
                PackageDownloadUrl = downloadUrl,
                ExpectedSha256 = expectedSha
            };
        }
        catch (Exception ex)
        {
            _log.Warn("Fallback releases/latest redirect check failed.", ex);
            return null;
        }
    }

    public Task<UpdateReleaseInfo?> ParseReleaseJsonAsync(string json, bool isPortableMode, CancellationToken ct = default)
        => ParseReleaseJsonAsync(json, isPortableMode, CurrentVersion, allowSmallPatchZip: false, ct);

    public async Task<UpdateReleaseInfo?> ParseReleaseJsonAsync(
        string json,
        bool isPortableMode,
        string currentVersion,
        bool allowSmallPatchZip = true,
        CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tagName = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
        if (!TryParseVersion(tagName, out var parsedVer))
            return null;

        var versionString = $"{parsedVer.Major}.{parsedVer.Minor}.{parsedVer.Build}";
        var updateKind = ClassifyUpdateKind(currentVersion, versionString);
        var releaseName = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? tagName : tagName;
        var body = root.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() ?? string.Empty : string.Empty;
        var htmlUrl = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() ?? OfficialRepoUrl : OfficialRepoUrl;
        DateTime? publishedAt = null;
        if (root.TryGetProperty("published_at", out var pubEl) &&
            DateTime.TryParse(pubEl.GetString(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
        {
            publishedAt = dt;
        }

        (string Name, string Url, long Size, string Digest)? portableAsset = null;
        (string Name, string Url, long Size, string Digest)? setupAsset = null;
        (string Name, string Url, long Size, string Digest)? patchAsset = null;
        string? checksumsAssetUrl = null;

        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsEl.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? string.Empty : string.Empty;
                var dlUrl = asset.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() ?? string.Empty : string.Empty;
                var size = asset.TryGetProperty("size", out var sEl) && sEl.TryGetInt64(out var sz) ? sz : 0;
                var digest = asset.TryGetProperty("digest", out var dEl) ? dEl.GetString() ?? string.Empty : string.Empty;
                var sha = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                    ? digest["sha256:".Length..].Trim().ToUpperInvariant()
                    : string.Empty;

                if (!IsTrustedOfficialDownloadUrl(dlUrl))
                    continue;

                // Windows updater MUST NEVER select Android packages (.apk / .aab) from unified releases
                if (name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".aab", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("android", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (name.Contains("sha256", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    checksumsAssetUrl = dlUrl;
                    continue;
                }

                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && name.Contains("portable", StringComparison.OrdinalIgnoreCase))
                {
                    portableAsset ??= (name, dlUrl, size, sha);
                }
                else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                         (name.Contains("update", StringComparison.OrdinalIgnoreCase) || name.Contains("patch", StringComparison.OrdinalIgnoreCase)))
                {
                    patchAsset ??= (name, dlUrl, size, sha);
                }
                else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Contains("setup", StringComparison.OrdinalIgnoreCase))
                {
                    setupAsset ??= (name, dlUrl, size, sha);
                }
            }
        }

        string selectedAssetName = string.Empty;
        string selectedAssetUrl = string.Empty;
        long selectedAssetSize = 0;
        string selectedAssetDigest = string.Empty;
        UpdateDeliveryMode deliveryMode;

        if (isPortableMode)
        {
            deliveryMode = UpdateDeliveryMode.PortableZip;
            if (portableAsset is not null)
            {
                (selectedAssetName, selectedAssetUrl, selectedAssetSize, selectedAssetDigest) = portableAsset.Value;
            }
        }
        else if (updateKind == UpdateKind.SmallUpdate && allowSmallPatchZip && patchAsset is not null)
        {
            // Fast, lightweight small-update ZIP package for writable installations (zero wizard)
            deliveryMode = UpdateDeliveryMode.SmallPatchZip;
            (selectedAssetName, selectedAssetUrl, selectedAssetSize, selectedAssetDigest) = patchAsset.Value;
        }
        else
        {
            // Complete silent wizard-free installer (handles both Major updates and Small updates seamlessly)
            deliveryMode = UpdateDeliveryMode.SilentInstaller;
            if (setupAsset is not null)
            {
                (selectedAssetName, selectedAssetUrl, selectedAssetSize, selectedAssetDigest) = setupAsset.Value;
            }
        }

        // Resolve expected SHA-256 from (1) GitHub API asset digest, (2) official SHA256SUMS.txt asset, or (3) official release body
        var expectedSha256 = selectedAssetDigest;
        if (string.IsNullOrWhiteSpace(expectedSha256) && !string.IsNullOrWhiteSpace(checksumsAssetUrl) && !string.IsNullOrWhiteSpace(selectedAssetName))
        {
            expectedSha256 = await TryFetchSha256FromChecksumsAssetAsync(checksumsAssetUrl, selectedAssetName, ct) ?? string.Empty;
        }
        if (string.IsNullOrWhiteSpace(expectedSha256) && !string.IsNullOrWhiteSpace(selectedAssetName))
        {
            expectedSha256 = ExtractSha256FromText(body, selectedAssetName) ?? string.Empty;
        }

        // If SmallPatchZip lacked a checksum but Setup.exe has one, fall back safely to SilentInstaller
        if (deliveryMode == UpdateDeliveryMode.SmallPatchZip &&
            string.IsNullOrWhiteSpace(expectedSha256) &&
            setupAsset is not null)
        {
            deliveryMode = UpdateDeliveryMode.SilentInstaller;
            (selectedAssetName, selectedAssetUrl, selectedAssetSize, selectedAssetDigest) = setupAsset.Value;
            expectedSha256 = selectedAssetDigest;
            if (string.IsNullOrWhiteSpace(expectedSha256) && !string.IsNullOrWhiteSpace(checksumsAssetUrl))
                expectedSha256 = await TryFetchSha256FromChecksumsAssetAsync(checksumsAssetUrl, selectedAssetName, ct) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(expectedSha256))
                expectedSha256 = ExtractSha256FromText(body, selectedAssetName) ?? string.Empty;
        }

        return new UpdateReleaseInfo
        {
            TagName = tagName,
            Version = versionString,
            ReleaseName = releaseName,
            ReleaseNotes = body,
            HtmlUrl = htmlUrl,
            PublishedAtUtc = publishedAt,
            PackageFileName = selectedAssetName,
            PackageDownloadUrl = selectedAssetUrl,
            PackageSizeBytes = selectedAssetSize,
            ExpectedSha256 = expectedSha256.ToUpperInvariant(),
            IsPortablePackage = isPortableMode,
            UpdateKind = updateKind,
            DeliveryMode = deliveryMode
        };
    }

    private async Task<string?> TryFetchSha256FromChecksumsAssetAsync(string checksumsUrl, string assetFileName, CancellationToken ct)
    {
        if (!IsTrustedOfficialDownloadUrl(checksumsUrl)) return null;
        try
        {
            var text = await _http.GetStringAsync(checksumsUrl, ct);
            return ExtractSha256FromText(text, assetFileName);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not download SHA256SUMS.txt asset from GitHub Release.", ex);
            return null;
        }
    }

    public static string? ExtractSha256FromText(string? text, string assetFileName)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(assetFileName))
            return null;

        var normalizedTarget = NormalizeAssetMatchName(assetFileName);
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var normalizedLine = NormalizeAssetMatchName(line);
            if (!normalizedLine.Contains(normalizedTarget, StringComparison.OrdinalIgnoreCase))
                continue;

            var match = Sha256HexRegex.Match(line);
            if (match.Success)
                return match.Value.ToUpperInvariant();
        }

        return null;
    }

    private static string NormalizeAssetMatchName(string text)
    {
        return text.Replace('.', ' ').Replace('_', ' ').Replace('-', ' ');
    }

    public async Task<UpdateDownloadResult> DownloadAndVerifyPackageAsync(
        UpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (Interlocked.CompareExchange(ref _isBusyFlag, 1, 0) != 0)
        {
            return new UpdateDownloadResult
            {
                Success = false,
                ErrorKey = "Update_Status_AlreadyRunning"
            };
        }

        try
        {
            if (release is null || string.IsNullOrWhiteSpace(release.PackageDownloadUrl))
            {
                return new UpdateDownloadResult
                {
                    Success = false,
                    ErrorKey = "Update_Err_PackageMissing"
                };
            }

            if (!IsTrustedOfficialDownloadUrl(release.PackageDownloadUrl))
            {
                return new UpdateDownloadResult
                {
                    Success = false,
                    ErrorKey = "Update_Err_UntrustedSource"
                };
            }

            if (string.IsNullOrWhiteSpace(release.ExpectedSha256) || !Sha256HexRegex.IsMatch(release.ExpectedSha256))
            {
                _log.Warn($"Refusing to install update {release.Version}: no valid SHA-256 checksum published on official GitHub Release.");
                return new UpdateDownloadResult
                {
                    Success = false,
                    ErrorKey = "Update_Err_ChecksumMissing"
                };
            }

            Directory.CreateDirectory(_paths.UpdatesDirectory);
            var safeFileName = RecordingService.SanitizeFileName(Path.GetFileNameWithoutExtension(release.PackageFileName), "DareWorldRadioUpdate")
                               + Path.GetExtension(release.PackageFileName);
            var destPath = Path.Combine(_paths.UpdatesDirectory, safeFileName);
            var tempPath = destPath + ".download";

            try
            {
                const int maxDownloadAttempts = 3;
                Exception? lastDownloadEx = null;
                HttpStatusCode? lastDownloadStatus = null;
                var downloadSucceeded = false;

                for (var attempt = 1; attempt <= maxDownloadAttempts; attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var existingBytes = File.Exists(tempPath) ? new FileInfo(tempPath).Length : 0L;
                        if (release.PackageSizeBytes > 0 && existingBytes > release.PackageSizeBytes)
                        {
                            try { File.Delete(tempPath); } catch { }
                            existingBytes = 0L;
                        }

                        _log.Info($"Downloading update package (attempt {attempt}/{maxDownloadAttempts}, resumeFrom={existingBytes}): {release.PackageDownloadUrl}");
                        using var dlReq = new HttpRequestMessage(HttpMethod.Get, release.PackageDownloadUrl);
                        if (existingBytes > 0)
                        {
                            dlReq.Headers.Range = new RangeHeaderValue(existingBytes, null);
                        }

                        using var resp = await _http.SendAsync(dlReq, HttpCompletionOption.ResponseHeadersRead, ct);
                        if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && existingBytes > 0)
                        {
                            try { File.Delete(tempPath); } catch { }
                            continue;
                        }

                        if (!resp.IsSuccessStatusCode)
                        {
                            lastDownloadStatus = resp.StatusCode;
                            var statusCode = (int)resp.StatusCode;
                            if (statusCode >= 400 && statusCode < 500 && resp.StatusCode != HttpStatusCode.RequestTimeout && resp.StatusCode != HttpStatusCode.TooManyRequests)
                            {
                                break;
                            }
                            throw new HttpRequestException($"HTTP {statusCode}", null, resp.StatusCode);
                        }

                        var appendMode = resp.StatusCode == HttpStatusCode.PartialContent && existingBytes > 0;
                        var startOffset = appendMode ? existingBytes : 0L;
                        var remainingLength = resp.Content.Headers.ContentLength;
                        var totalBytes = appendMode
                            ? (remainingLength.HasValue ? existingBytes + remainingLength.Value : release.PackageSizeBytes)
                            : (remainingLength ?? release.PackageSizeBytes);

                        await using (var remoteStream = await resp.Content.ReadAsStreamAsync(ct))
                        await using (var localStream = new FileStream(
                            tempPath,
                            appendMode ? FileMode.Append : FileMode.Create,
                            FileAccess.Write,
                            FileShare.None,
                            81920,
                            useAsync: true))
                        {
                            var buffer = new byte[81920];
                            long received = startOffset;
                            int read;
                            while ((read = await remoteStream.ReadAsync(buffer, ct)) > 0)
                            {
                                await localStream.WriteAsync(buffer.AsMemory(0, read), ct);
                                received += read;
                                if (totalBytes > 0)
                                {
                                    progress?.Report(Math.Clamp((double)received / totalBytes * 100.0, 0, 100));
                                }
                            }
                        }

                        downloadSucceeded = true;
                        break;
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        lastDownloadEx = ex;
                        if (IsTlsException(ex)) break;
                        _log.Warn($"Update download attempt {attempt}/{maxDownloadAttempts} interrupted: {ex.Message}");
                        if (attempt < maxDownloadAttempts)
                        {
                            await Task.Delay(TimeSpan.FromMilliseconds(900 * attempt), ct);
                        }
                    }
                }

                if (!downloadSucceeded)
                {
                    var (errKind, errKey, detail) = await ClassifyFailureAsync(lastDownloadEx, lastDownloadStatus, false, ct);
                    return new UpdateDownloadResult
                    {
                        Success = false,
                        ErrorKind = errKind == UpdateErrorKind.Other ? UpdateErrorKind.DownloadFailed : errKind,
                        ErrorKey = errKind == UpdateErrorKind.Other ? "Update_Err_DownloadFailed" : errKey,
                        ErrorDetail = detail
                    };
                }

                if (!File.Exists(tempPath) || new FileInfo(tempPath).Length == 0)
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                    return new UpdateDownloadResult
                    {
                        Success = false,
                        ErrorKind = UpdateErrorKind.DownloadFailed,
                        ErrorKey = "Update_Err_DownloadFailed"
                    };
                }

                // Compute and verify SHA-256 checksum strictly before accepting the package
                var computedSha = await ComputeSha256Async(tempPath, ct);
                if (!computedSha.Equals(release.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    _log.Error($"SHA-256 mismatch for {safeFileName}! Expected={release.ExpectedSha256}, Actual={computedSha}. Deleting file.");
                    try { File.Delete(tempPath); } catch { }
                    return new UpdateDownloadResult
                    {
                        Success = false,
                        ComputedSha256 = computedSha,
                        ChecksumVerified = false,
                        ErrorKey = "Update_Err_ChecksumMismatch"
                    };
                }

                // Verify archive integrity for ZIP packages or PE header for EXE installers
                var isZipPackage = release.DeliveryMode is UpdateDeliveryMode.PortableZip or UpdateDeliveryMode.SmallPatchZip
                                   || release.IsPortablePackage
                                   || destPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

                if (isZipPackage)
                {
                    try
                    {
                        using var zip = ZipFile.OpenRead(tempPath);
                        if (zip.Entries.Count == 0)
                            throw new InvalidDataException("Empty zip archive.");
                    }
                    catch (Exception zipEx)
                    {
                        _log.Error("Downloaded ZIP update package is corrupted.", zipEx);
                        try { File.Delete(tempPath); } catch { }
                        return new UpdateDownloadResult { Success = false, ErrorKey = "Update_Err_InvalidPackage", ErrorDetail = zipEx.Message };
                    }
                }
                else
                {
                    if (!IsValidWindowsExecutableHeader(tempPath))
                    {
                        _log.Error("Downloaded installer EXE failed PE header integrity check.");
                        try { File.Delete(tempPath); } catch { }
                        return new UpdateDownloadResult { Success = false, ErrorKey = "Update_Err_InvalidPackage", ErrorDetail = "Invalid PE header" };
                    }
                }

                if (File.Exists(destPath)) File.Delete(destPath);
                File.Move(tempPath, destPath);
                progress?.Report(100);

                _log.Info($"Update package downloaded and SHA-256 verified: '{destPath}' ({computedSha}).");
                return new UpdateDownloadResult
                {
                    Success = true,
                    DownloadedFilePath = destPath,
                    ComputedSha256 = computedSha,
                    ChecksumVerified = true
                };
            }
            catch (OperationCanceledException)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                return new UpdateDownloadResult { Success = false, ErrorKey = "Update_Err_Cancelled" };
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                _log.Error("Update package download failed.", ex);
                return new UpdateDownloadResult
                {
                    Success = false,
                    ErrorKey = "Update_Err_DownloadFailed",
                    ErrorDetail = ex.Message
                };
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isBusyFlag, 0);
        }
    }

    public static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct = default)
    {
        using var sha = SHA256.Create();
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await sha.ComputeHashAsync(stream, ct);
        return Convert.ToHexString(hash);
    }

    public static bool IsValidWindowsExecutableHeader(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Length < 64) return false;
            var header = new byte[2];
            var read = fs.Read(header, 0, 2);
            return read == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
        }
        catch
        {
            return false;
        }
    }

    public bool OpenManualDownloadPage(Action<string>? openUrlOverride = null)
    {
        if (openUrlOverride is not null)
        {
            openUrlOverride(OfficialLatestReleasePageUrl);
            return true;
        }

        return LicenseContentProvider.TryOpenExternalUri(OfficialLatestReleasePageUrl, _log);
    }

    /// <summary>
    /// Installs a SHA-256-verified update package completely automatically (ZERO wizard) for both
    /// small and major updates, backing up user data and supporting full automatic rollback on failure.
    /// </summary>
    public UpdateInstallResult LaunchVerifiedUpdate(
        string verifiedPackagePath,
        string newVersion,
        UpdateDeliveryMode? deliveryModeOverride = null,
        string? languageCode = null,
        IProgress<UpdateProgressReport>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(verifiedPackagePath) || !File.Exists(verifiedPackagePath))
        {
            return new UpdateInstallResult { Success = false, ErrorKey = "Update_Err_PackageMissing" };
        }

        using var installMutex = new Mutex(false, @"Local\DareWorldRadio_Updater_Install_Lock", out _);
        var acquired = false;
        try
        {
            acquired = installMutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        if (!acquired)
        {
            return new UpdateInstallResult { Success = false, ErrorKey = "Update_Status_AlreadyRunning" };
        }

        try
        {
            progress?.Report(new UpdateProgressReport(84, "Update_Status_BackingUpData"));
            var userBackupDir = BackupUserDataSnapshot();

            var mode = deliveryModeOverride ?? (IsPortableMode
                ? UpdateDeliveryMode.PortableZip
                : verifiedPackagePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                    ? UpdateDeliveryMode.SmallPatchZip
                    : UpdateDeliveryMode.SilentInstaller);

            return mode switch
            {
                UpdateDeliveryMode.PortableZip => PrepareAndLaunchArchiveUpdate(verifiedPackagePath, newVersion, isOverlayPatch: false, userBackupDir, progress),
                UpdateDeliveryMode.SmallPatchZip => PrepareAndLaunchArchiveUpdate(verifiedPackagePath, newVersion, isOverlayPatch: true, userBackupDir, progress),
                _ => PrepareAndLaunchSilentInstallerUpdate(verifiedPackagePath, newVersion, languageCode ?? "sr-Latn", userBackupDir, progress)
            };
        }
        finally
        {
            try { installMutex.ReleaseMutex(); } catch { }
        }
    }

    /// <summary>
    /// Creates a pre-update backup snapshot of user settings, shortcuts, and SQLite database
    /// (favorites, custom stations, listening history) so no user data can ever be lost.
    /// </summary>
    public string BackupUserDataSnapshot()
    {
        var backupDir = Path.Combine(_paths.UpdatesDirectory, $"UserDataBackup_v{CurrentVersion}");
        try
        {
            Directory.CreateDirectory(backupDir);
            if (File.Exists(_paths.SettingsFilePath))
            {
                File.Copy(_paths.SettingsFilePath, Path.Combine(backupDir, "settings.json"), overwrite: true);
            }
            if (File.Exists(_paths.DatabaseFilePath))
            {
                try
                {
                    using var walConn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_paths.DatabaseFilePath}");
                    walConn.Open();
                    using var cp = walConn.CreateCommand();
                    cp.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                    cp.ExecuteNonQuery();
                }
                catch
                {
                    // Proceed with raw file + WAL copy if checkpoint cannot run
                }
                File.Copy(_paths.DatabaseFilePath, Path.Combine(backupDir, "dare_world_radio.db"), overwrite: true);
            }
            var walPath = _paths.DatabaseFilePath + "-wal";
            if (File.Exists(walPath))
            {
                File.Copy(walPath, Path.Combine(backupDir, "dare_world_radio.db-wal"), overwrite: true);
            }
            var shmPath = _paths.DatabaseFilePath + "-shm";
            if (File.Exists(shmPath))
            {
                File.Copy(shmPath, Path.Combine(backupDir, "dare_world_radio.db-shm"), overwrite: true);
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not create complete pre-update user data backup.", ex);
        }
        return backupDir;
    }

    private UpdateInstallResult PrepareAndLaunchSilentInstallerUpdate(
        string installerExePath,
        string newVersion,
        string languageCode,
        string userBackupDir,
        IProgress<UpdateProgressReport>? progress)
    {
        try
        {
            progress?.Report(new UpdateProgressReport(92, "Update_Status_PreparingSilentInstall"));

            var installDir = _paths.BaseDirectory;
            var currentExePath = Environment.ProcessPath ?? Path.Combine(installDir, "DareWorldRadio.exe");
            var currentExeName = Path.GetFileName(currentExePath);
            var appBackupDir = Path.Combine(_paths.UpdatesDirectory, $"AppBackup_v{CurrentVersion}");
            var innoLogPath = Path.Combine(_paths.LogsDirectory, $"silent_update_v{newVersion}.log");
            var supervisorLogPath = Path.Combine(_paths.LogsDirectory, "auto_update_supervisor.log");
            var scriptPath = Path.Combine(_paths.UpdatesDirectory, "apply_installer_update.ps1");
            var requiresElevation = !CanWriteToDirectory(installDir);
            var installerArgs = BuildSilentInstallerArguments(installDir, languageCode, innoLogPath, requiresElevation);

            var scriptContent = BuildSilentInstallerUpdateScript(
                processId: Environment.ProcessId,
                installerExePath: installerExePath,
                installerArgs: installerArgs,
                installDir: installDir,
                exeName: currentExeName,
                appBackupDir: appBackupDir,
                userBackupDir: userBackupDir,
                dataDir: _paths.DataDirectory,
                databasePath: _paths.DatabaseFilePath,
                settingsPath: _paths.SettingsFilePath,
                lockFilePath: UpdateLockFilePath,
                failureMarkerPath: UpdateFailureMarkerPath,
                logFilePath: supervisorLogPath,
                previousVersion: CurrentVersion,
                targetVersion: newVersion,
                requiresElevation: requiresElevation,
                completedMarkerPath: UpdateCompletedMarkerPath,
                scriptFilePath: scriptPath);

            Directory.CreateDirectory(_paths.UpdatesDirectory);
            File.WriteAllText(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            progress?.Report(new UpdateProgressReport(98, "Update_Status_LaunchingSilentInstall"));

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });

            progress?.Report(new UpdateProgressReport(100, "Update_Status_RestartingForUpdate"));
            _log.Info($"Launched wizard-free silent installer supervisor for version {newVersion} (dir={installDir}, lang={languageCode}, elevated={requiresElevation}).");

            return new UpdateInstallResult
            {
                Success = true,
                ShouldExitApplication = true
            };
        }
        catch (Exception ex)
        {
            _log.Error("Could not launch silent installer update supervisor.", ex);
            return new UpdateInstallResult
            {
                Success = false,
                ErrorKey = "Update_Err_InstallFailed",
                ErrorDetail = ex.Message
            };
        }
    }

    private UpdateInstallResult PrepareAndLaunchArchiveUpdate(
        string zipPath,
        string newVersion,
        bool isOverlayPatch,
        string userBackupDir,
        IProgress<UpdateProgressReport>? progress)
    {
        var stagingRoot = Path.Combine(_paths.UpdatesDirectory, $"Staging_{newVersion}_{Guid.NewGuid():N}");
        try
        {
            progress?.Report(new UpdateProgressReport(88, "Update_Status_ExtractingPackage"));
            Directory.CreateDirectory(stagingRoot);
            ZipFile.ExtractToDirectory(zipPath, stagingRoot, overwriteFiles: true);

            var payloadRoot = ResolveExtractedPortableRoot(stagingRoot);
            if (payloadRoot is null && isOverlayPatch)
            {
                // Small patch archives may contain DLLs/resources without re-bundling the native host EXE
                var topFiles = Directory.GetFiles(stagingRoot, "*", SearchOption.AllDirectories);
                if (topFiles.Length > 0)
                {
                    var subDirs = Directory.GetDirectories(stagingRoot);
                    payloadRoot = (Directory.GetFiles(stagingRoot).Length == 0 && subDirs.Length == 1)
                        ? subDirs[0]
                        : stagingRoot;
                }
            }

            if (payloadRoot is null)
            {
                TryDeleteDirectory(stagingRoot);
                return new UpdateInstallResult { Success = false, ErrorKey = "Update_Err_InvalidPackage" };
            }

            progress?.Report(new UpdateProgressReport(95, "Update_Status_PreparingSilentInstall"));

            var backupDir = Path.Combine(_paths.UpdatesDirectory, $"AppBackup_v{CurrentVersion}");
            var currentExePath = Environment.ProcessPath ?? Path.Combine(_paths.BaseDirectory, IsPortableMode ? "Dare World Radio Portable.exe" : "DareWorldRadio.exe");
            var currentExeName = Path.GetFileName(currentExePath);
            var scriptPath = Path.Combine(_paths.UpdatesDirectory, isOverlayPatch ? "apply_patch_update.ps1" : "apply_portable_update.ps1");
            var logPath = Path.Combine(_paths.LogsDirectory, isOverlayPatch ? "patch_update.log" : "portable_update.log");

            var scriptContent = BuildArchiveUpdatePowerShellScript(
                processId: Environment.ProcessId,
                targetDir: _paths.BaseDirectory,
                stagingPayloadDir: payloadRoot,
                stagingContainerDir: stagingRoot,
                backupDir: backupDir,
                userBackupDir: userBackupDir,
                settingsPath: _paths.SettingsFilePath,
                databasePath: _paths.DatabaseFilePath,
                exeName: currentExeName,
                lockFilePath: UpdateLockFilePath,
                failureMarkerPath: UpdateFailureMarkerPath,
                logFilePath: logPath,
                previousVersion: CurrentVersion,
                targetVersion: newVersion,
                isOverlayPatch: isOverlayPatch,
                completedMarkerPath: UpdateCompletedMarkerPath,
                downloadedPackagePath: zipPath,
                scriptFilePath: scriptPath);

            File.WriteAllText(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            progress?.Report(new UpdateProgressReport(98, "Update_Status_LaunchingSilentInstall"));

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });

            progress?.Report(new UpdateProgressReport(100, "Update_Status_RestartingForUpdate"));
            _log.Info($"Launched automatic archive updater script (overlay={isOverlayPatch}) for version {newVersion} with full rollback support.");

            return new UpdateInstallResult
            {
                Success = true,
                ShouldExitApplication = true
            };
        }
        catch (Exception ex)
        {
            TryDeleteDirectory(stagingRoot);
            _log.Error("Failed to prepare archive update.", ex);
            return new UpdateInstallResult
            {
                Success = false,
                ErrorKey = "Update_Err_InstallFailed",
                ErrorDetail = ex.Message
            };
        }
    }

    public static bool CanWriteToDirectory(string dir)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return false;
            var probe = Path.Combine(dir, $".dwr_write_probe_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string? ResolveExtractedPortableRoot(string stagingRoot)
    {
        if (ContainsPortableExecutable(stagingRoot))
            return stagingRoot;

        var subDirs = Directory.GetDirectories(stagingRoot);
        if (subDirs.Length == 1 && ContainsPortableExecutable(subDirs[0]))
            return subDirs[0];

        return null;
    }

    private static bool ContainsPortableExecutable(string dir)
    {
        return File.Exists(Path.Combine(dir, "Dare World Radio Portable.exe")) ||
               File.Exists(Path.Combine(dir, "DareWorldRadio.exe"));
    }

    /// <summary>
    /// Core atomic file replacement + automatic rollback logic (supports both full replacement and
    /// overlay small-update patching while preserving all user data folders).
    /// </summary>
    public static (bool Success, bool RolledBack, string? ErrorMessage) ApplyPortableUpdateWithRollback(
        string targetDir,
        string stagingPayloadDir,
        string backupDir,
        bool simulateFailureAfterCopy = false,
        bool isOverlayPatch = false)
    {
        try
        {
            if (Directory.Exists(backupDir))
                Directory.Delete(backupDir, recursive: true);
            Directory.CreateDirectory(backupDir);

            // 1. Backup existing program files (excluding protected user data)
            CopyNonProtectedEntries(targetDir, backupDir);

            try
            {
                // 2. Replace or overlay program files from staging payload (never touching protected user data)
                if (!isOverlayPatch)
                {
                    DeleteNonProtectedEntries(targetDir);
                }
                CopyNonProtectedEntries(stagingPayloadDir, targetDir);

                if (simulateFailureAfterCopy)
                    throw new IOException("Simulated failure during update verification.");

                if (!ContainsPortableExecutable(targetDir))
                    throw new FileNotFoundException("Updated executable not found after copy.");

                return (true, false, null);
            }
            catch (Exception updateEx)
            {
                // 3. Rollback: restore previous working version completely while keeping user data intact
                try
                {
                    DeleteNonProtectedEntries(targetDir);
                    CopyNonProtectedEntries(backupDir, targetDir);
                    return (false, true, updateEx.Message);
                }
                catch (Exception rollbackEx)
                {
                    return (false, false, $"Update failed ({updateEx.Message}); rollback error: {rollbackEx.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            return (false, false, ex.Message);
        }
    }

    private static void CopyNonProtectedEntries(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var name = Path.GetFileName(file);
            if (ProtectedPortableTopEntries.Contains(name)) continue;
            File.Copy(file, Path.Combine(destDir, name), overwrite: true);
        }

        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            var name = Path.GetFileName(dir);
            if (ProtectedPortableTopEntries.Contains(name)) continue;
            CopyDirectoryRecursive(dir, Path.Combine(destDir, name));
        }
    }

    private static void DeleteNonProtectedEntries(string targetDir)
    {
        foreach (var file in Directory.GetFiles(targetDir))
        {
            var name = Path.GetFileName(file);
            if (ProtectedPortableTopEntries.Contains(name)) continue;
            File.Delete(file);
        }

        foreach (var dir in Directory.GetDirectories(targetDir))
        {
            var name = Path.GetFileName(dir);
            if (ProtectedPortableTopEntries.Contains(name)) continue;
            Directory.Delete(dir, recursive: true);
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        }
        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            CopyDirectoryRecursive(subDir, Path.Combine(destDir, Path.GetFileName(subDir)));
        }
    }

    public static string BuildSilentInstallerUpdateScript(
        int processId,
        string installerExePath,
        string installerArgs,
        string installDir,
        string exeName,
        string appBackupDir,
        string userBackupDir,
        string dataDir,
        string databasePath,
        string settingsPath,
        string lockFilePath,
        string failureMarkerPath,
        string logFilePath,
        string previousVersion,
        string targetVersion,
        bool requiresElevation,
        string? completedMarkerPath = null,
        string? scriptFilePath = null)
    {
        static string Esc(string s) => s.Replace("'", "''");
        var verbClause = requiresElevation ? "-Verb RunAs" : "";
        var effectiveCompletedMarker = string.IsNullOrWhiteSpace(completedMarkerPath)
            ? Path.Combine(Path.GetDirectoryName(failureMarkerPath) ?? string.Empty, "update_completed.json")
            : completedMarkerPath;
        var effectiveScriptPath = scriptFilePath ?? string.Empty;

        return $$"""
            $ErrorActionPreference = 'Stop'
            $pidToWait = {{processId}}
            $installerExe = '{{Esc(installerExePath)}}'
            $installerArgs = '{{Esc(installerArgs)}}'
            $installDir = '{{Esc(installDir)}}'
            $exeName = '{{Esc(exeName)}}'
            $appBackupDir = '{{Esc(appBackupDir)}}'
            $userBackupDir = '{{Esc(userBackupDir)}}'
            $databasePath = '{{Esc(databasePath)}}'
            $settingsPath = '{{Esc(settingsPath)}}'
            $lockFile = '{{Esc(lockFilePath)}}'
            $failureMarker = '{{Esc(failureMarkerPath)}}'
            $completedMarker = '{{Esc(effectiveCompletedMarker)}}'
            $scriptSelf = '{{Esc(effectiveScriptPath)}}'
            $logFile = '{{Esc(logFilePath)}}'
            $prevVer = '{{Esc(previousVersion)}}'
            $newVer = '{{Esc(targetVersion)}}'
            $protected = @('Data', 'Database', 'Logs', 'Recordings', 'Updates', '_update_backup', '_update_staging', 'settings.json', 'portable.flag', 'navigation_state.json')

            function Write-Log($msg) {
                $ts = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
                Add-Content -Path $logFile -Value "[$ts] $msg" -Encoding UTF8 -ErrorAction SilentlyContinue
            }

            function Copy-FileWithRetry($srcFile, $dstFile) {
                for ($attempt = 1; $attempt -le 5; $attempt++) {
                    try {
                        Copy-Item -Path $srcFile -Destination $dstFile -Force
                        return
                    } catch {
                        if ($attempt -eq 5) { throw }
                        Start-Sleep -Milliseconds (300 * $attempt)
                    }
                }
            }

            function Copy-MergeTree($srcDir, $dstDir, $excludeTop) {
                if (-not (Test-Path $dstDir)) { New-Item -ItemType Directory -Path $dstDir -Force | Out-Null }
                Get-ChildItem -Path $srcDir -Force | ForEach-Object {
                    if ($excludeTop -and ($excludeTop -contains $_.Name)) { return }
                    $destPath = Join-Path $dstDir $_.Name
                    if ($_.PSIsContainer) {
                        Copy-MergeTree -srcDir $_.FullName -dstDir $destPath -excludeTop $null
                    } else {
                        Copy-FileWithRetry -srcFile $_.FullName -dstFile $destPath
                    }
                }
            }

            function Wait-ForAppProcessesToExit($targetPid, $dirPath) {
                for ($i = 0; $i -lt 60; $i++) {
                    if (-not (Get-Process -Id $targetPid -ErrorAction SilentlyContinue)) { break }
                    Start-Sleep -Milliseconds 500
                }
                $normDir = $dirPath.TrimEnd('\').ToLowerInvariant()
                for ($j = 0; $j -lt 20; $j++) {
                    $running = Get-Process -ErrorAction SilentlyContinue | Where-Object {
                        $_.Id -ne $PID -and ($_.ProcessName -like 'Dare*World*Radio*' -or $_.ProcessName -eq 'DareWorldRadio')
                    } | Where-Object {
                        try { $_.MainModule.FileName.ToLowerInvariant().StartsWith($normDir) } catch { $false }
                    }
                    if (-not $running) { break }
                    Start-Sleep -Milliseconds 300
                }
                Start-Sleep -Milliseconds 400
            }

            $mutex = New-Object System.Threading.Mutex($false, '{{ActiveUpdateMutexName}}')
            $hasMutex = $false
            try { $hasMutex = $mutex.WaitOne(5000) } catch [System.Threading.AbandonedMutexException] { $hasMutex = $true }
            Set-Content -Path $lockFile -Value $PID -Encoding ASCII -Force

            try {
                Write-Log "Starting silent wizard-free update $prevVer -> $newVer (waiting for PID $pidToWait)..."
                Wait-ForAppProcessesToExit -targetPid $pidToWait -dirPath $installDir

                # Backup current binaries for automatic rollback if silent installer fails or new version fails to launch
                try {
                    if (Test-Path $appBackupDir) { Remove-Item -Path $appBackupDir -Recurse -Force -ErrorAction SilentlyContinue }
                    Copy-MergeTree -srcDir $installDir -dstDir $appBackupDir -excludeTop $protected
                    Write-Log "Pre-update application backup completed."
                } catch {
                    Write-Log "Warning: non-fatal backup issue: $($_.Exception.Message)"
                }

                Write-Log "Executing silent installer: $installerExe $installerArgs"
                $proc = Start-Process -FilePath $installerExe -ArgumentList $installerArgs {{verbClause}} -Wait -PassThru
                $exitCode = $proc.ExitCode
                Write-Log "Silent installer exited with code $exitCode."

                $exeToRun = Join-Path $installDir $exeName
                if (-not (Test-Path $exeToRun)) {
                    $exeToRun = Join-Path $installDir 'DareWorldRadio.exe'
                }

                if ($exitCode -ne 0 -or -not (Test-Path $exeToRun)) {
                    throw "Silent installer returned exit code $exitCode or executable missing."
                }

                # Ensure user data survived untouched
                if (-not (Test-Path $settingsPath) -and (Test-Path (Join-Path $userBackupDir 'settings.json'))) {
                    Copy-Item -Path (Join-Path $userBackupDir 'settings.json') -Destination $settingsPath -Force
                }
                if (-not (Test-Path $databasePath) -and (Test-Path (Join-Path $userBackupDir 'dare_world_radio.db'))) {
                    Copy-Item -Path (Join-Path $userBackupDir 'dare_world_radio.db') -Destination $databasePath -Force
                }

                # Write completion marker BEFORE launching new version; old installer & backup are deleted ONLY AFTER new version confirms startup
                $completed = @{
                    PreviousVersion = $prevVer
                    TargetVersion = $newVer
                    DownloadedPackagePath = $installerExe
                    AppBackupDir = $appBackupDir
                    UserBackupDir = $userBackupDir
                    InstallerScriptPath = $scriptSelf
                    TimestampUtc = (Get-Date).ToUniversalTime().ToString('o')
                } | ConvertTo-Json
                Set-Content -Path $completedMarker -Value $completed -Encoding UTF8 -Force

                Write-Log "Silent update installed. Releasing lock and launching updated $exeToRun..."
                Remove-Item -Path $lockFile -Force -ErrorAction SilentlyContinue
                if ($hasMutex) { $mutex.ReleaseMutex(); $hasMutex = $false }

                $launched = Start-Process -FilePath $exeToRun -ArgumentList "--updated-from `"$prevVer`" --updated-to `"$newVer`"" -WorkingDirectory $installDir -PassThru
                Start-Sleep -Milliseconds 4500
                if ($launched -and $launched.HasExited -and $launched.ExitCode -ne 0) {
                    throw "Updated application exited abnormally immediately after launch (exit code $($launched.ExitCode))."
                }
                Write-Log "New version process confirmed running (PID=$($launched.Id))."
            }
            catch {
                $errText = $_.Exception.Message
                Write-Log "Silent update FAILED: $errText. Attempting rollback..."
                Remove-Item -Path $completedMarker -Force -ErrorAction SilentlyContinue
                $rolledBack = $false
                try {
                    if (Test-Path $appBackupDir) {
                        Copy-MergeTree -srcDir $appBackupDir -dstDir $installDir -excludeTop $protected
                        $rolledBack = $true
                        Write-Log "Rollback restored previous application files."
                    }
                    if (-not (Test-Path $settingsPath) -and (Test-Path (Join-Path $userBackupDir 'settings.json'))) {
                        Copy-Item -Path (Join-Path $userBackupDir 'settings.json') -Destination $settingsPath -Force
                    }
                    if (-not (Test-Path $databasePath) -and (Test-Path (Join-Path $userBackupDir 'dare_world_radio.db'))) {
                        Copy-Item -Path (Join-Path $userBackupDir 'dare_world_radio.db') -Destination $databasePath -Force
                    }
                }
                catch {
                    Write-Log "Rollback error: $($_.Exception.Message)"
                }

                $record = @{
                    TargetVersion = $newVer
                    PreviousVersion = $prevVer
                    ErrorDetail = $errText
                    RolledBack = $rolledBack
                    TimestampUtc = (Get-Date).ToUniversalTime().ToString('o')
                } | ConvertTo-Json
                Set-Content -Path $failureMarker -Value $record -Encoding UTF8 -Force -ErrorAction SilentlyContinue

                Remove-Item -Path $lockFile -Force -ErrorAction SilentlyContinue
                if ($hasMutex) { $mutex.ReleaseMutex(); $hasMutex = $false }

                $fallbackExe = Join-Path $installDir $exeName
                if (-not (Test-Path $fallbackExe)) { $fallbackExe = Join-Path $installDir 'DareWorldRadio.exe' }
                if (Test-Path $fallbackExe) {
                    Start-Process -FilePath $fallbackExe -WorkingDirectory $installDir
                }
            }
            finally {
                Remove-Item -Path $lockFile -Force -ErrorAction SilentlyContinue
                if ($hasMutex) { try { $mutex.ReleaseMutex() } catch {} }
                $mutex.Dispose()
            }
            """;
    }

    public static string BuildArchiveUpdatePowerShellScript(
        int processId,
        string targetDir,
        string stagingPayloadDir,
        string stagingContainerDir,
        string backupDir,
        string userBackupDir,
        string settingsPath,
        string databasePath,
        string exeName,
        string lockFilePath,
        string failureMarkerPath,
        string logFilePath,
        string previousVersion,
        string targetVersion,
        bool isOverlayPatch,
        string? completedMarkerPath = null,
        string? downloadedPackagePath = null,
        string? scriptFilePath = null)
    {
        static string Esc(string s) => s.Replace("'", "''");
        var effectiveCompletedMarker = string.IsNullOrWhiteSpace(completedMarkerPath)
            ? Path.Combine(Path.GetDirectoryName(failureMarkerPath) ?? string.Empty, "update_completed.json")
            : completedMarkerPath;
        var effectivePackagePath = downloadedPackagePath ?? string.Empty;
        var effectiveScriptPath = scriptFilePath ?? string.Empty;

        var deleteExistingBlock = isOverlayPatch
            ? "# Overlay small-update patch: preserve untouched runtime binaries while replacing updated files"
            : """
                Get-ChildItem -Path $targetDir -Force | Where-Object { $protected -notcontains $_.Name } | ForEach-Object {
                    Remove-Item -Path $_.FullName -Recurse -Force
                }
              """;
        var updateRegistryBlock = isOverlayPatch
            ? $$"""
                # Keep Windows Apps & Features version synchronized after small patch update
                $uninstKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{{InnoAppId}}_is1'
                if (Test-Path $uninstKey) {
                    Set-ItemProperty -Path $uninstKey -Name 'DisplayVersion' -Value $newVer -ErrorAction SilentlyContinue
                    Set-ItemProperty -Path $uninstKey -Name 'DisplayName' -Value "Dare World Radio $newVer" -ErrorAction SilentlyContinue
                }
              """
            : "";

        return $$"""
            $ErrorActionPreference = 'Stop'
            $pidToWait = {{processId}}
            $targetDir = '{{Esc(targetDir)}}'
            $payloadDir = '{{Esc(stagingPayloadDir)}}'
            $stagingContainer = '{{Esc(stagingContainerDir)}}'
            $backupDir = '{{Esc(backupDir)}}'
            $userBackupDir = '{{Esc(userBackupDir)}}'
            $settingsPath = '{{Esc(settingsPath)}}'
            $databasePath = '{{Esc(databasePath)}}'
            $exeName = '{{Esc(exeName)}}'
            $lockFile = '{{Esc(lockFilePath)}}'
            $failureMarker = '{{Esc(failureMarkerPath)}}'
            $completedMarker = '{{Esc(effectiveCompletedMarker)}}'
            $downloadedPkg = '{{Esc(effectivePackagePath)}}'
            $scriptSelf = '{{Esc(effectiveScriptPath)}}'
            $logFile = '{{Esc(logFilePath)}}'
            $prevVer = '{{Esc(previousVersion)}}'
            $newVer = '{{Esc(targetVersion)}}'
            $protected = @('Data', 'Database', 'Logs', 'Recordings', 'Updates', '_update_backup', '_update_staging', 'settings.json', 'portable.flag', 'navigation_state.json')

            function Write-Log($msg) {
                $ts = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
                Add-Content -Path $logFile -Value "[$ts] $msg" -Encoding UTF8 -ErrorAction SilentlyContinue
            }

            function Copy-FileWithRetry($srcFile, $dstFile) {
                for ($attempt = 1; $attempt -le 5; $attempt++) {
                    try {
                        Copy-Item -Path $srcFile -Destination $dstFile -Force
                        return
                    } catch {
                        if ($attempt -eq 5) { throw }
                        Start-Sleep -Milliseconds (300 * $attempt)
                    }
                }
            }

            function Copy-MergeTree($srcDir, $dstDir, $excludeTop) {
                if (-not (Test-Path $dstDir)) { New-Item -ItemType Directory -Path $dstDir -Force | Out-Null }
                Get-ChildItem -Path $srcDir -Force | ForEach-Object {
                    if ($excludeTop -and ($excludeTop -contains $_.Name)) { return }
                    $destPath = Join-Path $dstDir $_.Name
                    if ($_.PSIsContainer) {
                        Copy-MergeTree -srcDir $_.FullName -dstDir $destPath -excludeTop $null
                    } else {
                        Copy-FileWithRetry -srcFile $_.FullName -dstFile $destPath
                    }
                }
            }

            function Wait-ForAppProcessesToExit($targetPid, $dirPath) {
                for ($i = 0; $i -lt 60; $i++) {
                    if (-not (Get-Process -Id $targetPid -ErrorAction SilentlyContinue)) { break }
                    Start-Sleep -Milliseconds 500
                }
                $normDir = $dirPath.TrimEnd('\').ToLowerInvariant()
                for ($j = 0; $j -lt 20; $j++) {
                    $running = Get-Process -ErrorAction SilentlyContinue | Where-Object {
                        $_.Id -ne $PID -and ($_.ProcessName -like 'Dare*World*Radio*' -or $_.ProcessName -eq 'DareWorldRadio')
                    } | Where-Object {
                        try { $_.MainModule.FileName.ToLowerInvariant().StartsWith($normDir) } catch { $false }
                    }
                    if (-not $running) { break }
                    Start-Sleep -Milliseconds 300
                }
                Start-Sleep -Milliseconds 400
            }

            $mutex = New-Object System.Threading.Mutex($false, '{{ActiveUpdateMutexName}}')
            $hasMutex = $false
            try { $hasMutex = $mutex.WaitOne(5000) } catch [System.Threading.AbandonedMutexException] { $hasMutex = $true }
            Set-Content -Path $lockFile -Value $PID -Encoding ASCII -Force

            try {
                Write-Log "Starting automatic archive update $prevVer -> $newVer (waiting for PID $pidToWait)..."
                Wait-ForAppProcessesToExit -targetPid $pidToWait -dirPath $targetDir

                if (Test-Path $backupDir) { Remove-Item -Path $backupDir -Recurse -Force }
                Write-Log "Creating backup of current program files..."
                Copy-MergeTree -srcDir $targetDir -dstDir $backupDir -excludeTop $protected

                Write-Log "Applying new program files while preserving all user data..."
                {{deleteExistingBlock}}
                Copy-MergeTree -srcDir $payloadDir -dstDir $targetDir -excludeTop $protected

                $exeToRun = Join-Path $targetDir $exeName
                if (-not (Test-Path $exeToRun)) {
                    $exeToRun = Join-Path $targetDir 'Dare World Radio Portable.exe'
                }
                if (-not (Test-Path $exeToRun)) {
                    $exeToRun = Join-Path $targetDir 'DareWorldRadio.exe'
                }
                if (-not (Test-Path $exeToRun)) {
                    throw "Updated executable not found in $targetDir"
                }

                {{updateRegistryBlock}}

                # Write completion marker BEFORE launching; backup and downloaded package are deleted ONLY AFTER new version confirms startup
                $completed = @{
                    PreviousVersion = $prevVer
                    TargetVersion = $newVer
                    DownloadedPackagePath = $downloadedPkg
                    AppBackupDir = $backupDir
                    UserBackupDir = $userBackupDir
                    InstallerScriptPath = $scriptSelf
                    TimestampUtc = (Get-Date).ToUniversalTime().ToString('o')
                } | ConvertTo-Json
                Set-Content -Path $completedMarker -Value $completed -Encoding UTF8 -Force

                Write-Log "Archive update applied. Cleaning staging and relaunching $exeToRun..."
                Remove-Item -Path $stagingContainer -Recurse -Force -ErrorAction SilentlyContinue
                Remove-Item -Path $lockFile -Force -ErrorAction SilentlyContinue
                if ($hasMutex) { $mutex.ReleaseMutex(); $hasMutex = $false }

                $launched = Start-Process -FilePath $exeToRun -ArgumentList "--updated-from `"$prevVer`" --updated-to `"$newVer`"" -WorkingDirectory $targetDir -PassThru
                Start-Sleep -Milliseconds 4500
                if ($launched -and $launched.HasExited -and $launched.ExitCode -ne 0) {
                    throw "Updated application exited abnormally immediately after launch (exit code $($launched.ExitCode))."
                }
                Write-Log "New version process confirmed running (PID=$($launched.Id))."
            }
            catch {
                $errText = $_.Exception.Message
                Write-Log "Update FAILED: $errText. Rolling back to previous version..."
                Remove-Item -Path $completedMarker -Force -ErrorAction SilentlyContinue
                $rolledBack = $false
                try {
                    Get-ChildItem -Path $targetDir -Force | Where-Object { $protected -notcontains $_.Name } | ForEach-Object {
                        Remove-Item -Path $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
                    }
                    Copy-MergeTree -srcDir $backupDir -dstDir $targetDir -excludeTop $protected
                    if (-not (Test-Path $settingsPath) -and (Test-Path (Join-Path $userBackupDir 'settings.json'))) {
                        Copy-Item -Path (Join-Path $userBackupDir 'settings.json') -Destination $settingsPath -Force
                    }
                    if (-not (Test-Path $databasePath) -and (Test-Path (Join-Path $userBackupDir 'dare_world_radio.db'))) {
                        Copy-Item -Path (Join-Path $userBackupDir 'dare_world_radio.db') -Destination $databasePath -Force
                    }
                    $rolledBack = $true
                    Write-Log "Rollback completed successfully."
                }
                catch {
                    Write-Log "Rollback encountered error: $($_.Exception.Message)"
                }

                $record = @{
                    TargetVersion = $newVer
                    PreviousVersion = $prevVer
                    ErrorDetail = $errText
                    RolledBack = $rolledBack
                    TimestampUtc = (Get-Date).ToUniversalTime().ToString('o')
                } | ConvertTo-Json
                Set-Content -Path $failureMarker -Value $record -Encoding UTF8 -Force -ErrorAction SilentlyContinue

                Remove-Item -Path $lockFile -Force -ErrorAction SilentlyContinue
                if ($hasMutex) { $mutex.ReleaseMutex(); $hasMutex = $false }

                $fallbackExe = Join-Path $targetDir $exeName
                if (-not (Test-Path $fallbackExe)) { $fallbackExe = Join-Path $targetDir 'Dare World Radio Portable.exe' }
                if (-not (Test-Path $fallbackExe)) { $fallbackExe = Join-Path $targetDir 'DareWorldRadio.exe' }
                if (Test-Path $fallbackExe) {
                    Start-Process -FilePath $fallbackExe -WorkingDirectory $targetDir
                }
            }
            finally {
                Remove-Item -Path $lockFile -Force -ErrorAction SilentlyContinue
                if ($hasMutex) { try { $mutex.ReleaseMutex() } catch {} }
                $mutex.Dispose()
            }
            """;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch { }
    }

    public void Dispose()
    {
        if (_ownsHttp)
        {
            try { _http.Dispose(); } catch { }
        }
    }
}
