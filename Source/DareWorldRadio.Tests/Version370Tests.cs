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
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version370Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Catalog")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repo root.");
    }

    [Fact]
    public void CentralCatalog370_OkRadioIsDeduplicated_PreservesSisterStations_AndMatchesAndroidSha256()
    {
        var root = FindRepoRoot();
        var winDb = Path.Combine(root, "Database", "dare_world_radio.db");
        var winGz = Path.Combine(root, "Catalog", "catalog.db.gz");
        var winManifest = Path.Combine(root, "Catalog", "catalog-manifest.json");
        Assert.True(File.Exists(winDb));
        Assert.True(File.Exists(winGz));
        Assert.True(File.Exists(winManifest));

        using var mDoc = JsonDocument.Parse(File.ReadAllText(winManifest));
        Assert.Equal("4.6.3", mDoc.RootElement.GetProperty("catalog_version").GetString());
        var expectedGzSha = mDoc.RootElement.GetProperty("gzip_sha256").GetString()!;
        var expectedCount = mDoc.RootElement.GetProperty("station_count").GetInt32();

        var actualGzSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(winGz))).ToLowerInvariant();
        Assert.Equal(expectedGzSha, actualGzSha);

        // If sibling Android repo exists locally AND release is unified (not windows-only), verify byte-for-byte parity
        var parent = Directory.GetParent(root)?.FullName;
        using var vCheck = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        var isWindowsOnly = vCheck.RootElement.TryGetProperty("releasePlatform", out var rp) && rp.GetString() == "windows";
        if (!isWindowsOnly && !string.IsNullOrEmpty(parent))
        {
            var andBin = Path.Combine(parent, "Dare World Radio Android", "app", "src", "main", "assets", "catalog", "catalog.db.bin");
            if (File.Exists(andBin))
            {
                var andSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(andBin))).ToLowerInvariant();
                Assert.Equal(expectedGzSha, andSha);
            }
        }

        // Verify OK Radio in Serbia: canonical OK Radio Beograd kept, duplicates removed, sister stations preserved
        using var conn = new SqliteConnection($"Data Source={winDb};Mode=ReadOnly");
        conn.Open();
        using var cntCmd = conn.CreateCommand();
        cntCmd.CommandText = "SELECT COUNT(*) FROM stations";
        Assert.Equal(expectedCount, Convert.ToInt32(cntCmd.ExecuteScalar()));

        using var klikCmd = conn.CreateCommand();
        klikCmd.CommandText = "SELECT name, country, country_code, city, url FROM stations WHERE station_uuid = 'a8e12e86-f5f7-4a2b-a122-a4c1248ce834'";
        using (var kr = klikCmd.ExecuteReader())
        {
            Assert.True(kr.Read(), "Klik FM Kula must exist in catalog");
            Assert.Equal("Radio Klik FM Kula", kr.GetString(0));
            Assert.Equal("Serbia", kr.GetString(1));
            Assert.Equal("RS", kr.GetString(2));
            Assert.Equal("Kula", kr.GetString(3));
            Assert.Equal("https://radio.dukahosting.com:7046/stream", kr.GetString(4));
        }

        using var v37Cmd = conn.CreateCommand();
        v37Cmd.CommandText = "SELECT COUNT(*) FROM stations WHERE station_uuid LIKE 'dwr-v37-%' OR station_uuid LIKE 'dwr-380-%'";
        Assert.True(Convert.ToInt32(v37Cmd.ExecuteScalar()) >= 77);

        using var okCmd = conn.CreateCommand();
        okCmd.CommandText = "SELECT station_uuid, name, city FROM stations WHERE country_code='RS' AND LOWER(name) LIKE '%ok radio%'";
        var okStations = new List<(string Uuid, string Name, string City)>();
        using (var r = okCmd.ExecuteReader())
        {
            while (r.Read())
                okStations.Add((r.GetString(0), r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2)));
        }

        // Exactly 1 canonical "OK Radio" (Beograd), plus distinct sister stations (OK Radio Prelo, OK radio plus, OK Radio Boem)
        Assert.Single(okStations, s => s.Name.Equals("OK Radio", StringComparison.OrdinalIgnoreCase));
        var canonicalOk = okStations.Single(s => s.Name.Equals("OK Radio", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("c97e2821-9f9e-4ee3-b043-25823e459832", canonicalOk.Uuid);
        Assert.Equal("Beograd", canonicalOk.City);
        Assert.Contains(okStations, s => s.Uuid == "88d6361f-c3f7-45bd-a8ae-b7d0e90a9733"); // OK Radio Prelo preserved
        Assert.Contains(okStations, s => s.Uuid == "fdd72176-a374-4119-ad34-f1fda65bbc1f"); // OK radio plus preserved
        Assert.Contains(okStations, s => s.Uuid == "4f9ba177-c271-434f-92e1-954f345aca20"); // OK Radio Boem preserved
        Assert.DoesNotContain(okStations, s => s.Uuid == "dwr-v27-66890d772931dcb4");
        Assert.DoesNotContain(okStations, s => s.Uuid == "dwr-v27-79a4703660119b9f");
    }

    [Fact]
    public async Task ProblemReporting_ValidatesIncompleteReports_FailsHonestWhenOfflineOrServerDown_AndSavesDirectlyViaRelay()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v370_rep_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);

            // 1. Incomplete report (WrongUrl without proposed URL or description) MUST fail validation
            var incomplete = new StationProblemReportDraft
            {
                StationName = "Radio Test",
                ProblemType = StationProblemType.WrongUrl,
                ProposedStreamUrl = "",
                Description = ""
            };
            var valIncomplete = StationProblemReportService.ValidateDraft(incomplete);
            Assert.False(valIncomplete.IsValid);

            // 2. Non-audio YouTube URL MUST fail validation
            var youtubeDraft = new StationProblemReportDraft
            {
                StationName = "Radio Test",
                ProblemType = StationProblemType.WrongUrl,
                ProposedStreamUrl = "https://youtube.com/watch?v=abc"
            };
            Assert.False(StationProblemReportService.ValidateDraft(youtubeDraft).IsValid);

            // 3. Valid draft when OFFLINE (HttpRequestException) -> MUST return Success=false (NEVER falsely claim sent!)
            var validDraft = new StationProblemReportDraft
            {
                StationUuid = "test-uuid-1",
                StationName = "OK Radio",
                CurrentCountry = "Serbia",
                CurrentCity = "Beograd",
                CurrentStreamUrl = "https://sslstream.okradio.net/;",
                ProblemType = StationProblemType.Duplicate,
                Description = "Pojavljuje se dva puta u listi Srbije."
            };
            using var offlineHttp = new HttpClient(new StubHandler(_ => throw new HttpRequestException("Network offline")));
            using var offlineSvc = new StationProblemReportService(log, paths, offlineHttp);
            var offlineRes = await offlineSvc.SubmitReportAsync(validDraft);
            Assert.False(offlineRes.Success);
            Assert.False(offlineRes.SavedDirectlyToCentralDb);

            // 4. Valid draft when SERVER DOWN (HTTP 503) -> MUST return Success=false
            using var downHttp = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
            using var downSvc = new StationProblemReportService(log, paths, downHttp);
            var downRes = await downSvc.SubmitReportAsync(validDraft, relayEndpointUrl: "https://relay.example.test/report");
            Assert.False(downRes.Success);

            // 5. Valid draft via relay returning HTTP 201 -> MUST return unique ID DWR-REP-42 & SavedDirectlyToCentralDb=true
            using var okHttp = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"ok\":true,\"report_id\":\"DWR-REP-42\",\"html_url\":\"https://github.com/daretadija-code/dare-world-radio/issues/42\"}", Encoding.UTF8, "application/json")
            }));
            using var okSvc = new StationProblemReportService(log, paths, okHttp);
            var okRes = await okSvc.SubmitReportAsync(validDraft, relayEndpointUrl: "https://relay.example.test/report");
            Assert.True(okRes.Success);
            Assert.True(okRes.SavedDirectlyToCentralDb);
            Assert.Equal("DWR-REP-42", okRes.ReportId);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task AdminSystem_RejectsRegularUser_AllowsOwnerApproveRejectEdit_AndParsesAuditHistory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v370_admin_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);

            // 1. Regular (non-owner) GitHub user MUST be denied admin access
            using var nonOwnerHttp = new HttpClient(new StubHandler(req =>
            {
                var u = req.RequestUri!.ToString();
                if (u.EndsWith("/user"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"login\":\"random-listener\"}") };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"permissions\":{\"admin\":false,\"push\":false}}") };
            }));
            using var nonOwnerSvc = new StationProblemReportService(log, paths, nonOwnerHttp);
            var denied = await nonOwnerSvc.AuthenticateAdminAsync("ghp_1234567890abcdef", rememberLocally: false);
            Assert.False(denied.IsAuthenticated);
            Assert.False(nonOwnerSvc.IsAdminAuthenticated);

            var sampleReport = new StationProblemReportItem
            {
                IssueNumber = 99,
                StationUuid = "dup-1",
                StationName = "Duplirana Stanica",
                ProblemType = StationProblemType.Duplicate,
                Labels = ["station-problem-report", "pending"]
            };
            var blockedDecision = await nonOwnerSvc.ProcessAdminDecisionAsync(sampleReport, "approved");
            Assert.False(blockedDecision.Success);

            // 2. Verified repository owner (daretadija-code) CAN authenticate, edit, approve, and reject
            var capturedMethods = new List<string>();
            using var ownerHttp = new HttpClient(new StubHandler(req =>
            {
                var u = req.RequestUri!.ToString();
                capturedMethods.Add($"{req.Method} {u}");
                if (u.EndsWith("/user"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"login\":\"daretadija-code\"}") };
                if (u.EndsWith("/repos/daretadija-code/dare-world-radio"))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"permissions\":{\"admin\":true,\"push\":true}}") };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"number\":99}") };
            }));
            using var ownerSvc = new StationProblemReportService(log, paths, ownerHttp);
            var authed = await ownerSvc.AuthenticateAdminAsync("ghp_owner_verified_token_1234", rememberLocally: false);
            Assert.True(authed.IsAuthenticated);
            Assert.Equal("daretadija-code", ownerSvc.VerifiedAdminLogin);

            var approveRes = await ownerSvc.ProcessAdminDecisionAsync(sampleReport, "approved", adminNote: "Potvrđen duplikat");
            Assert.True(approveRes.Success);
            var rejectRes = await ownerSvc.ProcessAdminDecisionAsync(sampleReport, "rejected", adminNote: "Nije duplikat");
            Assert.True(rejectRes.Success);
            Assert.Contains(capturedMethods, m => m.StartsWith("PATCH "));

            // 3. Audit history file in Catalog/problem-reports-audit.json parses cleanly
            var auditPath = Path.Combine(FindRepoRoot(), "Catalog", "problem-reports-audit.json");
            var entries = StationProblemReportService.ParseAuditHistoryJson(File.ReadAllText(auditPath));
            Assert.True(entries.Count >= 2);
            Assert.Contains(entries, e => e.ProcessedBy == "daretadija-code" && e.StationName.Contains("OK Radio"));
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task CatalogSyncAndMigration_PreservesLargeFavorites_CustomStations_AndUserSettings_AndFallsBackOffline()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dwr_v370_sync_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settingsSvc = new SettingsService(paths, log);
            var s = settingsSvc.Load();
            s.LanguageCode = "sr-Latn";
            s.LastVolume = 83;
            s.ReportRelayUrl = "https://relay.example.test/report";
            settingsSvc.Save(s);

            var db = new DatabaseService(paths, log);
            await db.InitializeAsync();

            // Seed 160 user favorites + 1 custom station
            var favStations = Enumerable.Range(1, 160).Select(i => new RadioStation
            {
                StationUuid = $"fav-user-{i:D3}",
                Name = $"Omiljena Stanica {i}",
                Url = $"https://radio{i}.example.test/stream.mp3",
                UrlResolved = $"https://radio{i}.example.test/stream.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Continent = "Europe",
                City = "Beograd",
                IsCustom = i == 1
            }).ToList();

            await db.UpsertNewStationsAsync(favStations);
            await db.SaveCustomStationAsync(favStations[0]);
            await db.BulkAddFavoritesAsync(favStations);

            // Simulate central catalog sync updating a station + removing an unrelated duplicate
            var curatedJson = """
            {
              "schema_version": 1,
              "catalog_version": "3.7.0",
              "updated_at_utc": "2026-12-11T18:30:00Z",
              "upsert_stations": [
                {
                  "station_uuid": "fav-user-010",
                  "name": "Omiljena Stanica 10 (Ažurirana)",
                  "url": "https://radio10-new.example.test/stream.mp3",
                  "url_resolved": "https://radio10-new.example.test/stream.mp3",
                  "country": "Serbia",
                  "country_code": "RS",
                  "continent": "Europe",
                  "city": "Novi Sad"
                }
              ],
              "remove_uuids": ["unrelated-dup-uuid"]
            }
            """;
            using var syncHttp = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(curatedJson, Encoding.UTF8, "application/json")
            }));
            using var syncSvc = new CentralCatalogSyncService(db, log, syncHttp);
            var syncRes = await syncSvc.CheckAndApplyUpdateAsync(forceApply: true);
            Assert.True(syncRes.Checked);

            // Verify ALL 160 favorites + custom station + user settings survived!
            var keptFavs = await db.GetFavoritesAsync(null, default(FavoriteSortMode));
            Assert.Equal(160, keptFavs.Count);
            Assert.NotNull(await db.GetStationByUuidAsync("fav-user-001"));
            var reloadedSettings = settingsSvc.Load();
            Assert.Equal(83, reloadedSettings.LastVolume);
            Assert.Equal("https://relay.example.test/report", reloadedSettings.ReportRelayUrl);

            // Offline sync fallback: network failure MUST preserve local stations cleanly
            using var offlineHttp = new HttpClient(new StubHandler(_ => throw new HttpRequestException("Offline")));
            using var offlineSync = new CentralCatalogSyncService(db, log, offlineHttp);
            var offlineSyncRes = await offlineSync.CheckAndApplyUpdateAsync(forceApply: true);
            Assert.False(offlineSyncRes.AppliedUpdate);
            Assert.Equal(160, (await db.GetFavoritesAsync(null, default(FavoriteSortMode))).Count);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void VersionHistory370_Separates360And370_FormatsCopyableSingleAllAndSections_AndAll18LocalesHave370Keys()
    {
        var root = FindRepoRoot();
        var paths = new AppPaths(root);
        var log = new LogService(paths);
        var loc = new LocalizationService(paths, log);
        loc.SetLanguage("sr-Latn");

        var svc = new VersionHistoryService(log);
        var rel370 = svc.Releases.Single(r => r.Version == "3.7.0");
        var rel360 = svc.Releases.Single(r => r.Version == "3.6.0");
        Assert.NotNull(rel370);
        Assert.NotNull(rel360); // 3.6.0 remains strictly separate!

        var singleCopy = svc.FormatSingleVersionForCopy(rel370, VersionPlatformFilter.All, loc);
        Assert.Contains("Dare World Radio 3.7.0", singleCopy);
        Assert.Contains("Šta je novo:", singleCopy);
        Assert.Contains("Šta je popravljeno:", singleCopy);
        Assert.Contains("Šta je izmenjeno:", singleCopy);
        Assert.DoesNotContain("{", singleCopy);

        var allCopy = svc.FormatAllVersionsForCopy(VersionPlatformFilter.All, loc);
        Assert.Contains("Dare World Radio 3.7.1", allCopy);
        Assert.Contains("Dare World Radio 3.7.0", allCopy);
        Assert.Contains("Dare World Radio 3.6.0", allCopy);
        Assert.Contains("Dare World Radio 2.0.0", allCopy);

        var fixedSecCopy = svc.FormatSectionForCopy(rel370, "fixed", VersionPlatformFilter.All, loc);
        Assert.Contains("Šta je popravljeno", fixedSecCopy);
        Assert.Contains("OK Radija", fixedSecCopy);

        Assert.Equal("Sadržaj je uspešno kopiran.", loc["WhatsNew_Msg_Copied"]);

        // Verify all 18 localization files contain all v3.7.0 keys
        var requiredKeys = new[]
        {
            "Rep_Btn_ReportProblem", "Rep_DialogTitle", "Rep_Type_Duplicate", "Rep_Type_WrongUrl",
            "Admin_Btn_OpenReports", "Admin_Btn_Approve", "Admin_Btn_Reject", "Admin_Btn_Resolve",
            "WhatsNew_Btn_CopyCurrent", "WhatsNew_Btn_CopyAll", "WhatsNew_Msg_Copied",
            "WhatsNew_Sec4_New", "WhatsNew_Sec4_Fixed", "WhatsNew_Sec4_Changed", "WhatsNew_Sec4_Removed"
        };
        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var key in requiredKeys)
            {
                Assert.True(doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }

    [Fact]
    public void ReportAndAdminWindows_PassAccessibilityAudit_WithoutStaticLiveRegionNames()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = System.Windows.Application.Current ?? new System.Windows.Application();
                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/DarkTheme.xaml", UriKind.Absolute)
                });
                var root = FindRepoRoot();
                var paths = new AppPaths(root);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");
                var a11y = new AccessibilityService(settings);
                using var svc = new StationProblemReportService(log, paths);
                var st = new RadioStation { StationUuid = "ok-1", Name = "OK Radio", Country = "Serbia", City = "Beograd", Url = "https://sslstream.okradio.net/;" };

                var repWin = new ReportStationProblemWindow(st, svc, loc, a11y);
                Assert.False(string.IsNullOrWhiteSpace(repWin.Title));
                var combo = Assert.IsAssignableFrom<System.Windows.Controls.ComboBox>(repWin.FindName("ProblemTypeCombo"));
                var submitBtn = Assert.IsType<System.Windows.Controls.Button>(repWin.FindName("SubmitButton"));
                var statusTxt = Assert.IsType<System.Windows.Controls.TextBlock>(repWin.FindName("StatusText"));
                Assert.Equal(8, combo.Items.Count);
                Assert.False(string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetName(submitBtn)));
                Assert.True(string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(statusTxt)));

                var admWin = new AdminReportsWindow(svc, loc, a11y);
                Assert.False(string.IsNullOrWhiteSpace(admWin.Title));
                var approveBtn = Assert.IsType<System.Windows.Controls.Button>(admWin.FindName("ApproveButton"));
                var rejectBtn = Assert.IsType<System.Windows.Controls.Button>(admWin.FindName("RejectButton"));
                var saveEditBtn = Assert.IsType<System.Windows.Controls.Button>(admWin.FindName("SaveEditButton"));
                var bannerTxt = Assert.IsType<System.Windows.Controls.TextBlock>(admWin.FindName("StatusBannerText"));
                Assert.False(approveBtn.IsEnabled); // Must be disabled for unauthenticated user!
                Assert.False(rejectBtn.IsEnabled);
                Assert.False(saveEditBtn.IsEnabled);
                Assert.True(string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(bannerTxt)));
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(threadEx);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_responder(request));
    }
}
