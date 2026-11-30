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
                using var tray = new TrayIconService(log);
                using var vm = new MainViewModel(db, api, player, settings, loc, a11y, theme, log);

                // Verify all 15 main navigation sections exist (including License)
                Assert.Equal(15, vm.NavigationItems.Count);

                // Instantiate MainWindow and audit UIA tree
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

                // Audit SettingsWindow (all 6 categories)
                var settingsWin = new SettingsWindow(vm);
                settingsWin.Measure(new System.Windows.Size(780, 640));
                settingsWin.Arrange(new Rect(0, 0, 780, 640));
                settingsWin.UpdateLayout();
                AuditInteractiveControls(settingsWin, "SettingsWindow");

                // Audit AboutWindow & LicenseWindow in both Serbian Latin and Serbian Cyrillic
                foreach (var langCode in new[] { "sr-Latn", "sr-Cyrl" })
                {
                    loc.SetLanguage(langCode);

                    var aboutWin = new AboutWindow(loc, log);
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
                    AuditInteractiveControls(licenseWin, $"LicenseWindow({langCode})");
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

    private static void AuditInteractiveControls(DependencyObject root, string windowName)
    {
        foreach (var child in EnumerateVisualTree(root))
        {
            if (child is System.Windows.Controls.Button btn)
            {
                var name = AutomationProperties.GetName(btn);
                var contentText = btn.Content?.ToString();
                Assert.True(!string.IsNullOrWhiteSpace(name) || !string.IsNullOrWhiteSpace(contentText),
                    $"Unlabeled Button found in {windowName}");
            }
            else if (child is System.Windows.Controls.TextBox tb)
            {
                var name = AutomationProperties.GetName(tb);
                var labeledBy = AutomationProperties.GetLabeledBy(tb);
                Assert.True(!string.IsNullOrWhiteSpace(name) || labeledBy is not null,
                    $"Unlabeled TextBox found in {windowName} (Name={tb.Name})");
            }
            else if (child is System.Windows.Controls.ComboBox cb)
            {
                var name = AutomationProperties.GetName(cb);
                var labeledBy = AutomationProperties.GetLabeledBy(cb);
                Assert.True(!string.IsNullOrWhiteSpace(name) || labeledBy is not null,
                    $"Unlabeled ComboBox found in {windowName} (Name={cb.Name})");
            }
            else if (child is Slider sl)
            {
                var name = AutomationProperties.GetName(sl);
                Assert.True(!string.IsNullOrWhiteSpace(name),
                    $"Unlabeled Slider found in {windowName} (Name={sl.Name})");
            }
        }
    }

    private static IEnumerable<DependencyObject> EnumerateVisualTree(DependencyObject parent)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var grandChild in EnumerateVisualTree(child))
                yield return grandChild;
        }
    }
}
