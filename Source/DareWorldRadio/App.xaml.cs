using System.Windows;
using System.Windows.Threading;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using DareWorldRadio.Views;

namespace DareWorldRadio;

public partial class App : System.Windows.Application
{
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
    private TrayIconService? _tray;
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _paths = new AppPaths();
            _log = new LogService(_paths);

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            _log.Info($"Starting Dare World Radio {LicenseContentProvider.AppVersion} (Portable={_paths.IsPortableMode}, DataDir={_paths.DataDirectory}, LibVlcDir={_paths.LibVlcDirectory ?? "auto"})");

            _settings = new SettingsService(_paths, _log);
            _loc = new LocalizationService(_paths, _log);
            _loc.SetLanguage(_settings.Current.LanguageCode);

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
            _tray = new TrayIconService(_log);
            _tray.Initialize(_loc);
            _loc.LanguageChanged += (_, _) => _tray.UpdateLanguage(_loc);

            _mainViewModel = new MainViewModel(_db, _api, _player, _recorder, _updater, _voice, _settings, _loc, _a11y, _theme, _log);

            var startMinimized = _settings.Current.StartMinimized ||
                                 e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            var mainWindow = new MainWindow(_mainViewModel, _tray, startMinimized);
            MainWindow = mainWindow;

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

    protected override void OnExit(ExitEventArgs e)
    {
        _log?.Info("Shutting down Dare World Radio...");
        try { _voice?.StopListening(); } catch { }
        try { _recorder?.StopRecordingSafelyForShutdown(); } catch { }
        try { _mainViewModel?.Dispose(); } catch { }
        try { _voice?.Dispose(); } catch { }
        try { _recorder?.Dispose(); } catch { }
        try { _player?.Dispose(); } catch { }
        try { _updater?.Dispose(); } catch { }
        try { _api?.Dispose(); } catch { }
        try { _tray?.Dispose(); } catch { }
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
