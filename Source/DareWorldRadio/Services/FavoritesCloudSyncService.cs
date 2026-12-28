// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum SyncProviderKind
{
    GitHubGist = 0,
    CustomServer = 1
}

public sealed class SyncAccountSession
{
    public string Provider { get; set; } = FavoritesCloudSyncService.ProviderGitHubGist;
    public string Email { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string ServerUrl { get; set; } = FavoritesCloudSyncService.GitHubApiBaseUrl;
    public string Token { get; set; } = string.Empty;
    public string GistId { get; set; } = string.Empty;
    public DateTime? LastSyncedUtc { get; set; }

    public SyncProviderKind ProviderKind =>
        string.Equals(Provider, FavoritesCloudSyncService.ProviderCustomServer, StringComparison.OrdinalIgnoreCase)
            ? SyncProviderKind.CustomServer
            : SyncProviderKind.GitHubGist;

    public string DisplayAccount =>
        !string.IsNullOrWhiteSpace(Email) ? Email :
        !string.IsNullOrWhiteSpace(AccountName) ? AccountName : "Dare World Radio";
}

public sealed class SyncOperationResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public int ImportedCount { get; init; }
    public int RemovedCount { get; init; }
    public int UploadedCount { get; init; }
    public int CategoriesMergedCount { get; init; }

    public static SyncOperationResult Ok(
        string msg,
        int imported = 0,
        int uploaded = 0,
        int removed = 0,
        int categoriesMerged = 0) =>
        new()
        {
            Success = true,
            Message = msg,
            ImportedCount = imported,
            RemovedCount = removed,
            UploadedCount = uploaded,
            CategoriesMergedCount = categoriesMerged
        };

    public static SyncOperationResult Fail(string msg) =>
        new() { Success = false, Message = msg };
}

/// <summary>
/// Unified Cross-Device Favorites Synchronization Service (Windows <-> Android).
/// Supports:
/// 1. Built-in default GitHub Cloud Account Sync (Private Gist `dare-world-radio-favorites.json` — zero server setup,
///    shared identically between Dare World Radio for Windows and Dare World Radio for Android).
/// 2. Optional self-hosted Cloudflare Sync Relay (salted PBKDF2-SHA256 auth, bearer token, JSON schema v1).
///
/// Security:
/// - Session tokens are encrypted at rest with Windows DPAPI (ProtectedData, CurrentUser scope).
/// - Passwords are NEVER stored locally.
/// - Bidirectional merge reconciles additions, categories, and 30-day deletions deterministically by station_uuid.
/// </summary>
public sealed class FavoritesCloudSyncService
{
    public const string ProviderGitHubGist = "github_gist";
    public const string ProviderCustomServer = "custom_server";
    public const string GitHubApiBaseUrl = "https://api.github.com";
    public const string GitHubSignInTokenUrl = "https://github.com/settings/tokens/new?scopes=gist&description=Dare+World+Radio+Sync";
    public const string GitHubSignInUrl = "https://github.com/login";
    public const string GitHubCreateAccountUrl = "https://github.com/signup";
    public const string SyncGistFileName = "dare-world-radio-favorites.json";
    public const string SyncGistDescription = "Dare World Radio Favorites Sync (Windows & Android)";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private static readonly HttpClient SharedHttp = CreateDefaultHttpClient();

    private readonly HttpClient _http;
    private readonly string _sessionPath;
    private readonly DatabaseService _db;
    private readonly LogService _log;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private CancellationTokenSource? _debounceCts;

    public event EventHandler<SyncOperationResult>? SyncCompleted;

    public SyncAccountSession? CurrentSession { get; private set; }
    public bool IsSignedIn => CurrentSession is not null && !string.IsNullOrWhiteSpace(CurrentSession.Token);

    public FavoritesCloudSyncService(AppPaths paths, DatabaseService db, LogService log, HttpClient? httpClient = null)
    {
        _sessionPath = Path.Combine(paths.DataDirectory, "sync_session.dpapi");
        _db = db;
        _log = log;
        _http = httpClient ?? SharedHttp;
        LoadSessionSafe();
    }

