using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DareWorldRadio.Services;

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
}

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = string.Empty;
    public UpdateReleaseInfo? LatestRelease { get; init; }
    public string? ErrorKey { get; init; }
    public string? ErrorDetail { get; init; }
}

public sealed class UpdateDownloadResult
{
    public bool Success { get; init; }
    public string DownloadedFilePath { get; init; } = string.Empty;
    public string ComputedSha256 { get; init; } = string.Empty;
    public bool ChecksumVerified { get; init; }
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

public sealed class UpdateService : IDisposable
{
    public const string RepoOwner = "daretadija-code";
    public const string RepoName = "dare-world-radio";
    public const string OfficialRepoUrl = "https://github.com/daretadija-code/dare-world-radio";
    public const string OfficialLatestReleasePageUrl = "https://github.com/daretadija-code/dare-world-radio/releases/latest";
    public const string OfficialLatestReleaseApiUrl = "https://api.github.com/repos/daretadija-code/dare-world-radio/releases/latest";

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
        "portable.flag"
    };

    private readonly AppPaths _paths;
    private readonly LogService _log;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private int _isBusyFlag;

    public bool IsBusy => Volatile.Read(ref _isBusyFlag) != 0;
    public string CurrentVersion => LicenseContentProvider.AppVersion;
    public bool IsPortableMode => _paths.IsPortableMode;

