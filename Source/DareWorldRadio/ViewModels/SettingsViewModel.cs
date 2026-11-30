using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.ViewModels;

public sealed partial class ShortcutBindingRow : ObservableObject
{
    public string ActionKey { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;

    [ObservableProperty]
    private string _gesture = string.Empty;
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly SettingsService _settingsService;
    private readonly DatabaseService _db;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly int _initialDefaultVolume;

    public LocalizationService Loc => _loc;
    public IReadOnlyList<LanguageOption> Languages => LocalizationService.SupportedLanguages;
    public IReadOnlyList<VoiceLanguageOption> VoiceLanguages => VoiceCommandService.SupportedVoiceLanguages;

    public ObservableCollection<OptionItem<AppTheme>> ThemeOptions { get; } = new();
    public ObservableCollection<OptionItem<CloseBehavior>> CloseBehaviorOptions { get; } = new();
    public ObservableCollection<OptionItem<AutoRefreshInterval>> RefreshIntervalOptions { get; } = new();
    public ObservableCollection<OptionItem<RecordingFormat>> RecordingFormatOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> RecordingBitrateOptions { get; } = new();
    public ObservableCollection<ShortcutBindingRow> ShortcutRows { get; } = new();

    public event EventHandler<bool>? CloseRequested;
    public event Func<string, bool>? ConfirmRequested;
    public event Func<string, string?>? BrowseFolderRequested;

    [ObservableProperty] private string _saveErrorMessage = string.Empty;
    public bool HasSaveError => !string.IsNullOrWhiteSpace(SaveErrorMessage);
    public bool SaveSucceeded { get; private set; }

    // General
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _rememberWindowBounds;
    [ObservableProperty] private LanguageOption? _selectedLanguage;

    // Playback
    [ObservableProperty] private int _defaultVolume;
    [ObservableProperty] private bool _autoConnectLastStation;
    [ObservableProperty] private bool _autoReconnect;
    [ObservableProperty] private bool _autoFallbackStream;
    [ObservableProperty] private OptionItem<CloseBehavior>? _selectedCloseBehavior;
    [ObservableProperty] private bool _showSongMetadata;

    // Database
    [ObservableProperty] private bool _autoRefreshDatabase;
    [ObservableProperty] private OptionItem<AutoRefreshInterval>? _selectedRefreshInterval;
    [ObservableProperty] private string _lastRefreshDisplay = string.Empty;
    [ObservableProperty] private bool _onlyWorkingStations;

    // Appearance
    [ObservableProperty] private OptionItem<AppTheme>? _selectedTheme;
    [ObservableProperty] private double _fontSize;
    [ObservableProperty] private bool _highContrastMode;

    // Accessibility
    [ObservableProperty] private bool _announcePlaybackChanges;
    [ObservableProperty] private bool _announceSongChanges;
    [ObservableProperty] private bool _accessibleNotificationsEnabled;

    // Voice Commands
    [ObservableProperty] private VoiceLanguageOption? _selectedVoiceLanguage;
    public string VoiceMicrophoneSummary => _main.VoiceService.HasMicrophone()
        ? _loc.Format("Voice_MicDetected", _main.VoiceService.GetDefaultMicrophoneName() ?? _loc["Voice_MicDefault"])
        : _loc["Voice_Err_NoMicrophone"];

    // Privacy
    [ObservableProperty] private bool _saveListeningHistory;

    // Recording
    [ObservableProperty] private string _recordingDirectory = string.Empty;
    [ObservableProperty] private OptionItem<RecordingFormat>? _selectedRecordingFormat;
    [ObservableProperty] private OptionItem<int>? _selectedRecordingBitrate;

    // Updates
    [ObservableProperty] private bool _checkUpdatesOnStartup;
    public string CurrentVersionDisplay => LicenseContentProvider.AppVersion;
    public string InstallModeDisplay => _main.UpdateService.IsPortableMode ? _loc["Update_Mode_Portable"] : _loc["Update_Mode_Installer"];

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        _settingsService = main.SettingsService;
        _db = main.DatabaseService;
        _loc = main.Loc;
        _a11y = main.AccessibilityService;
        _initialDefaultVolume = _settingsService.Current.DefaultVolume;

        BuildOptions();
        LoadFromSettings(_settingsService.Current.Clone());
    }