    private static HttpClient CreateDefaultHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.Clear();
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", LicenseContentProvider.AppVersion));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static string BuildSignInPageUrl(SyncProviderKind provider, string? customServerUrl = null)
    {
        if (provider == SyncProviderKind.CustomServer)
        {
            var baseUrl = NormalizeServerUrl(customServerUrl ?? string.Empty);
            return string.IsNullOrWhiteSpace(baseUrl) ? GitHubSignInTokenUrl : $"{baseUrl}/login";
        }
        return GitHubSignInTokenUrl;
    }

    public static string BuildCreateAccountPageUrl(SyncProviderKind provider, string? customServerUrl = null)
    {
        if (provider == SyncProviderKind.CustomServer)
        {
            var baseUrl = NormalizeServerUrl(customServerUrl ?? string.Empty);
            return string.IsNullOrWhiteSpace(baseUrl) ? GitHubCreateAccountUrl : $"{baseUrl}/register";
        }
        return GitHubCreateAccountUrl;
    }

    public static bool TryOpenUrlInDefaultBrowser(string url, out string? error)
    {
        error = null;
        var clean = (url ?? string.Empty).Trim();
        if (!Uri.TryCreate(clean, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            error = "Invalid URL.";
            return false;
        }
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri.AbsoluteUri,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Authenticates against GitHub Cloud Account using a personal access token with `gist` scope.
    /// The exact same GitHub account works seamlessly on both Windows and Android.
    /// </summary>
    public async Task<SyncOperationResult> SignInWithGitHubTokenAsync(string token, CancellationToken ct = default)
    {
        var cleanToken = (token ?? string.Empty).Trim();
        if (cleanToken.Length < 10)
            return SyncOperationResult.Fail(LocalizationService.Instance?["FavSync_Err_TokenRequired"] ?? "Access token is required.");

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{GitHubApiBaseUrl}/user");
            ApplyGitHubHeaders(req, cleanToken);
            using var resp = await _http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);

            if (!resp.IsSuccessStatusCode)
            {
                var detail = ExtractErrorMessage(body);
                return SyncOperationResult.Fail(
                    LocalizationService.Instance?.Format("FavSync_Err_AuthRejected", (int)resp.StatusCode, detail)
                    ?? $"Authentication failed ({(int)resp.StatusCode}): {detail}");
            }

            if (resp.Headers.TryGetValues("X-OAuth-Scopes", out var scopesHeader))
            {
                var scopes = string.Join(",", scopesHeader)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (scopes.Length > 0 && !scopes.Any(s => s.Equals("gist", StringComparison.OrdinalIgnoreCase)))
                {
                    return SyncOperationResult.Fail(
                        LocalizationService.Instance?["FavSync_Err_MissingGistScope"]
                        ?? "Token is missing required 'gist' permission.");
                }
            }

            using var doc = JsonDocument.Parse(body);
            var login = doc.RootElement.TryGetProperty("login", out var lEl) ? lEl.GetString() ?? string.Empty : string.Empty;
            var email = doc.RootElement.TryGetProperty("email", out var eEl) ? eEl.GetString() ?? string.Empty : string.Empty;
            var display = !string.IsNullOrWhiteSpace(email) ? email : login;
            if (string.IsNullOrWhiteSpace(display))
                return SyncOperationResult.Fail("Could not read account profile from GitHub.");

            // Locate existing Dare World Radio private sync Gist (if created on Android or another Windows PC)
            var existingGistId = await FindExistingSyncGistIdAsync(cleanToken, ct);

            CurrentSession = new SyncAccountSession
            {
                Provider = ProviderGitHubGist,
                AccountName = login,
                Email = display,
                ServerUrl = GitHubApiBaseUrl,
                Token = cleanToken,
                GistId = existingGistId ?? string.Empty,
                LastSyncedUtc = null
            };
            SaveSessionProtected(CurrentSession);
            _log.Info($"Cloud sync signed in with GitHub account: {login} (existingGist={!string.IsNullOrEmpty(existingGistId)})");
            return SyncOperationResult.Ok(
                LocalizationService.Instance?.Format("FavSync_Msg_SignedInAs", display) ?? $"Signed in as {display}.");
        }
        catch (Exception ex)
        {
            _log.Warn($"GitHub cloud sync authentication failed: {ex.Message}");
            return SyncOperationResult.Fail(ex.Message);
        }
    }

