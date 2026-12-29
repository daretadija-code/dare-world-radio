// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Threading;
using DareWorldRadio.Controls;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;

namespace DareWorldRadio;

public partial class App : System.Windows.Application
{
    static App()
    {
        // Stabilizes WPF .NET 8 ItemAutomationPeer lifecycle during NVDA / UIA tree traversal
        AppContext.SetSwitch("Switch.System.Windows.Automation.Peers.ItemAutomationPeerKeepsItsItemAlive", true);
    }
    public const string SingleInstanceMutexName = @"Local\DareWorldRadio_SingleInstance_Mutex";
    public const string ActivateInstanceEventName = @"Local\DareWorldRadio_ActivateInstance_Event";

    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private EventWaitHandle? _activateEvent;
    private CancellationTokenSource? _activateListenerCts;

    private AppPaths? _paths;
    private LogService? _log;
    private SettingsService? _settings;
    private LocalizationService? _loc;
    private ThemeService? _theme;
    private AccessibilityService? _a11y;
    private DatabaseService? _db;
    private RadioBrowserApiService? _api;
    private RadioPlayerService? _player;
    private RecordingService? _recorder;
    private ScheduledRecordingService? _scheduledRecorder;
    private FavoritesCloudSyncService? _cloudSync;
    private UpdateService? _updater;
    private VoiceCommandService? _voice;
    private NavigationStateService? _navState;
    private TrayIconService? _tray;
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var updatedFromVersion = ExtractNamedArg(e.Args, "--updated-from");
        var updatedToVersion = ExtractNamedArg(e.Args, "--updated-to");
        var deepLinkArg = e.Args.FirstOrDefault(a =>
            a.StartsWith($"{StationShareService.DeepLinkScheme}://", StringComparison.OrdinalIgnoreCase));
        var isPostUpdateRelaunch = !string.IsNullOrWhiteSpace(updatedFromVersion);

