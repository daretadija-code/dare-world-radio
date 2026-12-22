// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Xunit;

namespace DareWorldRadio.Tests;

[CollectionDefinition("WpfUi", DisableParallelization = true)]
public sealed class WpfUiTestCollectionDefinition { }

[Collection("WpfUi")]
public sealed class UiAndAccessibilityTests
{
    [Fact]
    public void MainWindow_SettingsWindow_AboutWindow_And_All5Themes_PassAccessibilityAudit()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_UiTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var app = System.Windows.Application.Current ?? new System.Windows.Application();
                app.Resources.MergedDictionaries.Clear();
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });
                app.Resources["BoolToVis"] = new Converters.BoolToVisibilityConverter();
                app.Resources["InvBoolToVis"] = new Converters.BoolToVisibilityConverter { Invert = true };
                app.Resources["InvBool"] = new Converters.InverseBoolConverter();
                app.Resources["StrToVis"] = new Converters.StringNotEmptyToVisibilityConverter();
                app.Resources["EqToVis"] = new Converters.EqualToVisibilityConverter();

                var paths = new AppPaths(tempDir);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                loc.SetLanguage("sr-Latn");

                // Test all 5 themes load cleanly
                foreach (var themeName in new[] { "LightTheme", "DarkTheme", "BlueTheme", "GreenTheme", "HighContrastTheme" })
                {
                    var dict = new ResourceDictionary
                    {
                        Source = new Uri($"pack://application:,,,/DareWorldRadio;component/Themes/{themeName}.xaml", UriKind.Absolute)
                    };
                    Assert.True(dict.Contains("AppBackgroundBrush"), $"{themeName} missing AppBackgroundBrush");
                    Assert.True(dict.Contains("PrimaryTextBrush"), $"{themeName} missing PrimaryTextBrush");
                    Assert.True(dict.Contains("FocusBorderBrush"), $"{themeName} missing FocusBorderBrush");
                }
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DareWorldRadio;component/Themes/DarkTheme.xaml", UriKind.Absolute)
                });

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

                // Verify all 21 main navigation sections exist (including RadioNetworks, Categories, Recordings, WhatsNew, Support, License, Community)
                Assert.Equal(21, vm.NavigationItems.Count);

                // Instantiate MainWindow and audit UIA tree (Home + Recordings views)
                var mainWin = new MainWindow(vm, tray, startMinimized: false);
                mainWin.Measure(new System.Windows.Size(1280, 820));
                mainWin.Arrange(new Rect(0, 0, 1280, 820));
                mainWin.UpdateLayout();

                // Verify visible accessible Exit button exists and ForceExit (Alt+F4 / Exit) works cleanly even with MinimizeToTray
                var exitBtn = mainWin.FindName("SidebarExitButton") as System.Windows.Controls.Button;
                Assert.NotNull(exitBtn);
                var exitEventFired = false;
                vm.ExitApplicationRequested += (_, _) => exitEventFired = true;
                vm.ExitApplicationCommand.Execute(null);
                Assert.True(exitEventFired);
                settings.Current.CloseBehavior = Models.CloseBehavior.MinimizeToTray;
                var closedCleanly = false;
                mainWin.Closed += (_, _) => closedCleanly = true;
                mainWin.Show();
                mainWin.ForceExit();
                Assert.True(closedCleanly, "ForceExit (Alt+F4 / Exit button) must close MainWindow even with MinimizeToTray enabled.");
                settings.Current.CloseBehavior = Models.CloseBehavior.ExitApplication;
                mainWin = new MainWindow(vm, tray, startMinimized: false);
                mainWin.Measure(new System.Windows.Size(1280, 820));
                mainWin.Arrange(new Rect(0, 0, 1280, 820));
                mainWin.UpdateLayout();

                // Verify LiveRegions exist and are Visible (critical for NVDA & JAWS)
                var polite = (TextBlock?)mainWin.FindName("LivePoliteText");
                var assertive = (TextBlock?)mainWin.FindName("LiveAssertiveText");
                Assert.NotNull(polite);
                Assert.NotNull(assertive);
                Assert.Equal(Visibility.Visible, polite!.Visibility);
                Assert.Equal(Visibility.Visible, assertive!.Visibility);
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(polite));
                Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(assertive));

                AuditInteractiveControls(mainWin, "MainWindow");

                // Verify critical accessibility fixes: TabNavigation="Once" on ALL ListBoxes (prevents infinite Tab loop)
                var expectedListBoxes = new[]
                {
                    "NavListBox",
                    "PrimaryFacetListBox",
                    "SecondaryFacetListBox",
                    "StationsListBox",
                    "HomePopularListBox",
                    "HomeRecentListBox",
                    "HomeFavoriteListBox",
                    "CustomStationsListBox",
                    "RecordingsListBox",
                    "HistoryListBox"
                };
                foreach (var lbName in expectedListBoxes)
                {
                    var lb = mainWin.FindName(lbName) as System.Windows.Controls.ListBox;
                    Assert.NotNull(lb);
                    Assert.Equal(
                        System.Windows.Input.KeyboardNavigationMode.Once,
                        System.Windows.Input.KeyboardNavigation.GetTabNavigation(lb!));
                }

                // Verify the two update buttons were removed from MainWindow header (update remains in Settings)
                Assert.Null(mainWin.FindName("CheckUpdatesHeaderButton"));
                Assert.Null(mainWin.FindName("ManualDownloadHeaderButton"));

                // Verify all remaining main-window radio controls exist and have accessible names
                foreach (var controlName in new[]
                {
                    "VoiceCommandsHeaderButton",
                    "RandomStationButton",
                    "RefreshDbButton",
                    "VoiceStartStopButton",
                    "VoiceLanguageComboBox",
                    "VoiceManualInputBox",
                    "VoiceExecuteTextButton",
                    "SearchFieldComboBox",
                    "CategoryFilterBox",
                    "OnlyWorkingCheckBox",
                    "CopyUrlToolbarButton",
                    "CheckStreamToolbarButton",
                    "LoadNewStationsToolbarButton",
                    "CleanupDbToolbarButton",
                    "PrevStationBarButton",
                    "PlayBarButton",
                    "PauseBarButton",
                    "StopBarButton",
                    "NextStationBarButton"
                })
                {
                    var ctrl = mainWin.FindName(controlName) as DependencyObject;
                    Assert.NotNull(ctrl);
                    Assert.True(HasAccessibleName(ctrl!),
                        $"Control {controlName} must have AutomationProperties.Name");
                }

                // Verify StationsListBox has an accessible ContextMenu with Copy URL item
                var stationsLb = (System.Windows.Controls.ListBox?)mainWin.FindName("StationsListBox");
                Assert.NotNull(stationsLb?.ContextMenu);
                var copyMenuItem = stationsLb!.ContextMenu!.Items.OfType<System.Windows.Controls.MenuItem>()
                    .FirstOrDefault(m =>
                    {
                        var cmdBinding = System.Windows.Data.BindingOperations.GetBinding(m, System.Windows.Controls.MenuItem.CommandProperty);
                        return cmdBinding?.Path?.Path == nameof(MainViewModel.CopyStationUrlCommand);
                    });
                Assert.NotNull(copyMenuItem);
                Assert.True(HasAccessibleName(copyMenuItem!));

                // Switch to Continents view, verify PrimaryFacetListBox & SecondaryFacetListBox accessible names
                vm.NavigateToSection(NavigationSection.Continents);
                vm.PrimaryFacets.Add(new FacetCount { Key = ContinentMapper.Europe, DisplayName = "Evropa", Count = 10 });
                vm.SecondaryFacets.Add(new FacetCount { Key = "Serbia", CountryCode = "RS", DisplayName = "Srbija", Count = 5 });
                mainWin.UpdateLayout();
                AuditInteractiveControls(mainWin, "MainWindow(Continents)");
                var primaryLb = (System.Windows.Controls.ListBox?)mainWin.FindName("PrimaryFacetListBox");
                var secondaryLb = (System.Windows.Controls.ListBox?)mainWin.FindName("SecondaryFacetListBox");
                Assert.NotNull(primaryLb);
                Assert.NotNull(secondaryLb);
                Assert.True(HasAccessibleName(primaryLb!));
                Assert.True(HasAccessibleName(secondaryLb!));

                // Switch to Recordings view and audit again
                vm.NavigateToSection(NavigationSection.Recordings);
                mainWin.UpdateLayout();
                AuditInteractiveControls(mainWin, "MainWindow(Recordings)");

                // Audit SettingsWindow (exact 10 tabs in fixed order including Help [9] and Keyboard Shortcuts [10])
                var settingsWin = new SettingsWindow(vm);
                settingsWin.Measure(new System.Windows.Size(960, 700));
                settingsWin.Arrange(new Rect(0, 0, 960, 700));
                settingsWin.UpdateLayout();
                AuditInteractiveControls(settingsWin, "SettingsWindow");

                var tabCtrl = settingsWin.FindName("SettingsTabControl") as TabControl;
                Assert.NotNull(tabCtrl);
                Assert.Equal(23, tabCtrl!.Items.Count);

                // Verify exact tab names, PositionInSet (1..23), SizeOfSet (23), and ZERO skipping on Right/Left navigation
                var expectedTabNames = new[]
                {
                    "TabGeneral", "TabPlayback", "TabDatabase", "TabAppearance", "TabAccessibility",
                    "TabPrivacy", "TabRecording", "TabUpdates", "TabHelp", "TabShortcuts",
                    "TabSubmitStations", "TabAdminSubmissions", "TabWhatsNew", "TabDownloadStats", "TabEqualizer", "TabImportExport", "TabMenuLayout",
                    "TabAlarmTimer", "TabNotifications", "TabCommunityAbout", "TabFavoritesCollections", "TabAudioDevicesSound", "TabPersonalization"
                };
                for (var i = 0; i < 23; i++)
                {
                    var ti = tabCtrl.Items[i] as TabItem;
                    Assert.NotNull(ti);
                    Assert.Equal(expectedTabNames[i], ti!.Name);
                    Assert.Equal(i + 1, AutomationProperties.GetPositionInSet(ti));
                    Assert.Equal(23, AutomationProperties.GetSizeOfSet(ti));
                    Assert.True(HasAccessibleName(ti), $"TabItem {ti.Name} must have AutomationProperties.Name");
                }

                // Verify navigation includes RadioNetworks plus License, What's New & Our Community at the end
                Assert.Equal(21, vm.NavigationItems.Count);
                Assert.Equal(NavigationSection.RadioNetworks, vm.NavigationItems[2].Section);
                Assert.Equal(NavigationSection.License, vm.NavigationItems[18].Section);
                Assert.Equal(NavigationSection.WhatsNew, vm.NavigationItems[19].Section);
                Assert.Equal(vm.Loc["Nav_WhatsNew"], vm.NavigationItems[19].Title);
                Assert.Equal(NavigationSection.Community, vm.NavigationItems[20].Section);
                Assert.Equal(vm.Loc["Nav_Community"], vm.NavigationItems[20].Title);

                // Walk forward 0 -> 13 without skipping any tab
                // and verify ONLY the selected TabItem is a Tab stop (prevents Shift+Tab from jumping to Tab 1)
                settingsWin.SelectAndFocusTab(0);
                Assert.Equal(0, tabCtrl.SelectedIndex);
                for (var expected = 1; expected < 23; expected++)
                {
                    var actual = settingsWin.NavigateTabByDelta(+1);
                    Assert.Equal(expected, actual);
                    Assert.Equal(expected, tabCtrl.SelectedIndex);
                    for (var k = 0; k < 23; k++)
                    {
                        var item = (TabItem)tabCtrl.Items[k];
                        Assert.Equal(k == expected, item.IsTabStop);
                    }
                }
                // Clamping at end (tab 23)
                Assert.Equal(22, settingsWin.NavigateTabByDelta(+1));

                // Walk backward 22 -> 0 without skipping any tab
                for (var expected = 21; expected >= 0; expected--)
                {
                    var actual = settingsWin.NavigateTabByDelta(-1);
                    Assert.Equal(expected, actual);
                    Assert.Equal(expected, tabCtrl.SelectedIndex);
                }
                // Clamping at start (tab 1)
                Assert.Equal(0, settingsWin.NavigateTabByDelta(-1));

                // Audit SubmitStationWindow accessibility (all inputs & buttons have accessible names)
                var submitWin = new SubmitStationWindow(loc, a11y, log);
                submitWin.Measure(new System.Windows.Size(620, 640));
                submitWin.Arrange(new System.Windows.Rect(0, 0, 620, 640));
                submitWin.UpdateLayout();
                AuditInteractiveControls(submitWin, "SubmitStationWindow");

                // Verify Tab 9 (Pomoć / Help) controls & accessible content + 2.4.0 TXT/PDF download controls
                var helpTopicsLb = settingsWin.FindName("HelpTopicsListBox") as System.Windows.Controls.ListBox;
                var helpContentBox = settingsWin.FindName("HelpContentTextBox") as System.Windows.Controls.TextBox;
                var helpFormatCombo = settingsWin.FindName("HelpDownloadFormatCombo") as System.Windows.Controls.ComboBox;
                var helpDownloadBtn = settingsWin.FindName("DownloadCompleteManualButton") as System.Windows.Controls.Button;
                Assert.NotNull(helpTopicsLb);
                Assert.NotNull(helpContentBox);
                Assert.NotNull(helpFormatCombo);
                Assert.NotNull(helpDownloadBtn);
                Assert.True(HasAccessibleName(helpFormatCombo!));
                Assert.True(HasAccessibleName(helpDownloadBtn!));
                Assert.Equal(System.Windows.Input.KeyboardNavigationMode.Once, System.Windows.Input.KeyboardNavigation.GetTabNavigation(helpTopicsLb!));
                Assert.True(helpContentBox!.IsReadOnly);
                Assert.True(helpContentBox.IsReadOnlyCaretVisible);
                Assert.True(helpContentBox.Focusable);
                Assert.True(settingsWin.ViewModel.HelpTopics.Count >= 12);
                Assert.False(string.IsNullOrWhiteSpace(settingsWin.ViewModel.CurrentHelpContent));

                // Verify Tab 10 (Tastaturne prečice / Keyboard Shortcuts) controls & accessibility
                var shortcutsLb = settingsWin.FindName("ShortcutsListBox") as System.Windows.Controls.ListBox;
                var captureBox = settingsWin.FindName("ShortcutCaptureBox") as System.Windows.Controls.TextBox;
                var changeBtn = settingsWin.FindName("ChangeShortcutButton") as System.Windows.Controls.Button;
                var resetSingleBtn = settingsWin.FindName("ResetSingleShortcutButton") as System.Windows.Controls.Button;
                var resetAllBtn = settingsWin.FindName("ResetAllShortcutsButton") as System.Windows.Controls.Button;
                Assert.NotNull(shortcutsLb);
                Assert.NotNull(captureBox);
                Assert.NotNull(changeBtn);
                Assert.NotNull(resetSingleBtn);
                Assert.NotNull(resetAllBtn);
                Assert.Equal(System.Windows.Input.KeyboardNavigationMode.Once, System.Windows.Input.KeyboardNavigation.GetTabNavigation(shortcutsLb!));
                Assert.True(HasAccessibleName(captureBox!));
                Assert.True(HasAccessibleName(changeBtn!));
                Assert.True(HasAccessibleName(resetSingleBtn!));
                Assert.True(HasAccessibleName(resetAllBtn!));

                var saveBtn = settingsWin.FindName("SaveChangesButton") as System.Windows.Controls.Button;
                Assert.NotNull(saveBtn);
                Assert.True(HasAccessibleName(saveBtn!));
                var autoUpdateBtn = settingsWin.FindName("SetAutoUpdateButton") as System.Windows.Controls.Button;
                var manualDlBtn = settingsWin.FindName("SetManualDownloadButton") as System.Windows.Controls.Button;
                Assert.NotNull(autoUpdateBtn);
                Assert.NotNull(manualDlBtn);
                Assert.True(HasAccessibleName(autoUpdateBtn!));
                Assert.True(HasAccessibleName(manualDlBtn!));

                // Verify SettingsWindow closes automatically upon successful SaveChanges without extra close button
                var settingsClosedEventFired = false;
                settingsWin.Closed += (_, _) => settingsClosedEventFired = true;
                settingsWin.ViewModel.DefaultVolume = 70;
                settingsWin.ViewModel.SaveCommand.Execute(null);
                Assert.True(settingsWin.ViewModel.SaveSucceeded);
                Assert.True(settingsClosedEventFired);

                // Audit AboutWindow, LicenseWindow, DonationWindow, UpdateWindow, and UpdateResultWindow across Latin, Cyrillic, English, Arabic (RTL), Chinese, and Japanese
                var sampleRelease = new UpdateReleaseInfo
                {
                    TagName = "v2.4.0",
                    Version = "2.4.0",
                    ReleaseName = "Dare World Radio 2.4.0",
                    ReleaseNotes = "Test release notes for accessibility audit.",
                    HtmlUrl = UpdateService.OfficialRepoUrl + "/releases/tag/v2.4.0",
                    PackageFileName = "Dare.World.Radio.2.4.0.Portable.zip",
                    PackageDownloadUrl = UpdateService.OfficialRepoUrl + "/releases/download/v2.4.0/Dare.World.Radio.2.4.0.Portable.zip",
                    PackageSizeBytes = 115_000_000,
                    ExpectedSha256 = new string('A', 64),
                    IsPortablePackage = true,
                    UpdateKind = UpdateKind.SmallUpdate,
                    DeliveryMode = UpdateDeliveryMode.PortableZip
                };

                foreach (var langCode in new[] { "sr-Latn", "sr-Cyrl", "en", "ar", "zh-CN", "ja" })
                {
                    loc.SetLanguage(langCode);
                    theme.ApplyLanguageFont(loc.CurrentFontFamilyName);
                    var expectedFlow = langCode == "ar" ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;

                    var aboutWin = new AboutWindow(loc, log, a11y);
                    aboutWin.Measure(new System.Windows.Size(720, 660));
                    aboutWin.Arrange(new Rect(0, 0, 720, 660));
                    aboutWin.UpdateLayout();
                    Assert.Equal(expectedFlow, aboutWin.FlowDirection);
                    AuditInteractiveControls(aboutWin, $"AboutWindow({langCode})");

                    var licenseWin = new LicenseWindow(loc, log);
                    licenseWin.Measure(new System.Windows.Size(740, 620));
                    licenseWin.Arrange(new Rect(0, 0, 740, 620));
                    licenseWin.UpdateLayout();
                    Assert.Equal(expectedFlow, licenseWin.FlowDirection);
                    var licenseBox = (System.Windows.Controls.TextBox?)licenseWin.FindName("LicenseTextBox");
                    Assert.NotNull(licenseBox);
                    Assert.True(licenseBox!.IsReadOnly);
                    Assert.True(licenseBox.IsReadOnlyCaretVisible);
                    Assert.True(licenseBox.Focusable);
                    Assert.Contains("dare.tadija@gmail.com", licenseBox.Text);
                    Assert.Contains(LicenseContentProvider.AppVersion, licenseBox.Text);
                    AuditInteractiveControls(licenseWin, $"LicenseWindow({langCode})");

                    var donationWin = new DonationWindow(loc, a11y, log);
                    donationWin.Measure(new System.Windows.Size(700, 620));
                    donationWin.Arrange(new Rect(0, 0, 700, 620));
                    donationWin.UpdateLayout();
                    Assert.Equal(expectedFlow, donationWin.FlowDirection);
                    var supportBox = (System.Windows.Controls.TextBox?)donationWin.FindName("SupportMessageTextBox");
                    var paypalBox = (System.Windows.Controls.TextBox?)donationWin.FindName("PayPalEmailBox");
                    Assert.NotNull(supportBox);
                    Assert.NotNull(paypalBox);
                    Assert.True(supportBox!.IsReadOnly);
                    Assert.True(supportBox.Focusable);
                    Assert.Equal("dare.tadija@gmail.com", paypalBox!.Text);
                    Assert.Equal(System.Windows.FlowDirection.LeftToRight, paypalBox.FlowDirection);
                    AuditInteractiveControls(donationWin, $"DonationWindow({langCode})");

                    var communityWin = new CommunityWindow(loc, a11y, log, _ => true);
                    communityWin.Measure(new System.Windows.Size(700, 560));
                    communityWin.Arrange(new Rect(0, 0, 700, 560));
                    communityWin.UpdateLayout();
                    Assert.Equal(expectedFlow, communityWin.FlowDirection);
                    var communityBox = (System.Windows.Controls.TextBox?)communityWin.FindName("CommunityWelcomeTextBox");
                    Assert.NotNull(communityBox);
                    Assert.True(communityBox!.IsReadOnly);
                    Assert.True(communityBox.IsReadOnlyCaretVisible);
                    Assert.True(communityBox.Focusable);
                    Assert.False(string.IsNullOrWhiteSpace(communityBox.Text));
                    AuditInteractiveControls(communityWin, $"CommunityWindow({langCode})");

                    var updateWin = new UpdateWindow(updater, sampleRelease, loc, a11y, log);
                    updateWin.Measure(new System.Windows.Size(700, 600));
                    updateWin.Arrange(new Rect(0, 0, 700, 600));
                    updateWin.UpdateLayout();
                    Assert.Equal(expectedFlow, updateWin.FlowDirection);
                    var notesBox = (System.Windows.Controls.TextBox?)updateWin.FindName("ReleaseNotesTextBox");
                    Assert.NotNull(notesBox);
                    Assert.True(notesBox!.IsReadOnly);
                    Assert.True(notesBox.IsReadOnlyCaretVisible);
                    Assert.True(notesBox.Focusable);
                    AuditInteractiveControls(updateWin, $"UpdateWindow({langCode})");

                    var resultWin = new UpdateResultWindow(loc, a11y, loc["Update_SuccessDialogMessage"], detailMessage: "2.3.0 -> 2.4.0", isError: false);
                    resultWin.Measure(new System.Windows.Size(560, 280));
                    resultWin.Arrange(new Rect(0, 0, 560, 280));
                    resultWin.UpdateLayout();
                    Assert.Equal(expectedFlow, resultWin.FlowDirection);
                    var msgBlock = (TextBlock?)resultWin.FindName("ResultMessageText");
                    var okBtn = (System.Windows.Controls.Button?)resultWin.FindName("ConfirmButton");
                    Assert.NotNull(msgBlock);
                    Assert.NotNull(okBtn);
                    Assert.Equal(loc["Update_SuccessDialogMessage"], msgBlock!.Text);
                    Assert.Equal(loc["Btn_Ok"], okBtn!.Content?.ToString());
                    Assert.True(okBtn.IsDefault);
                    Assert.True(okBtn.IsCancel);
                    AuditInteractiveControls(resultWin, $"UpdateResultWindow({langCode})");
                }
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
                    if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                }
                catch { }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
        {
            throw new Exception("WPF UI / Accessibility audit failed.", threadEx);
        }
    }

    private static bool HasAccessibleName(DependencyObject ctrl)
    {
        if (!string.IsNullOrWhiteSpace(AutomationProperties.GetName(ctrl)))
            return true;
        if (AutomationProperties.GetLabeledBy(ctrl) is not null)
            return true;
        if (System.Windows.Data.BindingOperations.GetBinding(ctrl, AutomationProperties.NameProperty) is not null)
            return true;
        if (ctrl is FrameworkElement fe && fe.Style?.Setters.OfType<Setter>().Any(s => s.Property == AutomationProperties.NameProperty) == true)
            return true;
        return false;
    }

    private static void AuditInteractiveControls(DependencyObject root, string windowName)
    {
        foreach (var child in EnumerateVisualTree(root))
        {
            if (child is System.Windows.Controls.Button btn)
            {
                var contentText = btn.Content?.ToString();
                var hasContentBinding = System.Windows.Data.BindingOperations.GetBinding(btn, ContentControl.ContentProperty) is not null;
                var hasStyleContent = btn.Style?.Setters.OfType<Setter>().Any(s => s.Property == ContentControl.ContentProperty) == true;
                Assert.True(
                    HasAccessibleName(btn) || !string.IsNullOrWhiteSpace(contentText) || hasContentBinding || hasStyleContent,
                    $"Unlabeled Button found in {windowName} (Name={btn.Name})");
            }
            else if (child is System.Windows.Controls.TextBox tb)
            {
                Assert.True(HasAccessibleName(tb),
                    $"Unlabeled TextBox found in {windowName} (Name={tb.Name})");
            }
            else if (child is System.Windows.Controls.ComboBox cb)
            {
                Assert.True(HasAccessibleName(cb),
                    $"Unlabeled ComboBox found in {windowName} (Name={cb.Name})");
            }
            else if (child is Slider sl)
            {
                Assert.True(HasAccessibleName(sl),
                    $"Unlabeled Slider found in {windowName} (Name={sl.Name})");
            }
        }
    }

    private static IEnumerable<DependencyObject> EnumerateVisualTree(DependencyObject parent)
    {
        foreach (var childObj in LogicalTreeHelper.GetChildren(parent))
        {
            if (childObj is DependencyObject child)
            {
                yield return child;
                foreach (var grandChild in EnumerateVisualTree(child))
                    yield return grandChild;
            }
        }
    }
}
