// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.ViewModels;

public sealed partial class ShortcutBindingRow : ObservableObject
{
    public string ActionKey { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string DefaultGesture { get; init; } = string.Empty;

    [ObservableProperty]
    private string _gesture = string.Empty;

    public bool IsCustomized => !ShortcutParser.AreEqual(Gesture, DefaultGesture);

    public string AccessibleLabel => IsCustomized
        ? $"{DisplayName}: {Gesture} ({DefaultGesture})"
        : $"{DisplayName}: {Gesture}";

    partial void OnGestureChanged(string value)
    {
        OnPropertyChanged(nameof(IsCustomized));
        OnPropertyChanged(nameof(AccessibleLabel));
    }

    public override string ToString() => AccessibleLabel;
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly SettingsService _settingsService;
    private readonly DatabaseService _db;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly GitHubDownloadStatsService _downloadStatsService;
    private readonly bool _ownsDownloadStatsService;
    private readonly int _initialDefaultVolume;
    private bool _downloadStatsLoadedOnce;

    public LocalizationService Loc => _loc;
    public AccessibilityService AccessibilityService => _a11y;
    public IReadOnlyList<LanguageOption> Languages => LocalizationService.SupportedLanguages;
    public IReadOnlyList<VoiceLanguageOption> VoiceLanguages => VoiceCommandService.SupportedVoiceLanguages;

    public ObservableCollection<OptionItem<AppTheme>> ThemeOptions { get; } = new();
    public IReadOnlyList<RadioThemeDefinition> RadioThemes => RadioThemeCatalog.Themes;
    [ObservableProperty] private RadioThemeDefinition? _selectedRadioTheme;
    public string SelectedThemeCounterText => _loc.Format("Theme_SelectedCounter", SelectedRadioTheme?.Index ?? 1, RadioThemeCatalog.Themes.Count);

    private bool _syncingThemeSelection;

    partial void OnSelectedRadioThemeChanged(RadioThemeDefinition? value)
    {
        OnPropertyChanged(nameof(SelectedThemeCounterText));
        if (_syncingThemeSelection || value is null) return;
        _syncingThemeSelection = true;
        try
        {
            SelectedTheme = ThemeOptions.FirstOrDefault(o => o.Value == value.LegacyTheme) ?? SelectedTheme;
        }
        finally
        {
            _syncingThemeSelection = false;
        }
    }

    partial void OnSelectedThemeChanged(OptionItem<AppTheme>? value)
    {
        if (_syncingThemeSelection || value is null) return;
        _syncingThemeSelection = true;
        try
        {
            SelectedRadioTheme = RadioThemeCatalog.ResolveFromLegacyTheme(value.Value);
        }
        finally
        {
            _syncingThemeSelection = false;
        }
    }

    // Equalizer (dedicated Settings -> Equalizer section)
    public IReadOnlyList<EqualizerPresetDefinition> EqualizerPresetOptions => EqualizerPresets.BuiltIn;
    [ObservableProperty] private bool _equalizerEnabled;
    [ObservableProperty] private double _equalizerPreampDb;
    [ObservableProperty] private EqualizerPresetDefinition? _selectedEqualizerPreset;

    public ObservableCollection<OptionItem<CloseBehavior>> CloseBehaviorOptions { get; } = new();
    public ObservableCollection<OptionItem<MinimizeBehavior>> MinimizeBehaviorOptions { get; } = new();
    public ObservableCollection<OptionItem<MenuLayoutMode>> MenuLayoutOptions { get; } = new();
    public ObservableCollection<RadioPlayerService.AudioOutputDeviceInfo> AudioOutputDeviceOptions { get; } = new();
    public ObservableCollection<OptionItem<VolumeBoostLevel>> VolumeBoostOptions { get; } = new();
    public ObservableCollection<OptionItem<TimerEndAction>> EndActionOptions { get; } = new();
    public ObservableCollection<OptionItem<AutoRefreshInterval>> RefreshIntervalOptions { get; } = new();
    public ObservableCollection<OptionItem<RecordingFormat>> RecordingFormatOptions { get; } = new();
    public ObservableCollection<OptionItem<RecordingMode>> RecordingModeOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> RecordingBitrateOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> RecordingSegmentOptions { get; } = new();
    public ObservableCollection<OptionItem<ManualExportFormat>> ManualFormatOptions { get; } = new();
    public ObservableCollection<ShortcutBindingRow> ShortcutRows { get; } = new();
    public ObservableCollection<HelpTopicItem> HelpTopics { get; } = new();

    // 23-Category Enhancements (Categories 18-23 + Playback tuning)
    public ObservableCollection<OptionItem<string>> StartupScreenOptions { get; } = new();
    public ObservableCollection<OptionItem<FavoriteSortMode>> FavoriteSortOptions { get; } = new();
    public ObservableCollection<FavoriteCategory> FavoriteCollections { get; } = new();
    public ObservableCollection<OptionItem<int>> MaxHistoryOptions { get; } = new();
    public ObservableCollection<OptionItem<string>> RecordingFilenameTemplateOptions { get; } = new();
    public ObservableCollection<ShortcutBindingRow> FilteredShortcutRows { get; } = new();
    private List<HelpTopicItem> _allHelpTopics = [];
    [ObservableProperty] private int _playbackBufferMs = 1500;
    [ObservableProperty] private int _streamConnectTimeoutSeconds = 15;
    [ObservableProperty] private bool _fadeOutBeforeSleepTimer = true;
    [ObservableProperty] private bool _confirmBeforeRemoveFavorite = true;
    [ObservableProperty] private bool _autoSkipBrokenStation;
    [ObservableProperty] private int _maxReconnectAttempts = 4;
    [ObservableProperty] private bool _restoreLastVolumeOnStartup = true;
    [ObservableProperty] private bool _confirmBeforeExit;
    [ObservableProperty] private bool _showTechnicalBadgesInList = true;
    [ObservableProperty] private bool _enhancedFocusIndicator;
    [ObservableProperty] private bool _announceExtendedStationDetails;
    [ObservableProperty] private OptionItem<int>? _selectedMaxHistory;
    [ObservableProperty] private OptionItem<string>? _selectedRecordingFilenameTemplate;
    [ObservableProperty] private bool _notifyOnStreamError = true;
    [ObservableProperty] private int _stereoBalance;
    [ObservableProperty] private bool _rememberLastSettingsTab;
    [ObservableProperty] private int _defaultSleepTimerMinutes = 30;
    [ObservableProperty] private bool _trayNotificationsEnabled = true;
    [ObservableProperty] private bool _showSongInTrayTooltip = true;
    [ObservableProperty] private OptionItem<string>? _selectedStartupScreen;
    [ObservableProperty] private OptionItem<FavoriteSortMode>? _selectedFavoriteSortMode;
    [ObservableProperty] private FavoriteCategory? _selectedFavoriteCollection;
    [ObservableProperty] private string _newCollectionName = string.Empty;
    [ObservableProperty] private string _collectionsStatusMessage = string.Empty;
    [ObservableProperty] private string _communityActionStatusMessage = string.Empty;
    [ObservableProperty] private string _helpSearchText = string.Empty;
    [ObservableProperty] private string _shortcutSearchText = string.Empty;
    [ObservableProperty] private string _versionSearchText = string.Empty;
    public bool HasCollectionsStatus => !string.IsNullOrWhiteSpace(CollectionsStatusMessage);
    public bool HasCommunityActionStatus => !string.IsNullOrWhiteSpace(CommunityActionStatusMessage);
    public bool HasSelectedFavoriteCollection => SelectedFavoriteCollection is not null;
    public string AppAuthorDisplay => "Darko Tadić – Dare";
    public string AppRepositoryUrl => "https://github.com/daretadija-code/dare-world-radio";
    public string AndroidRepositoryUrl => "https://github.com/daretadija-code/dare-world-radio-android";
    public string LinuxRepositoryUrl => "https://github.com/daretadija-code/dare-world-radio-linux";
    public string SleepTimerStatusDisplay => _main.GetSleepTimerStatusDisplay();
    public bool IsSleepTimerActive => _main.IsSleepTimerActive;
    public string StereoBalanceDisplay => StereoBalance == 0
        ? _loc["Audio_Balance_Center"]
        : StereoBalance < 0
            ? _loc.Format("Audio_Balance_Left", Math.Abs(StereoBalance))
            : _loc.Format("Audio_Balance_Right", StereoBalance);
    public string ActiveEqualizerSummary => _loc.Format(
        "Eq_ActiveSummaryFormat",
        EqualizerEnabled ? _loc["Common_Enabled"] : _loc["Common_Disabled"],
        SelectedEqualizerPreset?.Name ?? "Normal",
        EqualizerPreampDb >= 0 ? $"+{EqualizerPreampDb:0.0} dB" : $"{EqualizerPreampDb:0.0} dB");
    public string CatalogDiagnosticsSummary => _loc.Format(
        "Db_DiagnosticsSummaryFormat",
        LicenseContentProvider.AppVersion,
        LastRefreshDisplay,
        OnlyWorkingStations ? _loc["Common_Enabled"] : _loc["Common_Disabled"],
        _settingsService.Current.RefreshInterval.ToString());
    public string AboutAppDetailedSummary => _loc.Format(
        "CommunityAbout_AppSummaryFormat",
        LicenseContentProvider.AppVersion,
        LicenseContentProvider.ReleaseDateIso,
        AppAuthorDisplay);
    public string AboutAuthorFullBio => _loc["About_Author_Bio_Full"];
    public string CommunityWelcomeText => _loc["Community_Welcome"];

    public event EventHandler<int>? NavigateToTabRequested;
    public event Func<string, string?>? SaveSettingsBackupDialogRequested;
    public event Func<string?>? OpenSettingsBackupDialogRequested;
    public event Func<string, string?>? SaveHistoryExportDialogRequested;

    // Station Submissions & Admin Review (Tabs 11 & 12 — public GitHub Issues intake, zero embedded secrets)
    private List<StationSubmissionItem> _allSubmissions = [];
    public ObservableCollection<StationSubmissionItem> FilteredSubmissions { get; } = new();
    public ObservableCollection<OptionItem<string>> SubmissionStatusFilters { get; } = new();
    public ObservableCollection<string> SubmissionCountryFilters { get; } = new();
    public ObservableCollection<OptionItem<bool>> SubmissionSortOptions { get; } = new();

    // What's New & Changed (Tab 13 — shared central Windows + Android version history)
    public ObservableCollection<VersionReleaseDisplayItem> VersionHistoryItems { get; } = new();
    [ObservableProperty] private VersionReleaseDisplayItem? _latestVersionDisplayItem;
    [ObservableProperty] private VersionPlatformFilter _versionPlatformFilter = VersionPlatformFilter.All;
    [ObservableProperty] private bool _showAllVersionHistory;
    public bool HasLatestVersionBanner => LatestVersionDisplayItem is not null;
    public string LatestVersionBannerTitle => LatestVersionDisplayItem is null
        ? _loc["Nav_WhatsNew"]
        : _loc.Format("WhatsNew_HomeBannerTitle", LatestVersionDisplayItem.Version, LatestVersionDisplayItem.ReleaseDate);
    public string LatestVersionBannerSummary => LatestVersionDisplayItem?.Summary ?? string.Empty;
    public string ToggleAllVersionHistoryButtonText => ShowAllVersionHistory
        ? _loc["WhatsNew_Btn_HideOlder"]
        : _loc.Format("WhatsNew_Btn_ViewAllChanges", VersionHistoryItems.Count);
    public bool IsVersionFilterAll => VersionPlatformFilter == VersionPlatformFilter.All;
    public bool IsVersionFilterWindows => VersionPlatformFilter == VersionPlatformFilter.Windows;
    public bool IsVersionFilterAndroid => VersionPlatformFilter == VersionPlatformFilter.Android;
    public bool IsVersionFilterLinux => VersionPlatformFilter == VersionPlatformFilter.Linux;
    public bool IsVersionFilterShared => VersionPlatformFilter == VersionPlatformFilter.Shared;

    [ObservableProperty] private StationSubmissionItem? _selectedSubmission;
    [ObservableProperty] private OptionItem<string>? _selectedSubmissionStatusFilter;
    [ObservableProperty] private string _selectedSubmissionCountryFilter = string.Empty;
    [ObservableProperty] private OptionItem<bool>? _selectedSubmissionSort;
    [ObservableProperty] private string _submissionSearchText = string.Empty;
    [ObservableProperty] private bool _isLoadingSubmissions;
    [ObservableProperty] private string _submissionsStatusMessage = string.Empty;
    [ObservableProperty] private string _submissionCheckMessage = string.Empty;
    [ObservableProperty] private int _pendingSubmissionsCount;

    public bool HasSelectedSubmission => SelectedSubmission is not null;
    public bool HasSubmissionsStatus => !string.IsNullOrWhiteSpace(SubmissionsStatusMessage);
    public bool HasSubmissionCheckMessage => !string.IsNullOrWhiteSpace(SubmissionCheckMessage);
    public string PendingSubmissionsBadge => _loc.Format("Admin_PendingCount", PendingSubmissionsCount);

    public event EventHandler? OpenSubmitStationRequested;
    public event EventHandler? OpenAdminReportsRequested;

    public event EventHandler<bool>? CloseRequested;
    public event Func<string, bool>? ConfirmRequested;
    public event Func<string, string?>? BrowseFolderRequested;
    public event Func<string, ManualExportFormat, (string? FilePath, ManualExportFormat Format)>? SaveManualDialogRequested;
    public event Func<string, string, string?>? SaveAuditReportDialogRequested;

    private StreamAuditReport? _lastStreamAuditReport;
    private CancellationTokenSource? _streamAuditCts;
    [ObservableProperty] private bool _isAuditingStreams;
    [ObservableProperty] private string _streamAuditStatusMessage = string.Empty;
    public bool HasStreamAuditStatus => !string.IsNullOrWhiteSpace(StreamAuditStatusMessage);
    public bool HasStreamAuditReport => _lastStreamAuditReport is not null;

    partial void OnStreamAuditStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasStreamAuditStatus));

    [ObservableProperty] private string _saveErrorMessage = string.Empty;
    public bool HasSaveError => !string.IsNullOrWhiteSpace(SaveErrorMessage);
    public bool SaveSucceeded { get; private set; }

    // General
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _rememberWindowBounds;
    [ObservableProperty] private bool _rememberNavigationPosition;
    [ObservableProperty] private LanguageOption? _selectedLanguage;

    // Playback
    [ObservableProperty] private int _defaultVolume;
    [ObservableProperty] private bool _autoConnectLastStation;
    [ObservableProperty] private bool _autoReconnect;
    [ObservableProperty] private bool _autoFallbackStream;
    [ObservableProperty] private OptionItem<CloseBehavior>? _selectedCloseBehavior;
    [ObservableProperty] private OptionItem<MinimizeBehavior>? _selectedMinimizeBehavior;
    [ObservableProperty] private OptionItem<MenuLayoutMode>? _selectedMenuLayout;
    [ObservableProperty] private RadioPlayerService.AudioOutputDeviceInfo? _selectedAudioOutputDevice;
    [ObservableProperty] private bool _monoOutputEnabled;
    [ObservableProperty] private OptionItem<VolumeBoostLevel>? _selectedVolumeBoost;
    [ObservableProperty] private bool _fadeOnPlayStopEnabled;
    [ObservableProperty] private bool _perStationVolumeEnabled;
    [ObservableProperty] private bool _alwaysOnTop;
    [ObservableProperty] private bool _muteOnLeftTrayClick;
    [ObservableProperty] private OptionItem<TimerEndAction>? _selectedSleepEndAction;
    [ObservableProperty] private bool _organizeRecordingsByStationFolder = true;
    [ObservableProperty] private bool _autoCreateRecordingPlaylist = true;
    [ObservableProperty] private bool _overwriteSameRecordingFile;
    [ObservableProperty] private int _recordingBufferSeconds = 30;
    [ObservableProperty] private bool _recordingWishlistEnabled;
    [ObservableProperty] private string _recordingWishlistKeywordsText = string.Empty;
    [ObservableProperty] private string _recordingExcludeKeywordsText = string.Empty;
    [ObservableProperty] private OptionItem<TimerEndAction>? _selectedScheduledEndAction;
    [ObservableProperty] private bool _showSongMetadata;
    [ObservableProperty] private bool _volumeNormalizationEnabled;

    // Database
    [ObservableProperty] private bool _autoRefreshDatabase;
    [ObservableProperty] private OptionItem<AutoRefreshInterval>? _selectedRefreshInterval;
    [ObservableProperty] private string _lastRefreshDisplay = string.Empty;
    [ObservableProperty] private bool _onlyWorkingStations;

    // Appearance
    [ObservableProperty] private OptionItem<AppTheme>? _selectedTheme;
    [ObservableProperty] private double _fontSize;
    [ObservableProperty] private bool _highContrastMode;
    [ObservableProperty] private bool _enableVisualAnimations;
    [ObservableProperty] private bool _showSplashOnStartup;
    [ObservableProperty] private bool _compactMode;

    // Accessibility & Voice Commands
    [ObservableProperty] private bool _announcePlaybackChanges;
    [ObservableProperty] private bool _announceSongChanges;
    [ObservableProperty] private bool _accessibleNotificationsEnabled;
    [ObservableProperty] private VoiceLanguageOption? _selectedVoiceLanguage;
    public string VoiceMicrophoneSummary => _main.VoiceService.HasMicrophone()
        ? _loc.Format("Voice_MicDetected", _main.VoiceService.GetDefaultMicrophoneName() ?? _loc["Voice_MicDefault"])
        : _loc["Voice_Err_NoMicrophone"];

    // Privacy
    [ObservableProperty] private bool _saveListeningHistory;

    // Recording
    [ObservableProperty] private string _recordingDirectory = string.Empty;
    [ObservableProperty] private OptionItem<RecordingFormat>? _selectedRecordingFormat;
    [ObservableProperty] private OptionItem<RecordingMode>? _selectedRecordingMode;
    [ObservableProperty] private OptionItem<int>? _selectedRecordingBitrate;
    [ObservableProperty] private OptionItem<int>? _selectedRecordingSegment;

    // Updates
    [ObservableProperty] private bool _checkUpdatesOnStartup;
    [ObservableProperty] private string _updateStatusMessage = string.Empty;
    public bool HasUpdateStatusMessage => !string.IsNullOrWhiteSpace(UpdateStatusMessage);
    public string CurrentVersionDisplay => LicenseContentProvider.AppVersion;
    public string InstallModeDisplay => _main.UpdateService.IsPortableMode ? _loc["Update_Mode_Portable"] : _loc["Update_Mode_Installer"];
    public string WindowsDirectDownloadUrl => UpdateService.OfficialLatestReleasePageUrl;
    public string AndroidDirectDownloadUrl => UpdateService.OfficialAndroidLatestReleasePageUrl;
    public string LinuxDirectDownloadUrl => UpdateService.OfficialLinuxLatestReleasePageUrl;
    public string PlatformInstallGuidesText => _loc["Update_InstallGuidesBody"];

    // Help (Tab 9)
    [ObservableProperty] private HelpTopicItem? _selectedHelpTopic;
    [ObservableProperty] private OptionItem<ManualExportFormat>? _selectedManualFormat;
    [ObservableProperty] private string _manualExportStatusMessage = string.Empty;
    public bool HasManualExportStatus => !string.IsNullOrWhiteSpace(ManualExportStatusMessage);
    public string CurrentHelpTitle => SelectedHelpTopic?.Title ?? _loc["Help_Topic_Complete"];
    public string CurrentHelpContent => SelectedHelpTopic?.Content ?? string.Empty;

    // Keyboard Shortcuts (Tab 10)
    [ObservableProperty] private ShortcutBindingRow? _selectedShortcutRow;
    [ObservableProperty] private bool _isCapturingShortcut;
    [ObservableProperty] private string _shortcutCapturePrompt = string.Empty;
    [ObservableProperty] private string _shortcutFeedbackMessage = string.Empty;
    [ObservableProperty] private bool _isShortcutFeedbackWarning;
    public bool HasShortcutFeedback => !string.IsNullOrWhiteSpace(ShortcutFeedbackMessage);
    public bool HasSelectedShortcut => SelectedShortcutRow is not null;

    public string SelectedShortcutSummary => SelectedShortcutRow is null
        ? _loc["Shortcut_SelectPrompt"]
        : _loc.Format("Shortcut_SelectedSummary", SelectedShortcutRow.DisplayName, SelectedShortcutRow.Gesture, SelectedShortcutRow.DefaultGesture);

    // Download & Update Statistics (Tab 14 — GitHub Releases across Windows + Android + Linux, cached locally)
    public ObservableCollection<ReleaseDownloadInfo> StatsWindowsReleases { get; } = new();
    public ObservableCollection<ReleaseDownloadInfo> StatsAndroidReleases { get; } = new();
    public ObservableCollection<ReleaseDownloadInfo> StatsLinuxReleases { get; } = new();
    public ObservableCollection<ReleaseDownloadInfo> StatsAllReleasesHistory { get; } = new();
    public ObservableCollection<VersionPlatformComparisonRow> StatsVersionComparisons { get; } = new();
    [ObservableProperty] private DownloadStatisticsSnapshot? _downloadStatsSnapshot;
    [ObservableProperty] private bool _isLoadingDownloadStats;
    [ObservableProperty] private string _downloadStatsStatusMessage = string.Empty;
    public bool HasDownloadStatsStatus => !string.IsNullOrWhiteSpace(DownloadStatsStatusMessage);
    public bool HasDownloadStatsData => DownloadStatsSnapshot is not null;

    public string StatsTotalWindowsDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.TotalWindowsDownloads:N0}";
    public string StatsTotalAndroidDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.TotalAndroidDownloads:N0}";
    public string StatsTotalLinuxDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.TotalLinuxDownloads:N0}";
    public string StatsTotalCombinedDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.TotalCombinedDownloads:N0}";
    public string StatsWinSetupDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.WindowsSetupDownloads:N0}";
    public string StatsWinPortableDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.WindowsPortableDownloads:N0}";
    public string StatsWinUpdateZipDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.WindowsUpdateZipDownloads:N0}";
    public string StatsWinLatestDisplay => DownloadStatsSnapshot is null
        ? "—"
        : $"{DownloadStatsSnapshot.LatestWindowsVersion} ({DownloadStatsSnapshot.LatestWindowsDate}): {DownloadStatsSnapshot.LatestWindowsDownloads:N0}";
    public string StatsAndroidApkDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.AndroidApkDownloads:N0}";
    public string StatsAndroidLatestDisplay => DownloadStatsSnapshot is null
        ? "—"
        : $"{DownloadStatsSnapshot.LatestAndroidVersion} ({DownloadStatsSnapshot.LatestAndroidDate}): {DownloadStatsSnapshot.LatestAndroidDownloads:N0}";
    public string StatsLinuxDebDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.LinuxDebDownloads:N0}";
    public string StatsLinuxAppImageDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.LinuxAppImageDownloads:N0}";
    public string StatsLinuxPortableDisplay => DownloadStatsSnapshot is null ? "—" : $"{DownloadStatsSnapshot.LinuxPortableDownloads:N0}";
    public string StatsLinuxLatestDisplay => DownloadStatsSnapshot is null
        ? "—"
        : $"{DownloadStatsSnapshot.LatestLinuxVersion} ({DownloadStatsSnapshot.LatestLinuxDate}): {DownloadStatsSnapshot.LatestLinuxDownloads:N0}";
    public string StatsWinUpdatesDisplay => DownloadStatsSnapshot is null
        ? "—"
        : _loc.Format("Stats_UpdatesWindowsDetail", DownloadStatsSnapshot.WindowsUpdateZipDownloads, DownloadStatsSnapshot.WindowsUpdateReleasesDownloads);
    public string StatsAndroidUpdatesDisplay => DownloadStatsSnapshot is null
        ? "—"
        : _loc.Format("Stats_UpdatesAndroidDetail", DownloadStatsSnapshot.AndroidUpdateReleasesDownloads);
    public string StatsLinuxUpdatesDisplay => DownloadStatsSnapshot is null
        ? "—"
        : _loc.Format("Stats_UpdatesLinuxDetail", DownloadStatsSnapshot.LinuxUpdateReleasesDownloads);
    public string StatsLastRefreshedDisplay => DownloadStatsSnapshot is null
        ? _loc["Stats_NeverRefreshed"]
        : DownloadStatsSnapshot.FetchedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");

    public SettingsViewModel(MainViewModel main, GitHubDownloadStatsService? downloadStatsService = null)
    {
        _main = main;
        _settingsService = main.SettingsService;
        _db = main.DatabaseService;
        _loc = main.Loc;
        _a11y = main.AccessibilityService;
        _downloadStatsService = downloadStatsService ?? new GitHubDownloadStatsService(new AppPaths(), main.LogService);
        _ownsDownloadStatsService = downloadStatsService is null;
        _initialDefaultVolume = _settingsService.Current.DefaultVolume;

        BuildOptions();
        BuildSubmissionFilterOptions();
        LoadFromSettings(_settingsService.Current.Clone());
        RefreshHelpTopics();
        RebuildVersionHistory();
        ApplyCachedDownloadStatsPreview();
    }

    private void BuildSubmissionFilterOptions()
    {
        SubmissionStatusFilters.Clear();
        SubmissionStatusFilters.Add(new OptionItem<string>("all", _loc["Filter_All"]));
        SubmissionStatusFilters.Add(new OptionItem<string>("pending", _loc["Sub_Cat_Pending"]));
        SubmissionStatusFilters.Add(new OptionItem<string>("reviewing", _loc["Sub_Cat_Reviewing"]));
        SubmissionStatusFilters.Add(new OptionItem<string>("approved", _loc["Sub_Cat_Approved"]));
        SubmissionStatusFilters.Add(new OptionItem<string>("rejected", _loc["Sub_Cat_Rejected"]));
        SelectedSubmissionStatusFilter = SubmissionStatusFilters[0];

        SubmissionSortOptions.Clear();
        SubmissionSortOptions.Add(new OptionItem<bool>(true, _loc["Sub_Sort_Newest"]));
        SubmissionSortOptions.Add(new OptionItem<bool>(false, _loc["Sub_Sort_Oldest"]));
        SelectedSubmissionSort = SubmissionSortOptions[0];

        SubmissionCountryFilters.Clear();
        SubmissionCountryFilters.Add(_loc["Filter_All"]);
        SelectedSubmissionCountryFilter = _loc["Filter_All"];
    }

    partial void OnSelectedSubmissionChanged(StationSubmissionItem? value)
    {
        OnPropertyChanged(nameof(HasSelectedSubmission));
        SubmissionCheckMessage = string.Empty;
        OnPropertyChanged(nameof(HasSubmissionCheckMessage));
    }

    partial void OnSubmissionsStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasSubmissionsStatus));
    partial void OnSubmissionCheckMessageChanged(string value) => OnPropertyChanged(nameof(HasSubmissionCheckMessage));
    partial void OnPendingSubmissionsCountChanged(int value) => OnPropertyChanged(nameof(PendingSubmissionsBadge));
    partial void OnSelectedSubmissionStatusFilterChanged(OptionItem<string>? value) => ApplySubmissionsFilter();
    partial void OnSelectedSubmissionCountryFilterChanged(string value) => ApplySubmissionsFilter();
    partial void OnSelectedSubmissionSortChanged(OptionItem<bool>? value) => ApplySubmissionsFilter();
    partial void OnSubmissionSearchTextChanged(string value) => ApplySubmissionsFilter();

    partial void OnSaveErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasSaveError));
    }

    partial void OnUpdateStatusMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasUpdateStatusMessage));
    }

    partial void OnSelectedHelpTopicChanged(HelpTopicItem? value)
    {
        OnPropertyChanged(nameof(CurrentHelpTitle));
        OnPropertyChanged(nameof(CurrentHelpContent));
    }

    partial void OnManualExportStatusMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasManualExportStatus));
    }

    partial void OnSelectedShortcutRowChanged(ShortcutBindingRow? value)
    {
        IsCapturingShortcut = false;
        ShortcutCapturePrompt = value?.Gesture ?? string.Empty;
        OnPropertyChanged(nameof(HasSelectedShortcut));
        OnPropertyChanged(nameof(SelectedShortcutSummary));
    }

    partial void OnShortcutFeedbackMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasShortcutFeedback));
    }

    private void BuildOptions()
    {
        ThemeOptions.Clear();
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.System, _loc["Theme_System"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Light, _loc["Theme_Light"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Dark, _loc["Theme_Dark"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Blue, _loc["Theme_Blue"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.Green, _loc["Theme_Green"]));
        ThemeOptions.Add(new OptionItem<AppTheme>(AppTheme.HighContrast, _loc["Theme_HighContrast"]));

        CloseBehaviorOptions.Clear();
        CloseBehaviorOptions.Add(new OptionItem<CloseBehavior>(CloseBehavior.ExitApplication, _loc["Set_CloseExit"]));
        CloseBehaviorOptions.Add(new OptionItem<CloseBehavior>(CloseBehavior.MinimizeToTray, _loc["Set_CloseTray"]));
        CloseBehaviorOptions.Add(new OptionItem<CloseBehavior>(CloseBehavior.AskEveryTime, _loc["Set_CloseAsk"]));

        MinimizeBehaviorOptions.Clear();
        MinimizeBehaviorOptions.Add(new OptionItem<MinimizeBehavior>(MinimizeBehavior.MinimizeToTaskbar, _loc["Set_MinimizeTaskbar"]));
        MinimizeBehaviorOptions.Add(new OptionItem<MinimizeBehavior>(MinimizeBehavior.MinimizeToTray, _loc["Set_MinimizeTray"]));

        MenuLayoutOptions.Clear();
        MenuLayoutOptions.Add(new OptionItem<MenuLayoutMode>(MenuLayoutMode.ClassicMenu, _loc["MenuLayout_Classic"]));
        MenuLayoutOptions.Add(new OptionItem<MenuLayoutMode>(MenuLayoutMode.LegacySidebar, _loc["MenuLayout_Legacy"]));

        AudioOutputDeviceOptions.Clear();
        foreach (var dev in _main.PlayerService.GetAvailableAudioOutputDevices())
        {
            AudioOutputDeviceOptions.Add(dev);
        }

        VolumeBoostOptions.Clear();
        VolumeBoostOptions.Add(new OptionItem<VolumeBoostLevel>(VolumeBoostLevel.Off, _loc["Set_VolumeBoost_Off"]));
        VolumeBoostOptions.Add(new OptionItem<VolumeBoostLevel>(VolumeBoostLevel.Low, _loc["Set_VolumeBoost_Low"]));
        VolumeBoostOptions.Add(new OptionItem<VolumeBoostLevel>(VolumeBoostLevel.Medium, _loc["Set_VolumeBoost_Medium"]));
        VolumeBoostOptions.Add(new OptionItem<VolumeBoostLevel>(VolumeBoostLevel.High, _loc["Set_VolumeBoost_High"]));

        EndActionOptions.Clear();
        EndActionOptions.Add(new OptionItem<TimerEndAction>(TimerEndAction.StopPlayback, _loc["EndAction_StopPlayback"]));
        EndActionOptions.Add(new OptionItem<TimerEndAction>(TimerEndAction.StopRecording, _loc["EndAction_StopRecording"]));
        EndActionOptions.Add(new OptionItem<TimerEndAction>(TimerEndAction.ExitApplication, _loc["EndAction_ExitApp"]));
        EndActionOptions.Add(new OptionItem<TimerEndAction>(TimerEndAction.SleepComputer, _loc["EndAction_SleepPc"]));
        EndActionOptions.Add(new OptionItem<TimerEndAction>(TimerEndAction.ShutdownComputer, _loc["EndAction_ShutdownPc"]));

        RefreshIntervalOptions.Clear();
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Disabled, _loc["Set_IntervalDisabled"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Daily, _loc["Set_IntervalDaily"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Every3Days, _loc["Set_Interval3Days"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Weekly, _loc["Set_IntervalWeekly"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Every14Days, _loc["Set_Interval14Days"]));
        RefreshIntervalOptions.Add(new OptionItem<AutoRefreshInterval>(AutoRefreshInterval.Monthly, _loc["Set_IntervalMonthly"]));

        RecordingFormatOptions.Clear();
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Mp3, _loc["Rec_Format_Mp3"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Aac, _loc["Rec_Format_Aac"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Ogg, _loc["Rec_Format_Ogg"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Opus, _loc["Rec_Format_Opus"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Flac, _loc["Rec_Format_Flac"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Wav, _loc["Rec_Format_Wav"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Original, _loc["Rec_Format_Original"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Avi, _loc["Rec_Format_Avi"]));

        RecordingModeOptions.Clear();
        RecordingModeOptions.Add(new OptionItem<RecordingMode>(RecordingMode.SingleFile, _loc["Rec_Mode_SingleFile"]));
        RecordingModeOptions.Add(new OptionItem<RecordingMode>(RecordingMode.SplitByTrack, _loc["Rec_Mode_SplitByTrack"]));
        RecordingModeOptions.Add(new OptionItem<RecordingMode>(RecordingMode.SingleSong, _loc["Rec_Mode_SingleSong"]));

        RecordingBitrateOptions.Clear();
        RecordingBitrateOptions.Add(new OptionItem<int>(128, "128 kbps"));
        RecordingBitrateOptions.Add(new OptionItem<int>(192, "192 kbps"));
        RecordingBitrateOptions.Add(new OptionItem<int>(320, _loc["Rec_Bitrate_320"]));

        RecordingSegmentOptions.Clear();
        RecordingSegmentOptions.Add(new OptionItem<int>(0, _loc["Rec_Segment_Off"]));
        RecordingSegmentOptions.Add(new OptionItem<int>(30, _loc.Format("Rec_Segment_Minutes", 30)));
        RecordingSegmentOptions.Add(new OptionItem<int>(60, _loc.Format("Rec_Segment_Minutes", 60)));
        RecordingSegmentOptions.Add(new OptionItem<int>(120, _loc.Format("Rec_Segment_Minutes", 120)));

        ManualFormatOptions.Clear();
        ManualFormatOptions.Add(new OptionItem<ManualExportFormat>(ManualExportFormat.Pdf, _loc["Help_Format_Pdf"]));
        ManualFormatOptions.Add(new OptionItem<ManualExportFormat>(ManualExportFormat.Txt, _loc["Help_Format_Txt"]));
        SelectedManualFormat = ManualFormatOptions[0];

        StartupScreenOptions.Clear();
        StartupScreenOptions.Add(new OptionItem<string>("Home", _loc["Nav_Home"]));
        StartupScreenOptions.Add(new OptionItem<string>("Favorites", _loc["Nav_Favorites"]));
        StartupScreenOptions.Add(new OptionItem<string>("History", _loc["Nav_History"]));
        StartupScreenOptions.Add(new OptionItem<string>("Search", _loc["Nav_Search"]));
        StartupScreenOptions.Add(new OptionItem<string>("Serbia", _loc["Nav_Serbia"]));
        StartupScreenOptions.Add(new OptionItem<string>("ExYu", _loc["Nav_ExYu"]));
        StartupScreenOptions.Add(new OptionItem<string>("RadioNetworks", _loc["Nav_RadioNetworks"]));

        FavoriteSortOptions.Clear();
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.AddedNewestFirst, _loc["Fav_Sort_Newest"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.AddedOldestFirst, _loc["Fav_Sort_Oldest"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.NameAsc, _loc["Fav_Sort_NameAsc"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.NameDesc, _loc["Fav_Sort_NameDesc"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.Manual, _loc["Fav_Sort_Manual"]));

        MaxHistoryOptions.Clear();
        MaxHistoryOptions.Add(new OptionItem<int>(50, _loc.Format("Privacy_HistoryLimit_Items", 50)));
        MaxHistoryOptions.Add(new OptionItem<int>(100, _loc.Format("Privacy_HistoryLimit_Items", 100)));
        MaxHistoryOptions.Add(new OptionItem<int>(250, _loc.Format("Privacy_HistoryLimit_Items", 250)));
        MaxHistoryOptions.Add(new OptionItem<int>(500, _loc.Format("Privacy_HistoryLimit_Items", 500)));
        MaxHistoryOptions.Add(new OptionItem<int>(0, _loc["Privacy_HistoryLimit_Unlimited"]));

        RecordingFilenameTemplateOptions.Clear();
        RecordingFilenameTemplateOptions.Add(new OptionItem<string>("Station_Date_Time", _loc["Rec_Template_StationDateTime"]));
        RecordingFilenameTemplateOptions.Add(new OptionItem<string>("Station_Track", _loc["Rec_Template_StationTrack"]));
        RecordingFilenameTemplateOptions.Add(new OptionItem<string>("Date_Station_Track", _loc["Rec_Template_DateStationTrack"]));

        InitializeV464OptionLists();
    }

    private void LoadFromSettings(AppSettings s)
    {
        StartWithWindows = s.StartWithWindows;
        StartMinimized = s.StartMinimized;
        RememberWindowBounds = s.RememberWindowBounds;
        RememberNavigationPosition = s.RememberNavigationPosition;
        SelectedLanguage = Languages.FirstOrDefault(l => l.Code.Equals(s.LanguageCode, StringComparison.OrdinalIgnoreCase)) ?? Languages[0];

        DefaultVolume = s.DefaultVolume;
        AutoConnectLastStation = s.AutoConnectLastStation;
        AutoReconnect = s.AutoReconnect;
        AutoFallbackStream = s.AutoFallbackStream;
        SelectedCloseBehavior = CloseBehaviorOptions.FirstOrDefault(o => o.Value == s.CloseBehavior) ?? CloseBehaviorOptions[0];
        SelectedMinimizeBehavior = MinimizeBehaviorOptions.FirstOrDefault(o => o.Value == s.MinimizeBehavior) ?? MinimizeBehaviorOptions[0];
        SelectedMenuLayout = MenuLayoutOptions.FirstOrDefault(o => o.Value == s.MenuLayoutMode) ?? MenuLayoutOptions[0];
        SelectedAudioOutputDevice = AudioOutputDeviceOptions.FirstOrDefault(d => d.DeviceId.Equals(s.SelectedAudioDeviceId, StringComparison.OrdinalIgnoreCase)) ?? AudioOutputDeviceOptions.FirstOrDefault();
        MonoOutputEnabled = s.MonoOutputEnabled;
        SelectedVolumeBoost = VolumeBoostOptions.FirstOrDefault(o => o.Value == s.VolumeBoost) ?? VolumeBoostOptions[0];
        FadeOnPlayStopEnabled = s.FadeOnPlayStopEnabled;
        PerStationVolumeEnabled = s.PerStationVolumeEnabled;
        AlwaysOnTop = s.AlwaysOnTop;
        MuteOnLeftTrayClick = s.MuteOnLeftTrayClick;
        SelectedSleepEndAction = EndActionOptions.FirstOrDefault(o => o.Value == s.SleepTimerEndAction) ?? EndActionOptions[0];
        OrganizeRecordingsByStationFolder = s.OrganizeRecordingsByStationFolder;
        AutoCreateRecordingPlaylist = s.AutoCreateRecordingPlaylist;
        OverwriteSameRecordingFile = s.OverwriteSameRecordingFile;
        RecordingBufferSeconds = s.RecordingBufferSeconds;
        RecordingWishlistEnabled = s.RecordingWishlistEnabled;
        RecordingWishlistKeywordsText = RecordingAutomationService.FormatKeywordList(s.RecordingWishlistKeywords);
        RecordingExcludeKeywordsText = RecordingAutomationService.FormatKeywordList(s.RecordingExcludeKeywords);
        SelectedScheduledEndAction = EndActionOptions.FirstOrDefault(o => o.Value == s.ScheduledRecordingEndAction) ?? EndActionOptions[1];
        ShowSongMetadata = s.ShowSongMetadata;
        VolumeNormalizationEnabled = s.VolumeNormalizationEnabled;

        AutoRefreshDatabase = s.AutoRefreshDatabase;
        SelectedRefreshInterval = RefreshIntervalOptions.FirstOrDefault(o => o.Value == s.RefreshInterval) ?? RefreshIntervalOptions[3];
        LastRefreshDisplay = s.LastDatabaseRefreshUtc.HasValue
            ? s.LastDatabaseRefreshUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")
            : _loc["Home_Never"];
        OnlyWorkingStations = s.OnlyWorkingStations;

        SelectedTheme = ThemeOptions.FirstOrDefault(o => o.Value == s.Theme) ?? ThemeOptions[2];
        SelectedRadioTheme = RadioThemeCatalog.ResolveById(s.ThemeId, s.Theme);
        OnPropertyChanged(nameof(SelectedThemeCounterText));
        FontSize = s.FontSize;
        HighContrastMode = s.HighContrastMode;
        EnableVisualAnimations = s.EnableVisualAnimations;

        var eq = s.Equalizer ?? new EqualizerSettings();
        eq.EnsureValidDefaults();
        EqualizerEnabled = eq.Enabled;
        EqualizerPreampDb = eq.PreampDb;
        SelectedEqualizerPreset = EqualizerPresets.BuiltIn.FirstOrDefault(p => p.Name.Equals(eq.ActivePresetName, StringComparison.OrdinalIgnoreCase))
                                  ?? EqualizerPresets.BuiltIn[0];
        ShowSplashOnStartup = s.ShowSplashOnStartup;
        CompactMode = s.CompactMode;

        AnnouncePlaybackChanges = s.AnnouncePlaybackChanges;
        AnnounceSongChanges = s.AnnounceSongChanges;
        AccessibleNotificationsEnabled = s.AccessibleNotificationsEnabled;

        SelectedVoiceLanguage = VoiceLanguages.FirstOrDefault(v => v.Code.Equals(s.VoiceRecognitionLanguage, StringComparison.OrdinalIgnoreCase)) ?? VoiceLanguages[0];

        SaveListeningHistory = s.SaveListeningHistory;

        RecordingDirectory = string.IsNullOrWhiteSpace(s.RecordingDirectory)
            ? _main.RecordingService.GetEffectiveRecordingsDirectory()
            : s.RecordingDirectory;
        SelectedRecordingFormat = RecordingFormatOptions.FirstOrDefault(o => o.Value == s.RecordingFormat) ?? RecordingFormatOptions[0];
        SelectedRecordingMode = RecordingModeOptions.FirstOrDefault(o => o.Value == s.RecordingMode) ?? RecordingModeOptions[0];
        SelectedRecordingBitrate = RecordingBitrateOptions.FirstOrDefault(o => o.Value == s.RecordingBitrateKbps) ?? RecordingBitrateOptions[1];
        SelectedRecordingSegment = RecordingSegmentOptions.FirstOrDefault(o => o.Value == s.RecordingSegmentMinutes) ?? RecordingSegmentOptions[0];
        CheckUpdatesOnStartup = s.CheckUpdatesOnStartup;

        PlaybackBufferMs = s.PlaybackBufferMs;
        StreamConnectTimeoutSeconds = s.StreamConnectTimeoutSeconds;
        FadeOutBeforeSleepTimer = s.FadeOutBeforeSleepTimer;
        ConfirmBeforeRemoveFavorite = s.ConfirmBeforeRemoveFavorite;
        AutoSkipBrokenStation = s.AutoSkipBrokenStation;
        MaxReconnectAttempts = s.MaxReconnectAttempts;
        RestoreLastVolumeOnStartup = s.RestoreLastVolumeOnStartup;
        ConfirmBeforeExit = s.ConfirmBeforeExit;
        ShowTechnicalBadgesInList = s.ShowTechnicalBadgesInList;
        EnhancedFocusIndicator = s.EnhancedFocusIndicator;
        AnnounceExtendedStationDetails = s.AnnounceExtendedStationDetails;
        SelectedMaxHistory = MaxHistoryOptions.FirstOrDefault(o => o.Value == s.MaxHistoryItems) ?? MaxHistoryOptions[2];
        SelectedRecordingFilenameTemplate = RecordingFilenameTemplateOptions.FirstOrDefault(o => o.Value.Equals(s.RecordingFilenameTemplate, StringComparison.OrdinalIgnoreCase)) ?? RecordingFilenameTemplateOptions[0];
        NotifyOnStreamError = s.NotifyOnStreamError;
        StereoBalance = s.StereoBalance;
        RememberLastSettingsTab = s.RememberLastSettingsTab;
        DefaultSleepTimerMinutes = s.DefaultSleepTimerMinutes;
        TrayNotificationsEnabled = s.TrayNotificationsEnabled;
        ShowSongInTrayTooltip = s.ShowSongInTrayTooltip;
        SelectedStartupScreen = StartupScreenOptions.FirstOrDefault(o => o.Value.Equals(s.StartupScreen, StringComparison.OrdinalIgnoreCase)) ?? StartupScreenOptions.FirstOrDefault();
        SelectedFavoriteSortMode = FavoriteSortOptions.FirstOrDefault(o => o.Value == s.FavoriteSortMode) ?? FavoriteSortOptions.FirstOrDefault();
        LoadV464FromSettings(s);
        _ = RefreshFavoriteCollectionsAsync();

        LoadShortcutRows(s.Shortcuts);
        OnPropertyChanged(nameof(SleepTimerStatusDisplay));
        OnPropertyChanged(nameof(IsSleepTimerActive));
        OnPropertyChanged(nameof(StereoBalanceDisplay));
        OnPropertyChanged(nameof(ActiveEqualizerSummary));
        OnPropertyChanged(nameof(CatalogDiagnosticsSummary));
        OnPropertyChanged(nameof(AboutAppDetailedSummary));
        OnPropertyChanged(nameof(AboutAuthorFullBio));
        OnPropertyChanged(nameof(CommunityWelcomeText));
    }

    private void LoadShortcutRows(IReadOnlyDictionary<string, string> sourceShortcuts)
    {
        var previousSelectedKey = SelectedShortcutRow?.ActionKey;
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
            (ShortcutActionNames.CheckUpdates, "Shortcut_CheckUpdates"),
            (ShortcutActionNames.QuickPlayStop, "Shortcut_QuickPlayStop"),
            (ShortcutActionNames.QuickRecord, "Shortcut_QuickRecord"),
            (ShortcutActionNames.RecordSingleSong, "Shortcut_RecordSingleSong"),
            (ShortcutActionNames.QuickAddFavorite, "Shortcut_QuickAddFavorite"),
            (ShortcutActionNames.ToggleAutoVolume, "Shortcut_ToggleAutoVolume"),
            (ShortcutActionNames.AnnounceNowPlaying, "Shortcut_AnnounceNowPlaying"),
            (ShortcutActionNames.AnnounceStreamInfo, "Shortcut_AnnounceStreamInfo"),
            (ShortcutActionNames.ToggleCompactWindow, "Shortcut_ToggleCompactWindow"),
            (ShortcutActionNames.OpenPreferences, "Shortcut_OpenPreferences"),
            (ShortcutActionNames.OpenScheduledRecordings, "Shortcut_OpenScheduledRecordings"),
            (ShortcutActionNames.MinimizeToTray, "Shortcut_MinimizeToTray"),
            (ShortcutActionNames.PasteAndPlayUrl, "Shortcut_PasteAndPlayUrl"),
            (ShortcutActionNames.OpenLocalFiles, "Shortcut_OpenLocalFiles"),
            (ShortcutActionNames.ToggleMonoOutput, "Shortcut_ToggleMonoOutput"),
            (ShortcutActionNames.CycleVolumeBoost, "Shortcut_CycleVolumeBoost")
        ];

        var defaults = AppSettings.CreateDefaultShortcuts();
        foreach (var (key, labelKey) in actions)
        {
            var defaultGesture = defaults[key];
            var gesture = sourceShortcuts.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val)
                ? ShortcutParser.Normalize(val) ?? defaultGesture
                : defaultGesture;
            ShortcutRows.Add(new ShortcutBindingRow
            {
                ActionKey = key,
                DisplayName = _loc[labelKey],
                DefaultGesture = defaultGesture,
                Gesture = gesture
            });
        }

        SelectedShortcutRow = !string.IsNullOrWhiteSpace(previousSelectedKey)
            ? ShortcutRows.FirstOrDefault(r => r.ActionKey == previousSelectedKey) ?? ShortcutRows.FirstOrDefault()
            : ShortcutRows.FirstOrDefault();
        ApplyShortcutFilter();
    }

    public void RefreshHelpTopics()
    {
        var previousId = SelectedHelpTopic?.Id;
        var activeMap = ShortcutRows.ToDictionary(r => r.ActionKey, r => r.Gesture, StringComparer.OrdinalIgnoreCase);
        _allHelpTopics = HelpContentProvider.GetTopics(_loc, activeMap).ToList();

        ApplyHelpTopicFilter(previousId);
    }

    private void ApplyHelpTopicFilter(string? preferredId = null)
    {
        var query = (HelpSearchText ?? string.Empty).Trim();
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _allHelpTopics
            : _allHelpTopics.Where(t =>
                t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                t.Content.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        HelpTopics.Clear();
        foreach (var t in filtered) HelpTopics.Add(t);

        var targetId = preferredId ?? SelectedHelpTopic?.Id;
        SelectedHelpTopic = !string.IsNullOrWhiteSpace(targetId)
            ? HelpTopics.FirstOrDefault(t => t.Id == targetId) ?? HelpTopics.FirstOrDefault()
            : HelpTopics.FirstOrDefault();
    }

    private void ApplyShortcutFilter()
    {
        var query = (ShortcutSearchText ?? string.Empty).Trim();
        var prevKey = SelectedShortcutRow?.ActionKey;
        FilteredShortcutRows.Clear();
        foreach (var row in ShortcutRows)
        {
            if (string.IsNullOrWhiteSpace(query) ||
                row.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.Gesture.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.ActionKey.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredShortcutRows.Add(row);
            }
        }
        SelectedShortcutRow = !string.IsNullOrWhiteSpace(prevKey)
            ? FilteredShortcutRows.FirstOrDefault(r => r.ActionKey == prevKey) ?? FilteredShortcutRows.FirstOrDefault()
            : FilteredShortcutRows.FirstOrDefault();
    }

    partial void OnHelpSearchTextChanged(string value) => ApplyHelpTopicFilter();
    partial void OnShortcutSearchTextChanged(string value) => ApplyShortcutFilter();
    partial void OnStereoBalanceChanged(int value) => OnPropertyChanged(nameof(StereoBalanceDisplay));
    partial void OnEqualizerEnabledChanged(bool value) => OnPropertyChanged(nameof(ActiveEqualizerSummary));
    partial void OnEqualizerPreampDbChanged(double value) => OnPropertyChanged(nameof(ActiveEqualizerSummary));
    partial void OnSelectedEqualizerPresetChanged(EqualizerPresetDefinition? value) => OnPropertyChanged(nameof(ActiveEqualizerSummary));
    partial void OnSelectedFavoriteCollectionChanged(FavoriteCategory? value) => OnPropertyChanged(nameof(HasSelectedFavoriteCollection));
    partial void OnCommunityActionStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasCommunityActionStatus));
    partial void OnVersionSearchTextChanged(string value) => RebuildVersionHistory();

    public void BeginShortcutCapture()
    {
        if (SelectedShortcutRow is null)
        {
            SetShortcutFeedback(_loc["Shortcut_SelectPrompt"], isWarning: true);
            return;
        }

        IsCapturingShortcut = true;
        ShortcutCapturePrompt = _loc["Shortcut_PressKeyNow"];
        var msg = _loc.Format("Shortcut_CaptureWaiting", SelectedShortcutRow.DisplayName);
        SetShortcutFeedback(msg, isWarning: false);
    }

    public void CancelShortcutCapture()
    {
        if (!IsCapturingShortcut) return;
        IsCapturingShortcut = false;
        ShortcutCapturePrompt = SelectedShortcutRow?.Gesture ?? string.Empty;
        SetShortcutFeedback(_loc["Shortcut_CaptureCancelled"], isWarning: false);
    }

    /// <summary>
    /// Validates a newly pressed key combination, checks for duplicate assignments across all functions,
    /// auto-saves immediately to disk on success, and announces the exact result for NVDA/JAWS.
    /// </summary>
    public bool TryAssignShortcut(ShortcutBindingRow? row, ModifierKeys modifiers, Key key)
    {
        if (row is null)
        {
            SetShortcutFeedback(_loc["Shortcut_SelectPrompt"], isWarning: true);
            return false;
        }

        if (!ShortcutParser.IsValidCustomizableShortcut(modifiers, key, out var rejectionKey))
        {
            var errMsg = _loc[rejectionKey ?? "Shortcut_Err_ModifierRequired"];
            SetShortcutFeedback(errMsg, isWarning: true);
            return false;
        }

        var formatted = ShortcutParser.Format(modifiers, key);

        // Check if this exact key combination is already bound to another function
        var conflict = ShortcutRows.FirstOrDefault(other =>
            !ReferenceEquals(other, row) &&
            !string.Equals(other.ActionKey, row.ActionKey, StringComparison.OrdinalIgnoreCase) &&
            ShortcutParser.AreEqual(other.Gesture, formatted));

        if (conflict is not null)
        {
            IsCapturingShortcut = false;
            ShortcutCapturePrompt = row.Gesture;
            var dupMsg = _loc.Format("Shortcut_Err_Duplicate", formatted, conflict.DisplayName);
            SetShortcutFeedback(dupMsg, isWarning: true);
            return false;
        }

        if (ShortcutParser.AreEqual(row.Gesture, formatted))
        {
            IsCapturingShortcut = false;
            ShortcutCapturePrompt = row.Gesture;
            var sameMsg = _loc.Format("Shortcut_Msg_Unchanged", row.DisplayName, formatted);
            SetShortcutFeedback(sameMsg, isWarning: false);
            return true;
        }

        row.Gesture = formatted;
        IsCapturingShortcut = false;
        ShortcutCapturePrompt = formatted;
        OnPropertyChanged(nameof(SelectedShortcutSummary));

        if (PersistShortcutsImmediately(out var saveErr))
        {
            RefreshHelpTopics();
            var okMsg = _loc.Format("Shortcut_Msg_Updated", row.DisplayName, formatted);
            SetShortcutFeedback(okMsg, isWarning: false);
            return true;
        }

        SetShortcutFeedback(_loc.Format("Err_SettingsSaveFailed", saveErr ?? string.Empty), isWarning: true);
        return false;
    }

    [RelayCommand]
    public void ResetSelectedShortcut()
    {
        var row = SelectedShortcutRow;
        if (row is null)
        {
            SetShortcutFeedback(_loc["Shortcut_SelectPrompt"], isWarning: true);
            return;
        }

        var defaultGesture = row.DefaultGesture;
        var conflict = ShortcutRows.FirstOrDefault(other =>
            !ReferenceEquals(other, row) &&
            ShortcutParser.AreEqual(other.Gesture, defaultGesture));

        if (conflict is not null)
        {
            var dupMsg = _loc.Format("Shortcut_Err_ResetDuplicate", defaultGesture, conflict.DisplayName);
            SetShortcutFeedback(dupMsg, isWarning: true);
            return;
        }

        row.Gesture = defaultGesture;
        IsCapturingShortcut = false;
        ShortcutCapturePrompt = defaultGesture;
        OnPropertyChanged(nameof(SelectedShortcutSummary));

        if (PersistShortcutsImmediately(out var saveErr))
        {
            RefreshHelpTopics();
            var msg = _loc.Format("Shortcut_Msg_ResetSingle", row.DisplayName, defaultGesture);
            SetShortcutFeedback(msg, isWarning: false);
        }
        else
        {
            SetShortcutFeedback(_loc.Format("Err_SettingsSaveFailed", saveErr ?? string.Empty), isWarning: true);
        }
    }

    [RelayCommand]
    public void ResetAllShortcuts()
    {
        if (ConfirmRequested is not null && !ConfirmRequested(_loc["Shortcut_Confirm_ResetAll"]))
            return;

        var defaults = AppSettings.CreateDefaultShortcuts();
        foreach (var row in ShortcutRows)
        {
            if (defaults.TryGetValue(row.ActionKey, out var defVal))
            {
                row.Gesture = defVal;
            }
        }

        IsCapturingShortcut = false;
        ShortcutCapturePrompt = SelectedShortcutRow?.Gesture ?? string.Empty;
        OnPropertyChanged(nameof(SelectedShortcutSummary));

        if (PersistShortcutsImmediately(out var saveErr))
        {
            RefreshHelpTopics();
            SetShortcutFeedback(_loc["Shortcut_Msg_ResetAll"], isWarning: false);
        }
        else
        {
            SetShortcutFeedback(_loc.Format("Err_SettingsSaveFailed", saveErr ?? string.Empty), isWarning: true);
        }
    }

    private bool PersistShortcutsImmediately(out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            var updated = _settingsService.Current.Clone();
            updated.Shortcuts.Clear();
            foreach (var row in ShortcutRows)
            {
                if (ShortcutParser.TryParse(row.Gesture, out _, out _))
                {
                    updated.Shortcuts[row.ActionKey] = ShortcutParser.Normalize(row.Gesture) ?? row.Gesture.Trim();
                }
            }
            updated.EnsureValidDefaults();
            _settingsService.Save(updated);
            return true;
        }
        catch (Exception ex)
        {
            _main.LogService.Error("Failed to auto-save customized shortcuts.", ex);
            errorMessage = ex.Message;
            return false;
        }
    }

    private void SetShortcutFeedback(string message, bool isWarning)
    {
        IsShortcutFeedbackWarning = isWarning;
        ShortcutFeedbackMessage = message;
        if (isWarning)
        {
            _a11y.AnnounceError(message);
        }
        else
        {
            _a11y.Announce(message);
        }
    }

    [RelayCommand]
    public void OpenEqualizerFromSettings()
    {
        _main.OpenEqualizer();
        var eq = _settingsService.Current.Equalizer ?? new EqualizerSettings();
        eq.EnsureValidDefaults();
        EqualizerEnabled = eq.Enabled;
        EqualizerPreampDb = eq.PreampDb;
        SelectedEqualizerPreset = EqualizerPresets.BuiltIn.FirstOrDefault(p => p.Name.Equals(eq.ActivePresetName, StringComparison.OrdinalIgnoreCase))
                                  ?? EqualizerPresets.BuiltIn[0];
    }

    [RelayCommand]
    public void ResetAppearanceToDefault()
    {
        SelectedRadioTheme = RadioThemeCatalog.Themes[0];
        SelectedTheme = ThemeOptions.FirstOrDefault(o => o.Value == AppTheme.Dark) ?? ThemeOptions.FirstOrDefault();
        FontSize = 14;
        HighContrastMode = false;
        _a11y.Announce(SelectedThemeCounterText);
    }

    [RelayCommand]
    public void ResetEqualizerToFlat()
    {
        EqualizerEnabled = false;
        EqualizerPreampDb = 0;
        SelectedEqualizerPreset = EqualizerPresets.BuiltIn[0];
        var eq = _settingsService.Current.Equalizer.Clone();
        eq.Enabled = false;
        eq.PreampDb = 0f;
        eq.ActivePresetName = EqualizerPresets.BuiltIn[0].Name;
        eq.BandsDb = CustomEqualizerProfile.EnsureTenBands(EqualizerPresets.BuiltIn[0].BandsDb);
        _main.PlayerService.ApplyEqualizerSettings(eq);
        _a11y.Announce(_loc["Eq_Msg_Reset"]);
    }

    [RelayCommand]
    public void ApplyEqualizerNow()
    {
        var updated = _settingsService.Current.Clone();
        updated.Equalizer ??= new EqualizerSettings();
        updated.Equalizer.EnsureValidDefaults();
        updated.Equalizer.Enabled = EqualizerEnabled;
        updated.Equalizer.PreampDb = (float)Math.Clamp(EqualizerPreampDb, -12.0, 12.0);
        if (SelectedEqualizerPreset is not null)
        {
            updated.Equalizer.ActivePresetName = SelectedEqualizerPreset.Name;
            updated.Equalizer.BandsDb = CustomEqualizerProfile.EnsureTenBands(SelectedEqualizerPreset.BandsDb);
        }
        _settingsService.Save(updated);
        _main.PlayerService.ApplyEqualizerSettings(updated.Equalizer);
        _a11y.Announce(_loc["Msg_SettingsSaved"]);
    }

    [ObservableProperty] private string _importExportStatusMessage = string.Empty;
    public bool HasImportExportStatus => !string.IsNullOrWhiteSpace(ImportExportStatusMessage);

    partial void OnImportExportStatusMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasImportExportStatus));
    }

    [RelayCommand]
    private async Task ImportStationsFromSettingsAsync()
    {
        await _main.ImportFavoritesAsync();
        ImportExportStatusMessage = _main.NotificationMessage;
    }

    [RelayCommand]
    private async Task ExportStationsFromSettingsAsync(string? formatExt)
    {
        try
        {
            var favs = await _db.GetFavoritesAsync();
            var cats = await _db.GetFavoriteCategoriesAsync();
            var ext = (formatExt ?? ".json").Trim().ToLowerInvariant();
            if (!ext.StartsWith('.')) ext = "." + ext;
            var defaultName = $"DareWorldRadio_Stations_{DateTime.Now:yyyy-MM-dd}{ext}";
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = _loc["Favorites_Export"],
                FileName = defaultName,
                DefaultExt = ext,
                Filter = "Text File (*.txt)|*.txt|M3U Playlist (*.m3u)|*.m3u|PLS Playlist (*.pls)|*.pls|TapinRadio XML (*.xml)|*.xml|Dare World Radio JSON (*.json)|*.json|CSV (*.csv)|*.csv|All Files (*.*)|*.*"
            };
            dlg.FilterIndex = ext switch
            {
                ".txt" => 1,
                ".m3u" => 2,
                ".pls" => 3,
                ".xml" => 4,
                ".json" => 5,
                ".csv" => 6,
                _ => 5
            };
            if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.FileName)) return;

            var chosenExt = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            var content = chosenExt switch
            {
                ".txt" => FavoritesTransferService.ExportToTxt(favs),
                ".m3u" or ".m3u8" => FavoritesTransferService.ExportToM3u(favs),
                ".pls" => FavoritesTransferService.ExportToPls(favs),
                ".xml" => FavoritesTransferService.ExportToXml(cats, favs),
                ".csv" => FavoritesTransferService.ExportToCsv(favs),
                _ => FavoritesTransferService.ExportToJson(cats, favs)
            };
            var enc = chosenExt == ".csv"
                ? new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
                : new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            await File.WriteAllTextAsync(dlg.FileName, content, enc);

            ImportExportStatusMessage = _loc.Format("Favorites_ExportSuccess", favs.Count);
            _a11y.Announce(ImportExportStatusMessage);
        }
        catch (Exception ex)
        {
            _main.LogService.Warn("ExportStationsFromSettingsAsync failed.", ex);
            ImportExportStatusMessage = ex.Message;
            _a11y.AnnounceError(ImportExportStatusMessage);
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
            updated.RememberNavigationPosition = RememberNavigationPosition;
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
            updated.MinimizeBehavior = SelectedMinimizeBehavior?.Value ?? MinimizeBehavior.MinimizeToTaskbar;
            updated.MenuLayoutMode = SelectedMenuLayout?.Value ?? MenuLayoutMode.ClassicMenu;
        updated.MenuLayout404Initialized = true;
            updated.SelectedAudioDeviceId = SelectedAudioOutputDevice?.DeviceId ?? string.Empty;
            updated.MonoOutputEnabled = MonoOutputEnabled;
            updated.VolumeBoost = SelectedVolumeBoost?.Value ?? VolumeBoostLevel.Off;
            updated.FadeOnPlayStopEnabled = FadeOnPlayStopEnabled;
            updated.PerStationVolumeEnabled = PerStationVolumeEnabled;
            updated.AlwaysOnTop = AlwaysOnTop;
            updated.MuteOnLeftTrayClick = MuteOnLeftTrayClick;
            updated.SleepTimerEndAction = SelectedSleepEndAction?.Value ?? TimerEndAction.StopPlayback;
            updated.OrganizeRecordingsByStationFolder = OrganizeRecordingsByStationFolder;
            updated.AutoCreateRecordingPlaylist = AutoCreateRecordingPlaylist;
            updated.OverwriteSameRecordingFile = OverwriteSameRecordingFile;
            updated.RecordingBufferSeconds = Math.Clamp(RecordingBufferSeconds, 0, 180);
            updated.RecordingWishlistEnabled = RecordingWishlistEnabled;
            updated.RecordingWishlistKeywords = RecordingAutomationService.ParseKeywordList(RecordingWishlistKeywordsText);
            updated.RecordingExcludeKeywords = RecordingAutomationService.ParseKeywordList(RecordingExcludeKeywordsText);
            updated.ScheduledRecordingEndAction = SelectedScheduledEndAction?.Value ?? TimerEndAction.StopRecording;
            updated.ShowSongMetadata = ShowSongMetadata;
            updated.VolumeNormalizationEnabled = VolumeNormalizationEnabled;

            updated.AutoRefreshDatabase = AutoRefreshDatabase;
            updated.RefreshInterval = SelectedRefreshInterval?.Value ?? AutoRefreshInterval.Weekly;
            updated.OnlyWorkingStations = OnlyWorkingStations;

            var chosenTheme = SelectedRadioTheme ?? RadioThemeCatalog.ResolveFromLegacyTheme(SelectedTheme?.Value ?? AppTheme.Dark);
            updated.ThemeId = chosenTheme.Id;
            updated.Theme = chosenTheme.LegacyTheme;
            updated.FontSize = Math.Clamp(FontSize, 11, 24);
            updated.HighContrastMode = HighContrastMode;
            updated.EnableVisualAnimations = EnableVisualAnimations;
            updated.ShowSplashOnStartup = ShowSplashOnStartup;
            updated.CompactMode = CompactMode;

            updated.Equalizer ??= new EqualizerSettings();
            updated.Equalizer.EnsureValidDefaults();
            updated.Equalizer.Enabled = EqualizerEnabled;
            updated.Equalizer.PreampDb = (float)Math.Clamp(EqualizerPreampDb, -12.0, 12.0);
            if (SelectedEqualizerPreset is not null && !string.Equals(updated.Equalizer.ActivePresetName, SelectedEqualizerPreset.Name, StringComparison.OrdinalIgnoreCase))
            {
                updated.Equalizer.ActivePresetName = SelectedEqualizerPreset.Name;
                updated.Equalizer.BandsDb = CustomEqualizerProfile.EnsureTenBands(SelectedEqualizerPreset.BandsDb);
            }
            _main.PlayerService.ApplyEqualizerSettings(updated.Equalizer);

            updated.AnnouncePlaybackChanges = AnnouncePlaybackChanges;
            updated.AnnounceSongChanges = AnnounceSongChanges;
            updated.AccessibleNotificationsEnabled = AccessibleNotificationsEnabled;

            updated.VoiceRecognitionLanguage = SelectedVoiceLanguage?.Code ?? "sr-RS";

            updated.SaveListeningHistory = SaveListeningHistory;

            updated.RecordingDirectory = recDir;
            updated.RecordingFormat = SelectedRecordingFormat?.Value ?? RecordingFormat.Mp3;
            updated.RecordingMode = SelectedRecordingMode?.Value ?? RecordingMode.SingleFile;
            updated.RecordingBitrateKbps = SelectedRecordingBitrate?.Value ?? 192;
            updated.RecordingSegmentMinutes = SelectedRecordingSegment?.Value ?? 0;
            updated.CheckUpdatesOnStartup = CheckUpdatesOnStartup;

            updated.PlaybackBufferMs = Math.Clamp(PlaybackBufferMs, 500, 5000);
            updated.StreamConnectTimeoutSeconds = Math.Clamp(StreamConnectTimeoutSeconds, 5, 30);
            updated.FadeOutBeforeSleepTimer = FadeOutBeforeSleepTimer;
            updated.ConfirmBeforeRemoveFavorite = ConfirmBeforeRemoveFavorite;
            updated.AutoSkipBrokenStation = AutoSkipBrokenStation;
            updated.MaxReconnectAttempts = Math.Clamp(MaxReconnectAttempts, 1, 10);
            updated.RestoreLastVolumeOnStartup = RestoreLastVolumeOnStartup;
            updated.ConfirmBeforeExit = ConfirmBeforeExit;
            updated.ShowTechnicalBadgesInList = ShowTechnicalBadgesInList;
            updated.EnhancedFocusIndicator = EnhancedFocusIndicator;
            updated.AnnounceExtendedStationDetails = AnnounceExtendedStationDetails;
            updated.MaxHistoryItems = SelectedMaxHistory?.Value ?? 250;
            updated.RecordingFilenameTemplate = SelectedRecordingFilenameTemplate?.Value ?? "Station_Date_Time";
            updated.NotifyOnStreamError = NotifyOnStreamError;
            updated.StereoBalance = Math.Clamp(StereoBalance, -100, 100);
            updated.RememberLastSettingsTab = RememberLastSettingsTab;
            updated.DefaultSleepTimerMinutes = Math.Clamp(DefaultSleepTimerMinutes, 5, 240);
            updated.TrayNotificationsEnabled = TrayNotificationsEnabled;
            updated.ShowSongInTrayTooltip = ShowSongInTrayTooltip;
            updated.StartupScreen = SelectedStartupScreen?.Value ?? "Home";
            updated.FavoriteSortMode = SelectedFavoriteSortMode?.Value ?? FavoriteSortMode.AddedNewestFirst;
            ApplyV464ToSettings(updated);

            updated.Shortcuts.Clear();
            foreach (var row in ShortcutRows)
            {
                if (ShortcutParser.TryParse(row.Gesture, out _, out _))
                {
                    updated.Shortcuts[row.ActionKey] = ShortcutParser.Normalize(row.Gesture) ?? row.Gesture.Trim();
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
        if (ConfirmBeforeResetSettings && ConfirmRequested is not null && !ConfirmRequested.Invoke(_loc["Set464_Gen_ConfirmResetPrompt"]))
            return;
        SaveErrorMessage = string.Empty;
        var defaults = new AppSettings();
        defaults.EnsureValidDefaults();
        defaults.LastDatabaseRefreshUtc = _settingsService.Current.LastDatabaseRefreshUtc;
        LoadFromSettings(defaults);
        RefreshHelpTopics();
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
    private async Task RunExYuStreamAuditAsync()
    {
        if (IsAuditingStreams) return;
        IsAuditingStreams = true;
        _streamAuditCts?.Cancel();
        _streamAuditCts?.Dispose();
        _streamAuditCts = new CancellationTokenSource();
        var ct = _streamAuditCts.Token;

        try
        {
            StreamAuditStatusMessage = _loc["Audit_Status_Starting"];
            _a11y.Announce(StreamAuditStatusMessage);

            var stations = await _db.GetStationsForAuditAsync(exYuOnly: true, ct: ct);
            using var auditor = new StreamCatalogAuditService();
            var lastReported = 0;
            var progress = new Progress<(int Completed, int Total)>(p =>
            {
                if (p.Completed == p.Total || p.Completed - lastReported >= 25)
                {
                    lastReported = p.Completed;
                    StreamAuditStatusMessage = _loc.Format("Audit_Status_Progress", p.Completed, p.Total);
                }
            });

            var report = await auditor.AuditStationsAsync(stations, maxConcurrency: 12, progress: progress, ct: ct);
            _lastStreamAuditReport = report;
            OnPropertyChanged(nameof(HasStreamAuditReport));

            StreamAuditStatusMessage = _loc.Format(
                "Audit_Status_Completed",
                report.TotalChecked,
                report.ValidCount,
                report.UnstableCount,
                report.AlternativeFoundCount,
                report.BrokenCount + report.UnreachableCount);
            _a11y.Announce(StreamAuditStatusMessage);
        }
        catch (OperationCanceledException)
        {
            StreamAuditStatusMessage = _loc["Audit_Status_Cancelled"];
            _a11y.Announce(StreamAuditStatusMessage);
        }
        catch (Exception ex)
        {
            _main.LogService.Error("Stream audit failed.", ex);
            StreamAuditStatusMessage = _loc.Format("Audit_Status_Failed", ex.Message);
            _a11y.AnnounceError(StreamAuditStatusMessage);
        }
        finally
        {
            IsAuditingStreams = false;
        }
    }

    [RelayCommand]
    private void CancelStreamAudit()
    {
        try { _streamAuditCts?.Cancel(); } catch { }
    }

    [RelayCommand]
    private void ExportStreamAuditTxt()
    {
        if (_lastStreamAuditReport is null) return;
        var suggested = $"DareWorldRadio-StreamAudit-{DateTime.Now:yyyyMMdd-HHmm}.txt";
        var path = SaveAuditReportDialogRequested?.Invoke(suggested, "txt");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            StreamCatalogAuditService.ExportReportToTxt(_lastStreamAuditReport, path);
            StreamAuditStatusMessage = _loc.Format("Audit_Export_Success", path);
            _a11y.Announce(StreamAuditStatusMessage);
        }
        catch (Exception ex)
        {
            StreamAuditStatusMessage = _loc.Format("Audit_Status_Failed", ex.Message);
            _a11y.AnnounceError(StreamAuditStatusMessage);
        }
    }

    [RelayCommand]
    private void ExportStreamAuditCsv()
    {
        if (_lastStreamAuditReport is null) return;
        var suggested = $"DareWorldRadio-StreamAudit-{DateTime.Now:yyyyMMdd-HHmm}.csv";
        var path = SaveAuditReportDialogRequested?.Invoke(suggested, "csv");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            StreamCatalogAuditService.ExportReportToCsv(_lastStreamAuditReport, path);
            StreamAuditStatusMessage = _loc.Format("Audit_Export_Success", path);
            _a11y.Announce(StreamAuditStatusMessage);
        }
        catch (Exception ex)
        {
            StreamAuditStatusMessage = _loc.Format("Audit_Status_Failed", ex.Message);
            _a11y.AnnounceError(StreamAuditStatusMessage);
        }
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
        UpdateStatusMessage = _loc["Update_Status_Checking"];
        await _main.CheckForUpdatesManualAsync();
        if (!string.IsNullOrWhiteSpace(_main.NotificationMessage))
        {
            UpdateStatusMessage = _main.NotificationMessage;
        }
    }

    [RelayCommand]
    private void OpenManualDownloadPage()
    {
        _main.OpenManualDownloadPage();
        if (!string.IsNullOrWhiteSpace(_main.NotificationMessage))
        {
            UpdateStatusMessage = _main.NotificationMessage;
        }
    }

    [RelayCommand]
    private void OpenAndroidDownloadPage()
    {
        if (LicenseContentProvider.TryOpenExternalUri(UpdateService.OfficialAndroidLatestReleasePageUrl, _main.LogService))
        {
            UpdateStatusMessage = _loc["Update_Msg_ManualPageOpened"];
            _a11y.Announce(UpdateStatusMessage);
        }
    }

    [RelayCommand]
    private void OpenLinuxDownloadPage()
    {
        if (LicenseContentProvider.TryOpenExternalUri(UpdateService.OfficialLinuxLatestReleasePageUrl, _main.LogService))
        {
            UpdateStatusMessage = _loc["Update_Msg_ManualPageOpened"];
            _a11y.Announce(UpdateStatusMessage);
        }
    }

    [RelayCommand]
    public void DownloadCompleteManual()
    {
        var preferredFormat = SelectedManualFormat?.Value ?? ManualExportFormat.Pdf;
        var suggestedFileName = ManualExportService.BuildSuggestedFileName(_loc.CurrentLanguageCode, preferredFormat);
        var dialogResult = SaveManualDialogRequested?.Invoke(suggestedFileName, preferredFormat);
        if (dialogResult is null || string.IsNullOrWhiteSpace(dialogResult.Value.FilePath))
            return;

        var targetPath = dialogResult.Value.FilePath!;
        var chosenFormat = targetPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
            ? ManualExportFormat.Txt
            : targetPath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                ? ManualExportFormat.Pdf
                : dialogResult.Value.Format;

        try
        {
            var activeMap = ShortcutRows.ToDictionary(r => r.ActionKey, r => r.Gesture, StringComparer.OrdinalIgnoreCase);
            if (chosenFormat == ManualExportFormat.Txt)
            {
                ManualExportService.ExportTxt(targetPath, _loc, activeMap);
            }
            else
            {
                ManualExportService.ExportPdf(targetPath, _loc, activeMap);
            }

            ManualExportStatusMessage = _loc.Format("Help_Msg_ManualSaved", targetPath);
            _a11y.Announce(ManualExportStatusMessage);
        }
        catch (Exception ex)
        {
            _main.LogService.Error("Failed to export complete user manual.", ex);
            ManualExportStatusMessage = _loc.Format("Help_Err_ManualSaveFailed", ex.Message);
            _a11y.AnnounceError(ManualExportStatusMessage);
        }
    }

    [RelayCommand]
    private void OpenSubmitStationFromSettings()
    {
        OpenSubmitStationRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void OpenAdminReportsFromSettings()
    {
        OpenAdminReportsRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public async Task RefreshSubmissionsAsync()
    {
        if (IsLoadingSubmissions) return;
        IsLoadingSubmissions = true;
        SubmissionsStatusMessage = _loc["Admin_LoadingSubmissions"];
        try
        {
            using var svc = new GitHubSubmissionService(_main.LogService);
            var result = await svc.FetchSubmissionsAsync();
            if (!result.Success)
            {
                SubmissionsStatusMessage = _loc.Format("Admin_Err_GitHubUnavailable", result.ErrorDetail ?? string.Empty);
                _a11y.AnnounceError(SubmissionsStatusMessage);
                return;
            }

            _allSubmissions = result.Items;
            PendingSubmissionsCount = _allSubmissions.Count(x => x.Status == SubmissionStatus.Pending);

            var allLabel = _loc["Filter_All"];
            var prevCountry = SelectedSubmissionCountryFilter;
            var countries = _allSubmissions
                .Select(x => x.Country.Trim())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToList();
            SubmissionCountryFilters.Clear();
            SubmissionCountryFilters.Add(allLabel);
            foreach (var c in countries) SubmissionCountryFilters.Add(c);
            SelectedSubmissionCountryFilter = SubmissionCountryFilters.Contains(prevCountry) ? prevCountry : allLabel;

            ApplySubmissionsFilter();
            SubmissionsStatusMessage = _loc.Format("Admin_LoadedSummary", _allSubmissions.Count, PendingSubmissionsCount);
            _a11y.Announce(SubmissionsStatusMessage);
        }
        finally
        {
            IsLoadingSubmissions = false;
        }
    }

    private void ApplySubmissionsFilter()
    {
        IEnumerable<StationSubmissionItem> query = _allSubmissions;
        var statusKey = SelectedSubmissionStatusFilter?.Value ?? "all";
        query = statusKey switch
        {
            "pending" => query.Where(x => x.Status == SubmissionStatus.Pending),
            "reviewing" => query.Where(x => x.Status == SubmissionStatus.Reviewing),
            "approved" => query.Where(x => x.Status == SubmissionStatus.Approved),
            "rejected" => query.Where(x => x.Status == SubmissionStatus.Rejected),
            _ => query
        };

        var allLabel = _loc["Filter_All"];
        if (!string.IsNullOrWhiteSpace(SelectedSubmissionCountryFilter) &&
            !string.Equals(SelectedSubmissionCountryFilter, allLabel, StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(x => string.Equals(x.Country.Trim(), SelectedSubmissionCountryFilter.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(SubmissionSearchText))
        {
            var term = SubmissionSearchText.Trim();
            query = query.Where(x =>
                x.StationName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.City.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Country.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Genre.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var newestFirst = SelectedSubmissionSort?.Value ?? true;
        query = newestFirst
            ? query.OrderByDescending(x => x.CreatedAtUtc)
            : query.OrderBy(x => x.CreatedAtUtc);

        var prevIssue = SelectedSubmission?.IssueNumber;
        FilteredSubmissions.Clear();
        foreach (var item in query) FilteredSubmissions.Add(item);
        SelectedSubmission = (prevIssue.HasValue ? FilteredSubmissions.FirstOrDefault(x => x.IssueNumber == prevIssue.Value) : null)
            ?? FilteredSubmissions.FirstOrDefault();
    }

    [RelayCommand]
    private async Task VerifySelectedSubmissionAsync()
    {
        if (SelectedSubmission is null) return;
        SubmissionCheckMessage = _loc["Status_Connecting"];
        var item = SelectedSubmission;

        var dup = await GitHubSubmissionService.CheckDuplicateAsync(_db, item);
        var streamTest = RadioBrowserApiService.IsValidStreamUrl(item.StreamUrl)
            ? await _main.ApiService.TestStreamAsync(item.StreamUrl)
            : null;

        var streamSummary = streamTest is not null && streamTest.Success
            ? $"{_loc["Msg_StreamTestOk"]} ({streamTest.ContentType}{(streamTest.BitrateKbps > 0 ? $", {streamTest.BitrateKbps} kbps" : string.Empty)})"
            : _loc["Msg_StreamTestFail"];

        var dupSummary = dup.HasDuplicate
            ? _loc.Format("Admin_Check_DuplicateFound", dup.ExistingStation?.Name ?? string.Empty)
            : _loc["Admin_Check_NoDuplicate"];

        SubmissionCheckMessage = $"{streamSummary} | {dupSummary}";
        _a11y.Announce(SubmissionCheckMessage);
    }

    [RelayCommand]
    private async Task PlaySelectedSubmissionStreamAsync()
    {
        if (SelectedSubmission is null || string.IsNullOrWhiteSpace(SelectedSubmission.StreamUrl)) return;
        await _main.PlayStationFromSubmissionAsync(SelectedSubmission);
    }

    [RelayCommand]
    private void OpenSelectedSubmissionWebsite()
    {
        if (SelectedSubmission is null || string.IsNullOrWhiteSpace(SelectedSubmission.Website)) return;
        LicenseContentProvider.TryOpenExternalUri(SelectedSubmission.Website, _main.LogService);
    }

    [RelayCommand]
    private void OpenSelectedSubmissionGitHub()
    {
        if (SelectedSubmission is null || string.IsNullOrWhiteSpace(SelectedSubmission.HtmlUrl)) return;
        LicenseContentProvider.TryOpenExternalUri(SelectedSubmission.HtmlUrl, _main.LogService);
    }

    [RelayCommand]
    private void OpenSubmissionForAdminAction(string? actionType)
    {
        if (SelectedSubmission is null || string.IsNullOrWhiteSpace(SelectedSubmission.HtmlUrl)) return;
        LicenseContentProvider.TryOpenExternalUri(SelectedSubmission.HtmlUrl, _main.LogService);
        var notice = actionType switch
        {
            "approve" => _loc["Admin_Notice_ApproveOnGitHub"],
            "reject" => _loc["Admin_Notice_RejectOnGitHub"],
            _ => _loc["Admin_Notice_ReviewOnGitHub"]
        };
        SubmissionCheckMessage = notice;
        _a11y.Announce(notice);
    }

    // ==================== TAB 13: WHAT'S NEW & CHANGED ====================

    public void RebuildVersionHistory()
    {
        var allItems = _main.VersionHistoryService.BuildDisplayItems(VersionPlatformFilter.All, _loc);
        LatestVersionDisplayItem = allItems.FirstOrDefault();

        var filtered = _main.VersionHistoryService.BuildDisplayItems(VersionPlatformFilter, _loc);
        var query = (VersionSearchText ?? string.Empty).Trim();
        VersionHistoryItems.Clear();
        foreach (var item in filtered)
        {
            if (!string.IsNullOrWhiteSpace(query) &&
                !item.Version.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !item.Summary.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !item.CopyableText.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            item.IsExpanded = ShowAllVersionHistory || item.IsLatest || !string.IsNullOrWhiteSpace(query);
            VersionHistoryItems.Add(item);
        }

        OnPropertyChanged(nameof(HasLatestVersionBanner));
        OnPropertyChanged(nameof(LatestVersionBannerTitle));
        OnPropertyChanged(nameof(LatestVersionBannerSummary));
        OnPropertyChanged(nameof(ToggleAllVersionHistoryButtonText));
        OnPropertyChanged(nameof(IsVersionFilterAll));
        OnPropertyChanged(nameof(IsVersionFilterWindows));
        OnPropertyChanged(nameof(IsVersionFilterAndroid));
        OnPropertyChanged(nameof(IsVersionFilterLinux));
        OnPropertyChanged(nameof(IsVersionFilterShared));
    }

    partial void OnShowAllVersionHistoryChanged(bool value)
    {
        foreach (var item in VersionHistoryItems)
            item.IsExpanded = value || item.IsLatest;
        OnPropertyChanged(nameof(ToggleAllVersionHistoryButtonText));
    }

    [RelayCommand]
    public void SetVersionPlatformFilter(string? filterName)
    {
        var parsed = filterName?.Trim().ToLowerInvariant() switch
        {
            "windows" => VersionPlatformFilter.Windows,
            "android" => VersionPlatformFilter.Android,
            "linux" => VersionPlatformFilter.Linux,
            "shared" => VersionPlatformFilter.Shared,
            _ => VersionPlatformFilter.All
        };
        if (VersionPlatformFilter == parsed) return;
        VersionPlatformFilter = parsed;
        RebuildVersionHistory();
        _a11y.Announce(_loc.Format("WhatsNew_FilterAnnounce", VersionHistoryItems.Count));
    }

    [RelayCommand]
    public void ToggleShowAllVersionHistory()
    {
        ShowAllVersionHistory = !ShowAllVersionHistory;
        var msg = ShowAllVersionHistory
            ? _loc.Format("WhatsNew_AllExpandedAnnounce", VersionHistoryItems.Count)
            : _loc["WhatsNew_AllCollapsedAnnounce"];
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void CopyWhatsNew(VersionReleaseDisplayItem? item = null)
    {
        var target = item
            ?? VersionHistoryItems.FirstOrDefault(x => x.IsExpanded)
            ?? VersionHistoryItems.FirstOrDefault();
        var text = target?.CopyableText;
        if (string.IsNullOrWhiteSpace(text) && _main.VersionHistoryService.LatestRelease is { } latest)
            text = _main.VersionHistoryService.FormatSingleVersionForCopy(latest, VersionPlatformFilter, _loc);
        CopyVersionTextToClipboard(text);
    }

    [RelayCommand]
    public void CopyAllVersionHistory()
    {
        var text = _main.VersionHistoryService.FormatAllVersionsForCopy(VersionPlatformFilter, _loc);
        CopyVersionTextToClipboard(text);
    }

    [RelayCommand]
    public void CopyVersionSection(string? sectionText)
    {
        CopyVersionTextToClipboard(sectionText);
    }

    [RelayCommand]
    public void CopyVersionSectionItem(VersionReleaseSectionItem? section)
    {
        if (section is null || string.IsNullOrWhiteSpace(section.CopyText)) return;
        CopyVersionTextToClipboard(section.CopyText, section.CopiedAnnouncement);
    }

    private void CopyVersionTextToClipboard(string? text, string? customAnnouncement = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    System.Windows.Clipboard.SetDataObject(text, true);
                    var msg = !string.IsNullOrWhiteSpace(customAnnouncement)
                        ? customAnnouncement
                        : _loc["WhatsNew_Msg_Copied"];
                    _a11y.Announce(msg);
                    return;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    System.Threading.Thread.Sleep(25);
                }
            }
        }
        catch { }
    }

    // ==================== TAB 14: DOWNLOAD & UPDATE STATISTICS ====================

    partial void OnDownloadStatsStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasDownloadStatsStatus));

    partial void OnDownloadStatsSnapshotChanged(DownloadStatisticsSnapshot? value)
    {
        OnPropertyChanged(nameof(HasDownloadStatsData));
        OnPropertyChanged(nameof(StatsTotalWindowsDisplay));
        OnPropertyChanged(nameof(StatsTotalAndroidDisplay));
        OnPropertyChanged(nameof(StatsTotalLinuxDisplay));
        OnPropertyChanged(nameof(StatsTotalCombinedDisplay));
        OnPropertyChanged(nameof(StatsWinSetupDisplay));
        OnPropertyChanged(nameof(StatsWinPortableDisplay));
        OnPropertyChanged(nameof(StatsWinUpdateZipDisplay));
        OnPropertyChanged(nameof(StatsWinLatestDisplay));
        OnPropertyChanged(nameof(StatsAndroidApkDisplay));
        OnPropertyChanged(nameof(StatsAndroidLatestDisplay));
        OnPropertyChanged(nameof(StatsLinuxDebDisplay));
        OnPropertyChanged(nameof(StatsLinuxAppImageDisplay));
        OnPropertyChanged(nameof(StatsLinuxPortableDisplay));
        OnPropertyChanged(nameof(StatsLinuxLatestDisplay));
        OnPropertyChanged(nameof(StatsWinUpdatesDisplay));
        OnPropertyChanged(nameof(StatsAndroidUpdatesDisplay));
        OnPropertyChanged(nameof(StatsLinuxUpdatesDisplay));
        OnPropertyChanged(nameof(StatsLastRefreshedDisplay));

        StatsWindowsReleases.Clear();
        StatsAndroidReleases.Clear();
        StatsLinuxReleases.Clear();
        StatsAllReleasesHistory.Clear();
        StatsVersionComparisons.Clear();

        if (value is null) return;
        foreach (var r in value.WindowsReleases) StatsWindowsReleases.Add(r);
        foreach (var r in value.AndroidReleases) StatsAndroidReleases.Add(r);
        foreach (var r in value.LinuxReleases) StatsLinuxReleases.Add(r);
        foreach (var r in value.AllReleasesHistory) StatsAllReleasesHistory.Add(r);
        foreach (var c in value.VersionComparisons) StatsVersionComparisons.Add(c);
    }

    private void ApplyCachedDownloadStatsPreview()
    {
        var cached = _downloadStatsService.TryLoadCachedSnapshot();
        if (cached is not null)
        {
            DownloadStatsSnapshot = cached;
        }
    }

    public async Task EnsureDownloadStatsLoadedAsync()
    {
        if (_downloadStatsLoadedOnce || IsLoadingDownloadStats) return;
        _downloadStatsLoadedOnce = true;
        await LoadDownloadStatsInternalAsync(forceRefresh: false);
    }

    [RelayCommand]
    public async Task RefreshDownloadStatsAsync()
    {
        if (IsLoadingDownloadStats) return;
        _downloadStatsLoadedOnce = true;
        await LoadDownloadStatsInternalAsync(forceRefresh: true);
    }

    private async Task LoadDownloadStatsInternalAsync(bool forceRefresh)
    {
        IsLoadingDownloadStats = true;
        DownloadStatsStatusMessage = _loc["Stats_Loading"];
        try
        {
            var result = await _downloadStatsService.LoadStatisticsAsync(forceRefresh, IncludePrereleasesInStats);
            if (result.Snapshot is not null)
            {
                DownloadStatsSnapshot = result.Snapshot;
            }

            if (result.GitHubUnavailableFallback && result.Snapshot is not null)
            {
                DownloadStatsStatusMessage = _loc.Format("Stats_OfflineCachedNotice", StatsLastRefreshedDisplay);
            }
            else if (result.GitHubUnavailableFallback)
            {
                DownloadStatsStatusMessage = _loc["Stats_UnavailableNoCache"];
            }
            else if (result.FromCache)
            {
                DownloadStatsStatusMessage = _loc.Format("Stats_LoadedFromCache", StatsLastRefreshedDisplay);
            }
            else
            {
                DownloadStatsStatusMessage = _loc.Format(
                    "Stats_RefreshedSuccess",
                    result.Snapshot?.TotalCombinedDownloads ?? 0,
                    StatsLastRefreshedDisplay);
            }

            _a11y.Announce(DownloadStatsStatusMessage);
        }
        finally
        {
            IsLoadingDownloadStats = false;
        }
    }

    [RelayCommand]
    public void CopyDownloadStatsSummary()
    {
        if (DownloadStatsSnapshot is null) return;
        var s = DownloadStatsSnapshot;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(_loc["Settings_Cat_DownloadStats"]);
        sb.AppendLine($"{_loc["Stats_LastRefreshedLabel"]}: {StatsLastRefreshedDisplay}");
        sb.AppendLine();
        sb.AppendLine($"{_loc["Stats_TotalWindowsLabel"]}: {s.TotalWindowsDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_WinSetupLabel"]}: {s.WindowsSetupDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_WinPortableLabel"]}: {s.WindowsPortableDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_WinUpdateZipLabel"]}: {s.WindowsUpdateZipDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_LatestVersionLabel"]}: {s.LatestWindowsVersion} ({s.LatestWindowsDate}, {s.LatestWindowsDownloads:N0})");
        sb.AppendLine($"{_loc["Stats_TotalAndroidLabel"]}: {s.TotalAndroidDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_AndroidApkLabel"]}: {s.AndroidApkDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_LatestVersionLabel"]}: {s.LatestAndroidVersion} ({s.LatestAndroidDate}, {s.LatestAndroidDownloads:N0})");
        sb.AppendLine($"{_loc["Stats_TotalLinuxLabel"]}: {s.TotalLinuxDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_LinuxDebLabel"]}: {s.LinuxDebDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_LinuxAppImageLabel"]}: {s.LinuxAppImageDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_LinuxPortableLabel"]}: {s.LinuxPortableDownloads:N0}");
        sb.AppendLine($"  - {_loc["Stats_LatestVersionLabel"]}: {s.LatestLinuxVersion} ({s.LatestLinuxDate}, {s.LatestLinuxDownloads:N0})");
        sb.AppendLine($"{_loc["Stats_TotalCombinedLabel"]}: {s.TotalCombinedDownloads:N0}");
        sb.AppendLine();
        sb.AppendLine(_loc["Stats_AccuracyDisclaimer"]);
        CopyVersionTextToClipboard(sb.ToString());
    }

    [RelayCommand]
    private void RestoreClassicMenu()
    {
        SelectedMenuLayout = MenuLayoutOptions.FirstOrDefault(o => o.Value == MenuLayoutMode.ClassicMenu) ?? SelectedMenuLayout;
        _main.SwitchMenuLayoutMode(MenuLayoutMode.ClassicMenu);
    }

    [RelayCommand]
    private void RestoreLegacyMenu()
    {
        SelectedMenuLayout = MenuLayoutOptions.FirstOrDefault(o => o.Value == MenuLayoutMode.LegacySidebar) ?? SelectedMenuLayout;
        _main.SwitchMenuLayoutMode(MenuLayoutMode.LegacySidebar);
    }

    partial void OnCollectionsStatusMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasCollectionsStatus));
    }

    [RelayCommand]
    public async Task RefreshFavoriteCollectionsAsync()
    {
        try
        {
            var list = await _db.GetFavoriteCategoriesAsync();
            void Apply()
            {
                FavoriteCollections.Clear();
                foreach (var c in list) FavoriteCollections.Add(c);
            }
            if (System.Windows.Application.Current?.Dispatcher is { } d && !d.CheckAccess())
                d.Invoke(Apply);
            else
                Apply();
        }
        catch
        {
            // Keep existing collections untouched on transient read error
        }
    }

    [RelayCommand]
    public async Task CreateCollectionAsync()
    {
        var name = (NewCollectionName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            CollectionsStatusMessage = _loc["Fav_Collections_EnterName"];
            _a11y.Announce(CollectionsStatusMessage);
            return;
        }
        try
        {
            var created = await _db.AddFavoriteCategoryAsync(name);
            NewCollectionName = string.Empty;
            await RefreshFavoriteCollectionsAsync();
            CollectionsStatusMessage = _loc.Format("Fav_Collections_Created", created.Name);
            _a11y.Announce(CollectionsStatusMessage);
        }
        catch (Exception ex)
        {
            CollectionsStatusMessage = _loc.Format("Fav_Collections_CreateError", ex.Message);
            _a11y.Announce(CollectionsStatusMessage);
        }
    }

    [RelayCommand]
    public async Task DeleteSelectedCollectionAsync()
    {
        if (SelectedFavoriteCollection is null)
        {
            CollectionsStatusMessage = _loc["Fav_Collections_SelectToDelete"];
            _a11y.Announce(CollectionsStatusMessage);
            return;
        }
        var target = SelectedFavoriteCollection;
        if (ConfirmRequested?.Invoke(_loc.Format("Fav_Collections_ConfirmDelete", target.Name)) == false)
            return;
        try
        {
            await _db.DeleteFavoriteCategoryAsync(target.Id);
            SelectedFavoriteCollection = null;
            await RefreshFavoriteCollectionsAsync();
            CollectionsStatusMessage = _loc.Format("Fav_Collections_Deleted", target.Name);
            _a11y.Announce(CollectionsStatusMessage);
        }
        catch (Exception ex)
        {
            CollectionsStatusMessage = _loc.Format("Fav_Collections_DeleteError", ex.Message);
            _a11y.Announce(CollectionsStatusMessage);
        }
    }

    [RelayCommand]
    public void RefreshAudioDevices()
    {
        var currentId = SelectedAudioOutputDevice?.DeviceId ?? _settingsService.Current.SelectedAudioDeviceId;
        AudioOutputDeviceOptions.Clear();
        foreach (var dev in _main.PlayerService.GetAvailableAudioOutputDevices())
        {
            AudioOutputDeviceOptions.Add(dev);
        }
        SelectedAudioOutputDevice = AudioOutputDeviceOptions.FirstOrDefault(d => d.DeviceId.Equals(currentId, StringComparison.OrdinalIgnoreCase))
                                    ?? AudioOutputDeviceOptions.FirstOrDefault();
        _a11y.Announce(_loc.Format("Audio_Devices_Refreshed", AudioOutputDeviceOptions.Count));
    }

    // ==================== 4.2.5 ENHANCEMENT COMMANDS (ALL 23 TABS) ====================

    [RelayCommand]
    public void DetectSystemLanguage()
    {
        var detected = LocalizationService.DetectSystemLanguageCode();
        var match = Languages.FirstOrDefault(l => l.Code.Equals(detected, StringComparison.OrdinalIgnoreCase)) ?? Languages[0];
        SelectedLanguage = match;
        ApplyLanguageNow();
    }

    [RelayCommand]
    public void ApplyLanguageNow()
    {
        var code = SelectedLanguage?.Code ?? "en";
        var updated = _settingsService.Current.Clone();
        updated.LanguageCode = code;
        _settingsService.Save(updated);
        _loc.SetLanguage(code);

        // Rebuild all localized option lists and preserve selections
        var curTheme = SelectedTheme?.Value ?? AppTheme.Dark;
        var curClose = SelectedCloseBehavior?.Value ?? CloseBehavior.ExitApplication;
        var curMin = SelectedMinimizeBehavior?.Value ?? MinimizeBehavior.MinimizeToTaskbar;
        var curMenu = SelectedMenuLayout?.Value ?? MenuLayoutMode.LegacySidebar;
        var curBoost = SelectedVolumeBoost?.Value ?? VolumeBoostLevel.Off;
        var curSleepEnd = SelectedSleepEndAction?.Value ?? TimerEndAction.StopPlayback;
        var curSchedEnd = SelectedScheduledEndAction?.Value ?? TimerEndAction.StopRecording;
        var curRefresh = SelectedRefreshInterval?.Value ?? AutoRefreshInterval.Weekly;
        var curRecFmt = SelectedRecordingFormat?.Value ?? RecordingFormat.Mp3;
        var curRecMode = SelectedRecordingMode?.Value ?? RecordingMode.SingleFile;
        var curRecBitrate = SelectedRecordingBitrate?.Value ?? 192;
        var curRecSeg = SelectedRecordingSegment?.Value ?? 0;
        var curStartup = SelectedStartupScreen?.Value ?? "Home";
        var curFavSort = SelectedFavoriteSortMode?.Value ?? FavoriteSortMode.AddedNewestFirst;
        var curMaxHist = SelectedMaxHistory?.Value ?? 250;
        var curRecTpl = SelectedRecordingFilenameTemplate?.Value ?? "Station_Date_Time";

        BuildOptions();
        SelectedTheme = ThemeOptions.FirstOrDefault(o => o.Value == curTheme) ?? ThemeOptions[2];
        SelectedCloseBehavior = CloseBehaviorOptions.FirstOrDefault(o => o.Value == curClose) ?? CloseBehaviorOptions[0];
        SelectedMinimizeBehavior = MinimizeBehaviorOptions.FirstOrDefault(o => o.Value == curMin) ?? MinimizeBehaviorOptions[0];
        SelectedMenuLayout = MenuLayoutOptions.FirstOrDefault(o => o.Value == curMenu) ?? MenuLayoutOptions[0];
        SelectedVolumeBoost = VolumeBoostOptions.FirstOrDefault(o => o.Value == curBoost) ?? VolumeBoostOptions[0];
        SelectedSleepEndAction = EndActionOptions.FirstOrDefault(o => o.Value == curSleepEnd) ?? EndActionOptions[0];
        SelectedScheduledEndAction = EndActionOptions.FirstOrDefault(o => o.Value == curSchedEnd) ?? EndActionOptions[1];
        SelectedRefreshInterval = RefreshIntervalOptions.FirstOrDefault(o => o.Value == curRefresh) ?? RefreshIntervalOptions[3];
        SelectedRecordingFormat = RecordingFormatOptions.FirstOrDefault(o => o.Value == curRecFmt) ?? RecordingFormatOptions[0];
        SelectedRecordingMode = RecordingModeOptions.FirstOrDefault(o => o.Value == curRecMode) ?? RecordingModeOptions[0];
        SelectedRecordingBitrate = RecordingBitrateOptions.FirstOrDefault(o => o.Value == curRecBitrate) ?? RecordingBitrateOptions[1];
        SelectedRecordingSegment = RecordingSegmentOptions.FirstOrDefault(o => o.Value == curRecSeg) ?? RecordingSegmentOptions[0];
        SelectedStartupScreen = StartupScreenOptions.FirstOrDefault(o => o.Value.Equals(curStartup, StringComparison.OrdinalIgnoreCase)) ?? StartupScreenOptions[0];
        SelectedFavoriteSortMode = FavoriteSortOptions.FirstOrDefault(o => o.Value == curFavSort) ?? FavoriteSortOptions[0];
        SelectedMaxHistory = MaxHistoryOptions.FirstOrDefault(o => o.Value == curMaxHist) ?? MaxHistoryOptions[2];
        SelectedRecordingFilenameTemplate = RecordingFilenameTemplateOptions.FirstOrDefault(o => o.Value.Equals(curRecTpl, StringComparison.OrdinalIgnoreCase)) ?? RecordingFilenameTemplateOptions[0];

        LoadShortcutRows(_settingsService.Current.Shortcuts);
        RefreshHelpTopics();
        RebuildVersionHistory();

        OnPropertyChanged(nameof(SleepTimerStatusDisplay));
        OnPropertyChanged(nameof(StereoBalanceDisplay));
        OnPropertyChanged(nameof(ActiveEqualizerSummary));
        OnPropertyChanged(nameof(CatalogDiagnosticsSummary));
        OnPropertyChanged(nameof(AboutAppDetailedSummary));
        OnPropertyChanged(nameof(AboutAuthorFullBio));
        OnPropertyChanged(nameof(CommunityWelcomeText));
        OnPropertyChanged(nameof(SelectedThemeCounterText));

        _a11y.Announce(_loc.Format("General_LanguageApplied", SelectedLanguage?.NativeName ?? code));
    }

    [RelayCommand]
    public void CopyCatalogDiagnostics()
    {
        CopyVersionTextToClipboard(CatalogDiagnosticsSummary);
    }

    [RelayCommand]
    public void TestScreenReaderAnnouncement()
    {
        _a11y.Announce(_loc["A11y_TestAnnouncementMessage"]);
    }

    [RelayCommand]
    public async Task ExportListeningHistoryAsync()
    {
        var path = SaveHistoryExportDialogRequested?.Invoke($"dare-world-radio-history-{DateTime.Now:yyyyMMdd}.csv");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var history = await _db.GetHistoryAsync(500);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Name,Country,City,Tags,Bitrate,Url");
            foreach (var st in history)
            {
                static string Csv(string? v) => $"\"{(v ?? string.Empty).Replace("\"", "\"\"")}\"";
                sb.AppendLine($"{Csv(st.StationName)},{Csv(st.Country)},{Csv(st.City)},{Csv(st.Tags)},{st.Bitrate},{Csv(st.StreamUrl)}");
            }
            await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
            _a11y.Announce(_loc.Format("Privacy_HistoryExported", history.Count));
        }
        catch (Exception ex)
        {
            _a11y.AnnounceError(ex.Message);
        }
    }

    [RelayCommand]
    public void OpenRecordingsFolder()
    {
        var dir = string.IsNullOrWhiteSpace(RecordingDirectory)
            ? _main.RecordingService.GetEffectiveRecordingsDirectory()
            : RecordingDirectory;
        try
        {
            Directory.CreateDirectory(dir);
            LicenseContentProvider.TryOpenExternalUri(dir, _main.LogService);
            _a11y.Announce(_loc["Rec_FolderOpened"]);
        }
        catch (Exception ex)
        {
            _a11y.AnnounceError(ex.Message);
        }
    }

    [RelayCommand]
    public void JumpToWhatsNewTab()
    {
        NavigateToTabRequested?.Invoke(this, 12);
    }

    [RelayCommand]
    public void JumpToSubmitStationsTab()
    {
        NavigateToTabRequested?.Invoke(this, 10);
    }

    [RelayCommand]
    public void CopyDiagnosticsInfo()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Dare World Radio {LicenseContentProvider.AppVersion} (Windows)");
        sb.AppendLine($"Release Date: {LicenseContentProvider.ReleaseDateIso}");
        sb.AppendLine($"OS: {Environment.OSVersion}");
        sb.AppendLine($".NET: {Environment.Version}");
        sb.AppendLine($"Language: {_loc.CurrentLanguageCode}");
        sb.AppendLine($"Repository: {AppRepositoryUrl}");
        CopyVersionTextToClipboard(sb.ToString());
        CommunityActionStatusMessage = _loc["CommunityAbout_CopiedDiagnostics"];
    }

    [RelayCommand]
    public void CopyCurrentHelpTopic()
    {
        if (SelectedHelpTopic is null) return;
        CopyVersionTextToClipboard($"{SelectedHelpTopic.Title}{Environment.NewLine}{Environment.NewLine}{SelectedHelpTopic.Content}");
    }

    [RelayCommand]
    public void ExportShortcutsCheatSheet()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Dare World Radio {LicenseContentProvider.AppVersion} — {_loc["Settings_Cat_Shortcuts"]}");
        sb.AppendLine(new string('-', 50));
        foreach (var row in ShortcutRows)
        {
            sb.AppendLine($"{row.DisplayName}: {row.Gesture}");
        }
        CopyVersionTextToClipboard(sb.ToString());
    }

    [RelayCommand]
    public void CopySubmissionTemplate()
    {
        CopyVersionTextToClipboard(_loc["Submit_GuideBody"]);
    }

    [RelayCommand]
    public void CopySelectedSubmissionDetails()
    {
        if (SelectedSubmission is null) return;
        var s = SelectedSubmission;
        var text = $"Station: {s.StationName}{Environment.NewLine}Country: {s.Country}{Environment.NewLine}Stream: {s.StreamUrl}{Environment.NewLine}Status: {s.Status}";
        CopyVersionTextToClipboard(text);
    }

    [RelayCommand]
    public void ExportDownloadStatsCsv()
    {
        if (DownloadStatsSnapshot is null) return;
        var s = DownloadStatsSnapshot;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Category,LatestVersion,LatestDate,Downloads");
        sb.AppendLine($"\"Windows (Total)\",\"{s.LatestWindowsVersion}\",\"{s.LatestWindowsDate}\",{s.TotalWindowsDownloads}");
        sb.AppendLine($"\"Windows Setup EXE\",\"{s.LatestWindowsVersion}\",\"{s.LatestWindowsDate}\",{s.WindowsSetupDownloads}");
        sb.AppendLine($"\"Windows Portable ZIP\",\"{s.LatestWindowsVersion}\",\"{s.LatestWindowsDate}\",{s.WindowsPortableDownloads}");
        sb.AppendLine($"\"Windows Update ZIP\",\"{s.LatestWindowsVersion}\",\"{s.LatestWindowsDate}\",{s.WindowsUpdateZipDownloads}");
        sb.AppendLine($"\"Android (Total)\",\"{s.LatestAndroidVersion}\",\"{s.LatestAndroidDate}\",{s.TotalAndroidDownloads}");
        sb.AppendLine($"\"Android APK\",\"{s.LatestAndroidVersion}\",\"{s.LatestAndroidDate}\",{s.AndroidApkDownloads}");
        sb.AppendLine($"\"Linux (Total)\",\"{s.LatestLinuxVersion}\",\"{s.LatestLinuxDate}\",{s.TotalLinuxDownloads}");
        sb.AppendLine($"\"Linux DEB (amd64)\",\"{s.LatestLinuxVersion}\",\"{s.LatestLinuxDate}\",{s.LinuxDebDownloads}");
        sb.AppendLine($"\"Linux AppImage (x86_64)\",\"{s.LatestLinuxVersion}\",\"{s.LatestLinuxDate}\",{s.LinuxAppImageDownloads}");
        sb.AppendLine($"\"Linux Portable tar.gz\",\"{s.LatestLinuxVersion}\",\"{s.LatestLinuxDate}\",{s.LinuxPortableDownloads}");
        sb.AppendLine($"\"Combined Total (All 3 Platforms)\",\"\",\"\",{s.TotalCombinedDownloads}");
        CopyVersionTextToClipboard(sb.ToString());
    }

    [RelayCommand]
    public void ToggleEqualizerBypassQuick()
    {
        EqualizerEnabled = !EqualizerEnabled;
        var eq = _settingsService.Current.Equalizer?.Clone() ?? new EqualizerSettings();
        eq.Enabled = EqualizerEnabled;
        eq.PreampDb = (float)Math.Clamp(EqualizerPreampDb, -12.0, 12.0);
        _main.PlayerService.ApplyEqualizerSettings(eq);
        _a11y.Announce(ActiveEqualizerSummary);
    }

    [RelayCommand]
    public void ExportSettingsBackup()
    {
        var path = SaveSettingsBackupDialogRequested?.Invoke($"dare-world-radio-settings-backup-{DateTime.Now:yyyyMMdd}.json");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(_settingsService.Current, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json, System.Text.Encoding.UTF8);
            _a11y.Announce(_loc["ImportExport_BackupExported"]);
        }
        catch (Exception ex)
        {
            _a11y.AnnounceError(ex.Message);
        }
    }

    [RelayCommand]
    public void ImportSettingsBackup()
    {
        var path = OpenSettingsBackupDialogRequested?.Invoke();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        try
        {
            var json = File.ReadAllText(path, System.Text.Encoding.UTF8);
            var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json);
            if (restored is null) throw new InvalidOperationException("Invalid backup file.");
            restored.EnsureValidDefaults();
            LoadFromSettings(restored);
            _a11y.Announce(_loc["ImportExport_BackupImported"]);
        }
        catch (Exception ex)
        {
            _a11y.AnnounceError(_loc.Format("ImportExport_BackupError", ex.Message));
        }
    }

    [RelayCommand]
    public void StartSleepTimerNow()
    {
        _main.StartSleepTimer(DefaultSleepTimerMinutes);
        OnPropertyChanged(nameof(SleepTimerStatusDisplay));
        OnPropertyChanged(nameof(IsSleepTimerActive));
    }

    [RelayCommand]
    public void CancelSleepTimer()
    {
        _main.CancelSleepTimer();
        OnPropertyChanged(nameof(SleepTimerStatusDisplay));
        OnPropertyChanged(nameof(IsSleepTimerActive));
    }

    [RelayCommand]
    public void OpenScheduledRecordings()
    {
        _main.OpenScheduledRecordingCommand.Execute(null);
    }

    [RelayCommand]
    public void TestNotification()
    {
        _main.TriggerTestNotification();
    }

    // ==================== TAB 20: COMMUNITY, ABOUT APP & AUTHOR ====================

    [RelayCommand]
    public void OpenAboutWindow() => _main.OpenAboutDialog();

    [RelayCommand]
    public void OpenLicenseWindow() => _main.OpenLicenseDialog();

    [RelayCommand]
    public void OpenDonationWindow() => _main.OpenDonationDialog();

    [RelayCommand]
    public void OpenCommunityWindow() => _main.OpenCommunityDialog();

    [RelayCommand]
    public void OpenTelegramGroup()
    {
        var ok = LicenseContentProvider.TryOpenExternalUri("https://t.me/+ytDHHPW48pRjMThk", _main.LogService);
        CommunityActionStatusMessage = ok ? _loc["Community_OpenedTelegram"] : _loc["Community_OpenFailed"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenWhatsAppGroup()
    {
        var ok = LicenseContentProvider.TryOpenExternalUri("https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi", _main.LogService);
        CommunityActionStatusMessage = ok ? _loc["Community_OpenedWhatsApp"] : _loc["Community_OpenFailed"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenAuthorEmail()
    {
        var ok = LicenseContentProvider.TryOpenExternalUri($"mailto:{LicenseContentProvider.AuthorEmail}", _main.LogService);
        CommunityActionStatusMessage = ok ? _loc["CommunityAbout_OpenedEmail"] : _loc["Community_OpenFailed"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenAuthorTelegram()
    {
        var ok = LicenseContentProvider.TryOpenExternalUri(LicenseContentProvider.AuthorTelegramUrl, _main.LogService);
        CommunityActionStatusMessage = ok ? _loc["CommunityAbout_OpenedAuthorTelegram"] : _loc["Community_OpenFailed"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenWindowsGitHub()
    {
        var ok = LicenseContentProvider.TryOpenExternalUri(AppRepositoryUrl, _main.LogService);
        CommunityActionStatusMessage = ok ? _loc["CommunityAbout_OpenedGitHub"] : _loc["Community_OpenFailed"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenAndroidGitHub()
    {
        var ok = LicenseContentProvider.TryOpenExternalUri(AndroidRepositoryUrl, _main.LogService);
        CommunityActionStatusMessage = ok ? _loc["CommunityAbout_OpenedGitHub"] : _loc["Community_OpenFailed"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void CopyAuthorContact()
    {
        var text = $"{AppAuthorDisplay}{Environment.NewLine}Email: {LicenseContentProvider.AuthorEmail}{Environment.NewLine}Telegram: {LicenseContentProvider.AuthorTelegramUrl}{Environment.NewLine}GitHub: {AppRepositoryUrl}";
        CopyVersionTextToClipboard(text);
        CommunityActionStatusMessage = _loc["CommunityAbout_CopiedContact"];
    }

    [RelayCommand]
    public void ResetAudioSettingsToDefault()
    {
        SelectedAudioOutputDevice = AudioOutputDeviceOptions.FirstOrDefault();
        SelectedVolumeBoost = VolumeBoostOptions.FirstOrDefault(o => o.Value == VolumeBoostLevel.Off) ?? VolumeBoostOptions.FirstOrDefault();
        MonoOutputEnabled = false;
        VolumeNormalizationEnabled = false;
        FadeOnPlayStopEnabled = false;
        PerStationVolumeEnabled = false;
        StereoBalance = 0;
        _a11y.Announce(_loc["Audio_ResetDone"]);
    }

    [RelayCommand]
    public void ResetPersonalizationToDefault()
    {
        SelectedStartupScreen = StartupScreenOptions.FirstOrDefault(o => o.Value.Equals("Home", StringComparison.OrdinalIgnoreCase)) ?? StartupScreenOptions.FirstOrDefault();
        RememberNavigationPosition = true;
        CompactMode = false;
        EnableVisualAnimations = true;
        ShowSplashOnStartup = true;
        RememberLastSettingsTab = false;
        _a11y.Announce(_loc["Pers_ResetDone"]);
    }

    // 4.6.0: Tabs 24–30 functional properties & commands (Network, Audio Routing, Background/Power, Storage/Cache, Data Transfer, Privacy/Permissions, Diagnostics)
    [ObservableProperty] private string _networkTestResultText = string.Empty;
    [ObservableProperty] private string _storageSummaryText = string.Empty;
    [ObservableProperty] private string _diagnosticLogPreviewText = string.Empty;
    [ObservableProperty] private string _transferStatusMessage = string.Empty;

    [RelayCommand]
    public void ResetDefaultVolumeTo50()
    {
        DefaultVolume = 50;
        _a11y.Announce(_loc["Set460_VolumeReset50Done"]);
    }

    [RelayCommand]
    public async Task RunNetworkConnectionTestAsync()
    {
        NetworkTestResultText = _loc["Set460_NetworkTesting"];
        _a11y.Announce(NetworkTestResultText);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(StreamConnectTimeoutSeconds, 5, 30)) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"DareWorldRadio/{LicenseContentProvider.AppVersion}");
            using var resp = await http.GetAsync("https://raw.githubusercontent.com/daretadija-code/dare-world-radio/main/version.json");
            sw.Stop();
            NetworkTestResultText = resp.IsSuccessStatusCode
                ? _loc.Format("Set460_NetworkTestOk", sw.ElapsedMilliseconds)
                : _loc.Format("Set460_NetworkTestFail", $"HTTP {(int)resp.StatusCode}");
        }
        catch (Exception ex)
        {
            sw.Stop();
            NetworkTestResultText = _loc.Format("Set460_NetworkTestFail", ex.Message);
        }
        _a11y.Announce(NetworkTestResultText);
    }

    [RelayCommand]
    public void RefreshStorageSummary()
    {
        try
        {
            static long DirBytes(string path)
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return 0;
                long total = 0;
                foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch { }
                }
                return total;
            }
            var paths = new AppPaths();
            var dbSize = File.Exists(paths.DatabaseFilePath) ? new FileInfo(paths.DatabaseFilePath).Length : 0;
            var recDir = string.IsNullOrWhiteSpace(RecordingDirectory) ? paths.DefaultRecordingsDirectory : RecordingDirectory;
            var recBytes = DirBytes(recDir);
            var logBytes = DirBytes(paths.LogsDirectory);
            var totalBytes = dbSize + recBytes + logBytes;
            StorageSummaryText = _loc.Format(
                "Set460_StorageSummaryFmt",
                (dbSize / 1048576.0).ToString("F1"),
                (recBytes / 1048576.0).ToString("F1"),
                (logBytes / 1048576.0).ToString("F2"),
                (totalBytes / 1048576.0).ToString("F1"));
            _a11y.Announce(StorageSummaryText);
        }
        catch (Exception ex)
        {
            StorageSummaryText = ex.Message;
        }
    }

    [RelayCommand]
    public void ClearCacheAndTemp()
    {
        int removed = 0;
        var paths = new AppPaths();
        try
        {
            if (Directory.Exists(paths.LogsDirectory))
            {
                foreach (var f in Directory.EnumerateFiles(paths.LogsDirectory, "*.log").OrderByDescending(File.GetLastWriteTimeUtc).Skip(1))
                {
                    try { File.Delete(f); removed++; } catch { }
                }
            }
        }
        catch { }
        RefreshStorageSummary();
        var msg = _loc.Format("Set460_CacheClearedFmt", removed);
        StorageSummaryText = msg + Environment.NewLine + StorageSummaryText;
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void OpenLogsFolder()
    {
        try
        {
            var paths = new AppPaths();
            Directory.CreateDirectory(paths.LogsDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(paths.LogsDirectory) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _main.LogService.Error("Failed to open logs folder.", ex);
        }
    }

    [RelayCommand]
    public void OpenDataFolder()
    {
        try
        {
            var paths = new AppPaths();
            Directory.CreateDirectory(paths.DataDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(paths.DataDirectory) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _main.LogService.Error("Failed to open data folder.", ex);
        }
    }

    [RelayCommand]
    public void RefreshDiagnosticLog()
    {
        try
        {
            var paths = new AppPaths();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Dare World Radio {LicenseContentProvider.AppVersion} (Windows {Environment.OSVersion.Version})");
            sb.AppendLine($"Language: {_loc.CurrentLanguageCode} | Default Volume: {DefaultVolume}% | Timeout: {StreamConnectTimeoutSeconds}s");
            if (Directory.Exists(paths.LogsDirectory))
            {
                var latest = Directory.EnumerateFiles(paths.LogsDirectory, "*.log").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (latest is not null)
                {
                    sb.AppendLine($"Log: {Path.GetFileName(latest)}");
                    foreach (var line in File.ReadLines(latest).TakeLast(25))
                    {
                        sb.AppendLine(line);
                    }
                }
            }
            DiagnosticLogPreviewText = sb.ToString().Trim();
            _a11y.Announce(_loc["Set460_DiagRefreshed"]);
        }
        catch (Exception ex)
        {
            DiagnosticLogPreviewText = ex.Message;
        }
    }

    [RelayCommand]
    public void CopyFullDiagnosticReport()
    {
        if (string.IsNullOrWhiteSpace(DiagnosticLogPreviewText))
        {
            RefreshDiagnosticLog();
        }
        CopyVersionTextToClipboard(DiagnosticLogPreviewText);
        _a11y.Announce(_loc["Set460_DiagCopied"]);
    }

    public void Cleanup()
    {
        try { _streamAuditCts?.Cancel(); } catch { }
        try { _streamAuditCts?.Dispose(); } catch { }
        _streamAuditCts = null;
        if (_ownsDownloadStatsService)
        {
            _downloadStatsService.Dispose();
        }
    }
}
