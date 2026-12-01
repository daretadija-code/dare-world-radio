using System.Windows;
using System.Windows.Threading;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;

namespace DareWorldRadio;

public partial class App : System.Windows.Application
{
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
    private UpdateService? _updater;
    private VoiceCommandService? _voice;
    private NavigationStateService? _navState;
    private TrayIconService? _tray;
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _paths = new AppPaths();
            _log = new LogService(_paths);
            _settings = new SettingsService(_paths, _log);
            _loc = new LocalizationService(_paths, _log);
            if (!_settings.SettingsFileExistedOnLoad)
            {
                var detectedLang = LocalizationService.DetectSystemLanguageCode();
                _settings.Current.LanguageCode = detectedLang;
            }
            _loc.SetLanguage(_settings.Current.LanguageCode);

            var updatedFromVersion = ExtractNamedArg(e.Args, "--updated-from");
            var updatedToVersion = ExtractNamedArg(e.Args, "--updated-to");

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
            if (!TryAcquireSingleInstanceMutex(isPostUpdateRelaunch: !string.IsNullOrWhiteSpace(updatedFromVersion)))
            {
                _log.Info("Second instance detected; activating existing Dare World Radio window and exiting.");
                SignalExistingInstanceToActivate();
                Shutdown(0);
                return;
            }

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            _log.Info($"Starting Dare World Radio {LicenseContentProvider.AppVersion} (Portable={_paths.IsPortableMode}, DataDir={_paths.DataDirectory}, LibVlcDir={_paths.LibVlcDirectory ?? "auto"})");

            _theme = new ThemeService();
            _theme.ApplyTheme(_settings.Current.Theme, _settings.Current.FontSize, _settings.Current.HighContrastMode);

            _a11y = new AccessibilityService(_settings);
            _db = new DatabaseService(_paths, _log);
            _api = new RadioBrowserApiService(_log);
            _player = new RadioPlayerService(_log, _db, _settings, _paths.LibVlcDirectory);
            _recorder = new RecordingService(_paths, _settings, _log);
            _updater = new UpdateService(_paths, _log);
            _voice = new VoiceCommandService(_paths, _log);
            _voice.SetLanguage(_settings.Current.VoiceRecognitionLanguage);
            _navState = new NavigationStateService(_paths, _log);
            _tray = new TrayIconService(_log);
            _tray.Initialize(_loc);
            _loc.LanguageChanged += (_, _) =>
            {
                _tray.UpdateLanguage(_loc);
                _theme.ApplyLanguageFont(_loc.CurrentLanguageCode);
            };

            _mainViewModel = new MainViewModel(_db, _api, _player, _recorder, _updater, _voice, _settings, _loc, _a11y, _theme, _log, _navState)
            {
                UpdatedFromVersion = updatedFromVersion,
                UpdatedToVersion = updatedToVersion
            };

            var startMinimized = _settings.Current.StartMinimized ||
                                 e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            var mainWindow = new MainWindow(_mainViewModel, _tray, startMinimized);
            MainWindow = mainWindow;

            StartActivationListener(mainWindow);

            if (!startMinimized)
            {
                mainWindow.Show();
            }
            else
            {
                mainWindow.WindowState = WindowState.Minimized;
                mainWindow.Show();
            }
        }
        catch (Exception ex)
        {
            _log?.Error("Fatal error during application startup.", ex);
            System.Windows.MessageBox.Show(
                $"Dare World Radio could not start properly.\n\n{ex.Message}",
                "Dare World Radio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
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
                            Dispatcher.BeginInvoke(() => mainWindow.RestoreAndActivate());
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
        try { _activateListenerCts?.Cancel(); } catch { }
        try { _activateListenerCts?.Dispose(); } catch { }
        try { _activateEvent?.Dispose(); } catch { }
        try { _voice?.StopListening(); } catch { }
        try { _recorder?.StopRecordingSafelyForShutdown(); } catch { }
        try { _mainViewModel?.Dispose(); } catch { }
        try { _voice?.Dispose(); } catch { }
        try { _recorder?.Dispose(); } catch { }
        try { _player?.Dispose(); } catch { }
        try { _updater?.Dispose(); } catch { }
        try { _api?.Dispose(); } catch { }
        try { _tray?.Dispose(); } catch { }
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
        _mainViewModel?.ShowNotification(_loc?["Msg_SaveError"] ?? "Došlo je do neočekivane greške.", isError: true);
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