    partial void OnSaveErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasSaveError));
    }

    private void BuildOptions()
    {
        ThemeOptions.Clear();
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Light, _loc["Theme_Light"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Dark, _loc["Theme_Dark"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Blue, _loc["Theme_Blue"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Green, _loc["Theme_Green"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.HighContrast, _loc["Theme_HighContrast"]));

        CloseBehaviorOptions.Clear();
        CloseBehaviorOptions.Add(new OptionItem<CloseBehavior>(CloseBehavior.ExitApplication, _loc["Set_CloseExit"]));
        CloseBehaviorOptions.Add(new OptionItem<CloseBehavior>(CloseBehavior.MinimizeToTray, _loc["Set_CloseTray"]));

        RefreshIntervalOptions.Clear();
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Disabled, _loc["Set_IntervalDisabled"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Daily, _loc["Set_IntervalDaily"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Every3Days, _loc["Set_Interval3Days"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Weekly, _loc["Set_IntervalWeekly"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Every14Days, _loc["Set_Interval14Days"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Monthly, _loc["Set_IntervalMonthly"]));

        RecordingFormatOptions.Clear();
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Mp3, _loc["Rec_Format_Mp3"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Avi, _loc["Rec_Format_Avi"]));

        RecordingBitrateOptions.Clear();
        RecordingBitrateOptions.Add(new OptionItem<int>(128, "128 kbps"));
        RecordingBitrateOptions.Add(new OptionItem<int>(192, "192 kbps"));
        RecordingBitrateOptions.Add(new OptionItem<int>(320, _loc["Rec_Bitrate_320"]));
    }

    private void LoadFromSettings(AppSettings s)
    {
        StartWithWindows = s.StartWithWindows;
        StartMinimized = s.StartMinimized;
        RememberWindowBounds = s.RememberWindowBounds;
        SelectedLanguage = Languages.FirstOrDefault(l => l.Code.Equals(s.LanguageCode, StringComparison.OrdinalIgnoreCase)) ?? Languages[0];

        DefaultVolume = s.DefaultVolume;
        AutoConnectLastStation = s.AutoConnectLastStation;
        AutoReconnect = s.AutoReconnect;
        AutoFallbackStream = s.AutoFallbackStream;
        SelectedCloseBehavior = CloseBehaviorOptions.FirstOrDefault(o => o.Value == s.CloseBehavior) ?? CloseBehaviorOptions[0];
        ShowSongMetadata = s.ShowSongMetadata;

        AutoRefreshDatabase = s.AutoRefreshDatabase;
        SelectedRefreshInterval = RefreshIntervalOptions.FirstOrDefault(o => o.Value == s.RefreshInterval) ?? RefreshIntervalOptions[3];
        LastRefreshDisplay = s.LastDatabaseRefreshUtc.HasValue
            ? s.LastDatabaseRefreshUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")
            : _loc["Home_Never"];
        OnlyWorkingStations = s.OnlyWorkingStations;

        SelectedTheme = ThemeOptions.FirstOrDefault(o => o.Value == s.Theme) ?? ThemeOptions[1];
        FontSize = s.FontSize;
        HighContrastMode = s.HighContrastMode;

        AnnouncePlaybackChanges = s.AnnouncePlaybackChanges;
        AnnounceSongChanges = s.AnnounceSongChanges;
        AccessibleNotificationsEnabled = s.AccessibleNotificationsEnabled;

        SelectedVoiceLanguage = VoiceLanguages.FirstOrDefault(v => v.Code.Equals(s.VoiceRecognitionLanguage, StringComparison.OrdinalIgnoreCase)) ?? VoiceLanguages[0];

        SaveListeningHistory = s.SaveListeningHistory;

        RecordingDirectory = string.IsNullOrWhiteSpace(s.RecordingDirectory)
            ? _main.RecordingService.GetEffectiveRecordingsDirectory()
            : s.RecordingDirectory;
        SelectedRecordingFormat = RecordingFormatOptions.FirstOrDefault(o => o.Value == s.RecordingFormat) ?? RecordingFormatOptions[0];
        SelectedRecordingBitrate = RecordingBitrateOptions.FirstOrDefault(o => o.Value == s.RecordingBitrateKbps) ?? RecordingBitrateOptions[1];
        CheckUpdatesOnStartup = s.CheckUpdatesOnStartup;

        ShortcutRows.Clear();
        (string Key, string LabelKey)[] actions =
        [
            (ShortcutActionNames.FocusSearch, "Shortcut_FocusSearch"),
            (ShortcutActionNames.PlayPause, "Shortcut_PlayPause"),
            (ShortcutActionNames.Stop, "Shortcut_Stop"),
            (ShortcutActionNames.VolumeUp, "Shortcut_VolumeUp"),
            (ShortcutActionNames.VolumeDown, "Shortcut_VolumeDown"),
            (ShortcutActionNames.ToggleMute, "Shortcut_ToggleMute"),
            (ShortcutActionNames.NextStation, "Shortcut_NextStation"),
            (ShortcutActionNames.PreviousStation, "Shortcut_PreviousStation"),
            (ShortcutActionNames.ToggleFavorite, "Shortcut_ToggleFavorite"),
            (ShortcutActionNames.RefreshDatabase, "Shortcut_RefreshDatabase"),
            (ShortcutActionNames.OpenHistory, "Shortcut_OpenHistory"),
            (ShortcutActionNames.OpenFavorites, "Shortcut_OpenFavorites"),
            (ShortcutActionNames.ToggleRecording, "Shortcut_ToggleRecording"),
            (ShortcutActionNames.OpenRecordings, "Shortcut_OpenRecordings"),
            (ShortcutActionNames.CopyStreamUrl, "Shortcut_CopyStreamUrl"),
            (ShortcutActionNames.PlayRandomStation, "Shortcut_PlayRandomStation"),
            (ShortcutActionNames.ToggleVoiceCommands, "Shortcut_ToggleVoiceCommands"),
            (ShortcutActionNames.CheckUpdates, "Shortcut_CheckUpdates")
        ];

        var defaults = AppSettings.CreateDefaultShortcuts();
        foreach (var (key, labelKey) in actions)
        {
            var gesture = s.Shortcuts.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val)
                ? val
                : defaults[key];
            ShortcutRows.Add(new ShortcutBindingRow
            {
                ActionKey = key,
                DisplayName = _loc[labelKey],
                Gesture = gesture
            });
        }
    }

    [RelayCommand]
    private void Save()
    {
        SaveErrorMessage = string.Empty;
        SaveSucceeded = false;

        try
        {
            var recDir = RecordingDirectory?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(recDir))
            {
                if (recDir.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    throw new ArgumentException(_loc["Err_InvalidFolderPath"]);
                }
                Directory.CreateDirectory(recDir);
            }

            var updated = _settingsService.Current.Clone();

            updated.StartWithWindows = StartWithWindows;
            updated.StartMinimized = StartMinimized;
            updated.RememberWindowBounds = RememberWindowBounds;
            updated.LanguageCode = SelectedLanguage?.Code ?? "sr-Latn";

            var clampedDefaultVol = Math.Clamp(DefaultVolume, 0, 100);
            updated.DefaultVolume = clampedDefaultVol;
            if (clampedDefaultVol != _initialDefaultVolume)
            {
                updated.LastVolume = clampedDefaultVol;
            }
            updated.AutoConnectLastStation = AutoConnectLastStation;
            updated.AutoReconnect = AutoReconnect;
            updated.AutoFallbackStream = AutoFallbackStream;
            updated.CloseBehavior = SelectedCloseBehavior?.Value ?? CloseBehavior.ExitApplication;
            updated.ShowSongMetadata = ShowSongMetadata;

            updated.AutoRefreshDatabase = AutoRefreshDatabase;
            updated.RefreshInterval = SelectedRefreshInterval?.Value ?? AutoRefreshInterval.Weekly;
            updated.OnlyWorkingStations = OnlyWorkingStations;

            updated.Theme = SelectedTheme?.Value ?? AppTheme.Dark;
            updated.FontSize = Math.Clamp(FontSize, 11, 24);
            updated.HighContrastMode = HighContrastMode;

            updated.AnnouncePlaybackChanges = AnnouncePlaybackChanges;
            updated.AnnounceSongChanges = AnnounceSongChanges;
            updated.AccessibleNotificationsEnabled = AccessibleNotificationsEnabled;

            updated.VoiceRecognitionLanguage = SelectedVoiceLanguage?.Code ?? "sr-RS";

            updated.SaveListeningHistory = SaveListeningHistory;

            updated.RecordingDirectory = recDir;
            updated.RecordingFormat = SelectedRecordingFormat?.Value ?? RecordingFormat.Mp3;
            updated.RecordingBitrateKbps = SelectedRecordingBitrate?.Value ?? 192;
            updated.CheckUpdatesOnStartup = CheckUpdatesOnStartup;

            updated.Shortcuts.Clear();
            foreach (var row in ShortcutRows)
            {
                if (ShortcutParser.TryParse(row.Gesture, out _, out _))
                {
                    updated.Shortcuts[row.ActionKey] = row.Gesture.Trim();
                }
            }
            updated.EnsureValidDefaults();

            // Persist atomically to disk FIRST. If this throws, window stays open and shows an accessible error.
            _settingsService.Save(updated);
            SaveSucceeded = true;

            // Immediately close SettingsWindow so the user returns right away to MainWindow
            CloseRequested?.Invoke(this, true);

            // Apply live runtime settings safely (cannot reopen or block closing after successful save)
            try
            {
                _main.ApplyUpdatedSettings(applyDefaultVolume: clampedDefaultVol != _initialDefaultVolume);
            }
            catch (Exception applyEx)
            {
                _main.LogService.Error("Settings were saved, but an error occurred while applying live UI state.", applyEx);
            }
        }
        catch (Exception ex)
        {
            _main.LogService.Error("Failed to save settings from SettingsWindow.", ex);
            SaveSucceeded = false;
            SaveErrorMessage = _loc.Format("Err_SettingsSaveFailed", ex.Message);
            _a11y.AnnounceError(SaveErrorMessage);
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(this, false);
    }

    [RelayCommand]
    private void RestoreDefaults()
    {
        SaveErrorMessage = string.Empty;
        var defaults = new AppSettings();
        defaults.EnsureValidDefaults();
        defaults.LastDatabaseRefreshUtc = _settingsService.Current.LastDatabaseRefreshUtc;
        LoadFromSettings(defaults);
        _a11y.Announce(_loc["Msg_SettingsReset"]);
    }

    [RelayCommand]
    private async Task ManualRefreshNowAsync()
    {
        await _main.RefreshDatabaseAsync();
        LastRefreshDisplay = _settingsService.Current.LastDatabaseRefreshUtc.HasValue
            ? _settingsService.Current.LastDatabaseRefreshUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")
            : _loc["Home_Never"];
    }

    [RelayCommand]
    private async Task LoadNewStationsNowAsync()
    {
        await _main.LoadNewStationsAsync();
    }

    [RelayCommand]
    private async Task CleanupDatabaseNowAsync()
    {
        await _main.CleanupDatabaseAsync();
    }

    [RelayCommand]
    private async Task ClearCachedDatabaseAsync()
    {
        if (ConfirmRequested is not null && !ConfirmRequested(_loc["Confirm_ClearCache"]))
            return;

        await _db.ClearCachedRadioBrowserStationsAsync();
        _settingsService.Current.LastDatabaseRefreshUtc = null;
        _settingsService.Save(_settingsService.Current);
        LastRefreshDisplay = _loc["Home_Never"];
        await _main.RefreshStatsAndHomeAsync();
        _main.ShowNotification(_loc["Msg_CacheCleared"], isError: false);
        _a11y.Announce(_loc["Msg_CacheCleared"]);
    }

    [RelayCommand]
    private async Task ClearHistoryAsync()
    {
        if (ConfirmRequested is not null && !ConfirmRequested(_loc["Confirm_ClearHistory"]))
            return;

        await _db.ClearHistoryAsync();
        await _main.RefreshStatsAndHomeAsync();
        _main.ShowNotification(_loc["Msg_HistoryCleared"], isError: false);
        _a11y.Announce(_loc["Msg_HistoryCleared"]);
    }

    [RelayCommand]
    private async Task ClearAllLocalDataAsync()
    {
        if (ConfirmRequested is not null && !ConfirmRequested(_loc["Confirm_ClearAllData"]))
            return;

        await _db.ClearAllLocalDataAsync();
        _settingsService.Current.LastDatabaseRefreshUtc = null;
        _settingsService.Save(_settingsService.Current);
        LastRefreshDisplay = _loc["Home_Never"];
        await _main.RefreshStatsAndHomeAsync();
        _main.ShowNotification(_loc["Msg_LocalDataCleared"], isError: false);
        _a11y.Announce(_loc["Msg_LocalDataCleared"]);
    }

    [RelayCommand]
    private void BrowseRecordingFolder()
    {
        var chosen = BrowseFolderRequested?.Invoke(RecordingDirectory);
        if (!string.IsNullOrWhiteSpace(chosen))
        {
            RecordingDirectory = chosen;
            _a11y.Announce(_loc.Format("Rec_Msg_FolderChanged", chosen));
        }
    }

    [RelayCommand]
    private async Task CheckUpdatesNowAsync()
    {
        await _main.CheckForUpdatesManualAsync();
    }

    [RelayCommand]
    private void OpenManualDownloadPage()
    {
        _main.OpenManualDownloadPage();
    }
}
