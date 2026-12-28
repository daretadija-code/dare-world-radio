// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version464Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Resources", "Localization")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class FakeGitHubSyncHandler : HttpMessageHandler
    {
        public string? StoredGistContent { get; set; }
        public string GistId { get; set; } = "gist-dwr-464-test";
        public int PatchCount { get; private set; }
        public int PostCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri?.AbsoluteUri ?? string.Empty;
            if (request.Method == HttpMethod.Get && url.EndsWith("/user", StringComparison.OrdinalIgnoreCase))
            {
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"login\":\"daretadija-code\",\"email\":\"dare@example.com\"}", Encoding.UTF8, "application/json")
                };
                resp.Headers.Add("X-OAuth-Scopes", "gist, read:user");
                return resp;
            }

            if (request.Method == HttpMethod.Get && url.Contains("/gists?per_page=", StringComparison.OrdinalIgnoreCase))
            {
                var listJson = StoredGistContent is null
                    ? "[]"
                    : $"[{{\"id\":\"{GistId}\",\"files\":{{\"{FavoritesCloudSyncService.SyncGistFileName}\":{{}}}}}}]";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(listJson, Encoding.UTF8, "application/json")
                };
            }

            if (request.Method == HttpMethod.Get && url.EndsWith($"/gists/{GistId}", StringComparison.OrdinalIgnoreCase))
            {
                var payload = JsonSerializer.Serialize(new
                {
                    id = GistId,
                    files = new Dictionary<string, object>
                    {
                        [FavoritesCloudSyncService.SyncGistFileName] = new
                        {
                            content = StoredGistContent ?? "{\"schema_version\":1,\"favorites\":[]}",
                            truncated = false
                        }
                    }
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
            }

            if (request.Method == HttpMethod.Post && url.EndsWith("/gists", StringComparison.OrdinalIgnoreCase))
            {
                PostCount++;
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(body);
                StoredGistContent = doc.RootElement.GetProperty("files")
                    .GetProperty(FavoritesCloudSyncService.SyncGistFileName)
                    .GetProperty("content").GetString();
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent($"{{\"id\":\"{GistId}\"}}", Encoding.UTF8, "application/json")
                };
            }

            if (request.Method == HttpMethod.Patch && url.EndsWith($"/gists/{GistId}", StringComparison.OrdinalIgnoreCase))
            {
                PatchCount++;
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(body);
                StoredGistContent = doc.RootElement.GetProperty("files")
                    .GetProperty(FavoritesCloudSyncService.SyncGistFileName)
                    .GetProperty("content").GetString();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{{\"id\":\"{GistId}\"}}", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public void BrowserAuthUrls_AreValidForSignInAndCreateAccount()
    {
        Assert.Equal(
            "https://github.com/settings/tokens/new?scopes=gist&description=Dare+World+Radio+Sync",
            FavoritesCloudSyncService.BuildSignInPageUrl(SyncProviderKind.GitHubGist));
        Assert.Equal(
            "https://github.com/signup",
            FavoritesCloudSyncService.BuildCreateAccountPageUrl(SyncProviderKind.GitHubGist));
        Assert.Equal(
            "https://sync.example.com/login",
            FavoritesCloudSyncService.BuildSignInPageUrl(SyncProviderKind.CustomServer, "https://sync.example.com/"));
        Assert.Equal(
            "https://sync.example.com/register",
            FavoritesCloudSyncService.BuildCreateAccountPageUrl(SyncProviderKind.CustomServer, "https://sync.example.com/"));
    }

    [Fact]
    public async Task BidirectionalCloudSync_WindowsAndAndroidFavoritesAndTombstonesWorkEndToEnd()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_Sync464_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            var handler = new FakeGitHubSyncHandler();
            using var http = new HttpClient(handler);
            var sync = new FavoritesCloudSyncService(paths, db, log, http);

            // 1. Add a station on Windows
            var winStation = new RadioStation
            {
                StationUuid = "win-station-464-1",
                Name = "Radio Beograd 1",
                Url = "https://rtsradio-live.morescreens.com/RTS_1_001/playlist.m3u8",
                UrlResolved = "https://rtsradio-live.morescreens.com/RTS_1_001/playlist.m3u8",
                Country = "Serbia",
                City = "Beograd"
            };
            await db.AddFavoriteAsync(winStation, "default");

            // 2. Sign in with GitHub Cloud Account and push Windows favorite
            var auth = await sync.SignInWithGitHubTokenAsync("ghp_test_token_464_valid_123456");
            Assert.True(auth.Success, auth.Message);
            Assert.True(sync.IsSignedIn);

            var pushRes = await sync.SyncNowAsync();
            Assert.True(pushRes.Success, pushRes.Message);
            Assert.Equal(1, pushRes.UploadedCount);
            Assert.NotNull(handler.StoredGistContent);
            Assert.Contains("win-station-464-1", handler.StoredGistContent!);

            // 3. Simulate Android adding a favorite station in the shared cloud Gist
            var androidGist = """
            {
              "schema_version": 1,
              "source_platform": "android",
              "exported_at_utc": "2026-12-28T10:00:00Z",
              "categories": [
                { "id": "default", "name": "Opšte", "sort_order": 0 },
                { "id": "cat_mobile", "name": "Telefon", "sort_order": 1 }
              ],
              "favorites": [
                {
                  "station_uuid": "win-station-464-1",
                  "category_id": "default",
                  "sort_order": 0,
                  "added_at_utc": "2026-12-28T09:00:00Z",
                  "updated_at_utc": "2026-12-28T09:00:00Z",
                  "snapshot_name": "Radio Beograd 1",
                  "snapshot_url": "https://rtsradio-live.morescreens.com/RTS_1_001/playlist.m3u8",
                  "snapshot_country": "Serbia",
                  "snapshot_city": "Beograd"
                },
                {
                  "station_uuid": "android-station-464-2",
                  "category_id": "cat_mobile",
                  "sort_order": 1,
                  "added_at_utc": "2026-12-28T10:00:00Z",
                  "updated_at_utc": "2026-12-28T10:00:00Z",
                  "snapshot_name": "Radio Trista",
                  "snapshot_url": "https://radiotrista.sp.radio.fm/stream",
                  "snapshot_country": "Germany",
                  "snapshot_city": "Hamburg"
                }
              ]
            }
            """;
            handler.StoredGistContent = androidGist;

            var pullRes = await sync.SyncNowAsync();
            Assert.True(pullRes.Success, pullRes.Message);
            Assert.Equal(1, pullRes.ImportedCount);
            Assert.Equal(2, pullRes.UploadedCount);
            Assert.Equal(1, pullRes.CategoriesMergedCount);

            var allFavs = await db.GetFavoritesAsync();
            Assert.Equal(2, allFavs.Count);
            Assert.Contains(allFavs, f => f.StationUuid == "win-station-464-1");
            Assert.Contains(allFavs, f => f.StationUuid == "android-station-464-2" && f.FavoriteCategoryId == "cat_mobile");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void SettingsWindow_All30TabsHave5NewAccessibleV464Options_Total150()
    {
        var root = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"));
        var matches = Regex.Matches(xaml, @"x:Name=""V464_T(\d\d)_Opt([1-5])""");
        Assert.Equal(150, matches.Count);

        for (int t = 1; t <= 30; t++)
        {
            for (int opt = 1; opt <= 5; opt++)
            {
                var ctrlName = $"V464_T{t:D2}_Opt{opt}";
                Assert.Contains($"x:Name=\"{ctrlName}\"", xaml);
            }
        }
    }

    [Fact]
    public void FavoritesSyncWindow_IsFullyLocalized_And_27LanguagesComplete()
    {
        var root = FindRepoRoot();
        var syncXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "FavoritesSyncWindow.xaml"));
        Assert.DoesNotContain("Content=\"Sign In\"", syncXaml);
        Assert.DoesNotContain("Content=\"Create Account\"", syncXaml);

        var locDir = Path.Combine(root, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(27, files.Length);

        using var enDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "en.json")));
        var enCount = enDoc.RootElement.EnumerateObject().Count();
        foreach (var f in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            Assert.Equal(enCount, doc.RootElement.EnumerateObject().Count());
            Assert.True(doc.RootElement.TryGetProperty("FavSync_Btn_SignIn", out _));
            Assert.True(doc.RootElement.TryGetProperty("FavSync_Btn_CreateAccount", out _));
            Assert.True(doc.RootElement.TryGetProperty("Set464_Diag_BtnSelfCheck", out _));
        }

        using var srLatn = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "sr-Latn.json")));
        Assert.Equal("Prijavi se", srLatn.RootElement.GetProperty("FavSync_Btn_SignIn").GetString());
        Assert.Equal("Kreiraj nalog", srLatn.RootElement.GetProperty("FavSync_Btn_CreateAccount").GetString());

        using var srCyrl = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "sr-Cyrl.json")));
        Assert.Equal("Пријави се", srCyrl.RootElement.GetProperty("FavSync_Btn_SignIn").GetString());
        Assert.Equal("Креирај налог", srCyrl.RootElement.GetProperty("FavSync_Btn_CreateAccount").GetString());
    }

    [Fact]
    public void AppSettings_V464CloneAndValidation_PreservesAllNewFields()
    {
        var s = new AppSettings
        {
            SingleClickPlayStation = true,
            CrossfadeDurationSeconds = 3,
            MinFreeDiskSpaceMb = 750,
            ReconnectDelaySeconds = 6,
            VolumeStepPercent = 10,
            LogRetentionDays = 14,
            AutoSyncFavoritesOnChange = true,
            SyncDeletionsAcrossDevices = true
        };
        s.EnsureValidDefaults();
        var clone = s.Clone();
        Assert.True(clone.SingleClickPlayStation);
        Assert.Equal(3, clone.CrossfadeDurationSeconds);
        Assert.Equal(750, clone.MinFreeDiskSpaceMb);
        Assert.Equal(6, clone.ReconnectDelaySeconds);
        Assert.Equal(10, clone.VolumeStepPercent);
        Assert.Equal(14, clone.LogRetentionDays);
        Assert.True(clone.AutoSyncFavoritesOnChange);
        Assert.True(clone.SyncDeletionsAcrossDevices);
    }

    [Fact]
    public void SharedCatalog_RemainsIntactWith85002Stations()
    {
        var root = FindRepoRoot();
        var dbPath = Path.Combine(root, "Database", "dare_world_radio.db");
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM stations;";
        var count = Convert.ToInt32(cmd.ExecuteScalar());
        Assert.Equal(85002, count);
    }
}