        try
        {
            _paths = new AppPaths();
            _log = new LogService(_paths);
            _settings = new SettingsService(_paths, _log);
            _loc = new LocalizationService(_paths, _log);
            if (!_settings.SettingsFileExistedOnLoad)
            {
                // 3.8.7: English is the initial default language on fresh install (installer writes chosen language to settings.json)
                _settings.Current.LanguageCode = "en";
            }
            _loc.SetLanguage(_settings.Current.LanguageCode);

            // 1. Never allow launching the application while an automatic update installation is actively running
            if (WaitIfUpdateInProgress(_paths, maxWaitMs: 3000))
            {
                _log.Warn("Startup blocked: automatic update installation is still in progress.");
                System.Windows.MessageBox.Show(
                    _loc["Update_Msg_InstallInProgress"],
                    _loc["App_Title"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown(0);
                return;
            }

            // 2. Enforce strict single-instance policy (prevents two instances from running simultaneously)
            if (!TryAcquireSingleInstanceMutex(isPostUpdateRelaunch: isPostUpdateRelaunch))
            {
                if (!string.IsNullOrWhiteSpace(deepLinkArg))
                {
                    try
                    {
                        var dlFile = System.IO.Path.Combine(_paths.DataDirectory, "pending_deeplink.txt");
                        System.IO.File.WriteAllText(dlFile, deepLinkArg);
                    }
                    catch { }
                }
                _log.Info("Second instance detected; activating existing Dare World Radio window and exiting.");
                SignalExistingInstanceToActivate();
                Shutdown(0);
                return;
            }

            // Register per-user dareworldradio:// protocol handler in background so startup never blocks the UI thread on Registry I/O
            var startupLog = _log;
            _ = Task.Run(() => StationShareService.TryRegisterPerUserProtocolHandler(startupLog));

            _log.Info($"Starting Dare World Radio {LicenseContentProvider.AppVersion} (Portable={_paths.IsPortableMode}, DataDir={_paths.DataDirectory}, LibVlcDir={_paths.LibVlcDirectory ?? "auto"})");

            var startMinimized = _settings.Current.StartMinimized ||
                                 e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            // Skip visual SplashWindow when a screen reader (NVDA, JAWS, Narrator) is active:
            // prevents a two-window SplashWindow <-> MainWindow UIA focus/destroy deadlock on app launch.
            SplashWindow? splash = null;
            if (!startMinimized && _settings.Current.ShowSplashOnStartup && !AudioEqualizerIndicator.IsScreenReaderActive())
            {
                try
                {
                    splash = new SplashWindow(
                        LicenseContentProvider.AppVersion,
                        _loc["App_Author"],
                        _settings.Current.EnableVisualAnimations);
                    splash.Show();
                }
                catch { splash = null; }
            }

            _theme = new ThemeService();
            _theme.ApplyThemeById(_settings.Current.ThemeId, _settings.Current.Theme, _settings.Current.FontSize, _settings.Current.HighContrastMode);

            _a11y = new AccessibilityService(_settings);
            _db = new DatabaseService(_paths, _log);
            _api = new RadioBrowserApiService(_log);
            _player = new RadioPlayerService(_log, _db, _settings, _paths.LibVlcDirectory);
            _recorder = new RecordingService(_paths, _settings, _log, _player.StreamProxy);
            _scheduledRecorder = new ScheduledRecordingService(_paths, _recorder, _log);
            _scheduledRecorder.Start();
            _cloudSync = new FavoritesCloudSyncService(_paths, _db, _log);
            _updater = new UpdateService(_paths, _log);
            _voice = new VoiceCommandService(_paths, _log);
            _voice.SetLanguage(_settings.Current.VoiceRecognitionLanguage);
            _navState = new NavigationStateService(_paths, _log);
            _tray = new TrayIconService(_log);
            var needsEagerTray = startMinimized && _settings.Current.MinimizeBehavior == Models.MinimizeBehavior.MinimizeToTray;
            if (needsEagerTray)
            {
                _tray.Initialize(_loc);
            }
            _loc.LanguageChanged += (_, _) =>
            {
                _tray.UpdateLanguage(_loc);
                _theme.ApplyLanguageFont(_loc.CurrentLanguageCode);
            };

            _mainViewModel = new MainViewModel(_db, _api, _player, _recorder, _updater, _voice, _settings, _loc, _a11y, _theme, _log, _navState, scheduledRecorder: _scheduledRecorder, cloudSync: _cloudSync)
            {
                UpdatedFromVersion = updatedFromVersion,
                UpdatedToVersion = updatedToVersion,
                PendingDeepLinkUri = deepLinkArg
            };

            var mainWindow = new MainWindow(_mainViewModel, _tray, startMinimized);
            MainWindow = mainWindow;

            StartActivationListener(mainWindow);

            if (!startMinimized)
            {
                mainWindow.Show();
                if (splash is not null)
                {
                    var capturedSplash = splash;
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => capturedSplash.CloseGracefully());
                }
            }
            else
            {
                splash?.CloseGracefully();
                if (_settings.Current.MinimizeBehavior == Models.MinimizeBehavior.MinimizeToTray && _tray.IsAvailable)
                {
                    mainWindow.ShowActivated = false;
                    mainWindow.ShowInTaskbar = false;
                    mainWindow.WindowState = WindowState.Normal;
                    mainWindow.MinimizeToSystemTray();
                }
                else
                {
                    mainWindow.ShowActivated = false;
                    mainWindow.ShowInTaskbar = true;
                    mainWindow.WindowState = WindowState.Minimized;
                    mainWindow.Show();
                }
            }

            // Defer WinForms NotifyIcon/ContextMenuStrip creation until after MainWindow finishes initial
            // rendering and UIA stabilization (eliminates WPF + WinForms interop deadlock with NVDA on launch).
            if (!needsEagerTray)
            {
                var deferredTray = _tray;
                var deferredLoc = _loc;
                Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
                {
                    if (!Dispatcher.HasShutdownStarted && !deferredTray.IsAvailable)
                    {
                        deferredTray.Initialize(deferredLoc);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            var logPath = WriteStartupFailureDiagnostics(ex);

            // CRITICAL: During a post-update relaunch, exit immediately with non-zero code so the
            // updater supervisor detects the startup failure within its health-check window and
            // automatically rolls back to the previous working version instead of hanging on a modal dialog.
            if (isPostUpdateRelaunch)
            {
                Shutdown(-1);
                return;
            }

            var message = BuildFriendlyStartupErrorMessage(ex, logPath);
            var title = _loc?["App_Title"] ?? "Dare World Radio";
            System.Windows.MessageBox.Show(
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private string WriteStartupFailureDiagnostics(Exception ex)
    {
        try
        {
            if (_log is not null)
            {
                _log.Error("Fatal error during application startup.", ex);
                return _log.CurrentLogFilePath;
            }
        }
        catch
        {
            // Fall through to emergency temp log
        }

        var emergencyLog = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DareWorldRadio_startup_error.log");
        try
        {
            var text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [FATAL] Startup failed: {ex}\r\n";
            System.IO.File.AppendAllText(emergencyLog, text, System.Text.Encoding.UTF8);
        }
        catch
        {
            // Ignore secondary logging failure
        }
        return emergencyLog;
    }

    private string BuildFriendlyStartupErrorMessage(Exception ex, string logPath)
    {
        var rootCause = ex.InnerException is not null && !string.IsNullOrWhiteSpace(ex.InnerException.Message)
            ? $"{ex.Message} ({ex.InnerException.Message})"
            : ex.Message;

        if (_loc is not null)
        {
            var localized = _loc["Err_StartupFailed"];
            if (!string.IsNullOrWhiteSpace(localized) && !string.Equals(localized, "Err_StartupFailed", StringComparison.Ordinal))
            {
                return _loc.Format("Err_StartupFailed", rootCause, logPath);
            }
        }

        var sysLang = LocalizationService.DetectSystemLanguageCode();
        return sysLang switch
        {
            "sr-Latn" or "hr" or "bs" =>
                $"Dare World Radio nije mogao da se pokrene.\n\nVaša podešavanja i omiljene stanice su sačuvane. Pokušajte ponovo da pokrenete program ili pokrenite instalaciju (Setup.exe) ponovo.\n\nDetalj greške: {rootCause}\nDnevnik grešaka: {logPath}",
            "sr-Cyrl" =>
                $"Dare World Radio није могао да се покрене.\n\nВаша подешавања и омиљене станице су сачуване. Покушајте поново да покренете програм или поново покрените инсталацију (Setup.exe).\n\nДетаљ грешке: {rootCause}\nДневник грешака: {logPath}",
            "sl" =>
                $"Aplikacije Dare World Radio ni bilo mogoče pravilno zagnati.\n\nVaše nastavitve in priljubljene postaje so ohranjene. Poskusite program zagnati znova ali znova zaženite namestitveni program (Setup.exe).\n\nPodrobnost napake: {rootCause}\nDnevnik napak: {logPath}",
            _ =>
                $"Dare World Radio could not start properly.\n\nYour settings and favorite stations are preserved. Please restart the app or re-run Setup.exe.\n\nError detail: {rootCause}\nError log: {logPath}"
        };
    }

    private static string? ExtractNamedArg(string[] args, string argName)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals(argName, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1].Trim().Trim('"');
            }
            var prefix = argName + "=";
            if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return args[i][prefix.Length..].Trim().Trim('"');
            }
        }
        return null;
    }

    private static bool WaitIfUpdateInProgress(AppPaths paths, int maxWaitMs)
    {
        if (!UpdateService.IsUpdateInProgress(paths))
            return false;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            Thread.Sleep(250);
            if (!UpdateService.IsUpdateInProgress(paths))
                return false;
        }
        return UpdateService.IsUpdateInProgress(paths);
    }

    private bool TryAcquireSingleInstanceMutex(bool isPostUpdateRelaunch)
    {
        _singleInstanceMutex = new Mutex(false, SingleInstanceMutexName, out _);
        var waitMs = isPostUpdateRelaunch ? 3000 : 150;
        try
        {
            _ownsSingleInstanceMutex = _singleInstanceMutex.WaitOne(waitMs);
        }
        catch (AbandonedMutexException)
        {
            _ownsSingleInstanceMutex = true;
        }
        return _ownsSingleInstanceMutex;
    }

    private static void SignalExistingInstanceToActivate()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ActivateInstanceEventName, out var existingEvent))
            {
                using (existingEvent)
                {
                    existingEvent.Set();
                }
            }
        }
        catch
        {
            // Ignore signaling errors
        }
    }

    private void StartActivationListener(MainWindow mainWindow)
    {
        try
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateInstanceEventName);
            _activateListenerCts = new CancellationTokenSource();
            var ct = _activateListenerCts.Token;

            var listenerThread = new Thread(() =>
            {
                var handles = new WaitHandle[] { _activateEvent, ct.WaitHandle };
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        var signaled = WaitHandle.WaitAny(handles);
                        if (signaled == 0 && !ct.IsCancellationRequested)
                        {
                            Dispatcher.BeginInvoke(() =>
                            {
                                mainWindow.RestoreAndActivate();
                                if (_paths is not null && _mainViewModel is not null)
                                {
                                    try
                                    {
                                        var dlFile = System.IO.Path.Combine(_paths.DataDirectory, "pending_deeplink.txt");
                                        if (System.IO.File.Exists(dlFile))
                                        {
                                            var pendingUri = System.IO.File.ReadAllText(dlFile).Trim();
                                            System.IO.File.Delete(dlFile);
                                            if (!string.IsNullOrWhiteSpace(pendingUri))
                                            {
                                                _ = _mainViewModel.OpenDeepLinkAsync(pendingUri);
                                            }
                                        }
                                    }
                                    catch { }
                                }
                            });
                        }
                        else
                        {
                            break;
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            })
            {
                IsBackground = true,
                Name = "SingleInstanceActivationListener"
            };
            listenerThread.Start();
        }
        catch (Exception ex)
        {
            _log?.Warn("Could not start single-instance activation listener.", ex);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _log?.Info("Shutting down Dare World Radio...");

        // Hard safety watchdog: if any native audio/LibVLC/Whisper thread refuses to exit within 2.5 s,
        // terminate the process cleanly so DareWorldRadio.exe NEVER stays lingering in the background
        // locking DLLs during uninstall, reinstall, or update.
        var exitCode = e.ApplicationExitCode;
        var watchdog = new Thread(() =>
        {
            Thread.Sleep(2500);
            Environment.Exit(exitCode);
        })
        {
            IsBackground = true,
            Name = "ShutdownWatchdog"
        };
        watchdog.Start();

        // Hide and remove tray icon immediately so no ghost icon lingers in the notification area
        try { _tray?.Dispose(); } catch { }
        try { _activateListenerCts?.Cancel(); } catch { }
        try { _activateListenerCts?.Dispose(); } catch { }
        try { _activateEvent?.Dispose(); } catch { }
        try { _voice?.StopListening(); } catch { }
        try { _recorder?.StopRecordingSafelyForShutdown(); } catch { }
        try { _mainViewModel?.Dispose(); } catch { }
        try { _a11y?.Dispose(); } catch { }
        try { _voice?.Dispose(); } catch { }
        try { _recorder?.Dispose(); } catch { }
        try { _player?.Dispose(); } catch { }
        try { _updater?.Dispose(); } catch { }
        try { _api?.Dispose(); } catch { }
        try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
        if (_ownsSingleInstanceMutex)
        {
            try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
            _ownsSingleInstanceMutex = false;
        }
        try { _singleInstanceMutex?.Dispose(); } catch { }
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Error("Unhandled UI exception.", e.Exception);
        e.Handled = true;
        _mainViewModel?.ShowNotification(_loc?["Msg_SaveError"] ?? "An unexpected error occurred.", isError: true);
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            _log?.Error("Unhandled AppDomain exception.", ex);
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _log?.Error("Unobserved background task exception.", e.Exception);
        e.SetObserved();
    }
}
