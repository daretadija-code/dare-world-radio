// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version372Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Catalog")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root.");
    }

    private sealed class StubHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
        public List<(HttpMethod Method, string Url, string? Body)> Requests { get; } = [];

        public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri?.ToString() ?? string.Empty, body));
            return _handler(request);
        }
    }

    [Fact]
    public void KulaCatalogCleanup_KeepsOnlyKlikFmKula_AndMatchesAndroidSha256()
    {
        var root = FindRepoRoot();
        var winDbPath = Path.Combine(root, "Database", "dare_world_radio.db");
        var catalogGzPath = Path.Combine(root, "Catalog", "catalog.db.gz");
        var manifestPath = Path.Combine(root, "Catalog", "catalog-manifest.json");
        var curatedPath = Path.Combine(root, "Catalog", "curated_stations.json");

        Assert.True(File.Exists(winDbPath));
        Assert.True(File.Exists(catalogGzPath));
        Assert.True(File.Exists(manifestPath));
        Assert.True(File.Exists(curatedPath));

        // 1. Verify manifest version & SHA-256
        using var mDoc = JsonDocument.Parse(File.ReadAllText(manifestPath));
        Assert.Equal("4.6.0", mDoc.RootElement.GetProperty("catalog_version").GetString());
        Assert.True(mDoc.RootElement.GetProperty("station_count").GetInt32() >= 63146);
        var expectedSha = mDoc.RootElement.GetProperty("gzip_sha256").GetString();
        var actualSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(catalogGzPath))).ToLowerInvariant();
        Assert.Equal(expectedSha, actualSha);

        // Verify byte-identical Android catalog only for unified (non-windows-only) releases
        using var vCheck = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        var isWindowsOnly = vCheck.RootElement.TryGetProperty("releasePlatform", out var rp) && rp.GetString() == "windows";
        var androidBin = Path.Combine(Directory.GetParent(root)!.FullName,
            "Dare World Radio Android", "app", "src", "main", "assets", "catalog", "catalog.db.bin");
        if (!isWindowsOnly && File.Exists(androidBin))
        {
            var androidSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(androidBin))).ToLowerInvariant();
            Assert.Equal(actualSha, androidSha);
        }

        // 2. Verify Windows DB has ONLY Klik FM Kula in Kula (Serbia)
        void VerifyKulaInSqlite(string dbPath)
        {
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT station_uuid, name, country, city, tags, codec, bitrate, url_resolved FROM stations WHERE lower(city)='kula' AND lower(country)='serbia'";
            using var r = cmd.ExecuteReader();
            var rows = new List<(string Uuid, string Name, string Country, string City, string Tags, string Codec, int Bitrate, string Url)>();
            while (r.Read())
            {
                rows.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt32(6), r.GetString(7)));
            }

            // 4.0.5: Both Radio Klik FM Kula AND Radio Q (Kula) must be properly assigned to city 'Kula'
            Assert.True(rows.Count >= 2, $"Expected at least 2 stations in Kula (Klik FM Kula + Radio Q), found {rows.Count}.");
            var klik = Assert.Single(rows, x => x.Name.Contains("Klik FM Kula", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("Serbia", klik.Country);
            Assert.Equal("Kula", klik.City);
            Assert.Equal("pop, hits", klik.Tags);
            Assert.Equal("MP3", klik.Codec);
            Assert.Equal(128, klik.Bitrate);
            Assert.Equal("https://radio.dukahosting.com:7046/stream", klik.Url);
            Assert.Contains(rows, x => x.Name.Contains("Radio Q", StringComparison.OrdinalIgnoreCase) && x.City == "Kula");

            using var oldCmd = conn.CreateCommand();
            oldCmd.CommandText = "SELECT COUNT(*) FROM stations WHERE name LIKE '%Kulska Komuna%' OR name LIKE '%Kula Medija%' OR name LIKE '%Q Radio%' AND lower(city)='kula'";
            Assert.Equal(0L, Convert.ToInt64(oldCmd.ExecuteScalar()));
        }

        VerifyKulaInSqlite(winDbPath);

        // 3. Also verify decompressed shared catalog.db.gz
        var tmpDb = Path.Combine(Path.GetTempPath(), $"dwr_kula_test_{Guid.NewGuid():N}.db");
        try
        {
            using (var gz = new GZipStream(File.OpenRead(catalogGzPath), CompressionMode.Decompress))
            using (var fs = File.Create(tmpDb))
                gz.CopyTo(fs);
            VerifyKulaInSqlite(tmpDb);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (File.Exists(tmpDb)) File.Delete(tmpDb); } catch { }
        }

        // 4. Verify curated_stations.json archives both old Kula stations and upserts Klik FM Kula
        var curated = JsonSerializer.Deserialize<CuratedCatalogDocument>(
            File.ReadAllText(curatedPath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal("4.6.0", curated.CatalogVersion);
        Assert.Contains(curated.RemoveUuids, u => u == "dwr-rs-kula-medija");
        Assert.Contains(curated.RemoveUuids, u => u == "b70051c1-ed3b-4cdb-820a-226cb9ea965f");
        Assert.Contains(curated.ArchivedStations, a => a.StationUuid == "dwr-rs-kula-medija");
        Assert.Contains(curated.ArchivedStations, a => a.StationUuid == "b70051c1-ed3b-4cdb-820a-226cb9ea965f");
        Assert.Contains(curated.UpsertStations, s => s.Name == "Radio Klik FM Kula" && s.UrlResolved == "https://radio.dukahosting.com:7046/stream");
    }

    [Fact]
    public void SettingsService_StartMinimizedAndAllSettings_RoundTripAndStartupCommand()
    {
        // Startup registry command includes --minimized when enabled
        var cmdMin = SettingsService.BuildStartupRegistryCommand(@"C:\Program Files\Dare World Radio\DareWorldRadio.exe", true);
        Assert.Equal("\"C:\\Program Files\\Dare World Radio\\DareWorldRadio.exe\" --minimized", cmdMin);
        var cmdNorm = SettingsService.BuildStartupRegistryCommand(@"C:\Program Files\Dare World Radio\DareWorldRadio.exe", false);
        Assert.Equal("\"C:\\Program Files\\Dare World Radio\\DareWorldRadio.exe\"", cmdNorm);

        // Full settings round-trip persistence test (verifies ZERO paper-only settings)
        var tmpDir = Path.Combine(Path.GetTempPath(), $"dwr_settings_372_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            var paths = new AppPaths(tmpDir);
            var log = new LogService(paths);
            var svc1 = new SettingsService(paths, log);
            var updated = svc1.Current.Clone();
            updated.StartMinimized = true;
            updated.StartWithWindows = false;
            updated.CloseBehavior = CloseBehavior.MinimizeToTray;
            updated.AutoConnectLastStation = true;
            updated.RememberWindowBounds = true;
            updated.RememberNavigationPosition = true;
            updated.AutoRefreshDatabase = true;
            updated.RefreshInterval = AutoRefreshInterval.Daily;
            updated.OnlyWorkingStations = false;
            updated.CheckUpdatesOnStartup = false;
            updated.DefaultVolume = 63;
            updated.LastVolume = 58;
            updated.LanguageCode = "en";
            updated.Theme = AppTheme.HighContrast;
            updated.FontSize = 18;
            updated.HighContrastMode = true;
            updated.AnnouncePlaybackChanges = false;
            updated.AnnounceSongChanges = false;
            updated.AccessibleNotificationsEnabled = false;
            updated.SaveListeningHistory = false;
            updated.ShowSongMetadata = false;
            updated.AutoReconnect = false;
            updated.MaxReconnectAttempts = 6;
            updated.AutoFallbackStream = false;
            updated.FavoriteSortMode = FavoriteSortMode.NameAsc;
            updated.VoiceRecognitionLanguage = "en-US";
            updated.RecordingFormat = RecordingFormat.Ogg;
            updated.RecordingBitrateKbps = 320;
            updated.RecordingMode = RecordingMode.SplitByTrack;
            updated.RecordingSegmentMinutes = 30;
            updated.WindowMaximized = true;
            updated.ReportRelayUrl = "https://relay.example.com/report";
            svc1.Save(updated);

            var svc2 = new SettingsService(paths, log);
            var loaded = svc2.Current;
            Assert.True(loaded.StartMinimized);
            Assert.Equal(CloseBehavior.MinimizeToTray, loaded.CloseBehavior);
            Assert.True(loaded.AutoConnectLastStation);
            Assert.True(loaded.RememberWindowBounds);
            Assert.True(loaded.RememberNavigationPosition);
            Assert.Equal(AutoRefreshInterval.Daily, loaded.RefreshInterval);
            Assert.False(loaded.OnlyWorkingStations);
            Assert.False(loaded.CheckUpdatesOnStartup);
            Assert.Equal(63, loaded.DefaultVolume);
            Assert.Equal(58, loaded.LastVolume);
            Assert.Equal("en", loaded.LanguageCode);
            Assert.Equal(AppTheme.HighContrast, loaded.Theme);
            Assert.Equal(18, loaded.FontSize);
            Assert.True(loaded.HighContrastMode);
            Assert.False(loaded.AnnouncePlaybackChanges);
            Assert.False(loaded.AnnounceSongChanges);
            Assert.False(loaded.AccessibleNotificationsEnabled);
            Assert.False(loaded.SaveListeningHistory);
            Assert.False(loaded.ShowSongMetadata);
            Assert.False(loaded.AutoReconnect);
            Assert.Equal(6, loaded.MaxReconnectAttempts);
            Assert.False(loaded.AutoFallbackStream);
            Assert.Equal(FavoriteSortMode.NameAsc, loaded.FavoriteSortMode);
            Assert.Equal("en-US", loaded.VoiceRecognitionLanguage);
            Assert.Equal(RecordingFormat.Ogg, loaded.RecordingFormat);
            Assert.Equal(320, loaded.RecordingBitrateKbps);
            Assert.Equal(RecordingMode.SplitByTrack, loaded.RecordingMode);
            Assert.Equal(30, loaded.RecordingSegmentMinutes);
            Assert.True(loaded.WindowMaximized);
            Assert.Equal("https://relay.example.com/report", loaded.ReportRelayUrl);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    [Fact]
    public async Task AdminArchiveDeleteAndRestore_EnforcesServerAndOwnerAuthorization()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), $"dwr_admin_372_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            var paths = new AppPaths(tmpDir);
            var log = new LogService(paths);
            var testStation = new RadioStation
            {
                StationUuid = "dwr-test-station-001",
                Name = "Test Radio Beograd",
                Url = "https://stream.example.org/test.mp3",
                UrlResolved = "https://stream.example.org/test.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                City = "Belgrade",
                Tags = "pop",
                Codec = "MP3",
                Bitrate = 128
            };

            var currentCatalogJson = JsonSerializer.Serialize(new CuratedCatalogDocument
            {
                CatalogVersion = "3.7.2",
                UpsertStations = [],
                RemoveUuids = [],
                ArchivedStations = []
            });
            var currentAuditJson = "{\"schema_version\":1,\"entries\":[]}";

            // 1. Regular unauthenticated user MUST be denied with 0 HTTP calls
            var unauthHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
            using (var unauthSvc = new StationProblemReportService(log, paths, new HttpClient(unauthHandler)))
            {
                var delRes = await unauthSvc.ArchiveDeleteStationFromSharedCatalogAsync(testStation);
                Assert.False(delRes.Success);
                Assert.Equal("Unauthorized", delRes.ErrorDetail);
                Assert.Empty(unauthHandler.Requests);

                var restRes = await unauthSvc.RestoreArchivedStationToSharedCatalogAsync(new ArchivedStationEntry
                {
                    StationUuid = testStation.StationUuid,
                    Name = testStation.Name
                });
                Assert.False(restRes.Success);
                Assert.Equal("Unauthorized", restRes.ErrorDetail);
            }

            // 2. Non-owner user token MUST be rejected by AuthenticateAdminAsync
            var nonOwnerHandler = new StubHttpHandler(req =>
            {
                var u = req.RequestUri!.ToString();
                if (u.EndsWith("/user")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"login\":\"random-user\"}") };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"permissions\":{\"admin\":false,\"push\":false}}") };
            });
            using (var nonOwnerSvc = new StationProblemReportService(log, paths, new HttpClient(nonOwnerHandler)))
            {
                var auth = await nonOwnerSvc.AuthenticateAdminAsync("ghp_non_owner_token_123456", rememberLocally: false);
                Assert.False(auth.IsAuthenticated);
                Assert.False(nonOwnerSvc.IsAdminAuthenticated);
            }

            // 3. Authenticated owner (`daretadija-code`) archives station, then restores it
            var ownerHandler = new StubHttpHandler(req =>
            {
                var url = req.RequestUri!.ToString();
                if (url.EndsWith("/user"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"login\":\"daretadija-code\"}") };
                if (url.EndsWith("/repos/daretadija-code/dare-world-radio"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"permissions\":{\"admin\":true,\"push\":true}}") };
                if (url.Contains("curated_stations.json") && req.Method == HttpMethod.Get)
                {
                    var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(currentCatalogJson));
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(JsonSerializer.Serialize(new { sha = "sha-cat-1", content = b64 }))
                    };
                }
                if (url.Contains("curated_stations.json") && req.Method == HttpMethod.Put)
                {
                    var body = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                    using var doc = JsonDocument.Parse(body);
                    currentCatalogJson = Encoding.UTF8.GetString(Convert.FromBase64String(doc.RootElement.GetProperty("content").GetString()!));
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
                }
                if (url.Contains("problem-reports-audit.json") && req.Method == HttpMethod.Get)
                {
                    var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(currentAuditJson));
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(JsonSerializer.Serialize(new { sha = "sha-aud-1", content = b64 }))
                    };
                }
                if (url.Contains("problem-reports-audit.json") && req.Method == HttpMethod.Put)
                {
                    var body = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                    using var doc = JsonDocument.Parse(body);
                    currentAuditJson = Encoding.UTF8.GetString(Convert.FromBase64String(doc.RootElement.GetProperty("content").GetString()!));
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
                }
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

            using var ownerSvc = new StationProblemReportService(log, paths, new HttpClient(ownerHandler));
            var ownerAuth = await ownerSvc.AuthenticateAdminAsync("ghp_owner_test_token_123456", rememberLocally: false);
            Assert.True(ownerAuth.IsAuthenticated);

            var archiveRes = await ownerSvc.ArchiveDeleteStationFromSharedCatalogAsync(testStation, "Duplikat test");
            Assert.True(archiveRes.Success);

            var afterDelete = JsonSerializer.Deserialize<CuratedCatalogDocument>(
                currentCatalogJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            Assert.Contains(testStation.StationUuid, afterDelete.RemoveUuids);
            Assert.Single(afterDelete.ArchivedStations);
            Assert.Equal("daretadija-code", afterDelete.ArchivedStations[0].DeletedBy);
            Assert.False(string.IsNullOrWhiteSpace(afterDelete.ArchivedStations[0].DeletedAtUtc));
            Assert.Contains("admin_delete", currentAuditJson);

            // Restore archived station
            var restoreRes = await ownerSvc.RestoreArchivedStationToSharedCatalogAsync(afterDelete.ArchivedStations[0]);
            Assert.True(restoreRes.Success);

            var afterRestore = JsonSerializer.Deserialize<CuratedCatalogDocument>(
                currentCatalogJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            Assert.DoesNotContain(testStation.StationUuid, afterRestore.RemoveUuids);
            Assert.Empty(afterRestore.ArchivedStations);
            Assert.Contains(afterRestore.UpsertStations, s => s.StationUuid == testStation.StationUuid);
            Assert.Contains("admin_restore", currentAuditJson);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    [Fact]
    public async Task SimplifiedStationSubmission_ProbesQualityAndSendsWithoutGitHub()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), $"dwr_sub_372_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            var paths = new AppPaths(tmpDir);
            var log = new LogService(paths);

            // Quality parser
            Assert.Equal(("MP3", 128), GitHubSubmissionService.ParseQualityString("MP3 128 kbps"));
            Assert.Equal(("AAC+", 64), GitHubSubmissionService.ParseQualityString("HE-AAC 64"));
            Assert.Equal(("OPUS", 96), GitHubSubmissionService.ParseQualityString("OPUS 96 kbps"));

            // Zero-GitHub mailto fallback
            var draft = new StationSubmissionDraft
            {
                Name = "Radio Novi Sad Test",
                Country = "Srbija",
                City = "Novi Sad",
                Genre = "pop, rock",
                StreamUrl = "https://radio.example.rs/live.mp3",
                StreamQuality = "MP3 128 kbps",
                Platform = "Windows"
            };
            var mailto = GitHubSubmissionService.BuildZeroGitHubMailtoUrl(draft);
            Assert.StartsWith("mailto:dare.tadija@gmail.com?", mailto);
            Assert.DoesNotContain("github.com", mailto);

            // Live stream probe + direct relay submit
            var handler = new StubHttpHandler(req =>
            {
                var u = req.RequestUri!.ToString();
                if (u.Contains("radio.example.rs"))
                {
                    var resp = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(new byte[16])
                    };
                    resp.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/mpeg");
                    resp.Headers.TryAddWithoutValidation("icy-br", "128");
                    resp.Headers.TryAddWithoutValidation("icy-name", "Radio Novi Sad Test");
                    return resp;
                }
                if (u.EndsWith("/submit-station") && req.Method == HttpMethod.Post)
                {
                    return new HttpResponseMessage(HttpStatusCode.Created)
                    {
                        Content = new StringContent("{\"ok\":true,\"submission_id\":\"DWR-SUB-42\"}")
                    };
                }
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

            using var svc = new GitHubSubmissionService(log, new HttpClient(handler));
            var probe = await svc.ProbeStreamAsync(draft.StreamUrl);
            Assert.True(probe.IsReachable);
            Assert.True(probe.LooksPlayable);
            Assert.Equal("MP3", probe.DetectedCodec);
            Assert.Equal(128, probe.DetectedBitrate);
            Assert.Equal("MP3 128 kbps", probe.DetectedQualityDisplay);

            // Direct relay send (no GitHub account!)
            var relayRes = await svc.SubmitProposalDirectAsync(draft, relayBaseUrl: "https://relay.example.com/report");
            Assert.True(relayRes.Success);
            Assert.True(relayRes.SentDirectly);
            Assert.Equal("DWR-SUB-42", relayRes.TrackingId);

            // Without relay or admin token -> zero-GitHub email to dare.tadija@gmail.com
            var emailRes = await svc.SubmitProposalDirectAsync(draft);
            Assert.True(emailRes.Success);
            Assert.True(emailRes.OpenedEmailClient);
            Assert.StartsWith("mailto:dare.tadija@gmail.com?", emailRes.MailtoOrTrackingUrl);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    [Fact]
    public void SubmitStationWindowAndAdminWindow_AccessibilityAndLocalizationCompleteness()
    {
        var root = FindRepoRoot();
        var requiredKeys = new[]
        {
            "Admin_Menu_DeleteFromSharedCatalog", "Admin_Confirm_DeleteStation", "Admin_Err_DeleteUnauthorized",
            "Admin_Tab_Submissions", "Admin_Tab_Archived", "Admin_Heading_ReviewSubmission",
            "Admin_Btn_ApproveStation", "Admin_Btn_DeleteDuplicate", "Admin_Btn_RestoreStation",
            "Admin_Msg_SummaryLoaded", "Sub_Field_Quality", "Sub_Help_Name", "Sub_Help_Country",
            "Sub_Help_City", "Sub_Help_Genre", "Sub_Help_StreamUrl", "Sub_Help_Quality",
            "Sub_Btn_CheckStream", "Sub_Btn_PreviewAudio", "Sub_Btn_StopPreview", "Sub_Btn_SendProposal",
            "Sub_CheckSummary_Label", "Sub_Msg_CheckingStream", "Sub_Msg_QualityAutoDetected",
            "Sub_Warn_DuplicateFound", "Sub_Msg_NoDuplicateFound", "Sub_Msg_PreviewPlaying",
            "Sub_Msg_PreviewStopped", "Sub_Confirm_DuplicateSendAnyway", "Sub_Confirm_OfflineSendAnyway",
            "Sub_Msg_SendingProposal", "Sub_Msg_SentDirectSuccess", "Sub_Msg_SentEmailSuccess",
            "Sub_Msg_EmailCopiedFallback", "Sub_Err_SendFailed"
        };

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.Equal("4.6.0", doc.RootElement.GetProperty("App_Version").GetString());
            foreach (var key in requiredKeys)
            {
                Assert.True(
                    doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }

        // Verify WPF STA creation & UIA labels on SubmitStationWindow and 4 tabs on AdminReportsWindow
        Exception? staEx = null;
        var t = new Thread(() =>
        {
            try
            {
                var paths = new AppPaths(root);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");
                var a11y = new AccessibilityService(settings);

                var subWin = new SubmitStationWindow(loc, a11y, log)
                {
                    Left = -20000,
                    Top = -20000,
                    ShowInTaskbar = false
                };
                try
                {
                    subWin.Show();
                    subWin.UpdateLayout();
                    Assert.Equal(loc["Sub_WindowTitle"], subWin.Title);
                    Assert.Equal(loc["Sub_WindowTitle"], AutomationProperties.GetName(subWin));

                    foreach (var boxName in new[] { "NameBox", "CountryBox", "CityBox", "GenreBox", "StreamUrlBox", "QualityBox" })
                    {
                        var box = Assert.IsType<System.Windows.Controls.TextBox>(subWin.FindName(boxName));
                        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(box)), $"Missing UIA Name on {boxName}");
                        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(box)), $"Missing UIA HelpText on {boxName}");
                    }
                    foreach (var btnName in new[] { "CheckStreamButton", "PreviewAudioButton", "SendProposalButton", "CloseButton" })
                    {
                        var btn = Assert.IsType<System.Windows.Controls.Button>(subWin.FindName(btnName));
                        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(btn)), $"Missing UIA Name on {btnName}");
                    }
                }
                finally
                {
                    subWin.Close();
                }

                using var adminSvc = new StationProblemReportService(log, paths);
                var adminWin = new AdminReportsWindow(adminSvc, loc, a11y, log)
                {
                    Left = -20000,
                    Top = -20000,
                    ShowInTaskbar = false
                };
                try
                {
                    var tabs = Assert.IsType<System.Windows.Controls.TabControl>(adminWin.FindName("AdminTabControl"));
                    Assert.Equal(4, tabs.Items.Count);
                }
                finally
                {
                    adminWin.Close();
                }
            }
            catch (Exception ex)
            {
                staEx = ex;
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        Assert.Null(staEx);
    }
}
