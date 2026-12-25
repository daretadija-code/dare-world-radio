// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version240UpgradeTests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version240UpgradeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V240Test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _paths = new AppPaths(_tempDir);
        _log = new LogService(_paths);
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }
        catch { }
    }

    [Fact]
    public void Localization_All17Languages_18Locales_ExactPostUpdateMessages_And_EnglishFallback_Work()
    {
        // 18 locale entries covering all 17 distinct languages (Serbian Latin + Serbian Cyrillic preserved)
        Assert.Equal(27, LocalizationService.SupportedLanguages.Count);
        var supportedCodes = LocalizationService.SupportedLanguages.Select(l => l.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var expectedPostUpdateMessages = new Dictionary<string, (string Message, string OkButton)>
        {
            ["sr-Latn"] = ("Ažuriranje je uspešno završeno.", "U redu"),
            ["sr-Cyrl"] = ("Ажурирање је успешно завршено.", "У реду"),
            ["en"]      = ("The update has been completed successfully.", "OK"),
            ["de"]      = ("Das Update wurde erfolgreich abgeschlossen.", "OK"),
            ["fr"]      = ("La mise à jour a été effectuée avec succès.", "OK"),
            ["es"]      = ("La actualización se ha completado correctamente.", "Aceptar"),
            ["it"]      = ("L'aggiornamento è stato completato correttamente.", "OK"),
            ["ru"]      = ("Обновление успешно завершено.", "ОК"),
            ["hr"]      = ("Ažuriranje je uspješno završeno.", "U redu"),
            ["bs"]      = ("Ažuriranje je uspješno završeno.", "U redu"),
            ["sl"]      = ("Posodobitev je bila uspešno zaključena.", "V redu"),
            ["mk"]      = ("Ажурирањето е успешно завршено.", "Во ред"),
            ["zh-CN"]   = ("更新已成功完成。", "确定"),
            ["ar"]      = ("تم إكمال التحديث بنجاح.", "موافق"),
            ["ja"]      = ("アップデートが正常に完了しました。", "OK"),
            ["pt"]      = ("A atualização foi concluída com sucesso.", "OK"),
            ["pl"]      = ("Aktualizacja została pomyślnie zakończona.", "OK"),
            ["tr"]      = ("Güncelleme başarıyla tamamlandı.", "Tamam")
        };

        var locDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Resources", "Localization"));
        var enDict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(locDir, "en.json")))!;
        Assert.True(enDict.Count >= 480);

        var loc = new LocalizationService(_paths, _log);

        foreach (var (code, expected) in expectedPostUpdateMessages)
        {
            Assert.Contains(code, supportedCodes);
            var jsonPath = Path.Combine(locDir, $"{code}.json");
            Assert.True(File.Exists(jsonPath), $"Missing localization JSON: {jsonPath}");
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(jsonPath))!;

            // Complete parity with English reference dictionary
            foreach (var key in enDict.Keys)
            {
                Assert.True(dict.ContainsKey(key) && !string.IsNullOrWhiteSpace(dict[key]),
                    $"Locale '{code}' is missing or has empty key '{key}'");
            }

            // Exact post-update completion message & OK button
            loc.SetLanguage(code);
            Assert.Equal(expected.Message, loc["Update_SuccessDialogMessage"]);
            Assert.Equal(expected.OkButton, loc["Btn_Ok"]);

            // RTL and font family verification
            Assert.Equal(code == "ar", loc.IsRightToLeft);
            Assert.Equal(code == "ar" ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight, loc.CurrentFlowDirection);
            if (code == "zh-CN")
                Assert.Contains("Microsoft YaHei", loc.CurrentFontFamilyName);
            else if (code == "ja")
                Assert.Contains("Yu Gothic", loc.CurrentFontFamilyName);
        }

        // Verify English fallback for a missing key in a non-English language
        var fallbackTempDir = Path.Combine(_tempDir, "FallbackLocTest");
        var customLocDir = Path.Combine(fallbackTempDir, "Resources", "Localization");
        Directory.CreateDirectory(customLocDir);
        File.Copy(Path.Combine(locDir, "en.json"), Path.Combine(customLocDir, "en.json"));
        File.WriteAllText(Path.Combine(customLocDir, "tr.json"), "{\"App_Title\": \"Dare World Radio\"}", Encoding.UTF8);

        var customPaths = new AppPaths(fallbackTempDir);
        var fallbackLoc = new LocalizationService(customPaths, _log, localizationDirectoryOverride: customLocDir);
        fallbackLoc.SetLanguage("tr");
        // Key missing from partial tr.json MUST seamlessly fall back to English en.json
        Assert.Equal("The update has been completed successfully.", fallbackLoc["Update_SuccessDialogMessage"]);
    }

    [Theory]
    [InlineData("sr-Latn-RS", "sr-Latn")]
    [InlineData("sr-Latn-ME", "sr-Latn")]
    [InlineData("sr-Cyrl-RS", "sr-Cyrl")]
    [InlineData("sr-Cyrl-BA", "sr-Cyrl")]
    [InlineData("hr-HR", "hr")]
    [InlineData("bs-Latn-BA", "bs")]
    [InlineData("sl-SI", "sl")]
    [InlineData("mk-MK", "mk")]
    [InlineData("en-US", "en")]
    [InlineData("en-GB", "en")]
    [InlineData("de-DE", "de")]
    [InlineData("de-AT", "de")]
    [InlineData("de-CH", "de")]
    [InlineData("fr-FR", "fr")]
    [InlineData("fr-CA", "fr")]
    [InlineData("es-ES", "es")]
    [InlineData("es-MX", "es")]
    [InlineData("it-IT", "it")]
    [InlineData("ru-RU", "ru")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("zh-SG", "zh-CN")]
    [InlineData("zh-Hans", "zh-CN")]
    [InlineData("ar-SA", "ar")]
    [InlineData("ar-EG", "ar")]
    [InlineData("ar-AE", "ar")]
    [InlineData("ja-JP", "ja")]
    [InlineData("pt-PT", "pt")]
    [InlineData("pt-BR", "pt")]
    [InlineData("pl-PL", "pl")]
    [InlineData("tr-TR", "tr")]
    // Unsupported OS languages MUST fall back cleanly to English
    [InlineData("ko-KR", "en")]
    [InlineData("sv-SE", "sv")]
    [InlineData("fi-FI", "en")]
    [InlineData("hi-IN", "en")]
    [InlineData("th-TH", "en")]
    public void SystemLanguageDetection_MapsRegionalVariants_And_FallsBackToEnglish(string cultureName, string expectedCode)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var detected = LocalizationService.DetectSystemLanguageCode(culture);
        Assert.Equal(expectedCode, detected);
    }

    [Fact]
    public void CountryLocalization_SupportsAll17Languages()
    {
        Assert.Equal("Serbia", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "en"));
        Assert.Equal("Serbien", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "de"));
        Assert.Equal("Serbie", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "fr"));
        Assert.Equal("Сербия", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "ru"));
        Assert.Equal("Srbija", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "sl"));
        Assert.Equal("Србија", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "mk"));
        Assert.Equal("塞尔维亚", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "zh-CN"));
        Assert.Equal("صربيا", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "ar"));
        Assert.Equal("セルビア", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "ja"));
        Assert.Equal("Sérvia", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "pt"));
        Assert.Equal("Sırbistan", CountryLocalizationService.GetLocalizedCountryName("RS", "Serbia", "tr"));
        Assert.Equal("Alemania", CountryLocalizationService.GetLocalizedCountryName("DE", "Germany", "es"));
        Assert.Equal("Germania", CountryLocalizationService.GetLocalizedCountryName("DE", "Germany", "it"));
        Assert.Equal("Niemcy", CountryLocalizationService.GetLocalizedCountryName("DE", "Germany", "pl"));
    }

    [Fact]
    public async Task PostUpdateVerification_CleansOldInstallersOnlyOnVerifiedSuccess_And_PreservesUserData()
    {
        using var updater = new UpdateService(_paths, _log);
        Directory.CreateDirectory(_paths.UpdatesDirectory);
        Directory.CreateDirectory(_paths.DefaultRecordingsDirectory);

        // Seed user data that MUST NEVER be deleted
        var settingsSvc = new SettingsService(_paths, _log);
        var s = settingsSvc.Current.Clone();
        s.LanguageCode = "de";
        settingsSvc.Save(s);

        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        var navSvc = new NavigationStateService(_paths, _log);
        navSvc.Save(new NavigationState { LastSection = NavigationSection.Continents, LastContinentId = ContinentMapper.Europe });
        var userRecording = Path.Combine(_paths.DefaultRecordingsDirectory, "MyShow.mp3");
        await File.WriteAllTextAsync(userRecording, "AUDIO_DATA");

        // External user-downloaded installer outside UpdatesDirectory MUST NEVER be touched
        var externalUserDownload = Path.Combine(_tempDir, "UserManualDownloads", "Dare World Radio 2.3.0 Setup.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(externalUserDownload)!);
        await File.WriteAllTextAsync(externalUserDownload, "USER_SAVED_INSTALLER");

        // Seed auto-downloaded update artifacts inside UpdatesDirectory
        var oldSetup = Path.Combine(_paths.UpdatesDirectory, "Dare World Radio 2.3.0 Setup.exe");
        var newSetup = Path.Combine(_paths.UpdatesDirectory, "Dare World Radio 2.4.0 Setup.exe");
        var oldZip = Path.Combine(_paths.UpdatesDirectory, "Dare World Radio 2.3.0 Update.zip");
        var stagingDir = Path.Combine(_paths.UpdatesDirectory, "Staging_20261201");
        var appBackupDir = Path.Combine(_paths.UpdatesDirectory, "AppBackup_20261201");
        var userBackupDir = Path.Combine(_paths.UpdatesDirectory, "UserDataBackup_20261201");
        Directory.CreateDirectory(stagingDir);
        Directory.CreateDirectory(appBackupDir);
        Directory.CreateDirectory(userBackupDir);
        await File.WriteAllTextAsync(oldSetup, "OLD_AUTO_SETUP");
        await File.WriteAllTextAsync(newSetup, "NEW_AUTO_SETUP");
        await File.WriteAllTextAsync(oldZip, "OLD_AUTO_ZIP");
        await File.WriteAllTextAsync(Path.Combine(stagingDir, "temp.bin"), "TMP");
        await File.WriteAllTextAsync(Path.Combine(appBackupDir, "DareWorldRadio.exe"), "BACKUP_EXE");
        await File.WriteAllTextAsync(Path.Combine(userBackupDir, "settings.json"), "{}");

        // Case 1: Failure marker present -> MUST report error (never success) and KEEP backup artifacts!
        await File.WriteAllTextAsync(updater.UpdateFailureMarkerPath, JsonSerializer.Serialize(new UpdateFailureRecord
        {
            PreviousVersion = "2.3.0",
            TargetVersion = "2.4.0",
            ErrorDetail = "Simulated failure",
            RolledBack = true,
            TimestampUtc = DateTime.UtcNow
        }));

        var failedResult = updater.VerifyAndFinalizePostUpdate(runningVersionOverride: "2.3.0");
        Assert.True(failedResult.HasPostUpdateEvent);
        Assert.False(failedResult.IsSuccess);
        Assert.True(failedResult.RolledBack);
        Assert.True(Directory.Exists(appBackupDir), "Backup must NOT be deleted when update failed.");
        Assert.True(File.Exists(oldSetup), "Installer packages must NOT be deleted when update failed.");

        // Case 2: Completed marker present, BUT running version is still 2.3.0 (mismatch!) -> MUST NOT report success!
        await File.WriteAllTextAsync(updater.UpdateCompletedMarkerPath, JsonSerializer.Serialize(new UpdateCompletedRecord
        {
            PreviousVersion = "2.3.0",
            TargetVersion = "2.4.0",
            DownloadedPackagePath = newSetup,
            AppBackupDir = appBackupDir,
            UserBackupDir = userBackupDir,
            TimestampUtc = DateTime.UtcNow
        }));

        var mismatchResult = updater.VerifyAndFinalizePostUpdate("2.3.0", "2.4.0", runningVersionOverride: "2.3.0");
        Assert.True(mismatchResult.HasPostUpdateEvent);
        Assert.False(mismatchResult.IsSuccess);
        Assert.True(File.Exists(newSetup), "Artifacts must remain intact when version verification fails.");

        // Case 3: Verified launch of new version 2.4.0 -> MUST report success, clean old auto-downloaded installers/temp/backups, and preserve ALL user data & external downloads!
        await File.WriteAllTextAsync(updater.UpdateCompletedMarkerPath, JsonSerializer.Serialize(new UpdateCompletedRecord
        {
            PreviousVersion = "2.3.0",
            TargetVersion = "2.4.0",
            DownloadedPackagePath = newSetup,
            AppBackupDir = appBackupDir,
            UserBackupDir = userBackupDir,
            TimestampUtc = DateTime.UtcNow
        }));

        var okResult = updater.VerifyAndFinalizePostUpdate("2.3.0", "2.4.0", runningVersionOverride: "2.4.0");
        Assert.True(okResult.HasPostUpdateEvent);
        Assert.True(okResult.IsSuccess);
        Assert.Equal("2.3.0", okResult.PreviousVersion);
        Assert.Equal("2.4.0", okResult.RunningVersion);
        Assert.True(okResult.CleanedArtifactCount >= 6);

        // Auto-downloaded packages and staging/backup dirs inside UpdatesDirectory MUST be gone
        Assert.False(File.Exists(oldSetup));
        Assert.False(File.Exists(newSetup));
        Assert.False(File.Exists(oldZip));
        Assert.False(Directory.Exists(stagingDir));
        Assert.False(Directory.Exists(appBackupDir));
        Assert.False(Directory.Exists(userBackupDir));

        // User data and external user downloads MUST remain untouched
        Assert.True(File.Exists(_paths.SettingsFilePath));
        Assert.True(File.Exists(_paths.DatabaseFilePath));
        Assert.True(File.Exists(navSvc.StateFilePath));
        Assert.True(File.Exists(userRecording));
        Assert.True(File.Exists(externalUserDownload));
    }

    [Fact]
    public async Task EndToEnd_ExternalPowerShellUpdater_WaitsForExit_ReplacesFiles_LaunchesNewVersion_And_RollsBackOnCrash()
    {
        // Real end-to-end execution of BuildArchiveUpdatePowerShellScript with an actual child process & real PowerShell script
        var simRoot = Path.Combine(_tempDir, "E2EUpdater");
        var targetDir = Path.Combine(simRoot, "App");
        var stagingContainer = Path.Combine(simRoot, "StagingContainer");
        var stagingPayload = Path.Combine(stagingContainer, "Payload");
        var backupDir = Path.Combine(simRoot, "AppBackup");
        var userBackupDir = Path.Combine(simRoot, "UserBackup");
        var dataDir = Path.Combine(simRoot, "Data");
        Directory.CreateDirectory(targetDir);
        Directory.CreateDirectory(stagingPayload);
        Directory.CreateDirectory(userBackupDir);
        Directory.CreateDirectory(dataDir);

        var settingsPath = Path.Combine(dataDir, "settings.json");
        var dbPath = Path.Combine(dataDir, "dare_world_radio.db");
        await File.WriteAllTextAsync(settingsPath, "{\"LanguageCode\":\"en\"}");
        await File.WriteAllTextAsync(dbPath, "SQLITE_DATA");
        File.Copy(settingsPath, Path.Combine(userBackupDir, "settings.json"));
        File.Copy(dbPath, Path.Combine(userBackupDir, "dare_world_radio.db"));

        // Old version files + a real launchable cmd script wrapper (.cmd) to observe --updated-from / --updated-to args
        var launchMarker = Path.Combine(simRoot, "launched_args.txt");
        await File.WriteAllTextAsync(Path.Combine(targetDir, "version.txt"), "2.3.0");
        await File.WriteAllTextAsync(Path.Combine(targetDir, "DareWorldRadio.cmd"),
            $"@echo off\r\necho OLD %* > \"{launchMarker}\"\r\nexit /b 0\r\n");

        // New version payload (exits 0 after writing marker — stays alive ~2.5s so crash check sees healthy startup)
        await File.WriteAllTextAsync(Path.Combine(stagingPayload, "version.txt"), "2.4.0");
        await File.WriteAllTextAsync(Path.Combine(stagingPayload, "DareWorldRadio.cmd"),
            $"@echo off\r\necho NEW %* > \"{launchMarker}\"\r\nping -n 3 127.0.0.1 >nul\r\nexit /b 0\r\n");

        var lockFile = Path.Combine(simRoot, "update.lock");
        var failMarker = Path.Combine(simRoot, "update_failed.json");
        var completedMarker = Path.Combine(simRoot, "update_completed.json");
        var logFile = Path.Combine(simRoot, "update.log");
        var downloadedZip = Path.Combine(simRoot, "Dare World Radio 2.4.0 Update.zip");
        await File.WriteAllTextAsync(downloadedZip, "FAKE_ZIP");

        // Start a short-lived dummy "old app" process so the updater genuinely waits for PID exit before swapping files
        using var dummyOldProc = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -Command \"Start-Sleep -Milliseconds 600\"",
            UseShellExecute = false,
            CreateNoWindow = true
        })!;

        var scriptContent = UpdateService.BuildArchiveUpdatePowerShellScript(
            processId: dummyOldProc.Id,
            targetDir: targetDir,
            stagingPayloadDir: stagingPayload,
            stagingContainerDir: stagingContainer,
            backupDir: backupDir,
            userBackupDir: userBackupDir,
            settingsPath: settingsPath,
            databasePath: dbPath,
            exeName: "DareWorldRadio.cmd",
            lockFilePath: lockFile,
            failureMarkerPath: failMarker,
            logFilePath: logFile,
            previousVersion: "2.3.0",
            targetVersion: "2.4.0",
            isOverlayPatch: true,
            completedMarkerPath: completedMarker,
            downloadedPackagePath: downloadedZip);

        var scriptPath = Path.Combine(simRoot, "run_update.ps1");
        await File.WriteAllTextAsync(scriptPath, scriptContent, new UTF8Encoding(true));

        using var updaterProc = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        })!;
        Assert.True(updaterProc.WaitForExit(30000), "Updater PowerShell script timed out.");

        // Verify full lifecycle succeeded:
        Assert.False(File.Exists(failMarker), File.Exists(failMarker) ? await File.ReadAllTextAsync(failMarker) : "");
        Assert.True(File.Exists(completedMarker), "Completed marker was not written.");
        Assert.Equal("2.4.0", (await File.ReadAllTextAsync(Path.Combine(targetDir, "version.txt"))).Trim());
        Assert.True(File.Exists(launchMarker), "New executable was not launched.");
        var launchedArgs = await File.ReadAllTextAsync(launchMarker);
        Assert.Contains("--updated-from", launchedArgs);
        Assert.Contains("2.3.0", launchedArgs);
        Assert.Contains("--updated-to", launchedArgs);
        Assert.Contains("2.4.0", launchedArgs);
        Assert.False(File.Exists(lockFile), "Update lock file should be cleared after updater completes.");

        // Now test CRASH ROLLBACK: new executable crashes immediately with exit code 42 -> updater MUST roll back to 2.4.0 (previous)!
        var stagingContainer2 = Path.Combine(simRoot, "StagingContainerCrash");
        var stagingPayload2 = Path.Combine(stagingContainer2, "Payload");
        var backupDir2 = Path.Combine(simRoot, "AppBackupCrash");
        Directory.CreateDirectory(stagingPayload2);
        await File.WriteAllTextAsync(Path.Combine(stagingPayload2, "version.txt"), "2.5.0-BROKEN");
        await File.WriteAllTextAsync(Path.Combine(stagingPayload2, "DareWorldRadio.cmd"),
            "@echo off\r\nexit /b 42\r\n");

        var failMarker2 = Path.Combine(simRoot, "update_failed_crash.json");
        var completedMarker2 = Path.Combine(simRoot, "update_completed_crash.json");
        var crashScript = UpdateService.BuildArchiveUpdatePowerShellScript(
            processId: 99999999,
            targetDir: targetDir,
            stagingPayloadDir: stagingPayload2,
            stagingContainerDir: stagingContainer2,
            backupDir: backupDir2,
            userBackupDir: userBackupDir,
            settingsPath: settingsPath,
            databasePath: dbPath,
            exeName: "DareWorldRadio.cmd",
            lockFilePath: lockFile,
            failureMarkerPath: failMarker2,
            logFilePath: logFile,
            previousVersion: "2.4.0",
            targetVersion: "2.5.0",
            isOverlayPatch: true,
            completedMarkerPath: completedMarker2,
            downloadedPackagePath: downloadedZip);

        var crashScriptPath = Path.Combine(simRoot, "run_crash_update.ps1");
        await File.WriteAllTextAsync(crashScriptPath, crashScript, new UTF8Encoding(true));

        using var crashProc = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{crashScriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        })!;
        Assert.True(crashProc.WaitForExit(30000), "Crash rollback updater script timed out.");

        // Must have rolled back version.txt to 2.4.0 and written failure marker (and removed completed marker)
        Assert.Equal("2.4.0", (await File.ReadAllTextAsync(Path.Combine(targetDir, "version.txt"))).Trim());
        Assert.True(File.Exists(failMarker2), "Failure marker must be written after crash rollback.");
        Assert.False(File.Exists(completedMarker2), "Completed marker must be removed after crash rollback.");
    }

    [Fact]
    public async Task CursorMemory_UsesLocalNonCloudPath_SurvivesLanguageSwitch_And_FallsBackToNearest()
    {
        // 1. Verify cloud-synced path detection (OneDrive, Dropbox, Google Drive, iCloud)
        Assert.True(AppPaths.IsCloudSyncedPath(@"C:\Users\Dare\OneDrive\Dokumenti\Dare World Radio"));
        Assert.True(AppPaths.IsCloudSyncedPath(@"C:\Users\Dare\Dropbox\Radio"));
        Assert.True(AppPaths.IsCloudSyncedPath(@"C:\Users\Dare\Google Drive\Radio"));
        Assert.False(AppPaths.IsCloudSyncedPath(@"C:\Users\Dare\AppData\Local\Dare World Radio"));

        // Ensure NavigationStateFilePath is strictly local (never in OneDrive)
        Assert.False(AppPaths.IsCloudSyncedPath(_paths.NavigationStateFilePath));

        // 2. Seed database with Europe countries and stations
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();
        await db.SyncRadioBrowserStationsAsync(
        [
            new RadioStation { StationUuid = "st-rs-1", Name = "Radio Beograd 1", Url = "https://rs1.example.com/live.mp3", UrlResolved = "https://rs1.example.com/live.mp3", Country = "Serbia", CountryCode = "RS", Continent = ContinentMapper.Europe, City = "Belgrade", Votes = 900 },
            new RadioStation { StationUuid = "st-rs-2", Name = "Radio Beograd 2", Url = "https://rs2.example.com/live.mp3", UrlResolved = "https://rs2.example.com/live.mp3", Country = "Serbia", CountryCode = "RS", Continent = ContinentMapper.Europe, City = "Belgrade", Votes = 700 },
            new RadioStation { StationUuid = "st-de-1", Name = "Deutschlandfunk", Url = "https://de1.example.com/live.mp3", UrlResolved = "https://de1.example.com/live.mp3", Country = "Germany", CountryCode = "DE", Continent = ContinentMapper.Europe, City = "Berlin", Votes = 850 },
            new RadioStation { StationUuid = "st-fr-1", Name = "France Inter", Url = "https://fr1.example.com/live.mp3", UrlResolved = "https://fr1.example.com/live.mp3", Country = "France", CountryCode = "FR", Continent = ContinentMapper.Europe, City = "Paris", Votes = 800 }
        ]);

        var settings = new SettingsService(_paths, _log);
        var loc = new LocalizationService(_paths, _log);
        loc.SetLanguage("sr-Latn");
        var a11y = new AccessibilityService(settings);
        var theme = new ThemeService();
        var navSvc = new NavigationStateService(_paths, _log);
        using var api = new RadioBrowserApiService(_log);
        using var player = new RadioPlayerService(_log, db, settings);
        using var recorder = new RecordingService(_paths, settings, _log);
        using var updater = new UpdateService(_paths, _log);
        using var voice = new VoiceCommandService(_paths, _log);

        // Navigate in Serbian Latin to Continents -> Europe -> Serbia -> Radio Beograd 2 and save state
        using (var vm1 = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log, navSvc) { ForceSynchronousUiUpdates = true })
        {
            vm1.NavigateToSection(NavigationSection.Continents);
            await vm1.LoadActiveSectionAsync(ContinentMapper.Europe, "RS");
            var rb2 = vm1.Stations.First(s => s.StationUuid == "st-rs-2");
            vm1.SelectedStation = rb2;
            vm1.SaveNavigationStateNow(force: true);
        }

        // Switch UI language to Arabic (completely different translated country & continent names!) and restart ViewModel
        var settings2 = new SettingsService(_paths, _log);
        var s2 = settings2.Current.Clone();
        s2.LanguageCode = "ar";
        settings2.Save(s2);
        var loc2 = new LocalizationService(_paths, _log);
        loc2.SetLanguage("ar");
        var navSvc2 = new NavigationStateService(_paths, _log);

        using (var vm2 = new MainViewModel(db, api, player, recorder, updater, voice, settings2, loc2, a11y, theme, _log, navSvc2) { ForceSynchronousUiUpdates = true })
        {
            await vm2.RestoreSavedNavigationStateAsync(navSvc2.Current);
            Assert.Equal(NavigationSection.Continents, vm2.ActiveSection);
            Assert.Equal(ContinentMapper.Europe, vm2.SelectedPrimaryFacet?.Key);
            Assert.Equal("RS", vm2.SelectedSecondaryFacet?.CountryCode);
            Assert.Equal("st-rs-2", vm2.SelectedStation?.StationUuid);
        }

        // 3. Delete the previously selected station AND country -> MUST fall back cleanly to nearest available without throwing
        await db.SyncRadioBrowserStationsAsync(
        [
            new RadioStation { StationUuid = "st-de-1", Name = "Deutschlandfunk", Url = "https://de1.example.com/live.mp3", UrlResolved = "https://de1.example.com/live.mp3", Country = "Germany", CountryCode = "DE", Continent = ContinentMapper.Europe, City = "Berlin", Votes = 850 },
            new RadioStation { StationUuid = "st-fr-1", Name = "France Inter", Url = "https://fr1.example.com/live.mp3", UrlResolved = "https://fr1.example.com/live.mp3", Country = "France", CountryCode = "FR", Continent = ContinentMapper.Europe, City = "Paris", Votes = 800 }
        ]);

        var navSvc3 = new NavigationStateService(_paths, _log);
        using (var vm3 = new MainViewModel(db, api, player, recorder, updater, voice, settings2, loc2, a11y, theme, _log, navSvc3) { ForceSynchronousUiUpdates = true })
        {
            await vm3.RestoreSavedNavigationStateAsync(navSvc3.Current);
            Assert.Equal(NavigationSection.Continents, vm3.ActiveSection);
            Assert.Equal(ContinentMapper.Europe, vm3.SelectedPrimaryFacet?.Key);
            Assert.NotNull(vm3.SelectedSecondaryFacet);
            Assert.NotNull(vm3.SelectedStation);
        }
    }

    [Fact]
    public async Task DatabasePerformance_CachesCountriesAndStats_InvalidatesOnWrite_WithZeroDataLoss()
    {
        var db = new DatabaseService(_paths, _log);
        await db.InitializeAsync();

        // Seed 2,500 European stations across 25 countries
        var euCountries = new (string Code, string Name, string City)[]
        {
            ("RS", "Serbia", "Belgrade"), ("HR", "Croatia", "Zagreb"), ("BA", "Bosnia and Herzegovina", "Sarajevo"),
            ("SI", "Slovenia", "Ljubljana"), ("MK", "North Macedonia", "Skopje"), ("ME", "Montenegro", "Podgorica"),
            ("DE", "Germany", "Berlin"), ("AT", "Austria", "Vienna"), ("CH", "Switzerland", "Zurich"),
            ("FR", "France", "Paris"), ("IT", "Italy", "Rome"), ("ES", "Spain", "Madrid"),
            ("PT", "Portugal", "Lisbon"), ("PL", "Poland", "Warsaw"), ("NL", "Netherlands", "Amsterdam"),
            ("BE", "Belgium", "Brussels"), ("SE", "Sweden", "Stockholm"), ("NO", "Norway", "Oslo"),
            ("FI", "Finland", "Helsinki"), ("DK", "Denmark", "Copenhagen"), ("CZ", "Czechia", "Prague"),
            ("SK", "Slovakia", "Bratislava"), ("HU", "Hungary", "Budapest"), ("RO", "Romania", "Bucharest"),
            ("GB", "United Kingdom", "London")
        };

        var batch = new List<RadioStation>(2500);
        for (var i = 0; i < 2500; i++)
        {
            var c = euCountries[i % euCountries.Length];
            batch.Add(new RadioStation
            {
                StationUuid = $"perf-{i:D4}",
                Name = $"{c.Name} Radio {i}",
                Url = $"https://stream.example.com/{c.Code.ToLowerInvariant()}/{i}.mp3",
                UrlResolved = $"https://stream.example.com/{c.Code.ToLowerInvariant()}/{i}.mp3",
                Country = c.Name,
                CountryCode = c.Code,
                Continent = ContinentMapper.Europe,
                City = c.City,
                Tags = "pop, news, music",
                Language = "english",
                Votes = 2500 - i,
                ClickCount = 5000 - i,
                LastCheckOk = true
            });
        }
        await db.SyncRadioBrowserStationsAsync(batch);

        // Cold load + cached load of Europe -> All countries
        var swCold = Stopwatch.StartNew();
        var countriesCold = await db.GetCountriesAsync(ContinentMapper.Europe);
        swCold.Stop();

        var swCached = Stopwatch.StartNew();
        var countriesCached = await db.GetCountriesAsync(ContinentMapper.Europe);
        swCached.Stop();

        Assert.Equal(25, countriesCold.Count);
        Assert.Equal(25, countriesCached.Count);
        Assert.Equal(2500, countriesCached.Sum(c => c.Count));
        Assert.True(swCached.ElapsedMilliseconds <= Math.Max(20, swCold.ElapsedMilliseconds), "Cached country query should be fast.");

        // Query Europe -> All stations (page 1)
        var swQuery = Stopwatch.StartNew();
        var queryRes = await db.QueryStationsAsync(new StationQuery
        {
            Continent = ContinentMapper.Europe,
            OnlyWorking = true,
            Page = 1,
            PageSize = 100
        });
        swQuery.Stop();
        Assert.Equal(2500, queryRes.TotalCount);
        Assert.Equal(100, queryRes.Items.Count);
        Assert.True(swQuery.ElapsedMilliseconds < 2000, $"Europe/All query took too long: {swQuery.ElapsedMilliseconds}ms");

        // Cache invalidation check: adding a custom station in a new country ("Greece") must immediately appear
        await db.SaveCustomStationAsync(new RadioStation
        {
            Name = "Athens Live FM",
            Url = "https://athens.example.com/live.mp3",
            Country = "Greece",
            CountryCode = "GR",
            Continent = ContinentMapper.Europe,
            City = "Athens"
        });
        var countriesAfterWrite = await db.GetCountriesAsync(ContinentMapper.Europe);
        Assert.Equal(26, countriesAfterWrite.Count);
        Assert.Contains(countriesAfterWrite, c => c.CountryCode == "GR");
    }

    [Fact]
    public void ManualExport_GeneratesAccessibleTxtAndUnicodePdf_AcrossLatinCyrillicArabicChineseJapanese()
    {
        var loc = new LocalizationService(_paths, _log);
        var shortcuts = AppSettings.CreateDefaultShortcuts();
        var exportDir = Path.Combine(_tempDir, "ManualExports");
        Directory.CreateDirectory(exportDir);

        var testLangs = new[] { "sr-Latn", "sr-Cyrl", "en", "de", "fr", "es", "ru", "mk", "pl", "tr", "zh-CN", "ar", "ja" };

        foreach (var langCode in testLangs)
        {
            loc.SetLanguage(langCode);

            var txtPath = Path.Combine(exportDir, ManualExportService.BuildSuggestedFileName(langCode, ManualExportFormat.Txt));
            var pdfPath = Path.Combine(exportDir, ManualExportService.BuildSuggestedFileName(langCode, ManualExportFormat.Pdf));

            ManualExportService.ExportTxt(txtPath, loc, shortcuts);
            ManualExportService.ExportPdf(pdfPath, loc, shortcuts);

            // Verify TXT (UTF-8 with BOM, current version, shortcuts, author)
            Assert.True(File.Exists(txtPath));
            var txtBytes = File.ReadAllBytes(txtPath);
            Assert.True(txtBytes.Length > 3000, $"TXT manual too short for {langCode}");
            Assert.Equal(0xEF, txtBytes[0]);
            Assert.Equal(0xBB, txtBytes[1]);
            Assert.Equal(0xBF, txtBytes[2]);
            var txtContent = File.ReadAllText(txtPath, Encoding.UTF8);
            Assert.Contains(LicenseContentProvider.AppVersion, txtContent);
            Assert.Contains("Ctrl+F", txtContent);
            Assert.Contains("dare.tadija@gmail.com", txtContent);

            // Verify PDF (valid %PDF-1.7, embedded TrueType font, ToUnicode CMap, PDF /Lang, /MarkInfo, /Outlines, %%EOF)
            Assert.True(File.Exists(pdfPath));
            var pdfBytes = File.ReadAllBytes(pdfPath);
            Assert.True(pdfBytes.Length > 10_000, $"PDF manual too small for {langCode}: {pdfBytes.Length} bytes");
            var pdfAscii = Encoding.Latin1.GetString(pdfBytes);
            Assert.StartsWith("%PDF-1.7", pdfAscii);
            Assert.Contains("/Type /Font", pdfAscii);
            Assert.Contains("/Subtype /Type0", pdfAscii);
            Assert.Contains("/Subtype /CIDFontType2", pdfAscii);
            Assert.Contains("/FontFile2", pdfAscii);
            Assert.Contains("/ToUnicode", pdfAscii);
            Assert.Contains("/Outlines", pdfAscii);
            Assert.Contains("/MarkInfo", pdfAscii);
            Assert.Contains($"/Lang ({langCode})", pdfAscii);
            Assert.Contains("%%EOF", pdfAscii);
        }
    }

    [Fact]
    public void InnoSetupScript_HasAll17Languages_OsAutoDetect_And_LicenseDeclineConfirmation()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var issPath = Path.Combine(repoRoot, "Installer", "DareWorldRadio.iss");
        var iss = File.ReadAllText(issPath, Encoding.UTF8);

        Assert.Contains($"#define MyAppVersion \"{LicenseContentProvider.AppVersion}\"", iss);
        Assert.Contains("ShowLanguageDialog=no", iss);
        Assert.Contains("LanguageDetectionMethod=none", iss);
        Assert.Contains("DetectOptimalInnoLanguageFromWindowsUI", iss);
        Assert.Contains("ShowLicenseDeclineConfirmationDialog", iss);
        Assert.Contains("LicenseDeclinedReturn", iss);
        Assert.Contains("LicenseDeclinedCancel", iss);
        Assert.Contains("LangCombo", iss);

        // English MUST be the first [Languages] entry so unsupported OS locales fall back to English automatically
        var languagesBlockIdx = iss.IndexOf("[Languages]", StringComparison.Ordinal);
        Assert.True(languagesBlockIdx >= 0);
        var firstLangLine = iss.Substring(languagesBlockIdx)
            .Split('\n')
            .Select(l => l.Trim())
            .First(l => l.StartsWith("Name:", StringComparison.Ordinal));
        Assert.StartsWith("Name: \"english\";", firstLangLine);

        // Every single supported language has its Inno lang mapping and License file on disk
        foreach (var lang in LocalizationService.SupportedLanguages)
        {
            var innoName = UpdateService.MapLanguageCodeToInnoLang(lang.Code);
            Assert.Contains($"Name: \"{innoName}\";", iss);

            var licenseFile = Path.Combine(repoRoot, "Installer", "Licenses", $"License_{lang.Code}.txt");
            Assert.True(File.Exists(licenseFile), $"Missing installer license file: {licenseFile}");
            var licText = File.ReadAllText(licenseFile, Encoding.UTF8);
            Assert.Contains(LicenseContentProvider.AppVersion, licText);
            Assert.Contains("dare.tadija@gmail.com", licText);
        }

        // Custom ChineseSimplified.isl must exist
        Assert.True(File.Exists(Path.Combine(repoRoot, "Installer", "Languages", "ChineseSimplified.isl")));
    }

    [Fact]
    public void MainWindow_StartupAutoFocus_FocusesFirstNavigationTab_And_UpdateResultErrorMode_Works()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var uiTempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_FocusTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(uiTempDir);
            try
            {
                var app = System.Windows.Application.Current ?? new System.Windows.Application();
                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/DarkTheme.xaml", UriKind.Absolute)
                });
                app.Resources["BoolToVis"] = new Converters.BoolToVisibilityConverter();
                app.Resources["InvBoolToVis"] = new Converters.BoolToVisibilityConverter { Invert = true };
                app.Resources["InvBool"] = new Converters.InverseBoolConverter();
                app.Resources["StrToVis"] = new Converters.StringNotEmptyToVisibilityConverter();
                app.Resources["EqToVis"] = new Converters.EqualToVisibilityConverter();

                var paths = new AppPaths(uiTempDir);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");
                var theme = new ThemeService();
                var a11y = new AccessibilityService(settings);
                var db = new DatabaseService(paths, log);
                using var api = new RadioBrowserApiService(log);
                using var player = new RadioPlayerService(log, db, settings);
                using var recorder = new RecordingService(paths, settings, log);
                using var updater = new UpdateService(paths, log);
                using var voice = new VoiceCommandService(paths, log);
                using var tray = new TrayIconService(log);
                using var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, log);

                var mainWin = new MainWindow(vm, tray, startMinimized: false)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000,
                    Top = -20000,
                    ShowInTaskbar = false
                };
                try
                {
                    mainWin.Show();
                    mainWin.UpdateLayout();

                    // Startup auto-focus selects index 0 (Home / Početna) directly without needing Tab
                    mainWin.FocusActiveNavigationTab();
                    var navLb = (System.Windows.Controls.ListBox?)mainWin.FindName("NavListBox");
                    Assert.NotNull(navLb);
                    Assert.Equal(21, navLb!.Items.Count);
                    Assert.Equal(0, navLb.SelectedIndex);
                    Assert.Equal(NavigationSection.Home, vm.SelectedNavItem?.Section);
                }
                finally
                {
                    mainWin.Close();
                }

                // Verify UpdateResultWindow error mode shows error message (never success message)
                var errWin = new UpdateResultWindow(loc, a11y, loc["Update_FailedRollbackRestored"], detailMessage: "Simulated rollback detail", isError: true);
                errWin.Measure(new System.Windows.Size(560, 280));
                errWin.Arrange(new Rect(0, 0, 560, 280));
                errWin.UpdateLayout();
                var msg = (TextBlock?)errWin.FindName("ResultMessageText");
                Assert.NotNull(msg);
                Assert.NotEqual(loc["Update_SuccessDialogMessage"], msg!.Text);
                Assert.Contains("Simulated rollback detail", ((TextBlock?)errWin.FindName("ResultDetailText"))?.Text ?? "");
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
            finally
            {
                try
                {
                    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                    if (Directory.Exists(uiTempDir)) Directory.Delete(uiTempDir, true);
                }
                catch { }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("Startup focus / UpdateResultWindow STA test failed.", threadEx);
    }
}
