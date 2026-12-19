// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class SyncAccountSession
{
    public string Email { get; set; } = string.Empty;
    public string ServerUrl { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public DateTime? LastSyncedUtc { get; set; }
}

public sealed class SyncOperationResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public int ImportedCount { get; init; }
    public int UploadedCount { get; init; }

    public static SyncOperationResult Ok(string msg, int imported = 0, int uploaded = 0) =>
        new() { Success = true, Message = msg, ImportedCount = imported, UploadedCount = uploaded };
    public static SyncOperationResult Fail(string msg) =>
        new() { Success = false, Message = msg };
}

/// <summary>
/// Cross-device Favorites synchronization client (Windows <-> Android) backed by the
/// Dare World Radio Cloudflare Sync Relay (salted PBKDF2 auth, bearer token, JSON schema v1 merge).
/// Session tokens are encrypted at rest with Windows DPAPI (ProtectedData); passwords are NEVER stored locally.
/// </summary>
public sealed class FavoritesCloudSyncService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    private readonly string _sessionPath;
    private readonly DatabaseService _db;
    private readonly LogService _log;

    public SyncAccountSession? CurrentSession { get; private set; }
    public bool IsSignedIn => CurrentSession is not null && !string.IsNullOrWhiteSpace(CurrentSession.Token);

    public FavoritesCloudSyncService(AppPaths paths, DatabaseService db, LogService log)
    {
        _sessionPath = Path.Combine(paths.DataDirectory, "sync_session.dpapi");
        _db = db;
        _log = log;
        LoadSessionSafe();
    }

    public async Task<SyncOperationResult> RegisterAsync(string serverUrl, string email, string password, CancellationToken ct = default)
        => await AuthenticateAsync(serverUrl, "/auth/register", email, password, ct);

    public async Task<SyncOperationResult> SignInAsync(string serverUrl, string email, string password, CancellationToken ct = default)
        => await AuthenticateAsync(serverUrl, "/auth/login", email, password, ct);

    public void SignOut()
    {
        CurrentSession = null;
        try { if (File.Exists(_sessionPath)) File.Delete(_sessionPath); } catch { }
    }

    private async Task<SyncOperationResult> AuthenticateAsync(string serverUrl, string endpoint, string email, string password, CancellationToken ct)
    {
        var baseUrl = NormalizeServerUrl(serverUrl);
        if (string.IsNullOrWhiteSpace(baseUrl))
            return SyncOperationResult.Fail("Sync server URL is required.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return SyncOperationResult.Fail("Valid email address is required.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return SyncOperationResult.Fail("Password must be at least 8 characters.");

        try
        {
            var payload = JsonSerializer.Serialize(new { email = email.Trim().ToLowerInvariant(), password });
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}{endpoint}")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            using var resp = await Http.SendAsync(req, ct);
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
                Email = email.Trim().ToLowerInvariant(),
                ServerUrl = baseUrl,
                Token = token,
                LastSyncedUtc = null
            };
            SaveSessionProtected(CurrentSession);
            return SyncOperationResult.Ok("Signed in successfully.");
        }
        catch (Exception ex)
        {
            _log.Warn($"Sync authentication failed: {ex.Message}");
            return SyncOperationResult.Fail(ex.Message);
        }
    }

    public async Task<SyncOperationResult> SyncNowAsync(CancellationToken ct = default)
    {
        if (CurrentSession is null || string.IsNullOrWhiteSpace(CurrentSession.Token))
            return SyncOperationResult.Fail("Not signed in.");

        try
        {
            var baseUrl = NormalizeServerUrl(CurrentSession.ServerUrl);
            int importedCount = 0;

            // 1. Pull remote favorites snapshot and merge non-destructively into local SQLite DB
            var existingLocal = await _db.GetFavoritesAsync(ct: ct);
            using (var getReq = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/sync/favorites"))
            {
                getReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CurrentSession.Token);
                using var getResp = await Http.SendAsync(getReq, ct);
                if (getResp.IsSuccessStatusCode)
                {
                    var remoteJson = await getResp.Content.ReadAsStringAsync(ct);
                    if (!string.IsNullOrWhiteSpace(remoteJson) && remoteJson.Contains("favorites", StringComparison.OrdinalIgnoreCase))
                    {
                        var preview = FavoritesTransferService.ParseImportContent(remoteJson, "cloud-sync.json", existingLocal);
                        foreach (var st in preview.StationsToImport)
                        {
                            await _db.AddFavoriteAsync(st, st.FavoriteCategoryId ?? "default", ct);
                            importedCount++;
                        }
                    }
                }
            }

            // 2. Push merged local favorites snapshot back to cloud sync relay
            var allLocal = await _db.GetFavoritesAsync(ct: ct);
            var categories = await _db.GetFavoriteCategoriesAsync(ct);
            var mergedJson = FavoritesTransferService.ExportToJson(categories, allLocal);

            using (var putReq = new HttpRequestMessage(HttpMethod.Put, $"{baseUrl}/sync/favorites"))
            {
                putReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CurrentSession.Token);
                putReq.Content = new StringContent(mergedJson, Encoding.UTF8, "application/json");
                using var putResp = await Http.SendAsync(putReq, ct);
                if (!putResp.IsSuccessStatusCode)
                {
                    var err = await putResp.Content.ReadAsStringAsync(ct);
                    return SyncOperationResult.Fail($"Upload failed ({(int)putResp.StatusCode}): {ExtractErrorMessage(err)}");
                }
            }

            CurrentSession.LastSyncedUtc = DateTime.UtcNow;
            SaveSessionProtected(CurrentSession);
            _log.Info($"Cloud favorites sync completed: imported={importedCount}, uploaded={allLocal.Count}");
            return SyncOperationResult.Ok("Favorites synchronized.", importedCount, allLocal.Count);
        }
        catch (Exception ex)
        {
            _log.Warn($"Cloud favorites sync error: {ex.Message}");
            return SyncOperationResult.Fail(ex.Message);
        }
    }

    private static string NormalizeServerUrl(string url)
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
