// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.Views;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version371Tests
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
    public void CommunityWindow_UsesExactOfficialLinks_HandlesOpenAndError_AndPassesAccessibilityAudit()
    {
        Assert.Equal("https://t.me/+ytDHHPW48pRjMThk", CommunityWindow.OfficialTelegramGroupUrl);
        Assert.Equal("https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi", CommunityWindow.OfficialWhatsAppGroupUrl);

        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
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

                var root = FindRepoRoot();
                var paths = new AppPaths(root);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");
                var a11y = new AccessibilityService(settings);

                var openedUris = new List<string>();
                var shouldSucceed = true;
                var win = new CommunityWindow(loc, a11y, log, uri =>
                {
                    openedUris.Add(uri);
                    return shouldSucceed;
                })
                {
                    Left = -20000,
                    Top = -20000,
                    ShowInTaskbar = false
                };

                try
                {
                    win.Show();
                    win.UpdateLayout();

                    Assert.Equal("Naša zajednica — Dare World Radio", win.Title);

                    var welcomeBox = Assert.IsType<System.Windows.Controls.TextBox>(win.FindName("CommunityWelcomeTextBox"));
                    Assert.True(welcomeBox.IsReadOnly);
                    Assert.True(welcomeBox.IsReadOnlyCaretVisible);
                    Assert.True(welcomeBox.Focusable);
                    Assert.Contains("Dobro došli u zvaničnu zajednicu Dare World Radio!", welcomeBox.Text);
                    Assert.Contains("Naše Telegram i WhatsApp grupe namenjene su svim korisnicima i ljubiteljima programa, a ne samo testerima.", welcomeBox.Text);
                    Assert.Contains("Svi ste dobrodošli, bez obzira na to koju verziju programa koristite!", welcomeBox.Text);

                    var telegramBtn = Assert.IsType<System.Windows.Controls.Button>(win.FindName("JoinTelegramButton"));
                    var whatsappBtn = Assert.IsType<System.Windows.Controls.Button>(win.FindName("JoinWhatsAppButton"));
                    var statusTxt = Assert.IsType<TextBlock>(win.FindName("StatusText"));

                    Assert.Equal("✈️ Zvanična Telegram grupa – Dare World Radio", telegramBtn.Content?.ToString());
                    Assert.Equal("💬 Zvanična WhatsApp grupa – Dare World Radio", whatsappBtn.Content?.ToString());
                    Assert.Equal("Zvanična Telegram grupa – Dare World Radio", AutomationProperties.GetName(telegramBtn));
                    Assert.Equal("Zvanična WhatsApp grupa – Dare World Radio", AutomationProperties.GetName(whatsappBtn));
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(telegramBtn)));
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(whatsappBtn)));
                    Assert.True(string.IsNullOrEmpty(AutomationProperties.GetName(statusTxt)));
                    Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(statusTxt));

                    // Click Telegram -> opens exact official Telegram link & announces success
                    Assert.True(win.OpenTelegramGroup());
                    Assert.Equal("https://t.me/+ytDHHPW48pRjMThk", openedUris[^1]);
                    Assert.Equal(Visibility.Visible, statusTxt.Visibility);
                    Assert.Contains("Telegram", statusTxt.Text);

                    // Click WhatsApp -> opens exact official WhatsApp link & announces success
                    Assert.True(win.OpenWhatsAppGroup());
                    Assert.Equal("https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi", openedUris[^1]);
                    Assert.Contains("WhatsApp", statusTxt.Text);

                    // Failure case -> returns false and shows honest error message
                    shouldSucceed = false;
                    Assert.False(win.OpenTelegramGroup());
                    Assert.Equal(loc["Community_Err_OpenFailed"], statusTxt.Text);
                }
                finally
                {
                    win.Close();
                }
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

    [Fact]
    public void Version371_All18LocalesHaveCommunityKeys_VersionJsonParity_AndLegalDocsExist()
    {
        var root = FindRepoRoot();

        // Legal docs present
        Assert.True(File.Exists(Path.Combine(root, "LICENSE")));
        Assert.True(File.Exists(Path.Combine(root, "COPYRIGHT")));
        Assert.True(File.Exists(Path.Combine(root, "NOTICE")));
        Assert.Contains("GNU GENERAL PUBLIC LICENSE", File.ReadAllText(Path.Combine(root, "LICENSE")));
        Assert.Contains("Darko Tadić – Dare", File.ReadAllText(Path.Combine(root, "COPYRIGHT")));

        // Central version.json == 4.7.1 (Windows-only update; Android untouched at 40701)
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.7.1", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal(40701, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());

        // VersionHistoryService has 4.7.1 as latest and preserves earlier releases separately
        var paths = new AppPaths(root);
        var log = new LogService(paths);
        var histSvc = new VersionHistoryService(log);
        Assert.Equal("4.7.1", histSvc.Releases[0].Version);
        Assert.Equal("4.7.0", histSvc.Releases[1].Version);
        Assert.Equal("4.6.9", histSvc.Releases[2].Version);
        Assert.Equal("4.6.8", histSvc.Releases[3].Version);
        Assert.Equal("4.6.7", histSvc.Releases[4].Version);
        Assert.Equal("4.6.6", histSvc.Releases[5].Version);
        Assert.Equal("4.6.5", histSvc.Releases[6].Version);
        Assert.Equal("4.6.4", histSvc.Releases[7].Version);
        Assert.Equal("4.6.3", histSvc.Releases[8].Version);
        Assert.Equal("4.6.2", histSvc.Releases[9].Version);
        Assert.Equal("4.6.1", histSvc.Releases[10].Version);
        Assert.Equal("4.6.0", histSvc.Releases[11].Version);
        Assert.Equal("4.3.5", histSvc.Releases[12].Version);
        Assert.Equal("4.2.5", histSvc.Releases[13].Version);
        Assert.Equal("4.1.5", histSvc.Releases[14].Version);
        Assert.Equal("4.0.5", histSvc.Releases[15].Version);
        Assert.Equal("4.0.4", histSvc.Releases[16].Version);
        Assert.Equal("4.0.3", histSvc.Releases[17].Version);
        Assert.Equal("4.0.2", histSvc.Releases[18].Version);
        Assert.Equal("4.0.1", histSvc.Releases[19].Version);
        Assert.Equal("4.0.0", histSvc.Releases[20].Version);
        Assert.Equal("3.8.8", histSvc.Releases[21].Version);
        Assert.Equal("3.8.7", histSvc.Releases[22].Version);
        Assert.Equal("3.8.6", histSvc.Releases[23].Version);

        // NavigationStateService treats Community as a modal dialog section (never persisted as workspace tab)
        Assert.True(ViewModels.MainViewModel.IsDialogSection(NavigationSection.Community));

        // All 18 localization files contain all Community keys + 3.7.2
        var requiredKeys = new[]
        {
            "Nav_Community", "Community_WindowTitle", "Community_Heading", "Community_Subtitle",
            "Community_WelcomeLabel", "Community_WelcomeText", "Community_GroupsHeader",
            "Community_Btn_Telegram", "Community_Btn_WhatsApp",
            "Community_A11y_Telegram", "Community_A11y_WhatsApp",
            "Community_Help_Telegram", "Community_Help_WhatsApp",
            "Community_OpenHint", "Community_Msg_TelegramOpened",
            "Community_Msg_WhatsAppOpened", "Community_Err_OpenFailed"
        };

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.Contains("4.7.1", doc.RootElement.GetProperty("App_Version").GetString() ?? "");
            foreach (var key in requiredKeys)
            {
                Assert.True(
                    doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }
}