    public UpdateService(AppPaths paths, LogService log, HttpClient? httpClient = null)
    {
        _paths = paths;
        _log = log;
        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttp = false;
        }
        else
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
            };
            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            _http.DefaultRequestHeaders.UserAgent.Clear();
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", CurrentVersion));
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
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

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        if (Interlocked.CompareExchange(ref _isBusyFlag, 1, 0) != 0)
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = CurrentVersion,
                ErrorKey = "Update_Status_AlreadyRunning"
            };
        }

        try
        {
            _log.Info($"Checking GitHub Releases for updates (current={CurrentVersion}, portable={IsPortableMode})...");

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            using var req = new HttpRequestMessage(HttpMethod.Get, OfficialLatestReleaseApiUrl);
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, timeoutCts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                var status = (int)resp.StatusCode;
                _log.Warn($"GitHub update check returned HTTP {status}.");
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = CurrentVersion,
                    ErrorKey = "Update_Err_CheckFailed",
                    ErrorDetail = $"HTTP {status}"
                };
            }

            var json = await resp.Content.ReadAsStringAsync(timeoutCts.Token);
            var release = await ParseReleaseJsonAsync(json, IsPortableMode, timeoutCts.Token);
            if (release is null)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = CurrentVersion,
                    ErrorKey = "Update_Err_InvalidRelease"
                };
            }

            var isNewer = IsNewerVersion(CurrentVersion, release.Version);
            _log.Info($"Update check complete: current={CurrentVersion}, latest={release.Version}, updateAvailable={isNewer}");

            return new UpdateCheckResult
            {
                Success = true,
                IsUpdateAvailable = isNewer,
                CurrentVersion = CurrentVersion,
                LatestRelease = release
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new UpdateCheckResult { Success = false, CurrentVersion = CurrentVersion, ErrorKey = "Update_Err_Cancelled" };
        }
        catch (OperationCanceledException)
        {
            _log.Warn("GitHub update check timed out.");
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = CurrentVersion,
                ErrorKey = "Update_Err_NoNetwork",
                ErrorDetail = "Timeout"
            };
        }
        catch (HttpRequestException ex)
        {
            _log.Warn("Network error during update check.", ex);
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = CurrentVersion,
                ErrorKey = "Update_Err_NoNetwork",
                ErrorDetail = ex.Message
            };
        }
        catch (Exception ex)
        {
            _log.Error("Unexpected error during update check.", ex);
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = CurrentVersion,
                ErrorKey = "Update_Err_CheckFailed",
                ErrorDetail = ex.Message
            };
        }
        finally
        {
            Interlocked.Exchange(ref _isBusyFlag, 0);
        }
    }

    public async Task<UpdateReleaseInfo?> ParseReleaseJsonAsync(string json, bool isPortableMode, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tagName = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
        if (!TryParseVersion(tagName, out var parsedVer))
            return null;

        var releaseName = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? tagName : tagName;
        var body = root.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() ?? string.Empty : string.Empty;
        var htmlUrl = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() ?? OfficialRepoUrl : OfficialRepoUrl;
        DateTime? publishedAt = null;
        if (root.TryGetProperty("published_at", out var pubEl) &&
            DateTime.TryParse(pubEl.GetString(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
        {
            publishedAt = dt;
        }

        string selectedAssetName = string.Empty;
        string selectedAssetUrl = string.Empty;
        long selectedAssetSize = 0;
        string selectedAssetDigest = string.Empty;
        string? checksumsAssetUrl = null;

        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsEl.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? string.Empty : string.Empty;
                var dlUrl = asset.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() ?? string.Empty : string.Empty;
                var size = asset.TryGetProperty("size", out var sEl) && sEl.TryGetInt64(out var sz) ? sz : 0;
                var digest = asset.TryGetProperty("digest", out var dEl) ? dEl.GetString() ?? string.Empty : string.Empty;

                if (!IsTrustedOfficialDownloadUrl(dlUrl))
                    continue;

                if (name.Contains("sha256", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    checksumsAssetUrl = dlUrl;
                    continue;
                }

                var isMatch = isPortableMode
                    ? name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && name.Contains("portable", StringComparison.OrdinalIgnoreCase)
                    : name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Contains("setup", StringComparison.OrdinalIgnoreCase);

                if (isMatch && string.IsNullOrEmpty(selectedAssetUrl))
                {
                    selectedAssetName = name;
                    selectedAssetUrl = dlUrl;
                    selectedAssetSize = size;
                    if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    {
                        selectedAssetDigest = digest["sha256:".Length..].Trim().ToUpperInvariant();
                    }
                }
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

        return new UpdateReleaseInfo
        {
            TagName = tagName,
            Version = $"{parsedVer.Major}.{parsedVer.Minor}.{parsedVer.Build}",
            ReleaseName = releaseName,
            ReleaseNotes = body,
            HtmlUrl = htmlUrl,
            PublishedAtUtc = publishedAt,
            PackageFileName = selectedAssetName,
            PackageDownloadUrl = selectedAssetUrl,
            PackageSizeBytes = selectedAssetSize,
            ExpectedSha256 = expectedSha256.ToUpperInvariant(),
            IsPortablePackage = isPortableMode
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
                if (File.Exists(tempPath)) File.Delete(tempPath);

                _log.Info($"Downloading update package from official GitHub Release: {release.PackageDownloadUrl}");
                using var resp = await _http.GetAsync(release.PackageDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();

                var totalBytes = resp.Content.Headers.ContentLength ?? release.PackageSizeBytes;
                await using (var remoteStream = await resp.Content.ReadAsStreamAsync(ct))
                await using (var localStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    var buffer = new byte[81920];
                    long received = 0;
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

                if (new FileInfo(tempPath).Length == 0)
                {
                    try { File.Delete(tempPath); } catch { }
                    return new UpdateDownloadResult { Success = false, ErrorKey = "Update_Err_DownloadFailed" };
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

                // For Portable ZIP packages, verify archive integrity; for EXE installers, verify valid Windows PE header
                if (release.IsPortablePackage)
                {
                    try
                    {
                        using var zip = ZipFile.OpenRead(tempPath);
                        if (zip.Entries.Count == 0)
                            throw new InvalidDataException("Empty zip archive.");
                    }
                    catch (Exception zipEx)
                    {
                        _log.Error("Downloaded portable ZIP package is corrupted.", zipEx);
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
    /// Installs a SHA-256-verified update package safely for either Installer or Portable mode.
    /// Prevents concurrent update launches across processes via a named mutex.
    /// </summary>
    public UpdateInstallResult LaunchVerifiedUpdate(string verifiedPackagePath, string newVersion)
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
            // Always create a safety backup of user settings before any update
            BackupUserSettingsSnapshot();

            return IsPortableMode
                ? PrepareAndLaunchPortableUpdate(verifiedPackagePath, newVersion)
                : LaunchInstallerUpdate(verifiedPackagePath);
        }
        finally
        {
            try { installMutex.ReleaseMutex(); } catch { }
        }
    }

    private void BackupUserSettingsSnapshot()
    {
        try
        {
            if (File.Exists(_paths.SettingsFilePath))
            {
                var backupDir = Path.Combine(_paths.UpdatesDirectory, $"SettingsBackup_v{CurrentVersion}");
                Directory.CreateDirectory(backupDir);
                File.Copy(_paths.SettingsFilePath, Path.Combine(backupDir, "settings.json"), overwrite: true);
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not create pre-update settings backup.", ex);
        }
    }

    private UpdateInstallResult LaunchInstallerUpdate(string installerExePath)
    {
        try
        {
            _log.Info($"Launching verified installer update: {installerExePath}");
            Process.Start(new ProcessStartInfo
            {
                FileName = installerExePath,
                Arguments = "/CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                UseShellExecute = true
            });

            return new UpdateInstallResult
            {
                Success = true,
                ShouldExitApplication = true
            };
        }
        catch (Exception ex)
        {
            _log.Error("Could not launch installer update.", ex);
            return new UpdateInstallResult
            {
                Success = false,
                ErrorKey = "Update_Err_InstallFailed",
                ErrorDetail = ex.Message
            };
        }
    }

    private UpdateInstallResult PrepareAndLaunchPortableUpdate(string zipPath, string newVersion)
    {
        var stagingRoot = Path.Combine(_paths.UpdatesDirectory, $"Staging_{newVersion}_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(stagingRoot);
            ZipFile.ExtractToDirectory(zipPath, stagingRoot, overwriteFiles: true);

            var payloadRoot = ResolveExtractedPortableRoot(stagingRoot);
            if (payloadRoot is null)
            {
                TryDeleteDirectory(stagingRoot);
                return new UpdateInstallResult { Success = false, ErrorKey = "Update_Err_InvalidPackage" };
            }

            var backupDir = Path.Combine(_paths.BaseDirectory, "_update_backup");
            var currentExePath = Environment.ProcessPath ?? Path.Combine(_paths.BaseDirectory, "Dare World Radio Portable.exe");
            var currentExeName = Path.GetFileName(currentExePath);
            var scriptPath = Path.Combine(_paths.UpdatesDirectory, "apply_portable_update.ps1");
            var logPath = Path.Combine(_paths.LogsDirectory, "portable_update.log");

            var scriptContent = BuildPortableUpdatePowerShellScript(
                processId: Environment.ProcessId,
                targetDir: _paths.BaseDirectory,
                stagingPayloadDir: payloadRoot,
                stagingContainerDir: stagingRoot,
                backupDir: backupDir,
                exeName: currentExeName,
                logFilePath: logPath);

            File.WriteAllText(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });

            _log.Info($"Launched portable updater script for version {newVersion} with rollback support.");
            return new UpdateInstallResult
            {
                Success = true,
                ShouldExitApplication = true
            };
        }
        catch (Exception ex)
        {
            TryDeleteDirectory(stagingRoot);
            _log.Error("Failed to prepare portable update.", ex);
            return new UpdateInstallResult
            {
                Success = false,
                ErrorKey = "Update_Err_InstallFailed",
                ErrorDetail = ex.Message
            };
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
    /// Core portable file replacement + automatic rollback logic (used for direct verification in automated tests).
    /// Preserves all user data folders (Data, Database, Logs, Recordings, settings.json, portable.flag).
    /// </summary>
    public static (bool Success, bool RolledBack, string? ErrorMessage) ApplyPortableUpdateWithRollback(
        string targetDir,
        string stagingPayloadDir,
        string backupDir,
        bool simulateFailureAfterCopy = false)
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
                // 2. Replace program files from staging payload (never touching protected user data)
                DeleteNonProtectedEntries(targetDir);
                CopyNonProtectedEntries(stagingPayloadDir, targetDir);

                if (simulateFailureAfterCopy)
                    throw new IOException("Simulated failure during portable update verification.");

                if (!ContainsPortableExecutable(targetDir))
                    throw new FileNotFoundException("Updated portable executable not found after copy.");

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

    private static string BuildPortableUpdatePowerShellScript(
        int processId,
        string targetDir,
        string stagingPayloadDir,
        string stagingContainerDir,
        string backupDir,
        string exeName,
        string logFilePath)
    {
        static string Esc(string s) => s.Replace("'", "''");
        return $$"""
            $ErrorActionPreference = 'Stop'
            $pidToWait = {{processId}}
            $targetDir = '{{Esc(targetDir)}}'
            $payloadDir = '{{Esc(stagingPayloadDir)}}'
            $stagingContainer = '{{Esc(stagingContainerDir)}}'
            $backupDir = '{{Esc(backupDir)}}'
            $exeName = '{{Esc(exeName)}}'
            $logFile = '{{Esc(logFilePath)}}'
            $protected = @('Data', 'Database', 'Logs', 'Recordings', 'Updates', '_update_backup', '_update_staging', 'settings.json', 'portable.flag')

            function Write-Log($msg) {
                $ts = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
                Add-Content -Path $logFile -Value "[$ts] $msg" -Encoding UTF8 -ErrorAction SilentlyContinue
            }

            Write-Log "Starting Portable update for PID $pidToWait..."
            for ($i = 0; $i -lt 40; $i++) {
                if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 500
            }
            Start-Sleep -Milliseconds 500

            try {
                if (Test-Path $backupDir) { Remove-Item -Path $backupDir -Recurse -Force }
                New-Item -ItemType Directory -Path $backupDir -Force | Out-Null

                Write-Log "Creating backup of current program files..."
                Get-ChildItem -Path $targetDir -Force | Where-Object { $protected -notcontains $_.Name } | ForEach-Object {
                    Copy-Item -Path $_.FullName -Destination (Join-Path $backupDir $_.Name) -Recurse -Force
                }

                Write-Log "Applying new portable files while preserving user data..."
                Get-ChildItem -Path $targetDir -Force | Where-Object { $protected -notcontains $_.Name } | ForEach-Object {
                    Remove-Item -Path $_.FullName -Recurse -Force
                }
                Get-ChildItem -Path $payloadDir -Force | Where-Object { $protected -notcontains $_.Name } | ForEach-Object {
                    Copy-Item -Path $_.FullName -Destination (Join-Path $targetDir $_.Name) -Recurse -Force
                }

                $exeToRun = Join-Path $targetDir $exeName
                if (-not (Test-Path $exeToRun)) {
                    $exeToRun = Join-Path $targetDir 'Dare World Radio Portable.exe'
                }
                if (-not (Test-Path $exeToRun)) {
                    throw "Updated executable not found in $targetDir"
                }

                Write-Log "Portable update succeeded. Relaunching $exeToRun"
                Remove-Item -Path $stagingContainer -Recurse -Force -ErrorAction SilentlyContinue
                Start-Process -FilePath $exeToRun -WorkingDirectory $targetDir
            }
            catch {
                Write-Log "Update FAILED: $($_.Exception.Message). Rolling back to previous version..."
                try {
                    Get-ChildItem -Path $targetDir -Force | Where-Object { $protected -notcontains $_.Name } | ForEach-Object {
                        Remove-Item -Path $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
                    }
                    Get-ChildItem -Path $backupDir -Force | ForEach-Object {
                        Copy-Item -Path $_.FullName -Destination (Join-Path $targetDir $_.Name) -Recurse -Force
                    }
                    Write-Log "Rollback completed successfully."
                }
                catch {
                    Write-Log "Rollback encountered error: $($_.Exception.Message)"
                }

                $fallbackExe = Join-Path $targetDir $exeName
                if (Test-Path $fallbackExe) {
                    Start-Process -FilePath $fallbackExe -WorkingDirectory $targetDir
                }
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
