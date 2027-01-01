// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Controls;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version463Tests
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

    private static StationSubmissionDraft CreateSampleDraft() => new()
    {
        Name = "Radio Šumadija Čačak",
        Country = "Srbija",
        City = "Čačak",
        Genre = "narodna, pop",
        StreamUrl = "https://stream.example.rs/sumadija.mp3",
        StreamQuality = "MP3 128 kbps",
        Platform = "Windows"
    };

    [Fact]
    public void EmailClientLauncher_DefaultWindows_OpensMailtoViaShellExecute()
    {
        ProcessStartInfo? captured = null;
        var svc = new EmailClientLauncherService(
            processStarter: psi => { captured = psi; return true; });

        var payload = EmailClientLauncherService.BuildProposalPayload(CreateSampleDraft());
        var res = svc.Launch(ProposalEmailClient.DefaultWindows, payload);

        Assert.True(res.Success);
        Assert.False(res.ClientNotFound);
        Assert.Equal(ProposalEmailClient.DefaultWindows, res.Client);
        Assert.NotNull(captured);
        Assert.True(captured!.UseShellExecute);
        Assert.StartsWith("mailto:dare.tadija@gmail.com?subject=", captured.FileName);
        Assert.Contains("body=", captured.FileName);
    }

    [Fact]
    public void EmailClientLauncher_ClassicOutlook_PassesCorrectIpmNoteArguments()
    {
        ProcessStartInfo? captured = null;
        var svc = new EmailClientLauncherService(
            classicOutlookResolver: () => @"C:\Program Files\Microsoft Office\root\Office16\OUTLOOK.EXE",
            newOutlookResolver: () => null,
            processStarter: psi => { captured = psi; return true; });

        var payload = EmailClientLauncherService.BuildProposalPayload(CreateSampleDraft());
        var res = svc.Launch(ProposalEmailClient.MicrosoftOutlook, payload);

        Assert.True(res.Success);
        Assert.False(res.ClientNotFound);
        Assert.Equal(@"C:\Program Files\Microsoft Office\root\Office16\OUTLOOK.EXE", res.ResolvedExecutablePath);
        Assert.NotNull(captured);
        Assert.False(captured!.UseShellExecute);
        Assert.Equal(4, captured.ArgumentList.Count);
        Assert.Equal("/c", captured.ArgumentList[0]);
        Assert.Equal("ipm.note", captured.ArgumentList[1]);
        Assert.Equal("/m", captured.ArgumentList[2]);
        Assert.StartsWith("dare.tadija@gmail.com?subject=", captured.ArgumentList[3]);
        Assert.DoesNotContain("mailto:", captured.ArgumentList[3]);
    }

    [Fact]
    public void EmailClientLauncher_NewOutlookFallback_GeneratesUtf8UnsentEmlDraft()
    {
        ProcessStartInfo? captured = null;
        string? writtenEml = null;
        var svc = new EmailClientLauncherService(
            classicOutlookResolver: () => null,
            newOutlookResolver: () => @"C:\Users\Test\AppData\Local\Microsoft\WindowsApps\olk.exe",
            processStarter: psi => { captured = psi; return true; },
            draftEmlWriter: content =>
            {
                writtenEml = content;
                return @"C:\Temp\station-proposal-test.eml";
            });

        var payload = EmailClientLauncherService.BuildProposalPayload(CreateSampleDraft());
        var res = svc.Launch(ProposalEmailClient.MicrosoftOutlook, payload);

        Assert.True(res.Success);
        Assert.False(res.ClientNotFound);
        Assert.NotNull(captured);
        Assert.Equal(@"C:\Users\Test\AppData\Local\Microsoft\WindowsApps\olk.exe", captured!.FileName);
        Assert.Single(captured.ArgumentList);
        Assert.Equal(@"C:\Temp\station-proposal-test.eml", captured.ArgumentList[0]);
        Assert.NotNull(writtenEml);
        Assert.Contains("X-Unsent: 1", writtenEml);
        Assert.Contains("To: dare.tadija@gmail.com", writtenEml);
        Assert.Contains("Subject: =?UTF-8?B?", writtenEml);
        Assert.Contains("Content-Type: text/plain; charset=utf-8", writtenEml);

        // Verify base64 body decodes back with exact Serbian diacritics preserved
        var split = writtenEml!.Split("\r\n\r\n", 2, StringSplitOptions.None);
        Assert.Equal(2, split.Length);
        var decodedBody = Encoding.UTF8.GetString(Convert.FromBase64String(split[1].Trim()));
        Assert.Contains("Radio Šumadija Čačak", decodedBody);
        Assert.Contains("Čačak", decodedBody);
    }

    [Fact]
    public void EmailClientLauncher_MozillaThunderbird_UsesOsintComposeWithMailto()
    {
        ProcessStartInfo? captured = null;
        var svc = new EmailClientLauncherService(
            thunderbirdResolver: () => @"C:\Program Files\Mozilla Thunderbird\thunderbird.exe",
            processStarter: psi => { captured = psi; return true; });

        var payload = EmailClientLauncherService.BuildProposalPayload(CreateSampleDraft());
        var res = svc.Launch(ProposalEmailClient.MozillaThunderbird, payload);

        Assert.True(res.Success);
        Assert.False(res.ClientNotFound);
        Assert.Equal(@"C:\Program Files\Mozilla Thunderbird\thunderbird.exe", res.ResolvedExecutablePath);
        Assert.NotNull(captured);
        Assert.False(captured!.UseShellExecute);
        Assert.Equal(3, captured.ArgumentList.Count);
        Assert.Equal("-osint", captured.ArgumentList[0]);
        Assert.Equal("-compose", captured.ArgumentList[1]);
        Assert.StartsWith("mailto:dare.tadija@gmail.com?subject=", captured.ArgumentList[2]);
    }

    [Fact]
    public void EmailClientLauncher_MissingOutlookOrThunderbird_ReportsClientNotFound()
    {
        var svc = new EmailClientLauncherService(
            classicOutlookResolver: () => null,
            newOutlookResolver: () => null,
            thunderbirdResolver: () => null,
            processStarter: _ => true);

        var payload = EmailClientLauncherService.BuildProposalPayload(CreateSampleDraft());

        var outlookRes = svc.Launch(ProposalEmailClient.MicrosoftOutlook, payload);
        Assert.False(outlookRes.Success);
        Assert.True(outlookRes.ClientNotFound);
        Assert.Equal(ProposalEmailClient.MicrosoftOutlook, outlookRes.Client);

        var tbRes = svc.Launch(ProposalEmailClient.MozillaThunderbird, payload);
        Assert.False(tbRes.Success);
        Assert.True(tbRes.ClientNotFound);
        Assert.Equal(ProposalEmailClient.MozillaThunderbird, tbRes.Client);
    }

    [Fact]
    public void ExtractExecutableFromCommand_HandlesQuotedAndUnquotedRegistryCommands()
    {
        Assert.Equal(
            @"C:\Program Files\Mozilla Thunderbird\thunderbird.exe",
            EmailClientLauncherService.ExtractExecutableFromCommand(
                "\"C:\\Program Files\\Mozilla Thunderbird\\thunderbird.exe\" -osint -url \"%1\""));

        Assert.Equal(
            @"C:\Program Files\Microsoft Office\root\Office16\OUTLOOK.EXE",
            EmailClientLauncherService.ExtractExecutableFromCommand(
                @"C:\Program Files\Microsoft Office\root\Office16\OUTLOOK.EXE /c ipm.note /m ""%1"""));

        Assert.Null(EmailClientLauncherService.ExtractExecutableFromCommand("   "));
    }

    [Fact]
    public void SubmitStationWindow_EmailClientSelector_AccessibilityAndPersistence()
    {
        var root = FindRepoRoot();
        var tmpDir = Path.Combine(Path.GetTempPath(), $"dwr_463_email_ui_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        Exception? staEx = null;
        try
        {
            var t = new Thread(() =>
            {
                try
                {
                    var appPaths = new AppPaths(root);
                    var tmpPaths = new AppPaths(tmpDir);
                    var log = new LogService(tmpPaths);
                    var settings = new SettingsService(tmpPaths, log);
                    var loc = new LocalizationService(appPaths, log);
                    loc.SetLanguage("sr-Latn");
                    var a11y = new AccessibilityService(settings);

                    var win1 = new SubmitStationWindow(loc, a11y, log, settings: settings)
                    {
                        Left = -20000,
                        Top = -20000,
                        ShowInTaskbar = false
                    };
                    try
                    {
                        win1.Show();
                        win1.UpdateLayout();

                        var combo = Assert.IsAssignableFrom<ComboBox>(win1.FindName("EmailClientComboBox"));
                        Assert.Equal(3, combo.Items.Count);
                        Assert.Equal(ProposalEmailClient.DefaultWindows, win1.SelectedEmailClient);
                        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(combo)));
                        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(combo)));

                        // Select Mozilla Thunderbird and verify persistence
                        combo.SelectedIndex = 2;
                        Assert.Equal(ProposalEmailClient.MozillaThunderbird, win1.SelectedEmailClient);
                        Assert.Equal(ProposalEmailClient.MozillaThunderbird, settings.Current.PreferredProposalEmailClient);
                    }
                    finally
                    {
                        win1.Close();
                    }

                    // Reopen settings from disk and verify new window restores Mozilla Thunderbird
                    var settingsReloaded = new SettingsService(tmpPaths, log);
                    Assert.Equal(ProposalEmailClient.MozillaThunderbird, settingsReloaded.Current.PreferredProposalEmailClient);
                    var win2 = new SubmitStationWindow(loc, a11y, log, settings: settingsReloaded)
                    {
                        Left = -20000,
                        Top = -20000,
                        ShowInTaskbar = false
                    };
                    try
                    {
                        Assert.Equal(ProposalEmailClient.MozillaThunderbird, win2.SelectedEmailClient);
                    }
                    finally
                    {
                        win2.Close();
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
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    [Fact]
    public void Version463_LocalizationFilesAndMetadata_AreCompleteAcrossAll27Languages()
    {
        var root = FindRepoRoot();
        var requiredKeys = new[]
        {
            "Sub_Field_EmailClient",
            "Sub_Help_EmailClient",
            "Sub_EmailClient_DefaultWindows",
            "Sub_EmailClient_Outlook",
            "Sub_EmailClient_Thunderbird",
            "Sub_Confirm_EmailClientNotFoundFallback",
            "Sub_Msg_SentEmailSuccessClient"
        };

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.Equal("4.7.1", doc.RootElement.GetProperty("App_Version").GetString());
            foreach (var key in requiredKeys)
            {
                Assert.True(
                    doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }

    [Fact]
    public void Version463_CatalogContainsRadioTristaHamburgGermany()
    {
        var root = FindRepoRoot();
        var dbPath = Path.Combine(root, "Database", "dare_world_radio.db");
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name, country, country_code, city, language, codec, bitrate, url_resolved, backup_url_1 FROM stations WHERE station_uuid = 'dwr-de-radio-trista';";
        using var r = cmd.ExecuteReader();
        Assert.True(r.Read(), "Radio Trista must exist in 4.6.3 catalog");
        Assert.Equal("Radio Trista", r.GetString(0));
        Assert.Equal("Germany", r.GetString(1));
        Assert.Equal("DE", r.GetString(2));
        Assert.Equal("Hamburg", r.GetString(3));
        Assert.Equal("german", r.GetString(4));
        Assert.Equal("MP3", r.GetString(5));
        Assert.Equal(320, r.GetInt32(6));
        Assert.Equal("https://radiotrista.sp.radio.fm/stream", r.GetString(7));
        Assert.Equal("http://49.12.207.100/stream", r.GetString(8));
    }
}
