// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version261Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version261Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V261Test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _paths = new AppPaths(_tempDir);
        _log = new LogService(_paths);
    }

    public void Dispose()
    {
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }
        catch { }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(_handler(request));
    }

    private static string BuildReleaseJson(string tagVersion)
    {
        var shaSetup = new string('A', 64);
        var shaPortable = new string('B', 64);
        var shaUpdate = new string('C', 64);
        var ver = tagVersion.TrimStart('v');

        return $$"""
        {
          "tag_name": "v{{ver}}",
          "name": "Dare World Radio {{ver}}",
          "html_url": "https://github.com/daretadija-code/dare-world-radio/releases/tag/v{{ver}}",
          "published_at": "2026-12-03T12:00:00Z",
          "body": "Dare World Radio {{ver}} release notes.\n{{shaSetup}}  Dare World Radio {{ver}} Setup.exe\n{{shaPortable}}  Dare World Radio {{ver}} Portable.zip\n{{shaUpdate}}  Dare World Radio {{ver}} Update.zip",
          "assets": [
            {
              "name": "Dare.World.Radio.{{ver}}.Setup.exe",
              "size": 180000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v{{ver}}/Dare.World.Radio.{{ver}}.Setup.exe",
              "digest": "sha256:{{shaSetup}}"
            },
            {
              "name": "Dare.World.Radio.{{ver}}.Portable.zip",
              "size": 240000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v{{ver}}/Dare.World.Radio.{{ver}}.Portable.zip",
              "digest": "sha256:{{shaPortable}}"
            },
            {
              "name": "Dare.World.Radio.{{ver}}.Update.zip",
              "size": 24000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v{{ver}}/Dare.World.Radio.{{ver}}.Update.zip",
              "digest": "sha256:{{shaUpdate}}"
            },
            {
              "name": "SHA256SUMS.txt",
              "size": 310,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v{{ver}}/SHA256SUMS.txt"
            }
          ]
        }
        """;
    }

    private MainViewModel CreateViewModel(HttpClient httpClient, out LocalizationService loc)
    {
        var settings = new SettingsService(_paths, _log);
        loc = new LocalizationService(_paths, _log);
        loc.SetLanguage("sr-Latn");
        var a11y = new AccessibilityService(settings);
        var theme = new ThemeService();
        var db = new DatabaseService(_paths, _log);
        var api = new RadioBrowserApiService(_log);
        var player = new RadioPlayerService(_log, db, settings);
        var recorder = new RecordingService(_paths, settings, _log);
        var updater = new UpdateService(_paths, _log, httpClient);
        var voice = new VoiceCommandService(_paths, _log);
        return new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, _log)
        {
            ForceSynchronousUiUpdates = true
        };
    }

    [Fact]
    public async Task StartupUpdateCheck_PromptsImmediately_WithoutArtificialDelay_And_StartsDownloadWhenUserClicksYes()
    {
        using var http = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(BuildReleaseJson("v3.8.0"), Encoding.UTF8, "application/json")
            }));

        using var vm = CreateViewModel(http, out _);

        UpdateReleaseInfo? promptedRelease = null;
        UpdateReleaseInfo? autoStartedRelease = null;
        bool autoStartFlag = false;

        vm.PromptUpdateAvailableRequested += release =>
        {
            promptedRelease = release;
            return true; // User pressed Enter on "Da"
        };
        vm.OpenUpdateDialogWithAutoStartRequested += (release, autoStart) =>
        {
            autoStartedRelease = release;
            autoStartFlag = autoStart;
            return false;
        };

        var sw = Stopwatch.StartNew();
        await vm.CheckForUpdatesStartupAsync();
        sw.Stop();

        Assert.NotNull(promptedRelease);
        Assert.Equal("3.8.0", promptedRelease!.Version);
        Assert.NotNull(autoStartedRelease);
        Assert.True(autoStartFlag);
        Assert.True(sw.ElapsedMilliseconds < 1500, $"Startup update check must not have artificial 2s delay, took {sw.ElapsedMilliseconds}ms.");
    }

    [Fact]
    public async Task StartupUpdateCheck_DecliningWithNo_DoesNotStartDownload_And_KeepsMainWindowClean()
    {
        using var http = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(BuildReleaseJson("v3.8.0"), Encoding.UTF8, "application/json")
            }));

        using var vm = CreateViewModel(http, out _);

        var promptCount = 0;
        var downloadOpened = false;

        vm.PromptUpdateAvailableRequested += _ =>
        {
            promptCount++;
            return false; // User pressed "Ne" or Escape
        };
        vm.OpenUpdateDialogWithAutoStartRequested += (_, _) =>
        {
            downloadOpened = true;
            return false;
        };

        await vm.CheckForUpdatesStartupAsync();

        Assert.Equal(1, promptCount);
        Assert.False(downloadOpened);
        Assert.False(vm.HasUpdateAvailable);
        Assert.False(vm.IsUpdateDialogOpen);
    }

    [Fact]
    public async Task StartupUpdateCheck_WhenUpToDateOrOffline_ShowsNoDialog_And_NoBlockingError()
    {
        // Case 1: Already on latest version (2.6.2)
        using (var httpUpToDate = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(BuildReleaseJson("v2.6.2"), Encoding.UTF8, "application/json")
            })))
        {
            using var vm = CreateViewModel(httpUpToDate, out _);
            var prompted = false;
            vm.PromptUpdateAvailableRequested += _ =>
            {
                prompted = true;
                return true;
            };

            await vm.CheckForUpdatesStartupAsync();

            Assert.False(prompted);
            Assert.False(vm.HasUpdateAvailable);
            Assert.False(vm.HasNotification);
        }

        // Case 2: No internet / network error
        using (var httpOffline = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new HttpRequestException("Simulated offline state"))))
        {
            using var vm = CreateViewModel(httpOffline, out _);
            var prompted = false;
            vm.PromptUpdateAvailableRequested += _ =>
            {
                prompted = true;
                return true;
            };

            await vm.CheckForUpdatesStartupAsync();

            Assert.False(prompted);
            Assert.False(vm.HasUpdateAvailable);
            Assert.False(vm.HasNotification);
        }
    }

    [Fact]
    public async Task BackwardCompatibility_AllPreviousVersions_DetectAndResolveV261ReleasePackages()
    {
        var previousVersions = new[] { "2.1.0", "2.2.0", "2.3.0", "2.4.0", "2.5.0", "2.6.0" };
        foreach (var prev in previousVersions)
        {
            Assert.True(UpdateService.IsNewerVersion(prev, "v2.6.1"), $"Version {prev} must detect v2.6.1 as newer.");
            Assert.True(UpdateService.IsNewerVersion(prev, "2.6.1"), $"Version {prev} must detect 2.6.1 as newer.");
        }
        Assert.False(UpdateService.IsNewerVersion("2.6.1", "v2.6.1"));
        Assert.False(UpdateService.IsNewerVersion("2.6.1", "2.6.0"));

        using var updater = new UpdateService(_paths, _log);
        var json = BuildReleaseJson("v2.6.1");

        // Portable mode -> Portable.zip
        var portable = await updater.ParseReleaseJsonAsync(json, isPortableMode: true, currentVersion: "2.5.0", allowSmallPatchZip: true);
        Assert.NotNull(portable);
        Assert.Equal("2.6.1", portable!.Version);
        Assert.Equal(UpdateDeliveryMode.PortableZip, portable.DeliveryMode);
        Assert.Contains("Portable.zip", portable.PackageFileName, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new string('B', 64), portable.ExpectedSha256);

        // Installed writable mode (2.3.0 - 2.6.0) -> SmallPatchZip (Update.zip)
        var smallPatch = await updater.ParseReleaseJsonAsync(json, isPortableMode: false, currentVersion: "2.6.0", allowSmallPatchZip: true);
        Assert.NotNull(smallPatch);
        Assert.Equal("2.6.1", smallPatch!.Version);
        Assert.Equal(UpdateDeliveryMode.SmallPatchZip, smallPatch.DeliveryMode);
        Assert.Contains("Update.zip", smallPatch.PackageFileName, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new string('C', 64), smallPatch.ExpectedSha256);

        // Installed legacy / read-only Program Files mode (2.1.0 - 2.6.0) -> Setup.exe
        var setup = await updater.ParseReleaseJsonAsync(json, isPortableMode: false, currentVersion: "2.5.0", allowSmallPatchZip: false);
        Assert.NotNull(setup);
        Assert.Equal("2.6.1", setup!.Version);
        Assert.Equal(UpdateDeliveryMode.SilentInstaller, setup.DeliveryMode);
        Assert.Contains("Setup.exe", setup.PackageFileName, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new string('A', 64), setup.ExpectedSha256);
    }

    [Fact]
    public void UpdatePromptWindow_AutoFocusesYesButton_SupportsTabShiftTabEnterEscape_And_ExposesNativeUiaDialogForNvdaJawsNarrator()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var uiDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V261Ui_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(uiDir);
            try
            {
                var app = System.Windows.Application.Current ?? new System.Windows.Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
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

                var paths = new AppPaths(uiDir);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                var loc = new LocalizationService(paths, log);
                var a11y = new AccessibilityService(settings);

                // Verify all 18 localizations have updated startup prompt and Yes/No strings
                foreach (var lang in LocalizationService.SupportedLanguages)
                {
                    loc.SetLanguage(lang.Code);
                    Assert.False(string.IsNullOrWhiteSpace(loc["Update_StartupPromptMessage"]), $"Missing Update_StartupPromptMessage in {lang.Code}");
                    Assert.False(string.IsNullOrWhiteSpace(loc["Btn_Yes"]), $"Missing Btn_Yes in {lang.Code}");
                    Assert.False(string.IsNullOrWhiteSpace(loc["Btn_No"]), $"Missing Btn_No in {lang.Code}");
                }

                loc.SetLanguage("sr-Latn");
                const string expectedSrPrompt = "Dostupna je nova verzija Dare World Radio. Da li želite da preuzmete i instalirate najnovije ažuriranje?";
                Assert.Equal(expectedSrPrompt, loc["Update_StartupPromptMessage"]);

                var release = new UpdateReleaseInfo
                {
                    TagName = "v2.6.1",
                    Version = "2.6.1",
                    ReleaseName = "Dare World Radio 2.6.1"
                };

                var promptWin = new UpdatePromptWindow(release, "2.6.0", loc, a11y)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000,
                    Top = -20000
                };

                try
                {
                    promptWin.Show();
                    PumpDispatcher();

                    // 1. Verify exact UIA Dialog semantics for NVDA, JAWS, and Windows Narrator
                    var peer = UIElementAutomationPeer.CreatePeerForElement(promptWin);
                    Assert.NotNull(peer);
                    Assert.True(peer!.IsDialog(), "UpdatePromptWindow must expose UIA IsDialog=true for NVDA, JAWS, and Windows Narrator.");
                    Assert.Equal(loc["Update_WindowTitle"], peer.GetName());

                    var children = peer.GetChildren();
                    Assert.NotNull(children);
                    var childNames = children!.Select(c => c.GetName()).ToList();
                    Assert.Contains(expectedSrPrompt, childNames);
                    Assert.Contains("Da", childNames);
                    Assert.Contains("Ne", childNames);
                    Assert.DoesNotContain(loc["A11y_StatusLiveRegion"], childNames);
                    Assert.DoesNotContain(loc["A11y_AlertLiveRegion"], childNames);

                    // 2. Verify automatic keyboard focus lands directly on "Da" (YesButton) without pressing Tab
                    var yesBtn = promptWin.FindName("YesButton") as System.Windows.Controls.Button;
                    var noBtn = promptWin.FindName("NoButton") as System.Windows.Controls.Button;
                    Assert.NotNull(yesBtn);
                    Assert.NotNull(noBtn);
                    Assert.Equal("Da", yesBtn!.Content?.ToString());
                    Assert.Equal("Ne", noBtn!.Content?.ToString());
                    Assert.Equal("Da", AutomationProperties.GetName(yesBtn));
                    Assert.Equal("Ne", AutomationProperties.GetName(noBtn));
                    Assert.True(yesBtn.IsDefault);
                    Assert.True(noBtn.IsCancel);
                    Assert.Equal(0, yesBtn.TabIndex);
                    Assert.Equal(1, noBtn.TabIndex);

                    Assert.Equal(yesBtn, FocusManager.GetFocusedElement(promptWin));
                    Assert.Equal(yesBtn, Keyboard.FocusedElement);
                    Assert.True(yesBtn.IsKeyboardFocused, "Keyboard focus must automatically be on 'Da' button when popup appears.");

                    // 3. Verify Tab moves focus Da -> Ne, Tab cycles Ne -> Da, and Shift+Tab moves Da -> Ne
                    yesBtn.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    PumpDispatcher();
                    Assert.Equal(noBtn, Keyboard.FocusedElement);

                    noBtn.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    PumpDispatcher();
                    Assert.Equal(yesBtn, Keyboard.FocusedElement);

                    yesBtn.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
                    PumpDispatcher();
                    Assert.Equal(noBtn, Keyboard.FocusedElement);

                    // 4. Verify Escape closes dialog with UserConfirmedUpdate = false
                    var escArgs = new System.Windows.Input.KeyEventArgs(
                        Keyboard.PrimaryDevice,
                        PresentationSource.FromVisual(promptWin)!,
                        0,
                        Key.Escape)
                    {
                        RoutedEvent = UIElement.PreviewKeyDownEvent
                    };
                    promptWin.RaiseEvent(escArgs);
                    PumpDispatcher();
                    Assert.True(escArgs.Handled);
                    Assert.False(promptWin.UserConfirmedUpdate);
                    Assert.False(promptWin.IsVisible);
                }
                finally
                {
                    if (promptWin.IsVisible) promptWin.Close();
                }

                // 5. Verify confirming "Da" sets UserConfirmedUpdate = true and closes cleanly
                var confirmWin = new UpdatePromptWindow(release, "2.6.0", loc, a11y)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000,
                    Top = -20000
                };
                try
                {
                    confirmWin.Show();
                    PumpDispatcher();
                    var yesBtn2 = confirmWin.FindName("YesButton") as System.Windows.Controls.Button;
                    Assert.NotNull(yesBtn2);
                    Assert.True(yesBtn2!.IsKeyboardFocused);
                    yesBtn2.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    PumpDispatcher();
                    Assert.True(confirmWin.UserConfirmedUpdate);
                    Assert.False(confirmWin.IsVisible);
                }
                finally
                {
                    if (confirmWin.IsVisible) confirmWin.Close();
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
                    SqliteConnection.ClearAllPools();
                    if (Directory.Exists(uiDir)) Directory.Delete(uiDir, true);
                }
                catch { }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("Version 2.6.1 UpdatePromptWindow STA UIA & Keyboard test failed.", threadEx);
    }

    private static void PumpDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new DispatcherOperationCallback(_ =>
            {
                frame.Continue = false;
                return null;
            }),
            null);
        Dispatcher.PushFrame(frame);
    }
}