    public Task<SyncOperationResult> RegisterAsync(string serverUrl, string email, string password, CancellationToken ct = default)
        => AuthenticateCustomServerAsync(serverUrl, "/auth/register", email, password, ct);

    public Task<SyncOperationResult> SignInAsync(string serverUrl, string email, string password, CancellationToken ct = default)
        => AuthenticateCustomServerAsync(serverUrl, "/auth/login", email, password, ct);

    public void SignOut()
    {
        CurrentSession = null;
        try { if (File.Exists(_sessionPath)) File.Delete(_sessionPath); } catch { }
        _log.Info("Cloud sync signed out and local encrypted token deleted.");
    }

    private async Task<SyncOperationResult> AuthenticateCustomServerAsync(
        string serverUrl,
        string endpoint,
        string email,
        string password,
        CancellationToken ct)
    {
        var baseUrl = NormalizeServerUrl(serverUrl);
        if (string.IsNullOrWhiteSpace(baseUrl))
            return SyncOperationResult.Fail(LocalizationService.Instance?["FavSync_Err_ServerUrlRequired"] ?? "Sync server URL is required.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return SyncOperationResult.Fail(LocalizationService.Instance?["FavSync_Err_EmailRequired"] ?? "Valid email address is required.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return SyncOperationResult.Fail(LocalizationService.Instance?["FavSync_Err_PasswordRequired"] ?? "Password must be at least 8 characters.");

        try
        {
            var cleanEmail = email.Trim().ToLowerInvariant();
            var payload = JsonSerializer.Serialize(new { email = cleanEmail, password });
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}{endpoint}")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            using var resp = await _http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
            {
                return SyncOperationResult.Fail($"Server error ({(int)resp.StatusCode}): {ExtractErrorMessage(body)}");
            }

            using var doc = JsonDocument.Parse(body);
            var token = doc.RootElement.TryGetProperty("token", out var tokProp) ? tokProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(token))
                return SyncOperationResult.Fail("Server did not return a session token.");

            CurrentSession = new SyncAccountSession
            {
                Provider = ProviderCustomServer,
                AccountName = cleanEmail,
                Email = cleanEmail,
                ServerUrl = baseUrl,
                Token = token,
                GistId = string.Empty,
                LastSyncedUtc = null
            };
            SaveSessionProtected(CurrentSession);
            return SyncOperationResult.Ok(
                LocalizationService.Instance?.Format("FavSync_Msg_SignedInAs", cleanEmail) ?? $"Signed in as {cleanEmail}.");
        }
        catch (Exception ex)
        {
            _log.Warn($"Custom sync server authentication failed: {ex.Message}");
            return SyncOperationResult.Fail(ex.Message);
        }
    }

    /// <summary>
    /// Schedules a debounced background two-way sync after local favorite changes so stations added on Windows
    /// appear automatically on Android without blocking the UI.
    /// </summary>
    public void ScheduleAutoSync(
        bool includeCategoriesAndCustom = true,
        bool syncDeletions = true,
        int delayMs = 1800)
    {
        if (!IsSignedIn) return;
        try
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            var cts = new CancellationTokenSource();
            _debounceCts = cts;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(Math.Max(250, delayMs), cts.Token);
                    if (cts.IsCancellationRequested || !IsSignedIn) return;
                    await SyncNowAsync(includeCategoriesAndCustom, syncDeletions, cts.Token);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    _log.Warn($"Background auto-sync error: {ex.Message}");
                }
            });
        }
        catch { }
    }

    public async Task<SyncOperationResult> SyncNowAsync(
        bool includeCategoriesAndCustom = true,
        bool syncDeletions = true,
        CancellationToken ct = default)
    {
        if (CurrentSession is null || string.IsNullOrWhiteSpace(CurrentSession.Token))
            return SyncOperationResult.Fail(LocalizationService.Instance?["FavSync_Err_NotSignedIn"] ?? "Not signed in.");

        await _syncLock.WaitAsync(ct);
        try
        {
            // 1. Pull remote JSON snapshot from shared provider (GitHub Private Gist or Custom Sync Server)
            var (pullOk, remoteJson, pullErr) = CurrentSession.ProviderKind == SyncProviderKind.GitHubGist
                ? await PullFromGitHubGistAsync(CurrentSession, ct)
                : await PullFromCustomServerAsync(CurrentSession, ct);

            if (!pullOk)
                return SyncOperationResult.Fail(pullErr ?? "Could not fetch remote favorites.");

            int importedCount = 0;
            int removedCount = 0;
            int categoriesMerged = 0;

            var existingLocal = await _db.GetFavoritesAsync(ct: ct);
            var localTimestamps = await _db.GetFavoriteTimestampsAsync(ct);
            var localDeleted = await _db.GetDeletedFavoritesHistoryAsync(limit: 200, ct: ct);
            var localDeletedByUuid = localDeleted
                .GroupBy(d => d.StationUuid, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.Max(x => x.DeletedAtUtc).ToUniversalTime().ToString("O"),
                    StringComparer.OrdinalIgnoreCase);

            // 2. Deterministic two-way merge (categories + additions + 30-day deletions)
            if (!string.IsNullOrWhiteSpace(remoteJson) &&
                remoteJson.Contains("favorites", StringComparison.OrdinalIgnoreCase))
            {
                var remoteDoc = ParseRemoteSyncSnapshot(remoteJson, existingLocal);

                if (includeCategoriesAndCustom)
                {
                    var localCats = await _db.GetFavoriteCategoriesAsync(ct);
                    var localCatIds = new HashSet<string>(localCats.Select(c => c.Id), StringComparer.OrdinalIgnoreCase);
                    foreach (var cat in remoteDoc.Categories)
                    {
                        if (!string.IsNullOrWhiteSpace(cat.Id) && !localCatIds.Contains(cat.Id))
                        {
                            await _db.UpsertFavoriteCategoryAsync(cat, ct);
                            localCatIds.Add(cat.Id);
                            categoriesMerged++;
                        }
                    }
                }

                // Apply remote deletions (tombstones) only if deletion is strictly newer than local addition
                if (syncDeletions && remoteDoc.DeletedFavorites.Count > 0)
                {
                    foreach (var del in remoteDoc.DeletedFavorites)
                    {
                        if (string.IsNullOrWhiteSpace(del.StationUuid)) continue;
                        if (localTimestamps.TryGetValue(del.StationUuid, out var localAddedUtc))
                        {
                            if (IsUtcTimestampNewer(del.DeletedAtUtc, localAddedUtc))
                            {
                                var localSt = existingLocal.FirstOrDefault(s =>
                                    string.Equals(s.StationUuid, del.StationUuid, StringComparison.OrdinalIgnoreCase));
                                await _db.RemoveFavoriteAsync(del.StationUuid, localSt?.EffectiveStreamUrl, ct);
                                removedCount++;
                            }
                        }
                    }
                }

                // Import remote stations that are not locally present (unless locally deleted more recently)
                foreach (var st in remoteDoc.StationsToImport)
                {
                    if (syncDeletions &&
                        localDeletedByUuid.TryGetValue(st.StationUuid, out var localDelUtc) &&
                        IsUtcTimestampNewer(localDelUtc, st.AddedAtUtc))
                    {
                        continue;
                    }

                    var targetCat = includeCategoriesAndCustom && !string.IsNullOrWhiteSpace(st.FavoriteCategoryId)
                        ? st.FavoriteCategoryId
                        : "default";
                    await _db.AddFavoriteAsync(st, targetCat, ct);
                    importedCount++;
                }
            }

            // 3. Build unified snapshot from merged local DB and push back to cloud
            var allLocal = await _db.GetFavoritesAsync(ct: ct);
            var finalTimestamps = await _db.GetFavoriteTimestampsAsync(ct);
            foreach (var st in allLocal)
            {
                if (finalTimestamps.TryGetValue(st.StationUuid, out var ts) && !string.IsNullOrWhiteSpace(ts))
                    st.AddedAtUtc = ts;
            }
            var categories = await _db.GetFavoriteCategoriesAsync(ct);
            var activeUuids = new HashSet<string>(allLocal.Select(f => f.StationUuid), StringComparer.OrdinalIgnoreCase);
            var tombstones = syncDeletions
                ? (await _db.GetDeletedFavoritesHistoryAsync(limit: 200, ct: ct))
                    .Where(d => !string.IsNullOrWhiteSpace(d.StationUuid) && !activeUuids.Contains(d.StationUuid))
                    .GroupBy(d => d.StationUuid, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new DeletedFavoriteTombstone
                    {
                        StationUuid = g.Key,
                        DeletedAtUtc = g.Max(x => x.DeletedAtUtc).ToUniversalTime().ToString("O")
                    })
                    .ToList()
                : null;

            var mergedJson = FavoritesTransferService.ExportToJson(
                categories,
                allLocal,
                tombstones,
                includeCategories: includeCategoriesAndCustom,
                includeExtendedMetadata: true);

            var (pushOk, pushErr) = CurrentSession.ProviderKind == SyncProviderKind.GitHubGist
                ? await PushToGitHubGistAsync(CurrentSession, mergedJson, ct)
                : await PushToCustomServerAsync(CurrentSession, mergedJson, ct);

            if (!pushOk)
                return SyncOperationResult.Fail(pushErr ?? "Upload failed.");

            CurrentSession.LastSyncedUtc = DateTime.UtcNow;
            SaveSessionProtected(CurrentSession);
            _log.Info($"Cloud favorites sync completed ({CurrentSession.Provider}): imported={importedCount}, removed={removedCount}, categories={categoriesMerged}, total={allLocal.Count}");

            var result = SyncOperationResult.Ok(
                LocalizationService.Instance?["FavSync_Msg_SyncedOk"] ?? "Favorites synchronized.",
                imported: importedCount,
                uploaded: allLocal.Count,
                removed: removedCount,
                categoriesMerged: categoriesMerged);
            SyncCompleted?.Invoke(this, result);
            return result;
        }
        catch (Exception ex)
        {
            _log.Warn($"Cloud favorites sync error: {ex.Message}");
            return SyncOperationResult.Fail(ex.Message);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private static FavoritesImportPreview ParseRemoteSyncSnapshot(string remoteJson, IReadOnlyList<RadioStation> existingLocal)
    {
        var preview = FavoritesTransferService.ParseImportContent(remoteJson, SyncGistFileName, existingLocal);
        try
        {
            using var doc = JsonDocument.Parse(remoteJson);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("deleted_favorites", out var delArr) && delArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in delArr.EnumerateArray())
                    {
                        if (el.ValueKind != JsonValueKind.Object) continue;
                        var uuid = el.TryGetProperty("station_uuid", out var u) ? u.GetString() ?? string.Empty : string.Empty;
                        var ts = el.TryGetProperty("deleted_at_utc", out var d) ? d.GetString() ?? string.Empty : string.Empty;
                        if (!string.IsNullOrWhiteSpace(uuid) && !string.IsNullOrWhiteSpace(ts))
                        {
                            preview.DeletedFavorites.Add(new DeletedFavoriteTombstone
                            {
                                StationUuid = uuid.Trim(),
                                DeletedAtUtc = ts.Trim()
                            });
                        }
                    }
                }
                if (root.TryGetProperty("favorites", out var favArr) && favArr.ValueKind == JsonValueKind.Array)
                {
                    var tsByUuid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var el in favArr.EnumerateArray())
                    {
                        if (el.ValueKind != JsonValueKind.Object) continue;
                        var uuid = el.TryGetProperty("station_uuid", out var u) ? u.GetString() ?? string.Empty : string.Empty;
                        var upd = el.TryGetProperty("updated_at_utc", out var ut) ? ut.GetString() ?? string.Empty : string.Empty;
                        var add = el.TryGetProperty("added_at_utc", out var at) ? at.GetString() ?? string.Empty : string.Empty;
                        var best = !string.IsNullOrWhiteSpace(upd) ? upd : add;
                        if (!string.IsNullOrWhiteSpace(uuid) && !string.IsNullOrWhiteSpace(best))
                            tsByUuid[uuid.Trim()] = best.Trim();
                    }
                    foreach (var st in preview.StationsToImport)
                    {
                        if (tsByUuid.TryGetValue(st.StationUuid, out var ts))
                            st.AddedAtUtc = ts;
                    }
                }
            }
        }
        catch { }
        return preview;
    }

    private async Task<string?> FindExistingSyncGistIdAsync(string token, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{GitHubApiBaseUrl}/gists?per_page=100");
        ApplyGitHubHeaders(req, token);
        using var resp = await _http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode) return null;
        var body = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
        foreach (var gist in doc.RootElement.EnumerateArray())
        {
            if (gist.TryGetProperty("files", out var files) &&
                files.ValueKind == JsonValueKind.Object &&
                files.TryGetProperty(SyncGistFileName, out _))
            {
                if (gist.TryGetProperty("id", out var idEl) && !string.IsNullOrWhiteSpace(idEl.GetString()))
                    return idEl.GetString();
            }
        }
        return null;
    }

    private async Task<(bool Ok, string? Json, string? Error)> PullFromGitHubGistAsync(SyncAccountSession session, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(session.GistId))
        {
            var foundId = await FindExistingSyncGistIdAsync(session.Token, ct);
            if (!string.IsNullOrWhiteSpace(foundId))
                session.GistId = foundId;
        }
        if (string.IsNullOrWhiteSpace(session.GistId))
            return (true, null, null); // First sync — no remote gist yet

        using var req = new HttpRequestMessage(HttpMethod.Get, $"{GitHubApiBaseUrl}/gists/{session.GistId}");
        ApplyGitHubHeaders(req, session.Token);
        using var resp = await _http.SendAsync(req, ct);
        if ((int)resp.StatusCode == 404)
        {
            session.GistId = string.Empty;
            return (true, null, null);
        }
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            return (false, null, $"GitHub Gist pull failed ({(int)resp.StatusCode}): {ExtractErrorMessage(body)}");

        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("files", out var files) &&
            files.TryGetProperty(SyncGistFileName, out var fileEl))
        {
            var truncated = fileEl.TryGetProperty("truncated", out var tr) && tr.GetBoolean();
            if (truncated && fileEl.TryGetProperty("raw_url", out var rawEl) && !string.IsNullOrWhiteSpace(rawEl.GetString()))
            {
                using var rawReq = new HttpRequestMessage(HttpMethod.Get, rawEl.GetString());
                ApplyGitHubHeaders(rawReq, session.Token);
                using var rawResp = await _http.SendAsync(rawReq, ct);
                if (rawResp.IsSuccessStatusCode)
                    return (true, await rawResp.Content.ReadAsStringAsync(ct), null);
            }
            if (fileEl.TryGetProperty("content", out var contentEl))
                return (true, contentEl.GetString(), null);
        }
        return (true, null, null);
    }

    private async Task<(bool Ok, string? Error)> PushToGitHubGistAsync(SyncAccountSession session, string mergedJson, CancellationToken ct)
    {
        var filesObj = new Dictionary<string, object>
        {
            [SyncGistFileName] = new { content = mergedJson }
        };

        if (string.IsNullOrWhiteSpace(session.GistId))
        {
            var payload = JsonSerializer.Serialize(new
            {
                description = SyncGistDescription,
                @public = false,
                files = filesObj
            });
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{GitHubApiBaseUrl}/gists")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            ApplyGitHubHeaders(req, session.Token);
            using var resp = await _http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                return (false, $"GitHub Gist create failed ({(int)resp.StatusCode}): {ExtractErrorMessage(body)}");
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("id", out var idEl))
                session.GistId = idEl.GetString() ?? string.Empty;
            return (true, null);
        }
        else
        {
            var payload = JsonSerializer.Serialize(new
            {
                description = SyncGistDescription,
                files = filesObj
            });
            using var req = new HttpRequestMessage(HttpMethod.Patch, $"{GitHubApiBaseUrl}/gists/{session.GistId}")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            ApplyGitHubHeaders(req, session.Token);
            using var resp = await _http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                return (false, $"GitHub Gist update failed ({(int)resp.StatusCode}): {ExtractErrorMessage(body)}");
            return (true, null);
        }
    }

    private async Task<(bool Ok, string? Json, string? Error)> PullFromCustomServerAsync(SyncAccountSession session, CancellationToken ct)
    {
        var baseUrl = NormalizeServerUrl(session.ServerUrl);
        using var getReq = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/sync/favorites");
        getReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        using var getResp = await _http.SendAsync(getReq, ct);
        var body = await getResp.Content.ReadAsStringAsync(ct);
        if (!getResp.IsSuccessStatusCode)
            return (false, null, $"Pull failed ({(int)getResp.StatusCode}): {ExtractErrorMessage(body)}");
        return (true, body, null);
    }

    private async Task<(bool Ok, string? Error)> PushToCustomServerAsync(SyncAccountSession session, string mergedJson, CancellationToken ct)
    {
        var baseUrl = NormalizeServerUrl(session.ServerUrl);
        using var putReq = new HttpRequestMessage(HttpMethod.Put, $"{baseUrl}/sync/favorites")
        {
            Content = new StringContent(mergedJson, Encoding.UTF8, "application/json")
        };
        putReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        using var putResp = await _http.SendAsync(putReq, ct);
        if (!putResp.IsSuccessStatusCode)
        {
            var err = await putResp.Content.ReadAsStringAsync(ct);
            return (false, $"Upload failed ({(int)putResp.StatusCode}): {ExtractErrorMessage(err)}");
        }
        return (true, null);
    }

    private static void ApplyGitHubHeaders(HttpRequestMessage req, string token)
    {
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Accept.Clear();
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        req.Headers.UserAgent.Clear();
        req.Headers.UserAgent.Add(new ProductInfoHeaderValue("DareWorldRadio", LicenseContentProvider.AppVersion));
    }

    public static bool IsUtcTimestampNewer(string? candidateUtc, string? baselineUtc)
    {
        if (string.IsNullOrWhiteSpace(candidateUtc)) return false;
        if (string.IsNullOrWhiteSpace(baselineUtc)) return true;
        if (DateTimeOffset.TryParse(candidateUtc, out var c) && DateTimeOffset.TryParse(baselineUtc, out var b))
            return c > b;
        return string.CompareOrdinal(candidateUtc, baselineUtc) > 0;
    }

    public static string NormalizeServerUrl(string url)
    {
        var trimmed = (url ?? string.Empty).Trim().TrimEnd('/');
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http"))
            return trimmed;
        return string.Empty;
    }

    private static string ExtractErrorMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err))
                return err.GetString() ?? body;
            if (doc.RootElement.TryGetProperty("message", out var msg))
                return msg.GetString() ?? body;
        }
        catch { }
        return string.IsNullOrWhiteSpace(body) ? "Unknown error" : body[..Math.Min(160, body.Length)];
    }

    private void SaveSessionProtected(SyncAccountSession session)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_sessionPath)!);
            var raw = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(session, JsonOptions));
            var encrypted = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_sessionPath, encrypted);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not persist protected sync session.", ex);
        }
    }

    private void LoadSessionSafe()
    {
        try
        {
            if (!File.Exists(_sessionPath)) return;
            var encrypted = File.ReadAllBytes(_sessionPath);
            var raw = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            CurrentSession = JsonSerializer.Deserialize<SyncAccountSession>(Encoding.UTF8.GetString(raw), JsonOptions);
        }
        catch
        {
            CurrentSession = null;
        }
    }
}
