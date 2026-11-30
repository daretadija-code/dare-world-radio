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

                // Verify all 18 main navigation sections exist (including Categories, Recordings, Support, License)
                Assert.Equal(18, vm.NavigationItems.Count);

                // Instantiate MainWindow and audit UIA tree (Home + Recordings views)
                var mainWin = new MainWindow(vm, tray, startMinimized: false);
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

                // Verify new main-window controls exist and have accessible names
                foreach (var controlName in new[]
                {
                    "VoiceCommandsHeaderButton",
                    "RandomStationButton",
                    "CheckUpdatesHeaderButton",
                    "ManualDownloadHeaderButton",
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

                // Audit SettingsWindow (all 9 categories including Voice Commands, Recording & Updates)
                var settingsWin = new SettingsWindow(vm);
                settingsWin.Measure(new System.Windows.Size(820, 660));
                settingsWin.Arrange(new Rect(0, 0, 820, 660));
                settingsWin.UpdateLayout();
                AuditInteractiveControls(settingsWin, "SettingsWindow");
                var saveBtn = settingsWin.FindName("SaveChangesButton") as System.Windows.Controls.Button;
                Assert.NotNull(saveBtn);
                Assert.True(HasAccessibleName(saveBtn!));
                var manualDlBtn = settingsWin.FindName("SetManualDownloadButton") as System.Windows.Controls.Button;
                Assert.NotNull(manualDlBtn);
                Assert.True(HasAccessibleName(manualDlBtn!));

                // Verify SettingsWindow closes automatically upon successful SaveChanges without extra close button
                var settingsClosedEventFired = false;
                settingsWin.Closed += (_, _) => settingsClosedEventFired = true;
                settingsWin.ViewModel.DefaultVolume = 70;
                settingsWin.ViewModel.SaveCommand.Execute(null);
                Assert.True(settingsWin.ViewModel.SaveSucceeded);
                Assert.True(settingsClosedEventFired);

                // Audit AboutWindow, LicenseWindow, DonationWindow, and UpdateWindow in Serbian Latin and Cyrillic
                var sampleRelease = new UpdateReleaseInfo
                {
                    TagName = "v2.2.0",
                    Version = "2.2.0",
                    ReleaseName = "Dare World Radio 2.2.0",
                    ReleaseNotes = "Test release notes for accessibility audit.",
                    HtmlUrl = UpdateService.OfficialRepoUrl + "/releases/tag/v2.2.0",
                    PackageFileName = "Dare.World.Radio.Portable.zip",
                    PackageDownloadUrl = UpdateService.OfficialRepoUrl + "/releases/download/v2.2.0/Dare.World.Radio.Portable.zip",
                    PackageSizeBytes = 115_000_000,
                    ExpectedSha256 = new string('A', 64),
                    IsPortablePackage = true
                };

                foreach (var langCode in new[] { "sr-Latn", "sr-Cyrl" })
                {
                    loc.SetLanguage(langCode);

                    var aboutWin = new AboutWindow(loc, log, a11y);
                    aboutWin.Measure(new System.Windows.Size(720, 660));
                    aboutWin.Arrange(new Rect(0, 0, 720, 660));
                    aboutWin.UpdateLayout();
                    AuditInteractiveControls(aboutWin, $"AboutWindow({langCode})");

                    var licenseWin = new LicenseWindow(loc, log);
                    licenseWin.Measure(new System.Windows.Size(740, 620));
                    licenseWin.Arrange(new Rect(0, 0, 740, 620));
                    licenseWin.UpdateLayout();
                    var licenseBox = (System.Windows.Controls.TextBox?)licenseWin.FindName("LicenseTextBox");
                    Assert.NotNull(licenseBox);
                    Assert.True(licenseBox!.IsReadOnly);
                    Assert.True(licenseBox.IsReadOnlyCaretVisible);
                    Assert.True(licenseBox.Focusable);
                    Assert.Contains("dare.tadija@gmail.com", licenseBox.Text);
                    Assert.Contains("2.2.0", licenseBox.Text);
                    AuditInteractiveControls(licenseWin, $"LicenseWindow({langCode})");

                    var donationWin = new DonationWindow(loc, a11y, log);
                    donationWin.Measure(new System.Windows.Size(700, 620));
                    donationWin.Arrange(new Rect(0, 0, 700, 620));
                    donationWin.UpdateLayout();
                    var supportBox = (System.Windows.Controls.TextBox?)donationWin.FindName("SupportMessageTextBox");
                    var paypalBox = (System.Windows.Controls.TextBox?)donationWin.FindName("PayPalEmailBox");
                    Assert.NotNull(supportBox);
                    Assert.NotNull(paypalBox);
                    Assert.True(supportBox!.IsReadOnly);
                    Assert.True(supportBox.Focusable);
                    Assert.Equal("dare.tadija@gmail.com", paypalBox!.Text);
                    AuditInteractiveControls(donationWin, $"DonationWindow({langCode})");

                    var updateWin = new UpdateWindow(updater, sampleRelease, loc, a11y, log);
                    updateWin.Measure(new System.Windows.Size(700, 600));
                    updateWin.Arrange(new Rect(0, 0, 700, 600));
                    updateWin.UpdateLayout();
                    var notesBox = (System.Windows.Controls.TextBox?)updateWin.FindName("ReleaseNotesTextBox");
                    Assert.NotNull(notesBox);
                    Assert.True(notesBox!.IsReadOnly);
                    Assert.True(notesBox.IsReadOnlyCaretVisible);
                    Assert.True(notesBox.Focusable);
                    AuditInteractiveControls(updateWin, $"UpdateWindow({langCode})");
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
