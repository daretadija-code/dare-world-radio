// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.ObjectModel;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.ViewModels;

public sealed partial class NavigationItem : ObservableObject
{
    public NavigationSection Section { get; init; }
    public string IconGlyph { get; init; } = string.Empty;
    public string TitleKey { get; init; } = string.Empty;

    [ObservableProperty]
    private string _title = string.Empty;

    public override string ToString() => Title;
}

public sealed record NavigationSnapshot(
    NavigationSection Section,
    string? PrimaryFacetKey,
    string? SecondaryFacetKey,
    string SearchText,
    SearchField SearchField);

public sealed record OptionItem<T>(T Value, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly DatabaseService _db;
    private readonly RadioBrowserApiService _api;
    private readonly RadioPlayerService _player;
    private readonly RecordingService _recorder;
    private readonly ScheduledRecordingService? _scheduledRecorder;
    private readonly FavoritesCloudSyncService? _cloudSync;
    private readonly UpdateService _updater;
    private readonly VoiceCommandService _voice;
    private readonly SettingsService _settings;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly ThemeService _theme;
    private readonly LogService _log;
    private readonly NavigationStateService? _navState;
    private readonly CentralCatalogSyncService _centralCatalogSync;
    private readonly bool _ownsCentralCatalogSync;
    private VersionHistoryService? _versionHistory;
    private bool _versionHistoryPopulated;
    private bool _filterDropdownsLoaded;
    private StationProblemReportService? _adminService;
    private bool _ownsAdminService;

    private CancellationTokenSource? _syncCts;
    private CancellationTokenSource? _searchDebounceCts;
    private CancellationTokenSource? _facetLoadCts;
    private CancellationTokenSource? _queryCts;
    private System.Threading.Timer? _autoRefreshTimer;
    private System.Threading.Timer? _navStateSaveTimer;
    private readonly Stack<NavigationSnapshot> _navHistory = new();
    private bool _suppressFilterReload;
    private bool _suppressFacetReload;
    private bool _suppressFavoriteCategoryReload;
    private long _favoritesLoadVersion;
    private bool _isInitializing = true;
    private bool _isRestoringNavigationState;
    private bool _isUpdateDialogOpen;
    private bool _wasPausedBeforeResume;
    private int _enterToggleInFlight;
    private DateTime _lastEnterToggleUtc = DateTime.MinValue;
    private string _lastEnterToggleKey = string.Empty;
    private string? _pendingRestoreStationUuid;
    private int _pendingRestoreStationIndex;
    private int _pendingRestoreCountryIndex;
    private int _pendingRestorePrimaryIndex;

    /// <summary>
    /// Optional clipboard hook (defaults to WPF Clipboard.SetText). Overridable in automated tests.
    /// </summary>
    public Action<string>? CopyToClipboardAction { get; set; }

    /// <summary>
    /// Optional external URL opener hook (defaults to Process.Start). Overridable in automated tests.
    /// </summary>
    public Action<string>? OpenExternalUrlAction { get; set; }

    /// <summary>
    /// Optional previous version passed via --updated-from when automatically relaunched after an update.
    /// </summary>
    public string? UpdatedFromVersion { get; set; }

    /// <summary>
    /// Optional target version passed via --updated-to when automatically relaunched after an update.
    /// </summary>
    public string? UpdatedToVersion { get; set; }

    /// <summary>
    /// When true (used in unit tests without a running WPF message pump), RunOnUi executes inline.
    /// </summary>
    public bool ForceSynchronousUiUpdates { get; set; }

    public LocalizationService Loc => _loc;
    public SettingsService SettingsService => _settings;
    public DatabaseService DatabaseService => _db;
    public RadioPlayerService PlayerService => _player;
    public RadioBrowserApiService ApiService => _api;
    public RecordingService RecordingService => _recorder;
    public UpdateService UpdateService => _updater;
    public bool IsUpdateDialogOpen => _isUpdateDialogOpen;
    public VoiceCommandService VoiceService => _voice;
    public AccessibilityService AccessibilityService => _a11y;
    public ThemeService ThemeService => _theme;
    public LogService LogService => _log;
    public FavoritesCloudSyncService? CloudSyncService => _cloudSync;

    public event EventHandler? FocusSearchRequested;
    public event EventHandler? FocusStationListRequested;
    public event EventHandler? OpenSettingsDialogRequested;
    public event EventHandler? OpenAboutDialogRequested;
    public event EventHandler? OpenLicenseDialogRequested;
    public event EventHandler? OpenDonationDialogRequested;
    public event EventHandler? OpenCommunityDialogRequested;
    public event Func<UpdateReleaseInfo, bool>? OpenUpdateDialogRequested;
    public event Func<UpdateReleaseInfo, bool, bool>? OpenUpdateDialogWithAutoStartRequested;
    public event Func<UpdateReleaseInfo, bool>? PromptUpdateAvailableRequested;
    public event Action<string, string?, bool>? PostUpdateDialogRequested;
    public event EventHandler? ExitApplicationRequested;
    public event Func<string, string, string?>? TextPromptRequested;
    public event Func<string, string, string, string?>? TextPromptWithDefaultRequested;
    public event Func<string, string?>? BrowseFolderRequested;
    public event Func<string, bool>? ConfirmRequested;
    public event Func<string, string?>? SaveFavoritesFileRequested;
    public event Func<string?>? OpenFavoritesFileRequested;
    public event Func<string[]?>? OpenStationFilesRequested;
    public event Func<FavoritesImportPreview, List<RadioStation>?>? ShowImportPreviewRequested;
    public event EventHandler? OpenSubmitStationRequested;
    public event EventHandler? OpenEqualizerDialogRequested;
    public event EventHandler? OpenNowPlayingDialogRequested;
    public event Action<RadioStation>? ShareStationRequested;
    public event Action<RadioStation>? ReportStationProblemRequested;
    public event EventHandler? OpenAdminReportsRequested;
    public event Action<string?, string?, string?, PlaybackStatus>? MediaDisplayChanged;
    public string? PendingDeepLinkUri { get; set; }

    public ObservableCollection<NavigationItem> NavigationItems { get; } = new();
    public BulkObservableCollection<RadioStation> Stations { get; } = new();
    public BulkObservableCollection<FacetCount> PrimaryFacets { get; } = new();
    public BulkObservableCollection<FacetCount> SecondaryFacets { get; } = new();

    // Home dashboard quick collections
    public BulkObservableCollection<RadioStation> HomePopularStations { get; } = new();
    public BulkObservableCollection<RadioStation> HomeRecentStations { get; } = new();
    public BulkObservableCollection<RadioStation> HomeFavoriteStations { get; } = new();

    // Filter dropdown sources
    public ObservableCollection<OptionItem<SearchField>> SearchFieldOptions { get; } = new();
    public BulkObservableCollection<OptionItem<string>> ContinentFilterOptions { get; } = new();
    public BulkObservableCollection<OptionItem<string>> CountryFilterOptions { get; } = new();
    public BulkObservableCollection<OptionItem<string>> CityFilterOptions { get; } = new();
    public BulkObservableCollection<OptionItem<string>> GenreFilterOptions { get; } = new();
    public BulkObservableCollection<OptionItem<string>> LanguageFilterOptions { get; } = new();
    public BulkObservableCollection<OptionItem<string>> CategoryFilterOptions { get; } = new();
    public ObservableCollection<OptionItem<StationSortBy>> SortOptions { get; } = new();
    public ObservableCollection<int> PageSizeOptions { get; } = new([100, 250, 500, 1000]);
    public IReadOnlyList<VoiceLanguageOption> VoiceLanguageOptions => VoiceCommandService.SupportedVoiceLanguages;

    // Favorites
    public ObservableCollection<FavoriteCategory> FavoriteCategories { get; } = new();
    public ObservableCollection<FavoriteCategory> AssignableCategories { get; } = new();
    public ObservableCollection<DeletedFavoriteEntry> DeletedFavorites { get; } = new();
    public ObservableCollection<OptionItem<FavoriteSortMode>> FavoriteSortOptions { get; } = new();

    // Bulk checkbox multi-selection (unlimited across pages, views & searches)
    private readonly Dictionary<string, RadioStation> _checkedStations = new(StringComparer.OrdinalIgnoreCase);
    public int CheckedStationsCount => _checkedStations.Count;
    public bool HasCheckedStations => _checkedStations.Count > 0;
    public string CheckedStationsSummaryText => _loc.Format("Bulk_SelectedCount", _checkedStations.Count);

    // Unlimited playback queue (unified across all countries & folders when playing favorites)
    private List<RadioStation> _activePlaybackQueue = new();
    private bool _isPlayingFavoritesQueue;
    private readonly AutoSkipCoordinator _autoSkipCoordinator = new();
    public IReadOnlyList<RadioStation> ActivePlaybackQueue => _activePlaybackQueue;
    public bool IsPlayingFavoritesQueue => _isPlayingFavoritesQueue;

    // Central What's New / Version History (Windows + Android)
    public ObservableCollection<VersionReleaseDisplayItem> VersionHistoryItems { get; } = new();
    [ObservableProperty] private VersionReleaseDisplayItem? _selectedVersionHistoryItem;
    [ObservableProperty] private VersionReleaseDisplayItem? _latestVersionDisplayItem;
    [ObservableProperty] private VersionPlatformFilter _versionPlatformFilter = VersionPlatformFilter.All;
    [ObservableProperty] private bool _showAllVersionHistory;
    public bool IsLatestVersionSummaryOnly => !ShowAllVersionHistory;
    public bool HasLatestVersionBanner => LatestVersionDisplayItem is not null;
    public string LatestVersionBannerTitle => LatestVersionDisplayItem is null
        ? _loc["Nav_WhatsNew"]
        : _loc.Format("WhatsNew_HomeBannerTitle", LatestVersionDisplayItem.Version, LatestVersionDisplayItem.ReleaseDate);
    public string LatestVersionBannerSummary => LatestVersionDisplayItem?.Summary ?? string.Empty;
    public string LatestVersionDetailsText => LatestVersionDisplayItem?.FormattedDetails ?? string.Empty;
    public string SelectedVersionDetailsText => SelectedVersionHistoryItem?.FormattedDetails ?? LatestVersionDetailsText;
    public string ToggleAllVersionHistoryButtonText => ShowAllVersionHistory
        ? _loc["WhatsNew_Btn_HideOlder"]
        : _loc.Format("WhatsNew_Btn_ViewAllChanges", VersionHistoryItems.Count);
    public bool IsVersionFilterAll => VersionPlatformFilter == VersionPlatformFilter.All;
    public bool IsVersionFilterWindows => VersionPlatformFilter == VersionPlatformFilter.Windows;
    public bool IsVersionFilterAndroid => VersionPlatformFilter == VersionPlatformFilter.Android;
    public bool IsVersionFilterLinux => VersionPlatformFilter == VersionPlatformFilter.Linux;
    public bool IsVersionFilterShared => VersionPlatformFilter == VersionPlatformFilter.Shared;
    public VersionHistoryService VersionHistoryService => _versionHistory ??= new VersionHistoryService(_log);

    [ObservableProperty] private OptionItem<FavoriteSortMode>? _selectedFavoriteSortOption;
    [ObservableProperty] private DeletedFavoriteEntry? _selectedDeletedFavorite;
    [ObservableProperty] private bool _isDeletedFavoritesPanelVisible;
    public bool HasDeletedFavorites => DeletedFavorites.Count > 0;

    public bool ShowEmptyStationListNotice => IsStationBrowseView && !IsLoadingContent && Stations.Count == 0;
    public string EmptyStationListMessage
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SearchText))
                return _loc.Format("Search_NoResultsMessage", SearchText.Trim());
            if (ActiveSection == NavigationSection.Favorites)
                return _loc["Fav_EmptyMessage"];
            return _loc["Search_NoStationsInView"];
        }
    }

    // History
    public ObservableCollection<ListeningHistoryEntry> HistoryEntries { get; } = new();

    // Custom stations
    public ObservableCollection<RadioStation> CustomStations { get; } = new();

    // Recordings
    public ObservableCollection<RecordingItem> Recordings { get; } = new();
    public ObservableCollection<OptionItem<RecordingFormat>> RecordingFormatOptions { get; } = new();
    public ObservableCollection<OptionItem<RecordingMode>> RecordingModeOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> RecordingBitrateOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> RecordingSegmentOptions { get; } = new();

    [ObservableProperty] private NavigationItem? _selectedNavItem;
    [ObservableProperty] private NavigationSection _activeSection = NavigationSection.Home;
    [ObservableProperty] private string _sectionHeaderTitle = string.Empty;

    [ObservableProperty] private RadioStation? _selectedStation;
    [ObservableProperty] private FacetCount? _selectedPrimaryFacet;
    [ObservableProperty] private FacetCount? _selectedSecondaryFacet;
    [ObservableProperty] private FavoriteCategory? _selectedFavoriteCategory;
    [ObservableProperty] private FavoriteCategory? _targetAssignCategory;
    [ObservableProperty] private ListeningHistoryEntry? _selectedHistoryEntry;
    [ObservableProperty] private RadioStation? _selectedCustomStation;
    [ObservableProperty] private RecordingItem? _selectedRecording;

    // Search & Filters
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private OptionItem<SearchField>? _selectedSearchField;
    [ObservableProperty] private OptionItem<string>? _selectedContinentFilter;
    [ObservableProperty] private OptionItem<string>? _selectedCountryFilter;
    [ObservableProperty] private OptionItem<string>? _selectedCityFilter;
    [ObservableProperty] private OptionItem<string>? _selectedGenreFilter;
    [ObservableProperty] private OptionItem<string>? _selectedLanguageFilter;
    [ObservableProperty] private OptionItem<string>? _selectedCategoryFilter;
    [ObservableProperty] private bool _onlyWorkingStations = true;
    [ObservableProperty] private OptionItem<StationSortBy>? _selectedSortOption;
    [ObservableProperty] private int _selectedPageSize = 250;
    [ObservableProperty] private PopularSubMode _popularMode = PopularSubMode.MostPopular;

    // Pagination
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalMatchingStations;
    [ObservableProperty] private string _pageSummaryText = string.Empty;
    [ObservableProperty] private bool _canGoPreviousPage;
    [ObservableProperty] private bool _canGoNextPage;

    // Home Stats
    [ObservableProperty] private int _totalStationsCount;
    [ObservableProperty] private int _totalCountriesCount;
    [ObservableProperty] private int _totalFavoritesCount;
    [ObservableProperty] private string _lastSyncDisplay = string.Empty;

    // Sync / Loading / Status / Banner
    [ObservableProperty] private bool _isSyncing;
    [ObservableProperty] private string _syncProgressText = string.Empty;
    [ObservableProperty] private bool _isLoadingContent;
    [ObservableProperty] private string _loadingStatusText = string.Empty;
    [ObservableProperty] private string _notificationMessage = string.Empty;
    [ObservableProperty] private bool _isNotificationError;
    [ObservableProperty] private bool _hasNotification;
    [ObservableProperty] private bool _isAdminAuthenticated;
    [ObservableProperty] private string _adminLoginName = string.Empty;

    // Player UI properties
    [ObservableProperty] private RadioStation? _currentStation;
    [ObservableProperty] private string _currentStationName = string.Empty;
    [ObservableProperty] private string _currentStationLocation = string.Empty;
    [ObservableProperty] private string _currentStationGenre = string.Empty;
    [ObservableProperty] private string _currentStationFormat = string.Empty;
    [ObservableProperty] private string _currentAudioQualityAccessibleLabel = string.Empty;
    [ObservableProperty] private string _nowPlayingText = string.Empty;
    [ObservableProperty] private string _nowPlayingArtist = string.Empty;
    [ObservableProperty] private string _nowPlayingSongTitle = string.Empty;
    [ObservableProperty] private string _nowPlayingAccessibleLabel = string.Empty;
    [ObservableProperty] private string _playbackStatusText = string.Empty;
    [ObservableProperty] private string _elapsedTimeText = "00:00:00";
    [ObservableProperty] private int _volume = 70;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private bool _isCurrentStationFavorite;
    [ObservableProperty] private bool _isCompactMode;
    [ObservableProperty] private bool _enableVisualAnimations = true;

    public bool IsAudioEqualizerActive => _player.Status == PlaybackStatus.Playing;
    public string CompactModeButtonText => IsCompactMode ? _loc["Btn_FullMode"] : _loc["Btn_CompactMode"];

    partial void OnIsCompactModeChanged(bool value)
    {
        OnPropertyChanged(nameof(CompactModeButtonText));
        OnPropertyChanged(nameof(IsLegacySidebarVisible));
    }
    [ObservableProperty] private bool _saveListeningHistory = true;

    // My Radio Stations form fields
    [ObservableProperty] private string _customEditUuid = string.Empty;
    [ObservableProperty] private string _customName = string.Empty;
    [ObservableProperty] private string _customUrl = string.Empty;
    [ObservableProperty] private string _customCountry = string.Empty;
    [ObservableProperty] private string _customCity = string.Empty;
    [ObservableProperty] private string _customGenre = string.Empty;
    [ObservableProperty] private string _customLanguage = string.Empty;
    [ObservableProperty] private string _streamTestStatus = string.Empty;
    [ObservableProperty] private bool _isTestingStream;
    [ObservableProperty] private bool _isDiscoveringWebsiteStreams;
    [ObservableProperty] private DiscoveredAudioStream? _selectedDiscoveredStream;
    public ObservableCollection<DiscoveredAudioStream> DiscoveredWebsiteStreams { get; } = new();
    public bool HasMultipleDiscoveredStreams => DiscoveredWebsiteStreams.Count > 1;

    // Recording UI properties
    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private bool _isRecordingPaused;
    [ObservableProperty] private string _recordingStatusText = string.Empty;
    [ObservableProperty] private string _recordingDurationText = "00:00:00";
    [ObservableProperty] private string _recordingFileSizeText = string.Empty;
    [ObservableProperty] private string _recordingStationName = string.Empty;
    [ObservableProperty] private string _recordingDirectory = string.Empty;
    [ObservableProperty] private string _customRecordingName = string.Empty;
    [ObservableProperty] private OptionItem<RecordingFormat>? _selectedRecordingFormat;
    [ObservableProperty] private OptionItem<RecordingMode>? _selectedRecordingMode;
    [ObservableProperty] private OptionItem<int>? _selectedRecordingBitrate;
    [ObservableProperty] private OptionItem<int>? _selectedRecordingSegment;
    public bool IsRecordingSessionActive => IsRecording || IsRecordingPaused;
    public bool IsMp3RecordingSelected => (SelectedRecordingFormat?.Value ?? RecordingFormat.Mp3) == RecordingFormat.Mp3;
    public bool IsBitrateEnabled => !IsRecordingSessionActive &&
        (SelectedRecordingFormat?.Value ?? RecordingFormat.Mp3) is RecordingFormat.Mp3 or RecordingFormat.Aac or RecordingFormat.Ogg;
    public string RecordingPauseResumeText => IsRecordingPaused ? _loc["Rec_Btn_Resume"] : _loc["Rec_Btn_Pause"];

    // Auto-Update UI properties
    [ObservableProperty] private bool _isCheckingUpdates;
    [ObservableProperty] private bool _hasUpdateAvailable;
    [ObservableProperty] private string _updateAvailableBannerText = string.Empty;
    private UpdateReleaseInfo? _availableUpdateRelease;

    // Voice Commands UI properties
    [ObservableProperty] private bool _isVoicePanelVisible;
    [ObservableProperty] private bool _isVoiceListening;
    [ObservableProperty] private string _voiceStatusText = string.Empty;
    [ObservableProperty] private string _lastVoiceCommandText = string.Empty;
    [ObservableProperty] private string _manualVoiceCommandInput = string.Empty;
    [ObservableProperty] private VoiceLanguageOption? _selectedVoiceLanguage;
    [ObservableProperty] private bool _isCheckingSelectedStream;

    // View layout visibility helpers
    public bool CanGoBack => _navHistory.Count > 0;
    public bool IsHomeView => ActiveSection == NavigationSection.Home;
    public bool IsStationBrowseView => ActiveSection is NavigationSection.AllStations
        or NavigationSection.RadioNetworks
        or NavigationSection.Countries
        or NavigationSection.Continents
        or NavigationSection.Cities
        or NavigationSection.Genres
        or NavigationSection.Languages
        or NavigationSection.Categories
        or NavigationSection.Popular
        or NavigationSection.Favorites
        or NavigationSection.RecentlyPlayed;
    public bool IsFilterBarVisible => ActiveSection is NavigationSection.AllStations or NavigationSection.Popular;
    public bool IsFacetPaneVisible => ActiveSection is NavigationSection.RadioNetworks
        or NavigationSection.Countries
        or NavigationSection.Continents
        or NavigationSection.Cities
        or NavigationSection.Genres
        or NavigationSection.Languages
        or NavigationSection.Categories;
    public bool IsSecondaryFacetPaneVisible =>
        ActiveSection == NavigationSection.Continents ||
        (ActiveSection == NavigationSection.Countries && CountryMenuOrganizer.IsXyuGroup(SelectedPrimaryFacet));
    public bool IsPopularTabsVisible => ActiveSection == NavigationSection.Popular;
    public bool IsFavoritesToolbarVisible => ActiveSection == NavigationSection.Favorites;
    public bool IsPaginationVisible => ActiveSection is NavigationSection.AllStations
        or NavigationSection.Countries
        or NavigationSection.Continents
        or NavigationSection.Cities
        or NavigationSection.Genres
        or NavigationSection.Languages
        or NavigationSection.Categories
        or NavigationSection.Popular;
    public bool IsMyStationsView => ActiveSection == NavigationSection.MyStations;
    public bool IsRecordingsView => ActiveSection == NavigationSection.Recordings;
    public bool IsHistoryView => ActiveSection == NavigationSection.History;
    public bool IsWhatsNewView => ActiveSection == NavigationSection.WhatsNew;

    public string PrimaryFacetHeader => ActiveSection switch
    {
        NavigationSection.RadioNetworks => _loc["Nav_RadioNetworks"],
        NavigationSection.Continents => _loc["Nav_Continents"],
        NavigationSection.Countries => _loc["Nav_Countries"],
        NavigationSection.Cities => _loc["Nav_Cities"],
        NavigationSection.Genres => _loc["Nav_Genres"],
        NavigationSection.Languages => _loc["Nav_Languages"],
        NavigationSection.Categories => _loc["Nav_Categories"],
        _ => SectionHeaderTitle
    };

    public string SecondaryFacetHeader => ActiveSection switch
    {
        NavigationSection.Continents when SelectedPrimaryFacet is not null =>
            $"{_loc["Nav_Countries"]} — {SelectedPrimaryFacet.DisplayName}",
        NavigationSection.Countries when CountryMenuOrganizer.IsXyuGroup(SelectedPrimaryFacet) =>
            $"{CountryMenuOrganizer.XyuGroupDisplayName} — {_loc["Nav_Countries"]}",
        _ => _loc["Nav_Countries"]
    };

    public string StationListAccessibleName
    {
        get
        {
            if (ActiveSection is NavigationSection.Continents or NavigationSection.Countries)
            {
                if (IsSecondaryFacetPaneVisible && SelectedSecondaryFacet is not null && !string.IsNullOrWhiteSpace(SelectedSecondaryFacet.Key))
                    return $"{_loc["Col_Station"]} — {SelectedSecondaryFacet.DisplayName}";
                if (SelectedPrimaryFacet is not null)
                    return $"{_loc["Col_Station"]} — {SelectedPrimaryFacet.DisplayName}";
            }
            else if (IsFacetPaneVisible && SelectedPrimaryFacet is not null)
            {
                return $"{_loc["Col_Station"]} — {SelectedPrimaryFacet.DisplayName}";
            }
            return _loc["Nav_AllStations"];
        }
    }

    public MainViewModel(
        DatabaseService db,
        RadioBrowserApiService api,
        RadioPlayerService player,
        RecordingService recorder,
        UpdateService updater,
        VoiceCommandService voice,
        SettingsService settings,
        LocalizationService loc,
        AccessibilityService a11y,
        ThemeService theme,
        LogService log,
        NavigationStateService? navState = null,
        CentralCatalogSyncService? centralCatalogSync = null,
        ScheduledRecordingService? scheduledRecorder = null,
        FavoritesCloudSyncService? cloudSync = null)
    {
        _db = db;
        _api = api;
        _player = player;
        _recorder = recorder;
        _scheduledRecorder = scheduledRecorder;
        _cloudSync = cloudSync;
        _updater = updater;
        _voice = voice;
        _settings = settings;
        _loc = loc;
        _a11y = a11y;
        _theme = theme;
        _log = log;
        _navState = navState;
        if (centralCatalogSync is not null)
        {
            _centralCatalogSync = centralCatalogSync;
            _ownsCentralCatalogSync = false;
        }
        else
        {
            _centralCatalogSync = new CentralCatalogSyncService(_db, _log);
            _ownsCentralCatalogSync = true;
        }
        // Defer parsing 860 KB version-history.json and instantiating 530+ non-virtualized What's New
        // controls until the user opens What's New (prevents WPF startup UI/UIA freeze with NVDA).

        var startupVol = _settings.Current.RestoreLastVolumeOnStartup
            ? _settings.Current.LastVolume
            : _settings.Current.DefaultVolume;
        _volume = Math.Clamp(startupVol, 0, 100);
        _saveListeningHistory = _settings.Current.SaveListeningHistory;
        _onlyWorkingStations = _settings.Current.OnlyWorkingStations;
        _isCompactMode = _settings.Current.CompactMode;
        _enableVisualAnimations = _settings.Current.EnableVisualAnimations;
        InitializeVersion400State();
        _currentStationName = _loc["Player_NoStation"];
        _playbackStatusText = _loc["Status_Stopped"];
        _recordingStatusText = _loc["Rec_Status_Idle"];
        _recordingDirectory = _recorder.GetEffectiveRecordingsDirectory();
        _voiceStatusText = _loc["Voice_Status_Off"];
        _selectedVoiceLanguage = VoiceLanguageOptions.FirstOrDefault(v =>
            v.Code.Equals(_settings.Current.VoiceRecognitionLanguage, StringComparison.OrdinalIgnoreCase)) ?? VoiceLanguageOptions[0];
        _voice.SetLanguage(_selectedVoiceLanguage.Code);

        BuildNavigationItems();
        RebuildSearchFieldOptions();
        RebuildSortOptions();
        RebuildFavoriteSortOptions();
        RebuildRecordingOptions();
        Stations.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ShowEmptyStationListNotice));
            OnPropertyChanged(nameof(EmptyStationListMessage));
        };
        SelectedNavItem = NavigationItems[0];

        _player.StateChanged += OnPlayerStateChanged;
        _player.AudioQualityChanged += OnPlayerAudioQualityChanged;
        _player.NowPlayingChanged += OnPlayerNowPlayingChanged;
        _player.NowPlayingInfoChanged += OnPlayerNowPlayingInfoChanged;
        _player.MetadataAvailabilityChanged += OnPlayerMetadataAvailabilityChanged;
        _player.ElapsedChanged += OnPlayerElapsedChanged;
        _player.VolumeChanged += OnPlayerVolumeChanged;
        _player.MuteChanged += OnPlayerMuteChanged;
        _recorder.StateChanged += OnRecorderStateChanged;
        _recorder.ProgressUpdated += OnRecorderProgressUpdated;
        _voice.StatusChanged += OnVoiceStatusChanged;
        _voice.CommandRecognized += OnVoiceCommandRecognized;
        _loc.LanguageChanged += OnLanguageChanged;
    }

    public async Task InitializeAsync()
    {
        try
        {
            // Kick off non-blocking GitHub version check immediately in parallel with startup loading
            Task<UpdateCheckResult>? prefetchedUpdateTask = _settings.Current.CheckUpdatesOnStartup
                ? SafePrefetchStartupUpdateCheckAsync()
                : null;

            await _db.InitializeAsync();
            // 3.8.2: Self-heal favorite stream URLs via stable station_uuid while strictly preserving all favorites
            try { await _db.ReconcileFavoritesWithCatalogAsync(); }
            catch (Exception ex) { _log.Warn($"Favorite catalog reconciliation warning: {ex.Message}"); }
            // Do NOT eagerly initialize LibVLC/WASAPI during app startup: opening a WASAPI mmdevice
            // session while NVDA announces the newly opened window can trigger WASAPI Audio Ducking freezes.
            // LibVLC initializes seamlessly on-demand when the user starts playback (or AutoConnectLastStation runs).

            await LoadFavoriteCategoriesAsync();
            await RefreshStatsAndHomeAsync();

            _isInitializing = false;

            var stats = await _db.GetStatsAsync();
            if (stats.TotalStations == 0)
            {
                // First run: automatically download global catalog from Radio Browser API
                await RefreshDatabaseAsync(announceIfEmpty: true);
            }
            else if (IsAutoRefreshDue(stats.LastSyncUtc))
            {
                _ = RefreshDatabaseAsync(announceIfEmpty: false);
            }

            StartAutoRefreshTimer();
            RefreshRecordings();

            // Non-blocking check for saved administrator session (controls visibility of admin-only context menu actions)
            _ = RefreshAdminAuthStateAsync();

            // Non-blocking check for central shared catalog updates (same GitHub catalog as Android)
            if (_settings.Current.AutoRefreshDatabase)
            {
                _ = CheckCentralCatalogUpdateBackgroundAsync();
            }

            // Restore saved navigation position (tab, continent, country, city, station cursor) using language-independent IDs
            if (_settings.Current.RememberNavigationPosition && _navState is not null && _navState.HasSavedState)
            {
                await RestoreSavedNavigationStateAsync(_navState.Current);
            }

            // Strictly verify post-update startup, clean old auto-downloaded installer packages ONLY after confirmation,
            // and show the accessible localized post-update confirmation (or failure/rollback) dialog.
            var postUpdate = _updater.VerifyAndFinalizePostUpdate(UpdatedFromVersion, UpdatedToVersion);
            if (postUpdate.HasPostUpdateEvent)
            {
                if (postUpdate.IsSuccess)
                {
                    var primaryMsg = _loc["Update_SuccessDialogMessage"];
                    var detailMsg = _loc.Format("Update_Msg_CompletedSuccess", postUpdate.RunningVersion);
                    ShowNotification(detailMsg, isError: false);
                    _a11y.Announce(primaryMsg);
                    RunOnUi(() => PostUpdateDialogRequested?.Invoke(primaryMsg, detailMsg, false));
                }
                else
                {
                    var failMsg = postUpdate.RolledBack && !string.IsNullOrWhiteSpace(postUpdate.TargetVersion) && !string.IsNullOrWhiteSpace(postUpdate.PreviousVersion)
                        ? _loc.Format("Update_Msg_FailedRolledBack", postUpdate.TargetVersion, postUpdate.PreviousVersion)
                        : _loc["Update_Err_InstallFailed"];
                    ShowNotification(failMsg, isError: true);
                    _a11y.AnnounceError(failMsg);
                    RunOnUi(() => PostUpdateDialogRequested?.Invoke(failMsg, postUpdate.ErrorDetail, true));
                }
            }

            if (_settings.Current.CheckUpdatesOnStartup && !postUpdate.HasPostUpdateEvent)
            {
                _ = CheckForUpdatesStartupAsync(prefetchedUpdateTask);
            }

            if (_cloudSync is not null && _cloudSync.IsSignedIn && _settings.Current.AutoSyncFavoritesOnStartup)
            {
                _ = RunStartupCloudSyncAsync();
            }

            if (_settings.Current.AutoFocusSearchOnStartup)
            {
                RunOnUi(() => FocusSearchRequested?.Invoke(this, EventArgs.Empty));
            }

            if (!string.IsNullOrWhiteSpace(PendingDeepLinkUri))
            {
                var uri = PendingDeepLinkUri;
                PendingDeepLinkUri = null;
                await OpenDeepLinkAsync(uri);
            }
            else if (_settings.Current.AutoConnectLastStation)
            {
                await TryAutoPlayLastStationAsync();
            }
        }
        catch (Exception ex)
        {
            _log.Error("Application initialization failed.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
        }
    }

    private void BuildNavigationItems()
    {
        NavigationItems.Clear();
        (NavigationSection Sec, string Glyph, string Key)[] items =
        [
            (NavigationSection.Home, "⌂", "Nav_Home"),
            (NavigationSection.AllStations, "📻", "Nav_AllStations"),
            (NavigationSection.RadioNetworks, "📡", "Nav_RadioNetworks"),
            (NavigationSection.Countries, "🌍", "Nav_Countries"),
            (NavigationSection.Continents, "🧭", "Nav_Continents"),
            (NavigationSection.Cities, "🏙", "Nav_Cities"),
            (NavigationSection.Genres, "🎵", "Nav_Genres"),
            (NavigationSection.Languages, "🗣", "Nav_Languages"),
            (NavigationSection.Categories, "🗂", "Nav_Categories"),
            (NavigationSection.Popular, "🔥", "Nav_Popular"),
            (NavigationSection.Favorites, "★", "Nav_Favorites"),
            (NavigationSection.RecentlyPlayed, "⏱", "Nav_RecentlyPlayed"),
            (NavigationSection.MyStations, "➕", "Nav_MyStations"),
            (NavigationSection.Recordings, "⏺", "Nav_Recordings"),
            (NavigationSection.History, "📜", "Nav_History"),
            (NavigationSection.Settings, "⚙", "Nav_Settings"),
            (NavigationSection.Support, "❤", "Nav_Support"),
            (NavigationSection.About, "ℹ", "Nav_About"),
            (NavigationSection.License, "⚖", "Nav_License"),
            (NavigationSection.WhatsNew, "✨", "Nav_WhatsNew"),
            (NavigationSection.Community, "👥", "Nav_Community")
        ];

        foreach (var (sec, glyph, key) in items)
        {
            NavigationItems.Add(new NavigationItem
            {
                Section = sec,
                IconGlyph = glyph,
                TitleKey = key,
                Title = _loc[key]
            });
        }
        SectionHeaderTitle = _loc["Nav_Home"];
    }

    private void RebuildSearchFieldOptions()
    {
        var currentField = SelectedSearchField?.Value ?? SearchField.All;
        SearchFieldOptions.Clear();
        SearchFieldOptions.Add(new OptionItem<SearchField>(SearchField.All, _loc["Search_Scope_All"]));
        SearchFieldOptions.Add(new OptionItem<SearchField>(SearchField.Name, _loc["Search_Scope_Name"]));
        SearchFieldOptions.Add(new OptionItem<SearchField>(SearchField.Country, _loc["Search_Scope_Country"]));
        SearchFieldOptions.Add(new OptionItem<SearchField>(SearchField.City, _loc["Search_Scope_City"]));
        SearchFieldOptions.Add(new OptionItem<SearchField>(SearchField.Genre, _loc["Search_Scope_Genre"]));
        SearchFieldOptions.Add(new OptionItem<SearchField>(SearchField.Language, _loc["Search_Scope_Language"]));
        _suppressFilterReload = true;
        SelectedSearchField = SearchFieldOptions.FirstOrDefault(o => o.Value == currentField) ?? SearchFieldOptions[0];
        _suppressFilterReload = false;
    }

    private void RebuildSortOptions()
    {
        var currentSort = SelectedSortOption?.Value ?? StationSortBy.Popularity;
        SortOptions.Clear();
        SortOptions.Add(new OptionItem<StationSortBy>(StationSortBy.Popularity, _loc["Sort_Popularity"]));
        SortOptions.Add(new OptionItem<StationSortBy>(StationSortBy.Name, _loc["Sort_Name"]));
        SortOptions.Add(new OptionItem<StationSortBy>(StationSortBy.Listeners, _loc["Sort_Listeners"]));
        SortOptions.Add(new OptionItem<StationSortBy>(StationSortBy.RecentlyAdded, _loc["Sort_RecentlyAdded"]));
        _suppressFilterReload = true;
        SelectedSortOption = SortOptions.FirstOrDefault(o => o.Value == currentSort) ?? SortOptions[0];
        _suppressFilterReload = false;
    }

    private void RebuildFavoriteSortOptions()
    {
        var currentFavSort = SelectedFavoriteSortOption?.Value ?? _settings.Current.FavoriteSortMode;
        FavoriteSortOptions.Clear();
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.AddedNewestFirst, _loc["Fav_Sort_NewestFirst"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.AddedOldestFirst, _loc["Fav_Sort_OldestFirst"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.NameAsc, _loc["Fav_Sort_NameAsc"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.NameDesc, _loc["Fav_Sort_NameDesc"]));
        FavoriteSortOptions.Add(new OptionItem<FavoriteSortMode>(FavoriteSortMode.Manual, _loc["Fav_Sort_Manual"]));
        _suppressFavoriteCategoryReload = true;
        SelectedFavoriteSortOption = FavoriteSortOptions.FirstOrDefault(o => o.Value == currentFavSort) ?? FavoriteSortOptions[0];
        _suppressFavoriteCategoryReload = false;
    }

    partial void OnSelectedFavoriteSortOptionChanged(OptionItem<FavoriteSortMode>? value)
    {
        if (value is null || _suppressFavoriteCategoryReload) return;
        if (_settings.Current.FavoriteSortMode != value.Value)
        {
            _settings.Current.FavoriteSortMode = value.Value;
            try { _settings.Save(_settings.Current); } catch { }
        }
        if (!_isInitializing)
        {
            _ = RefreshStatsAndHomeAsync();
            if (ActiveSection == NavigationSection.Favorites)
            {
                _ = LoadFavoritesListAsync();
            }
            _a11y.Announce($"{_loc["Fav_SortLabel"]}: {value.DisplayName}");
        }
    }

    partial void OnIsLoadingContentChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowEmptyStationListNotice));
        OnPropertyChanged(nameof(EmptyStationListMessage));
    }

    private void RebuildRecordingOptions()
    {
        var currentFormat = SelectedRecordingFormat?.Value ?? _settings.Current.RecordingFormat;
        var currentMode = SelectedRecordingMode?.Value ?? _settings.Current.RecordingMode;
        var currentBitrate = SelectedRecordingBitrate?.Value ?? _settings.Current.RecordingBitrateKbps;
        var currentSegment = SelectedRecordingSegment?.Value ?? _settings.Current.RecordingSegmentMinutes;

        RecordingFormatOptions.Clear();
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Mp3, _loc["Rec_Format_Mp3"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Aac, _loc["Rec_Format_Aac"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Ogg, _loc["Rec_Format_Ogg"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Wav, _loc["Rec_Format_Wav"]));
        RecordingFormatOptions.Add(new OptionItem<RecordingFormat>(RecordingFormat.Avi, _loc["Rec_Format_Avi"]));

        RecordingModeOptions.Clear();
        RecordingModeOptions.Add(new OptionItem<RecordingMode>(RecordingMode.SingleFile, _loc["Rec_Mode_SingleFile"]));
        RecordingModeOptions.Add(new OptionItem<RecordingMode>(RecordingMode.SplitByTrack, _loc["Rec_Mode_SplitByTrack"]));

        RecordingBitrateOptions.Clear();
        RecordingBitrateOptions.Add(new OptionItem<int>(128, "128 kbps"));
        RecordingBitrateOptions.Add(new OptionItem<int>(192, "192 kbps"));
        RecordingBitrateOptions.Add(new OptionItem<int>(320, _loc["Rec_Bitrate_320"]));

        RecordingSegmentOptions.Clear();
        RecordingSegmentOptions.Add(new OptionItem<int>(0, _loc["Rec_Segment_Off"]));
        RecordingSegmentOptions.Add(new OptionItem<int>(30, _loc.Format("Rec_Segment_Minutes", 30)));
        RecordingSegmentOptions.Add(new OptionItem<int>(60, _loc.Format("Rec_Segment_Minutes", 60)));
        RecordingSegmentOptions.Add(new OptionItem<int>(120, _loc.Format("Rec_Segment_Minutes", 120)));

        SelectedRecordingFormat = RecordingFormatOptions.FirstOrDefault(o => o.Value == currentFormat) ?? RecordingFormatOptions[0];
        SelectedRecordingMode = RecordingModeOptions.FirstOrDefault(o => o.Value == currentMode) ?? RecordingModeOptions[0];
        SelectedRecordingBitrate = RecordingBitrateOptions.FirstOrDefault(o => o.Value == currentBitrate) ?? RecordingBitrateOptions[1];
        SelectedRecordingSegment = RecordingSegmentOptions.FirstOrDefault(o => o.Value == currentSegment) ?? RecordingSegmentOptions[0];
        OnPropertyChanged(nameof(IsMp3RecordingSelected));
        OnPropertyChanged(nameof(IsBitrateEnabled));
        OnPropertyChanged(nameof(IsRecordingSegmentEnabled));
        OnPropertyChanged(nameof(RecordingPauseResumeText));
    }

    public bool IsRecordingSegmentEnabled =>
        !IsRecordingSessionActive && (SelectedRecordingMode?.Value ?? RecordingMode.SingleFile) == RecordingMode.SingleFile;

    partial void OnSelectedRecordingModeChanged(OptionItem<RecordingMode>? value)
    {
        OnPropertyChanged(nameof(IsRecordingSegmentEnabled));
        if (value is not null && !_isInitializing && _settings.Current.RecordingMode != value.Value)
        {
            _settings.Current.RecordingMode = value.Value;
            try { _settings.Save(_settings.Current); } catch { }
        }
    }

    partial void OnSelectedRecordingFormatChanged(OptionItem<RecordingFormat>? value)
    {
        OnPropertyChanged(nameof(IsMp3RecordingSelected));
        OnPropertyChanged(nameof(IsBitrateEnabled));
        if (value is not null && !_isInitializing && _settings.Current.RecordingFormat != value.Value)
        {
            _settings.Current.RecordingFormat = value.Value;
            try { _settings.Save(_settings.Current); } catch { }
        }
    }

    partial void OnSelectedRecordingBitrateChanged(OptionItem<int>? value)
    {
        if (value is not null && !_isInitializing && _settings.Current.RecordingBitrateKbps != value.Value)
        {
            _settings.Current.RecordingBitrateKbps = value.Value;
            try { _settings.Save(_settings.Current); } catch { }
        }
    }

    partial void OnSelectedRecordingSegmentChanged(OptionItem<int>? value)
    {
        if (value is not null && !_isInitializing && _settings.Current.RecordingSegmentMinutes != value.Value)
        {
            _settings.Current.RecordingSegmentMinutes = value.Value;
            try { _settings.Save(_settings.Current); } catch { }
        }
    }

    partial void OnIsRecordingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsRecordingSessionActive));
        OnPropertyChanged(nameof(IsBitrateEnabled));
        OnPropertyChanged(nameof(IsRecordingSegmentEnabled));
    }

    partial void OnIsRecordingPausedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsRecordingSessionActive));
        OnPropertyChanged(nameof(IsBitrateEnabled));
        OnPropertyChanged(nameof(IsRecordingSegmentEnabled));
        OnPropertyChanged(nameof(RecordingPauseResumeText));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            foreach (var item in NavigationItems)
                item.Title = _loc[item.TitleKey];

            var activeNav = NavigationItems.FirstOrDefault(n => n.Section == ActiveSection);
            if (activeNav is not null) SectionHeaderTitle = activeNav.Title;

            RebuildSearchFieldOptions();
            RebuildSortOptions();
            RebuildFavoriteSortOptions();
            RebuildRecordingOptions();
            if (_versionHistoryPopulated || ActiveSection == NavigationSection.WhatsNew)
            {
                RebuildVersionHistory();
            }
            OnPropertyChanged(nameof(EmptyStationListMessage));
            OnPropertyChanged(nameof(CheckedStationsSummaryText));
            OnPropertyChanged(nameof(PrimaryFacetHeader));
            OnPropertyChanged(nameof(SecondaryFacetHeader));
            OnPropertyChanged(nameof(StationListAccessibleName));
            if (!IsRecording)
            {
                RecordingStatusText = _loc["Rec_Status_Idle"];
            }
            if (_availableUpdateRelease is not null)
            {
                UpdateAvailableBannerText = _loc.Format("Update_Banner_Available", _availableUpdateRelease.Version);
            }
            if (CurrentStation is null)
            {
                CurrentStationName = _loc["Player_NoStation"];
            }
            else
            {
                CurrentStation.RefreshLocalizedProperties();
                CurrentStationLocation = CurrentStation.DisplayLocation;
            }

            foreach (var s in Stations) s.RefreshLocalizedProperties();
            foreach (var s in HomePopularStations) s.RefreshLocalizedProperties();
            foreach (var s in HomeRecentStations) s.RefreshLocalizedProperties();
            foreach (var s in HomeFavoriteStations) s.RefreshLocalizedProperties();
            foreach (var s in CustomStations) s.RefreshLocalizedProperties();

            UpdatePlaybackStatusLocalization(_player.Status);
            NotifyPlayStopButtonStateChanged();
            PageSummaryText = _loc.Format("Page_Format", CurrentPage, TotalPages, $"{TotalMatchingStations:N0}");
            _ = LoadFilterDropdownsAsync();
            _ = RefreshStatsAndHomeAsync();
            if (ActiveSection is NavigationSection.Countries or NavigationSection.Continents or NavigationSection.Cities or NavigationSection.Categories)
            {
                _ = LoadActiveSectionAsync();
            }
            UpdateVoiceStatusLocalization(_voice.Status);
        });
    }

    public static bool IsDialogSection(NavigationSection section) =>
        section is NavigationSection.Settings or NavigationSection.Support or NavigationSection.About or NavigationSection.License or NavigationSection.Community;

    public bool SuppressAutoOpenDialogNav { get; set; }

    public void ActivateNavigationItem(NavigationItem? item)
    {
        if (item is null) return;
        if (item.Section == NavigationSection.Settings)
        {
            OpenSettingsDialogRequested?.Invoke(this, EventArgs.Empty);
            RestoreNavSelectionToActive();
            return;
        }
        if (item.Section == NavigationSection.Support)
        {
            OpenDonationDialogRequested?.Invoke(this, EventArgs.Empty);
            RestoreNavSelectionToActive();
            return;
        }
        if (item.Section == NavigationSection.About)
        {
            OpenAboutDialogRequested?.Invoke(this, EventArgs.Empty);
            RestoreNavSelectionToActive();
            return;
        }
        if (item.Section == NavigationSection.License)
        {
            OpenLicenseDialogRequested?.Invoke(this, EventArgs.Empty);
            RestoreNavSelectionToActive();
            return;
        }
        if (item.Section == NavigationSection.Community)
        {
            OpenCommunityDialogRequested?.Invoke(this, EventArgs.Empty);
            RestoreNavSelectionToActive();
            return;
        }

        SelectedNavItem = item;
    }

    private void RestoreNavSelectionToActive()
    {
        var restore = NavigationItems.FirstOrDefault(n => n.Section == ActiveSection);
        if (restore is not null && restore != SelectedNavItem)
        {
            RunOnUi(() => SelectedNavItem = restore);
        }
    }

    partial void OnSelectedNavItemChanged(NavigationItem? value)
    {
        if (value is null) return;

        if (IsDialogSection(value.Section))
        {
            if (!SuppressAutoOpenDialogNav)
            {
                ActivateNavigationItem(value);
            }
            return;
        }

        if (ActiveSection != value.Section)
        {
            PushNavigationSnapshot();
        }

        ActiveSection = value.Section;
        SectionHeaderTitle = value.Title;
        NotifySectionVisibilities();

        if (!_isInitializing && !_isRestoringNavigationState)
        {
            ScheduleSaveNavigationState();
            _ = LoadActiveSectionAsync();
        }
    }

    partial void OnSelectedStationChanged(RadioStation? value)
    {
        NotifyPlayStopButtonStateChanged();
        if (!_isInitializing && !_isRestoringNavigationState && value is not null)
        {
            ScheduleSaveNavigationState();
        }
    }

    partial void OnSelectedHistoryEntryChanged(ListeningHistoryEntry? value)
    {
        NotifyPlayStopButtonStateChanged();
    }

    partial void OnSelectedRecordingChanged(RecordingItem? value)
    {
        NotifyPlayStopButtonStateChanged();
    }

    partial void OnIsPlayingChanged(bool value)
    {
        NotifyPlayStopButtonStateChanged();
    }

    partial void OnIsPausedChanged(bool value)
    {
        NotifyPlayStopButtonStateChanged();
    }

    partial void OnCurrentStationChanged(RadioStation? value)
    {
        NotifyPlayStopButtonStateChanged();
    }

    partial void OnPlaybackStatusTextChanged(string value)
    {
        NotifyPlayStopButtonStateChanged();
    }

    private void PushNavigationSnapshot()
    {
        _navHistory.Push(new NavigationSnapshot(
            ActiveSection,
            SelectedPrimaryFacet?.Key,
            SelectedSecondaryFacet?.Key,
            SearchText,
            SelectedSearchField?.Value ?? SearchField.All));
        OnPropertyChanged(nameof(CanGoBack));
    }

    public void NavigateToSection(NavigationSection section)
    {
        var item = NavigationItems.FirstOrDefault(n => n.Section == section);
        if (item is not null)
        {
            if (IsDialogSection(section))
            {
                ActivateNavigationItem(item);
            }
            else
            {
                SelectedNavItem = item;
            }
        }
    }

    [RelayCommand]
    public void GoBack()
    {
        if (NavigateBack())
        {
            _a11y.Announce(_loc.Format("Msg_ReturnedToSection", SectionHeaderTitle));
        }
    }

    public bool NavigateBack()
    {
        if (_navHistory.Count == 0) return false;
        var prev = _navHistory.Pop();
        OnPropertyChanged(nameof(CanGoBack));

        var item = NavigationItems.FirstOrDefault(n => n.Section == prev.Section);
        if (item is null) return false;

        _suppressFilterReload = true;
        SearchText = prev.SearchText;
        SelectedSearchField = SearchFieldOptions.FirstOrDefault(o => o.Value == prev.SearchField) ?? SearchFieldOptions.FirstOrDefault();
        _suppressFilterReload = false;

        ActiveSection = prev.Section;
        SelectedNavItem = item;
        SectionHeaderTitle = item.Title;
        NotifySectionVisibilities();
        _ = LoadActiveSectionAsync(prev.PrimaryFacetKey, prev.SecondaryFacetKey);
        return true;
    }

    private void NotifySectionVisibilities()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(IsHomeView));
        OnPropertyChanged(nameof(IsStationBrowseView));
        OnPropertyChanged(nameof(IsFilterBarVisible));
        OnPropertyChanged(nameof(IsFacetPaneVisible));
        OnPropertyChanged(nameof(IsSecondaryFacetPaneVisible));
        OnPropertyChanged(nameof(IsPopularTabsVisible));
        OnPropertyChanged(nameof(IsFavoritesToolbarVisible));
        OnPropertyChanged(nameof(IsPaginationVisible));
        OnPropertyChanged(nameof(IsMyStationsView));
        OnPropertyChanged(nameof(IsRecordingsView));
        OnPropertyChanged(nameof(IsHistoryView));
        OnPropertyChanged(nameof(IsWhatsNewView));
        OnPropertyChanged(nameof(PrimaryFacetHeader));
        OnPropertyChanged(nameof(SecondaryFacetHeader));
        OnPropertyChanged(nameof(StationListAccessibleName));
        NotifyPlayStopButtonStateChanged();
    }

    public async Task LoadActiveSectionAsync(string? restorePrimaryKey = null, string? restoreSecondaryKey = null)
    {
        try
        {
            CurrentPage = 1;
            switch (ActiveSection)
            {
                case NavigationSection.Home:
                    await RefreshStatsAndHomeAsync();
                    break;

                case NavigationSection.AllStations:
                    await EnsureFilterDropdownsLoadedAsync();
                    await QueryStationsCurrentViewAsync();
                    break;

                case NavigationSection.RadioNetworks:
                    await LoadRadioNetworksFacetAsync(restorePrimaryKey);
                    break;

                case NavigationSection.Countries:
                    await LoadCountriesFacetAsync(restorePrimaryKey, restoreSecondaryKey);
                    break;

                case NavigationSection.Continents:
                    await LoadContinentsFacetAsync(restorePrimaryKey, restoreSecondaryKey);
                    break;

                case NavigationSection.Cities:
                    await LoadCitiesFacetAsync(restorePrimaryKey);
                    break;

                case NavigationSection.Genres:
                    await LoadGenresFacetAsync(restorePrimaryKey);
                    break;

                case NavigationSection.Languages:
                    await LoadLanguagesFacetAsync(restorePrimaryKey);
                    break;

                case NavigationSection.Categories:
                    await LoadCategoriesFacetAsync(restorePrimaryKey);
                    break;

                case NavigationSection.Popular:
                    await EnsureFilterDropdownsLoadedAsync();
                    await QueryPopularStationsAsync();
                    break;

                case NavigationSection.Favorites:
                    await LoadFavoriteCategoriesAsync();
                    await LoadFavoritesListAsync();
                    break;

                case NavigationSection.RecentlyPlayed:
                    await LoadRecentlyPlayedAsync();
                    break;

                case NavigationSection.MyStations:
                    await LoadCustomStationsAsync();
                    break;

                case NavigationSection.Recordings:
                    RefreshRecordings();
                    break;

                case NavigationSection.History:
                    await LoadHistoryAsync();
                    break;

                case NavigationSection.WhatsNew:
                    RebuildVersionHistory();
                    break;
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load section {ActiveSection}.", ex);
        }
    }

    // ==================== WHAT'S NEW / VERSION HISTORY ====================

    public void RebuildVersionHistory()
    {
        var vh = VersionHistoryService;
        var allItems = vh.BuildDisplayItems(VersionPlatformFilter.All, _loc);
        LatestVersionDisplayItem = allItems.FirstOrDefault();

        var filtered = vh.BuildDisplayItems(VersionPlatformFilter, _loc);
        var prevVersion = SelectedVersionHistoryItem?.Version;

        VersionHistoryItems.Clear();
        foreach (var item in filtered)
        {
            item.IsExpanded = ShowAllVersionHistory || item.IsLatest;
            VersionHistoryItems.Add(item);
        }

        SelectedVersionHistoryItem = VersionHistoryItems.FirstOrDefault(x =>
            string.Equals(x.Version, prevVersion, StringComparison.OrdinalIgnoreCase))
            ?? VersionHistoryItems.FirstOrDefault();

        _versionHistoryPopulated = true;
        NotifyVersionHistoryProperties();
    }

    partial void OnSelectedVersionHistoryItemChanged(VersionReleaseDisplayItem? value)
    {
        OnPropertyChanged(nameof(SelectedVersionDetailsText));
    }

    partial void OnShowAllVersionHistoryChanged(bool value)
    {
        foreach (var item in VersionHistoryItems)
        {
            item.IsExpanded = value || item.IsLatest;
        }
        OnPropertyChanged(nameof(IsLatestVersionSummaryOnly));
        OnPropertyChanged(nameof(ToggleAllVersionHistoryButtonText));
    }

    private void NotifyVersionHistoryProperties()
    {
        OnPropertyChanged(nameof(HasLatestVersionBanner));
        OnPropertyChanged(nameof(LatestVersionBannerTitle));
        OnPropertyChanged(nameof(LatestVersionBannerSummary));
        OnPropertyChanged(nameof(LatestVersionDetailsText));
        OnPropertyChanged(nameof(SelectedVersionDetailsText));
        OnPropertyChanged(nameof(ToggleAllVersionHistoryButtonText));
        OnPropertyChanged(nameof(IsVersionFilterAll));
        OnPropertyChanged(nameof(IsVersionFilterWindows));
        OnPropertyChanged(nameof(IsVersionFilterAndroid));
        OnPropertyChanged(nameof(IsVersionFilterLinux));
        OnPropertyChanged(nameof(IsVersionFilterShared));
    }

    [RelayCommand]
    public void ExitApplication()
    {
        ExitApplicationRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void OpenWhatsNew()
    {
        ShowAllVersionHistory = false;
        foreach (var item in VersionHistoryItems)
            item.IsExpanded = item.IsLatest;
        NavigateToSection(NavigationSection.WhatsNew);
    }

    [RelayCommand]
    public void OpenWhatsNewAllChanges()
    {
        ShowAllVersionHistory = true;
        foreach (var item in VersionHistoryItems)
            item.IsExpanded = true;
        NavigateToSection(NavigationSection.WhatsNew);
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
        if (string.IsNullOrWhiteSpace(text))
        {
            var latest = VersionHistoryService.LatestRelease;
            if (latest is not null)
                text = VersionHistoryService.FormatSingleVersionForCopy(latest, VersionPlatformFilter, _loc);
        }
        CopyTextWithAnnouncement(text);
    }

    [RelayCommand]
    public void CopyAllVersionHistory()
    {
        var text = VersionHistoryService.FormatAllVersionsForCopy(VersionPlatformFilter, _loc);
        CopyTextWithAnnouncement(text);
    }

    [RelayCommand]
    public void CopyVersionSection(string? sectionText)
    {
        CopyTextWithAnnouncement(sectionText);
    }

    [RelayCommand]
    public void CopyVersionSectionItem(VersionReleaseSectionItem? section)
    {
        if (section is null || string.IsNullOrWhiteSpace(section.CopyText)) return;
        CopyTextWithAnnouncement(section.CopyText, section.CopiedAnnouncement);
    }

    private void CopyTextWithAnnouncement(string? text, string? customAnnouncement = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            Exception? lastError = null;
            var copied = false;
            for (var attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    System.Windows.Clipboard.SetDataObject(text, true);
                    copied = true;
                    break;
                }
                catch (System.Runtime.InteropServices.COMException ex)
                {
                    lastError = ex;
                    System.Threading.Thread.Sleep(25);
                }
            }

            if (!copied)
                throw lastError ?? new InvalidOperationException("Clipboard unavailable.");

            var msg = !string.IsNullOrWhiteSpace(customAnnouncement)
                ? customAnnouncement
                : _loc["WhatsNew_Msg_Copied"];
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not copy version history to clipboard.", ex);
            var err = _loc["Err_Generic"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    [RelayCommand]
    public void ReportStationProblem(RadioStation? station = null)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null)
        {
            var msg = _loc["Msg_SelectStationFirst"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
            return;
        }
        ReportStationProblemRequested?.Invoke(target);
    }

    [RelayCommand]
    public void OpenAdminReports()
    {
        OpenAdminReportsRequested?.Invoke(this, EventArgs.Empty);
    }

    public StationProblemReportService GetOrCreateAdminService()
    {
        if (_adminService is null)
        {
            _adminService = new StationProblemReportService(_log, new AppPaths());
            _ownsAdminService = true;
        }
        return _adminService;
    }

    public void SetAdminServiceForTesting(StationProblemReportService service)
    {
        if (_ownsAdminService && _adminService is not null)
        {
            try { _adminService.Dispose(); } catch { }
        }
        _adminService = service;
        _ownsAdminService = false;
        RunOnUi(() =>
        {
            IsAdminAuthenticated = service.IsAdminAuthenticated;
            AdminLoginName = service.VerifiedAdminLogin;
        });
    }

    public async Task RefreshAdminAuthStateAsync(StationProblemReportService? source = null, CancellationToken ct = default)
    {
        try
        {
            var svc = source ?? GetOrCreateAdminService();
            if (!svc.IsAdminAuthenticated)
            {
                await svc.TryRestoreSavedAdminSessionAsync(ct);
            }
            RunOnUi(() =>
            {
                IsAdminAuthenticated = svc.IsAdminAuthenticated;
                AdminLoginName = svc.VerifiedAdminLogin;
            });
        }
        catch (Exception ex)
        {
            _log.Warn($"Admin session check skipped: {ex.Message}");
            RunOnUi(() =>
            {
                IsAdminAuthenticated = false;
                AdminLoginName = string.Empty;
            });
        }
    }

    [RelayCommand]
    public async Task AdminDeleteStationFromSharedCatalogAsync(RadioStation? station = null)
    {
        var svc = GetOrCreateAdminService();
        if (!IsAdminAuthenticated || !svc.IsAdminAuthenticated)
        {
            var denied = _loc["Admin_Err_DeleteUnauthorized"];
            ShowNotification(denied, isError: true);
            _a11y.AnnounceError(denied);
            return;
        }

        var target = station ?? SelectedStation;
        if (target is null)
        {
            var msg = _loc["Msg_SelectStationFirst"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
            return;
        }

        var confirmMsg = _loc.Format("Admin_Confirm_DeleteStation", target.Name);
        var confirmed = ConfirmRequested?.Invoke(confirmMsg) ?? false;
        if (!confirmed) return;

        var res = await svc.ArchiveDeleteStationFromSharedCatalogAsync(target);
        if (res.Success)
        {
            await ApplyAdminCatalogChangeLocallyAsync(upserted: null, removedUuid: target.StationUuid);
            ShowNotification(res.Message, isError: false);
            _a11y.Announce(res.Message);
        }
        else
        {
            var err = string.IsNullOrWhiteSpace(res.ErrorDetail) ? res.Message : $"{res.Message} ({res.ErrorDetail})";
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    public async Task ApplyAdminCatalogChangeLocallyAsync(CuratedStationEntry? upserted = null, string? removedUuid = null)
    {
        var upserts = upserted is not null
            ? new List<RadioStation> { upserted.ToRadioStation(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")) }
            : new List<RadioStation>();
        var removes = !string.IsNullOrWhiteSpace(removedUuid) ? new List<string> { removedUuid } : new List<string>();
        if (upserts.Count > 0 || removes.Count > 0)
        {
            await _db.ApplyCuratedCatalogPatchAsync(
                upserts,
                removes,
                LicenseContentProvider.AppVersion,
                $"admin-{DateTime.UtcNow:yyyyMMddHHmmss}");
        }

        await RefreshStatsAndHomeAsync();
        await QueryStationsCurrentViewAsync();
    }

    // ==================== DATABASE SYNC & AUTO-REFRESH ====================

    [RelayCommand]
    public async Task RefreshDatabaseAsync(bool announceIfEmpty = false)
    {
        if (IsSyncing) return;

        IsSyncing = true;
        SyncProgressText = _loc["Status_Syncing"];
        _a11y.Announce(SyncProgressText);

        _syncCts?.Cancel();
        _syncCts = new CancellationTokenSource();
        var ct = _syncCts.Token;

        try
        {
            var progress = new Progress<SyncProgress>(p =>
            {
                var status = p.DownloadedCount > 0
                    ? _loc.Format("Status_SyncDownloaded", $"{p.DownloadedCount:N0}")
                    : p.StatusMessage;
                RunOnUi(() => SyncProgressText = status);
            });

            var syncResult = await _centralCatalogSync.SyncUnifiedCatalogAsync(
                forceApply: true,
                progress: progress,
                ct: ct);

            if (!syncResult.Checked)
            {
                throw new HttpRequestException(syncResult.ErrorDetail ?? "Unified catalog sync failed.");
            }

            var upserted = syncResult.TotalStationsSynced;

            _settings.Current.LastDatabaseRefreshUtc = DateTime.UtcNow;
            _settings.Save(_settings.Current);

            await LoadFilterDropdownsAsync();
            await RefreshStatsAndHomeAsync();
            if (ActiveSection != NavigationSection.Home)
            {
                await LoadActiveSectionAsync();
            }

            var msg = _loc.Format("Msg_SyncSuccess", $"{upserted:N0}");
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly
        }
        catch (HttpRequestException ex)
        {
            _log.Warn("Radio Browser sync failed due to network error.", ex);
            var stats = await _db.GetStatsAsync();
            var msg = stats.TotalStations > 0 ? _loc["Msg_SyncOffline"] : _loc["Msg_SyncError"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
        }
        catch (Exception ex)
        {
            _log.Error("Unexpected error during database refresh.", ex);
            var msg = _loc["Msg_SyncError"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
        }
        finally
        {
            IsSyncing = false;
            SyncProgressText = string.Empty;
        }
    }

    [RelayCommand]
    public async Task RefreshSelectedCountryAsync()
    {
        if (IsSyncing) return;

        string? countryCode = null;
        string? countryDisplay = null;

        if (ActiveSection == NavigationSection.Countries && SelectedPrimaryFacet is not null)
        {
            if (CountryMenuOrganizer.IsXyuGroup(SelectedPrimaryFacet) &&
                SelectedSecondaryFacet is not null &&
                !string.IsNullOrWhiteSpace(SelectedSecondaryFacet.CountryCode))
            {
                countryCode = SelectedSecondaryFacet.CountryCode;
                countryDisplay = SelectedSecondaryFacet.DisplayName;
            }
            else
            {
                countryCode = SelectedPrimaryFacet.CountryCode;
                countryDisplay = SelectedPrimaryFacet.DisplayName;
            }
        }
        else if (ActiveSection == NavigationSection.Continents && SelectedSecondaryFacet is not null && !string.IsNullOrWhiteSpace(SelectedSecondaryFacet.CountryCode))
        {
            countryCode = SelectedSecondaryFacet.CountryCode;
            countryDisplay = SelectedSecondaryFacet.DisplayName;
        }
        else if (SelectedCountryFilter is not null && !string.IsNullOrWhiteSpace(SelectedCountryFilter.Value))
        {
            countryCode = CountryLocalizationService.NormalizeCountryCode(SelectedCountryFilter.Value, SelectedCountryFilter.Value);
            countryDisplay = SelectedCountryFilter.DisplayName;
        }

        if (string.IsNullOrWhiteSpace(countryCode))
        {
            await RefreshDatabaseAsync();
            return;
        }

        IsSyncing = true;
        SyncProgressText = _loc["Status_Syncing"];
        _a11y.Announce(SyncProgressText);

        _syncCts?.Cancel();
        _syncCts = new CancellationTokenSource();
        var ct = _syncCts.Token;

        try
        {
            var progress = new Progress<SyncProgress>(p =>
            {
                var status = p.DownloadedCount > 0
                    ? _loc.Format("Status_SyncDownloaded", $"{p.DownloadedCount:N0}")
                    : p.StatusMessage;
                RunOnUi(() => SyncProgressText = status);
            });

            var syncResult = await _centralCatalogSync.SyncUnifiedCatalogAsync(
                forceApply: true,
                progress: progress,
                ct: ct);
            if (!syncResult.Checked)
            {
                throw new HttpRequestException(syncResult.ErrorDetail ?? "Unified catalog sync failed.");
            }

            var upserted = syncResult.TotalStationsSynced;
            await LoadFilterDropdownsAsync();
            await RefreshStatsAndHomeAsync();
            await QueryStationsCurrentViewAsync();

            var label = string.IsNullOrWhiteSpace(countryDisplay)
                ? CountryLocalizationService.GetLocalizedCountryName(countryCode, countryCode)
                : countryDisplay;
            var msg = _loc.Format("Msg_CountrySyncSuccess", $"{upserted:N0}", label);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.Error($"Failed to refresh stations for country {countryCode}.", ex);
            var msg = _loc["Msg_SyncError"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
        }
        finally
        {
            IsSyncing = false;
            SyncProgressText = string.Empty;
        }
    }

    [RelayCommand]
    public async Task LoadNewStationsAsync()
    {
        if (IsSyncing) return;

        IsSyncing = true;
        SyncProgressText = _loc["Status_LoadingNewStations"];
        _a11y.Announce(SyncProgressText);

        _syncCts?.Cancel();
        _syncCts = new CancellationTokenSource();
        var ct = _syncCts.Token;

        try
        {
            var progress = new Progress<SyncProgress>(p =>
            {
                var status = p.DownloadedCount > 0
                    ? _loc.Format("Status_SyncDownloaded", $"{p.DownloadedCount:N0}")
                    : p.StatusMessage;
                RunOnUi(() => SyncProgressText = status);
            });

            var syncResult = await _centralCatalogSync.SyncUnifiedCatalogAsync(
                forceApply: true,
                progress: progress,
                ct: ct);
            if (!syncResult.Checked)
            {
                throw new HttpRequestException(syncResult.ErrorDetail ?? "Unified catalog sync failed.");
            }

            var upserted = syncResult.TotalStationsSynced;
            await LoadFilterDropdownsAsync();
            await RefreshStatsAndHomeAsync();
            if (ActiveSection != NavigationSection.Home)
            {
                await LoadActiveSectionAsync();
            }

            var msg = _loc.Format("Msg_NewStationsLoaded", $"{upserted:N0}");
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.Error("Failed to load newly added stations.", ex);
            var msg = _loc["Msg_SyncError"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
        }
        finally
        {
            IsSyncing = false;
            SyncProgressText = string.Empty;
        }
    }

    [RelayCommand]
    public async Task CleanupDatabaseAsync()
    {
        if (IsSyncing) return;

        IsSyncing = true;
        SyncProgressText = _loc["Status_CleaningDatabase"];
        _a11y.Announce(SyncProgressText);

        try
        {
            var (dups, broken) = await _db.CleanupDuplicatesAndBrokenStationsAsync();
            await LoadFilterDropdownsAsync();
            await RefreshStatsAndHomeAsync();
            if (ActiveSection != NavigationSection.Home)
            {
                await LoadActiveSectionAsync();
            }

            var msg = _loc.Format("Msg_CleanupComplete", $"{dups:N0}", $"{broken:N0}");
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Error("Failed to clean up duplicate and broken stations.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
            _a11y.AnnounceError(_loc["Msg_SaveError"]);
        }
        finally
        {
            IsSyncing = false;
            SyncProgressText = string.Empty;
        }
    }

    [RelayCommand]
    public async Task CheckSelectedStreamAvailabilityAsync()
    {
        var target = ActiveSection == NavigationSection.MyStations
            ? SelectedCustomStation ?? CurrentStation
            : SelectedStation ?? CurrentStation;

        if (target is null)
        {
            var err = _loc["Msg_NoStationSelected"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        if (IsCheckingSelectedStream) return;
        IsCheckingSelectedStream = true;

        try
        {
            var checkingMsg = _loc.Format("Msg_CheckingStream", target.Name);
            ShowNotification(checkingMsg, isError: false);
            _a11y.Announce(checkingMsg);

            var result = await _api.TestStreamAsync(target.EffectiveStreamUrl);
            target.LastCheckOk = result.Success;
            await _db.UpdateStationAvailabilityAsync(target.StationUuid, result.Success);

            if (result.Success)
            {
                var detail = string.IsNullOrWhiteSpace(result.ContentType)
                    ? _loc.Format("Msg_StreamCheckWorking", target.Name)
                    : $"{_loc.Format("Msg_StreamCheckWorking", target.Name)} ({result.ContentType}{(result.BitrateKbps > 0 ? $", {result.BitrateKbps} kbps" : string.Empty)})";
                ShowNotification(detail, isError: false);
                _a11y.Announce(detail);
            }
            else
            {
                var failMsg = _loc.Format("Msg_StreamCheckBroken", target.Name);
                ShowNotification(failMsg, isError: true);
                _a11y.AnnounceError(failMsg);
                if (OnlyWorkingStations && ActiveSection != NavigationSection.MyStations && ActiveSection != NavigationSection.Favorites)
                {
                    await QueryStationsCurrentViewAsync(announceCount: false);
                }
            }
        }
        finally
        {
            IsCheckingSelectedStream = false;
        }
    }

    private bool IsAutoRefreshDue(DateTime? lastSyncUtc)
    {
        if (!_settings.Current.AutoRefreshDatabase) return false;
        var days = (int)_settings.Current.RefreshInterval;
        if (days <= 0) return false;
        if (lastSyncUtc is null) return true;
        return (DateTime.UtcNow - lastSyncUtc.Value).TotalDays >= days;
    }

    private void StartAutoRefreshTimer()
    {
        _autoRefreshTimer?.Dispose();
        _autoRefreshTimer = new System.Threading.Timer(async _ =>
        {
            try
            {
                if (IsSyncing) return;
                var stats = await _db.GetStatsAsync();
                if (IsAutoRefreshDue(stats.LastSyncUtc))
                {
                    await RefreshDatabaseAsync(announceIfEmpty: false);
                }
            }
            catch { }
        }, null, TimeSpan.FromHours(1), TimeSpan.FromHours(6));
    }

    // ==================== SEARCH & FILTERS ====================

    partial void OnSearchTextChanged(string value)
    {
        if (_suppressFilterReload) return;
        DebouncedSearch();
    }

    partial void OnSelectedSearchFieldChanged(OptionItem<SearchField>? value)
    {
        if (_suppressFilterReload) return;
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            CurrentPage = 1;
            _ = ExecuteSearchInternalAsync(focusResults: false);
        }
    }

    partial void OnSelectedContinentFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        _ = OnContinentFilterChangedAsync();
    }

    private async Task OnContinentFilterChangedAsync()
    {
        SetLoadingIndicator(true, _loc["Status_LoadingCountries"]);
        try
        {
            var continentCode = SelectedContinentFilter?.Value;
            var countries = await _db.GetCountriesAsync(string.IsNullOrEmpty(continentCode) ? null : continentCode);
            var countryItems = new List<OptionItem<string>>(countries.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var c in countries)
            {
                var filterVal = !string.IsNullOrWhiteSpace(c.CountryCode) ? c.CountryCode : c.Key;
                countryItems.Add(new OptionItem<string>(filterVal, $"{c.DisplayName} ({c.Count:N0})"));
            }

            RunOnUi(() =>
            {
                _suppressFilterReload = true;
                CountryFilterOptions.ReplaceRange(countryItems);
                SelectedCountryFilter = CountryFilterOptions[0];
                _suppressFilterReload = false;
            });

            CurrentPage = 1;
            ScheduleSaveNavigationState();
            await ExecuteSearchInternalAsync(focusResults: false);
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    partial void OnSelectedCountryFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        _ = OnCountryFilterChangedAsync();
    }

    private async Task OnCountryFilterChangedAsync()
    {
        SetLoadingIndicator(true, _loc["Status_LoadingData"]);
        try
        {
            var countryVal = SelectedCountryFilter?.Value;
            var cc = string.IsNullOrWhiteSpace(countryVal)
                ? null
                : CountryLocalizationService.NormalizeCountryCode(countryVal, countryVal);
            var cities = await _db.GetCitiesAsync(
                country: string.IsNullOrEmpty(cc) ? countryVal : null,
                limit: 2000,
                countryCode: cc);

            var cityItems = new List<OptionItem<string>>(cities.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var c in cities)
                cityItems.Add(new OptionItem<string>(c.Key, $"{c.DisplayName} ({c.Count:N0})"));

            RunOnUi(() =>
            {
                _suppressFilterReload = true;
                CityFilterOptions.ReplaceRange(cityItems);
                SelectedCityFilter = CityFilterOptions[0];
                _suppressFilterReload = false;
            });

            CurrentPage = 1;
            ScheduleSaveNavigationState();
            await ExecuteSearchInternalAsync(focusResults: false);
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    partial void OnSelectedCityFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        ScheduleSaveNavigationState();
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedPageSizeChanged(int value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedGenreFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedLanguageFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedCategoryFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnOnlyWorkingStationsChanged(bool value)
    {
        if (!_isInitializing && _settings.Current.OnlyWorkingStations != value)
        {
            _settings.Current.OnlyWorkingStations = value;
            try { _settings.Save(_settings.Current); } catch { }
        }
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedSortOptionChanged(OptionItem<StationSortBy>? value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
        _ = ExecuteSearchInternalAsync(focusResults: false);
    }

    private void DebouncedSearch()
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts = new CancellationTokenSource();
        var ct = _searchDebounceCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(140, ct);
                if (ct.IsCancellationRequested) return;
                await RunOnUiAsync(async () =>
                {
                    if (ct.IsCancellationRequested) return;
                    if (!IsStationBrowseView)
                    {
                        if (string.IsNullOrWhiteSpace(SearchText))
                        {
                            return;
                        }
                        PushNavigationSnapshot();
                        ActiveSection = NavigationSection.AllStations;
                        var nav = NavigationItems.FirstOrDefault(n => n.Section == NavigationSection.AllStations);
                        if (nav is not null)
                        {
                            _isRestoringNavigationState = true;
                            try
                            {
                                SelectedNavItem = nav;
                                SectionHeaderTitle = nav.Title;
                            }
                            finally
                            {
                                _isRestoringNavigationState = false;
                            }
                        }
                        NotifySectionVisibilities();
                    }
                    CurrentPage = 1;
                    await QueryStationsCurrentViewAsync(announceCount: false);
                });
            }
            catch (OperationCanceledException) { }
        }, ct);
    }

    [RelayCommand]
    public async Task ClearSearchTextAsync()
    {
        _searchDebounceCts?.Cancel();
        if (string.IsNullOrEmpty(SearchText)) return;
        _suppressFilterReload = true;
        SearchText = string.Empty;
        _suppressFilterReload = false;
        CurrentPage = 1;
        await ExecuteSearchInternalAsync(focusResults: false);
        _a11y.Announce(_loc["Search_Cleared"]);
    }

    [RelayCommand]
    public async Task ExecuteSearchAsync()
    {
        _searchDebounceCts?.Cancel();
        if (!IsStationBrowseView)
        {
            PushNavigationSnapshot();
            ActiveSection = NavigationSection.AllStations;
            var nav = NavigationItems.FirstOrDefault(n => n.Section == NavigationSection.AllStations);
            if (nav is not null)
            {
                SelectedNavItem = nav;
                SectionHeaderTitle = nav.Title;
            }
            NotifySectionVisibilities();
        }
        CurrentPage = 1;
        await ExecuteSearchInternalAsync(focusResults: true);
    }

    private async Task ExecuteSearchInternalAsync(bool focusResults)
    {
        if (ActiveSection == NavigationSection.Favorites)
        {
            await LoadFavoritesListAsync();
        }
        else if (ActiveSection == NavigationSection.RecentlyPlayed)
        {
            await LoadRecentlyPlayedAsync();
        }
        else if (ActiveSection == NavigationSection.Popular)
        {
            await QueryPopularStationsAsync();
        }
        else
        {
            await QueryStationsCurrentViewAsync(announceCount: focusResults);
        }

        if (focusResults)
        {
            FocusStationListRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    public async Task ClearFiltersAsync()
    {
        _suppressFilterReload = true;
        SearchText = string.Empty;
        SelectedSearchField = SearchFieldOptions.FirstOrDefault();
        SelectedContinentFilter = ContinentFilterOptions.FirstOrDefault();
        SelectedCountryFilter = CountryFilterOptions.FirstOrDefault();
        SelectedCityFilter = CityFilterOptions.FirstOrDefault();
        SelectedGenreFilter = GenreFilterOptions.FirstOrDefault();
        SelectedLanguageFilter = LanguageFilterOptions.FirstOrDefault();
        SelectedCategoryFilter = CategoryFilterOptions.FirstOrDefault();
        SelectedSortOption = SortOptions.FirstOrDefault();
        _suppressFilterReload = false;

        CurrentPage = 1;
        await LoadFilterDropdownsAsync();
        await LoadActiveSectionAsync();
        _a11y.Announce(_loc["Search_Clear"]);
    }

    private async Task EnsureFilterDropdownsLoadedAsync()
    {
        if (_filterDropdownsLoaded) return;
        await LoadFilterDropdownsAsync();
    }

    private async Task LoadFilterDropdownsAsync()
    {
        var countriesTask = _db.GetCountriesAsync();
        var citiesTask = _db.GetCitiesAsync(limit: 2000);
        var genresTask = _db.GetGenresAsync(200);
        var languagesTask = _db.GetLanguagesAsync(150);
        var categoriesTask = _db.GetCategoryCountsAsync(OnlyWorkingStations);

        await Task.WhenAll(countriesTask, citiesTask, genresTask, languagesTask, categoriesTask);

        var countries = await countriesTask;
        var cities = await citiesTask;
        var genres = await genresTask;
        var languages = await languagesTask;
        var categories = await categoriesTask;

        RunOnUi(() =>
        {
            _suppressFilterReload = true;

            var prevCont = SelectedContinentFilter?.Value ?? string.Empty;
            var prevCountry = SelectedCountryFilter?.Value ?? string.Empty;
            var prevCity = SelectedCityFilter?.Value ?? string.Empty;
            var prevGenre = SelectedGenreFilter?.Value ?? string.Empty;
            var prevLang = SelectedLanguageFilter?.Value ?? string.Empty;
            var prevCat = SelectedCategoryFilter?.Value ?? string.Empty;

            var contItems = new List<OptionItem<string>>(ContinentMapper.OrderedContinents.Length + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var c in ContinentMapper.OrderedContinents)
                contItems.Add(new OptionItem<string>(c, _loc[ContinentMapper.GetLocalizationKey(c)]));
            ContinentFilterOptions.ReplaceRange(contItems);
            SelectedContinentFilter = ContinentFilterOptions.FirstOrDefault(x => x.Value == prevCont) ?? ContinentFilterOptions[0];

            var countryItems = new List<OptionItem<string>>(countries.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var c in countries)
            {
                var filterVal = !string.IsNullOrWhiteSpace(c.CountryCode) ? c.CountryCode : c.Key;
                countryItems.Add(new OptionItem<string>(filterVal, $"{c.DisplayName} ({c.Count:N0})"));
            }
            CountryFilterOptions.ReplaceRange(countryItems);
            SelectedCountryFilter = CountryFilterOptions.FirstOrDefault(x => x.Value == prevCountry) ?? CountryFilterOptions[0];

            var cityItems = new List<OptionItem<string>>(cities.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var c in cities)
                cityItems.Add(new OptionItem<string>(c.Key, $"{c.DisplayName} ({c.Count:N0})"));
            CityFilterOptions.ReplaceRange(cityItems);
            SelectedCityFilter = CityFilterOptions.FirstOrDefault(x => x.Value == prevCity) ?? CityFilterOptions[0];

            var genreItems = new List<OptionItem<string>>(genres.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var g in genres)
                genreItems.Add(new OptionItem<string>(g.Key, $"{g.DisplayName} ({g.Count:N0})"));
            GenreFilterOptions.ReplaceRange(genreItems);
            SelectedGenreFilter = GenreFilterOptions.FirstOrDefault(x => x.Value == prevGenre) ?? GenreFilterOptions[0];

            var langItems = new List<OptionItem<string>>(languages.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var l in languages)
                langItems.Add(new OptionItem<string>(l.Key, $"{l.DisplayName} ({l.Count:N0})"));
            LanguageFilterOptions.ReplaceRange(langItems);
            SelectedLanguageFilter = LanguageFilterOptions.FirstOrDefault(x => x.Value == prevLang) ?? LanguageFilterOptions[0];

            var catItems = new List<OptionItem<string>>(categories.Count + 1)
            {
                new(string.Empty, _loc["Filter_All"])
            };
            foreach (var cat in categories)
            {
                var label = _loc[StationCategoryClassifier.GetLocalizationKey(cat.Key)];
                catItems.Add(new OptionItem<string>(cat.Key, $"{label} ({cat.Count:N0})"));
            }
            CategoryFilterOptions.ReplaceRange(catItems);
            SelectedCategoryFilter = CategoryFilterOptions.FirstOrDefault(x => x.Value == prevCat) ?? CategoryFilterOptions[0];

            _filterDropdownsLoaded = true;
            _suppressFilterReload = false;
        });
    }

    // ==================== FACETS & PAGINATION ====================

    private List<FacetCount> _cachedXyuSubCountries = [];

    private async Task LoadCountriesFacetAsync(string? restoreKey = null, string? restoreSecondaryKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingCountries"]);
        try
        {
            var allCountries = await _db.GetCountriesAsync();
            var primaryMenu = CountryMenuOrganizer.BuildPrimaryCountriesMenu(allCountries);
            var xyuSubs = CountryMenuOrganizer.BuildXyuSubCountries(allCountries);
            _cachedXyuSubCountries = xyuSubs;

            // If restoring one of the 6 XYU country codes directly, select XYU group + that country
            var effectivePrimaryKey = restoreKey;
            var effectiveSecondaryKey = restoreSecondaryKey;
            if (!string.IsNullOrWhiteSpace(restoreKey) &&
                CountryMenuOrganizer.IsXyuCountryCode(CountryLocalizationService.NormalizeCountryCode(restoreKey, restoreKey)))
            {
                effectivePrimaryKey = CountryMenuOrganizer.XyuGroupKey;
                effectiveSecondaryKey = restoreKey;
            }

            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                PrimaryFacets.ReplaceRange(primaryMenu);
                var selectedPrimary = ResolveFacetByCanonicalKey(PrimaryFacets, effectivePrimaryKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                SelectedPrimaryFacet = selectedPrimary;

                if (CountryMenuOrganizer.IsXyuGroup(selectedPrimary))
                {
                    SecondaryFacets.ReplaceRange(xyuSubs);
                    SelectedSecondaryFacet = !string.IsNullOrWhiteSpace(effectiveSecondaryKey)
                        ? ResolveFacetByCanonicalKey(SecondaryFacets, effectiveSecondaryKey, _pendingRestoreCountryIndex)
                        : null;
                    _pendingRestoreCountryIndex = 0;
                }
                else
                {
                    SecondaryFacets.ReplaceRange([]);
                    SelectedSecondaryFacet = null;
                }

                _suppressFacetReload = false;
                OnPropertyChanged(nameof(IsSecondaryFacetPaneVisible));
                OnPropertyChanged(nameof(SecondaryFacetHeader));
                OnPropertyChanged(nameof(StationListAccessibleName));
            });
            await QueryStationsCurrentViewAsync();
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task LoadContinentsFacetAsync(string? restoreContinentKey = null, string? restoreCountryKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingCountries"]);
        try
        {
            var list = await _db.GetContinentCountsAsync();
            foreach (var item in list)
            {
                item.DisplayName = _loc[ContinentMapper.GetLocalizationKey(item.Key)];
            }

            FacetCount? selected = null;
            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange([]);
                PrimaryFacets.ReplaceRange(list);
                selected = ResolveFacetByCanonicalKey(PrimaryFacets, restoreContinentKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                SelectedPrimaryFacet = selected;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(SecondaryFacetHeader));
                OnPropertyChanged(nameof(StationListAccessibleName));
            });

            if (selected is not null)
            {
                await LoadCountriesForContinentAsync(selected.Key, restoreCountryKey, announce: false);
            }
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task LoadCitiesFacetAsync(string? restoreKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingData"]);
        try
        {
            var list = await _db.GetCitiesAsync(limit: 2000);
            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange([]);
                PrimaryFacets.ReplaceRange(list);
                SelectedPrimaryFacet = ResolveFacetByCanonicalKey(PrimaryFacets, restoreKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(StationListAccessibleName));
            });
            await QueryStationsCurrentViewAsync();
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task LoadRadioNetworksFacetAsync(string? restoreKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingData"]);
        try
        {
            var list = await RadioNetworkService.GetNetworkFacetsAsync(_db);
            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange([]);
                PrimaryFacets.ReplaceRange(list);
                SelectedPrimaryFacet = ResolveFacetByCanonicalKey(PrimaryFacets, restoreKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(StationListAccessibleName));
            });
            await QueryStationsCurrentViewAsync();
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task LoadGenresFacetAsync(string? restoreKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingData"]);
        try
        {
            var list = await _db.GetGenresAsync(300);
            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange([]);
                PrimaryFacets.ReplaceRange(list);
                SelectedPrimaryFacet = ResolveFacetByCanonicalKey(PrimaryFacets, restoreKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(StationListAccessibleName));
            });
            await QueryStationsCurrentViewAsync();
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task LoadLanguagesFacetAsync(string? restoreKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingData"]);
        try
        {
            var list = await _db.GetLanguagesAsync(250);
            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange([]);
                PrimaryFacets.ReplaceRange(list);
                SelectedPrimaryFacet = ResolveFacetByCanonicalKey(PrimaryFacets, restoreKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(StationListAccessibleName));
            });
            await QueryStationsCurrentViewAsync();
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task LoadCategoriesFacetAsync(string? restoreKey = null)
    {
        SetLoadingIndicator(true, _loc["Status_LoadingData"]);
        try
        {
            var list = await _db.GetCategoryCountsAsync(OnlyWorkingStations);
            foreach (var item in list)
            {
                item.DisplayName = _loc[StationCategoryClassifier.GetLocalizationKey(item.Key)];
            }

            RunOnUi(() =>
            {
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange([]);
                PrimaryFacets.ReplaceRange(list);
                SelectedPrimaryFacet = ResolveFacetByCanonicalKey(PrimaryFacets, restoreKey, _pendingRestorePrimaryIndex);
                _pendingRestorePrimaryIndex = 0;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(StationListAccessibleName));
            });
            await QueryStationsCurrentViewAsync();
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private static FacetCount? ResolveFacetByCanonicalKey(IReadOnlyList<FacetCount> facets, string? canonicalKey, int fallbackIndex)
    {
        if (facets.Count == 0) return null;
        if (canonicalKey is null) return facets[0];
        if (canonicalKey.Length == 0)
        {
            // Explicit "All" selection (Key == "")
            return facets.FirstOrDefault(f => string.IsNullOrEmpty(f.Key)) ?? facets[0];
        }

        return NavigationStateService.ResolveItemWithNearestFallback(
            facets,
            f => (!string.IsNullOrWhiteSpace(f.CountryCode) && f.CountryCode.Equals(canonicalKey, StringComparison.OrdinalIgnoreCase)) ||
                 f.Key.Equals(canonicalKey, StringComparison.OrdinalIgnoreCase),
            fallbackIndex);
    }

    partial void OnSelectedPrimaryFacetChanged(FacetCount? value)
    {
        OnPropertyChanged(nameof(IsSecondaryFacetPaneVisible));
        OnPropertyChanged(nameof(SecondaryFacetHeader));
        OnPropertyChanged(nameof(StationListAccessibleName));
        if (_suppressFacetReload || value is null) return;
        CurrentPage = 1;
        ScheduleSaveNavigationState();

        if (ActiveSection == NavigationSection.Continents)
        {
            _ = LoadCountriesForContinentAsync(value.Key, restoreCountryKey: null, announce: false);
        }
        else if (ActiveSection == NavigationSection.Countries)
        {
            if (CountryMenuOrganizer.IsXyuGroup(value))
            {
                RunOnUi(() =>
                {
                    _suppressFacetReload = true;
                    SecondaryFacets.ReplaceRange(_cachedXyuSubCountries);
                    SelectedSecondaryFacet = null;
                    _suppressFacetReload = false;
                    OnPropertyChanged(nameof(IsSecondaryFacetPaneVisible));
                    OnPropertyChanged(nameof(SecondaryFacetHeader));
                    OnPropertyChanged(nameof(StationListAccessibleName));
                });
            }
            else
            {
                RunOnUi(() =>
                {
                    _suppressFacetReload = true;
                    SecondaryFacets.ReplaceRange([]);
                    SelectedSecondaryFacet = null;
                    _suppressFacetReload = false;
                    OnPropertyChanged(nameof(IsSecondaryFacetPaneVisible));
                    OnPropertyChanged(nameof(SecondaryFacetHeader));
                    OnPropertyChanged(nameof(StationListAccessibleName));
                });
            }
            _ = QueryStationsCurrentViewAsync(announceCount: false);
        }
        else
        {
            _ = QueryStationsCurrentViewAsync(announceCount: false);
        }
    }

    public async Task LoadCountriesForContinentAsync(string continentKey, string? restoreCountryKey = null, bool announce = false)
    {
        _facetLoadCts?.Cancel();
        _facetLoadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _facetLoadCts = cts;
        var ct = cts.Token;

        SetLoadingIndicator(true, _loc["Status_LoadingCountries"]);
        try
        {
            var countries = await _db.GetCountriesAsync(continentKey, ct);
            if (ct.IsCancellationRequested) return;

            var secondaryItems = new List<FacetCount>(countries.Count + 1)
            {
                new()
                {
                    Key = string.Empty,
                    DisplayName = _loc["Filter_All"],
                    Count = countries.Sum(c => c.Count)
                }
            };
            secondaryItems.AddRange(countries);

            RunOnUi(() =>
            {
                if (ct.IsCancellationRequested) return;
                _suppressFacetReload = true;
                SecondaryFacets.ReplaceRange(secondaryItems);
                SelectedSecondaryFacet = ResolveFacetByCanonicalKey(SecondaryFacets, restoreCountryKey, _pendingRestoreCountryIndex);
                _pendingRestoreCountryIndex = 0;
                _suppressFacetReload = false;
                OnPropertyChanged(nameof(SecondaryFacetHeader));
                OnPropertyChanged(nameof(StationListAccessibleName));
            });

            await QueryStationsCurrentViewAsync(announceCount: false);

            if (announce && !ct.IsCancellationRequested && SelectedPrimaryFacet is not null)
            {
                _a11y.Announce(_loc.Format("A11y_ContinentSelected", SelectedPrimaryFacet.DisplayName, countries.Count));
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (ReferenceEquals(_facetLoadCts, cts))
            {
                SetLoadingIndicator(false);
            }
        }
    }

    partial void OnSelectedSecondaryFacetChanged(FacetCount? value)
    {
        OnPropertyChanged(nameof(StationListAccessibleName));
        if (_suppressFacetReload || (ActiveSection != NavigationSection.Continents && ActiveSection != NavigationSection.Countries) || value is null) return;
        CurrentPage = 1;
        ScheduleSaveNavigationState();
        _ = QueryStationsCurrentViewAsync(announceCount: false);
    }

    [RelayCommand]
    private async Task SetPopularModeAsync(string modeName)
    {
        if (Enum.TryParse<PopularSubMode>(modeName, out var mode))
        {
            PopularMode = mode;
            CurrentPage = 1;
            await QueryPopularStationsAsync();
        }
    }

    private async Task QueryPopularStationsAsync()
    {
        var sort = PopularMode switch
        {
            PopularSubMode.MostListened => StationSortBy.Listeners,
            PopularSubMode.RecentlyAdded => StationSortBy.RecentlyAdded,
            _ => StationSortBy.Popularity
        };

        var q = BuildBaseQuery();
        q.SortBy = sort;
        await ExecutePagedQueryAsync(q, announceCount: false);
    }

    private StationQuery BuildBaseQuery()
    {
        var selectedCountryVal = SelectedCountryFilter?.Value;
        var isIsoCode = !string.IsNullOrWhiteSpace(selectedCountryVal) && selectedCountryVal.Length == 2;
        var useFilterBar = IsFilterBarVisible;

        var q = new StationQuery
        {
            SearchText = SearchText,
            SearchField = SelectedSearchField?.Value ?? SearchField.All,
            Continent = useFilterBar ? SelectedContinentFilter?.Value : null,
            CountryCode = useFilterBar && isIsoCode ? selectedCountryVal : null,
            Country = useFilterBar && !isIsoCode ? selectedCountryVal : null,
            City = useFilterBar ? SelectedCityFilter?.Value : null,
            Genre = useFilterBar ? SelectedGenreFilter?.Value : null,
            Language = useFilterBar ? SelectedLanguageFilter?.Value : null,
            Category = useFilterBar ? SelectedCategoryFilter?.Value : null,
            OnlyWorking = OnlyWorkingStations,
            SortBy = SelectedSortOption?.Value ?? StationSortBy.Popularity,
            Page = CurrentPage,
            PageSize = Math.Clamp(SelectedPageSize, 50, 1000)
        };

        switch (ActiveSection)
        {
            case NavigationSection.Countries when SelectedPrimaryFacet is not null:
                q.Continent = null;
                if (CountryMenuOrganizer.IsXyuGroup(SelectedPrimaryFacet))
                {
                    if (SelectedSecondaryFacet is not null && !string.IsNullOrWhiteSpace(SelectedSecondaryFacet.CountryCode))
                    {
                        q.CountryCode = SelectedSecondaryFacet.CountryCode;
                        q.Country = null;
                        q.CountryCodes = null;
                    }
                    else
                    {
                        q.CountryCodes = CountryMenuOrganizer.OrderedXyuCountryCodes;
                        q.CountryCode = null;
                        q.Country = null;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(SelectedPrimaryFacet.CountryCode))
                {
                    q.CountryCode = SelectedPrimaryFacet.CountryCode;
                    q.Country = null;
                }
                else
                {
                    q.Country = SelectedPrimaryFacet.Key;
                    q.CountryCode = null;
                }
                break;
            case NavigationSection.Continents when SelectedPrimaryFacet is not null:
                q.Continent = SelectedPrimaryFacet.Key;
                q.CountryCode = null;
                q.Country = null;
                if (SelectedSecondaryFacet is not null && !string.IsNullOrWhiteSpace(SelectedSecondaryFacet.Key))
                {
                    if (!string.IsNullOrWhiteSpace(SelectedSecondaryFacet.CountryCode))
                    {
                        q.CountryCode = SelectedSecondaryFacet.CountryCode;
                        q.Country = null;
                    }
                    else
                    {
                        q.Country = SelectedSecondaryFacet.Key;
                        q.CountryCode = null;
                    }
                }
                break;
            case NavigationSection.Cities when SelectedPrimaryFacet is not null:
                q.City = SelectedPrimaryFacet.Key;
                break;
            case NavigationSection.Genres when SelectedPrimaryFacet is not null:
                q.Genre = SelectedPrimaryFacet.Key;
                break;
            case NavigationSection.Languages when SelectedPrimaryFacet is not null:
                q.Language = SelectedPrimaryFacet.Key;
                break;
            case NavigationSection.Categories when SelectedPrimaryFacet is not null:
                q.Category = SelectedPrimaryFacet.Key;
                break;
        }

        return q;
    }

    private async Task QueryStationsCurrentViewAsync(bool announceCount = false)
    {
        if (ActiveSection == NavigationSection.RadioNetworks)
        {
            await QueryRadioNetworkStationsAsync(announceCount);
            return;
        }
        var q = BuildBaseQuery();
        await ExecutePagedQueryAsync(q, announceCount);
    }

    private async Task QueryRadioNetworkStationsAsync(bool announceCount)
    {
        if (SelectedPrimaryFacet is null)
        {
            RunOnUi(() =>
            {
                Stations.ReplaceRange([]);
                TotalMatchingStations = 0;
                CurrentPage = 1;
                TotalPages = 1;
            });
            return;
        }

        SetLoadingIndicator(true, _loc["Status_LoadingStations"]);
        try
        {
            var items = await RadioNetworkService.GetNetworkStationsAsync(_db, SelectedPrimaryFacet.Key);
            foreach (var st in items) SyncStationPlayingState(st);
            RunOnUi(() =>
            {
                Stations.ReplaceRange(items);
                CurrentPage = 1;
                TotalPages = 1;
                TotalMatchingStations = items.Count;
                CanGoPreviousPage = false;
                CanGoNextPage = false;
                PageSummaryText = _loc.Format("Page_Format", 1, 1, $"{items.Count:N0}");
                SelectedStation = Stations.FirstOrDefault();
            });
            if (announceCount)
            {
                _a11y.Announce($"{SelectedPrimaryFacet.DisplayName}: {items.Count}");
            }
        }
        finally
        {
            SetLoadingIndicator(false);
        }
    }

    private async Task ExecutePagedQueryAsync(StationQuery query, bool announceCount)
    {
        _queryCts?.Cancel();
        _queryCts?.Dispose();
        var cts = new CancellationTokenSource();
        _queryCts = cts;
        var ct = cts.Token;

        SetLoadingIndicator(true, _loc["Status_LoadingStations"]);
        try
        {
            var result = await _db.QueryStationsAsync(query, ct);
            if (ct.IsCancellationRequested) return;

            foreach (var st in result.Items)
            {
                SyncStationPlayingState(st);
            }

            RunOnUi(() =>
            {
                if (ct.IsCancellationRequested) return;
                Stations.ReplaceRange(result.Items);

                CurrentPage = result.Page;
                TotalPages = result.TotalPages;
                TotalMatchingStations = result.TotalCount;
                CanGoPreviousPage = CurrentPage > 1;
                CanGoNextPage = CurrentPage < TotalPages;
                PageSummaryText = _loc.Format("Page_Format", CurrentPage, TotalPages, $"{TotalMatchingStations:N0}");

                if (!string.IsNullOrWhiteSpace(_pendingRestoreStationUuid) || _pendingRestoreStationIndex > 0)
                {
                    var uuid = _pendingRestoreStationUuid;
                    var idx = _pendingRestoreStationIndex;
                    _pendingRestoreStationUuid = null;
                    _pendingRestoreStationIndex = 0;
                    SelectedStation = NavigationStateService.ResolveItemWithNearestFallback(
                        Stations,
                        s => !string.IsNullOrWhiteSpace(uuid) && s.StationUuid.Equals(uuid, StringComparison.OrdinalIgnoreCase),
                        idx);
                }
                else
                {
                    SelectedStation = Stations.FirstOrDefault();
                }
            });

            if (announceCount && !ct.IsCancellationRequested)
            {
                var msg = result.TotalCount == 0
                    ? _loc["Search_NoResults"]
                    : _loc.Format("Search_ResultsFound", $"{result.TotalCount:N0}");
                _a11y.Announce(msg);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (ReferenceEquals(_queryCts, cts))
            {
                SetLoadingIndicator(false);
            }
        }
    }

    private void SetLoadingIndicator(bool isLoading, string? statusText = null)
    {
        RunOnUi(() =>
        {
            IsLoadingContent = isLoading;
            LoadingStatusText = isLoading ? (statusText ?? _loc["Status_LoadingData"]) : string.Empty;
        });
    }

    public NavigationState CaptureNavigationState()
    {
        var state = _navState?.Current.Clone() ?? new NavigationState();
        if (!IsDialogSection(ActiveSection))
        {
            state.LastSection = ActiveSection;
        }
        state.LastPage = Math.Max(1, CurrentPage);

        if (ActiveSection == NavigationSection.Continents)
        {
            state.LastContinentId = SelectedPrimaryFacet?.Key ?? string.Empty;
            state.LastPrimaryFacetKey = state.LastContinentId;
            state.LastPrimaryFacetIndex = SelectedPrimaryFacet is not null ? Math.Max(0, PrimaryFacets.IndexOf(SelectedPrimaryFacet)) : 0;

            state.LastCountryCode = SelectedSecondaryFacet?.CountryCode ?? string.Empty;
            state.LastCountryKey = SelectedSecondaryFacet?.Key ?? string.Empty;
            state.LastCountryIndex = SelectedSecondaryFacet is not null ? Math.Max(0, SecondaryFacets.IndexOf(SelectedSecondaryFacet)) : 0;
        }
        else if (ActiveSection == NavigationSection.Countries)
        {
            if (SelectedPrimaryFacet is not null && CountryMenuOrganizer.IsXyuGroup(SelectedPrimaryFacet))
            {
                state.LastPrimaryFacetKey = SelectedPrimaryFacet.Key;
                state.LastPrimaryFacetIndex = Math.Max(0, PrimaryFacets.IndexOf(SelectedPrimaryFacet));
                state.LastCountryCode = SelectedSecondaryFacet?.CountryCode ?? string.Empty;
                state.LastCountryKey = SelectedSecondaryFacet?.Key ?? string.Empty;
                state.LastCountryIndex = SelectedSecondaryFacet is not null ? Math.Max(0, SecondaryFacets.IndexOf(SelectedSecondaryFacet)) : 0;
            }
            else
            {
                state.LastCountryCode = SelectedPrimaryFacet?.CountryCode ?? string.Empty;
                state.LastCountryKey = SelectedPrimaryFacet?.Key ?? string.Empty;
                state.LastCountryIndex = SelectedPrimaryFacet is not null ? Math.Max(0, PrimaryFacets.IndexOf(SelectedPrimaryFacet)) : 0;
                state.LastPrimaryFacetKey = !string.IsNullOrWhiteSpace(state.LastCountryCode) ? state.LastCountryCode : state.LastCountryKey;
                state.LastPrimaryFacetIndex = state.LastCountryIndex;
            }
        }
        else if (ActiveSection == NavigationSection.Cities)
        {
            state.LastCityKey = SelectedPrimaryFacet?.Key ?? string.Empty;
            state.LastCityIndex = SelectedPrimaryFacet is not null ? Math.Max(0, PrimaryFacets.IndexOf(SelectedPrimaryFacet)) : 0;
            state.LastPrimaryFacetKey = state.LastCityKey;
            state.LastPrimaryFacetIndex = state.LastCityIndex;
        }
        else if (IsFacetPaneVisible)
        {
            state.LastPrimaryFacetKey = SelectedPrimaryFacet?.Key ?? string.Empty;
            state.LastPrimaryFacetIndex = SelectedPrimaryFacet is not null ? Math.Max(0, PrimaryFacets.IndexOf(SelectedPrimaryFacet)) : 0;
        }

        if (SelectedStation is not null)
        {
            state.LastStationUuid = SelectedStation.StationUuid;
            state.LastStationIndex = Math.Max(0, Stations.IndexOf(SelectedStation));
        }

        state.FilterContinentId = SelectedContinentFilter?.Value ?? string.Empty;
        state.FilterCountryCode = SelectedCountryFilter?.Value ?? string.Empty;
        state.FilterCityKey = SelectedCityFilter?.Value ?? string.Empty;
        return state;
    }

    public void SaveNavigationStateNow(bool force = false)
    {
        if (_navState is null || !_settings.Current.RememberNavigationPosition)
            return;
        if (!force && (_isInitializing || _isRestoringNavigationState))
            return;
        _navState.Save(CaptureNavigationState());
    }

    private void ScheduleSaveNavigationState()
    {
        if (_navState is null || !_settings.Current.RememberNavigationPosition || _isInitializing || _isRestoringNavigationState)
            return;

        _navStateSaveTimer ??= new System.Threading.Timer(_ =>
        {
            try { SaveNavigationStateNow(); } catch { }
        }, null, Timeout.Infinite, Timeout.Infinite);
        _navStateSaveTimer.Change(350, Timeout.Infinite);
    }

    public async Task RestoreSavedNavigationStateAsync(NavigationState state)
    {
        if (state is null || IsDialogSection(state.LastSection))
            return;

        _isRestoringNavigationState = true;
        try
        {
            // Restore filter bar canonical selections first
            if (!string.IsNullOrWhiteSpace(state.FilterContinentId) ||
                !string.IsNullOrWhiteSpace(state.FilterCountryCode) ||
                !string.IsNullOrWhiteSpace(state.FilterCityKey))
            {
                await EnsureFilterDropdownsLoadedAsync();
                if (!string.IsNullOrWhiteSpace(state.FilterContinentId))
                {
                    var countriesForCont = await _db.GetCountriesAsync(state.FilterContinentId);
                    RunOnUi(() =>
                    {
                        _suppressFilterReload = true;
                        SelectedContinentFilter = ContinentFilterOptions.FirstOrDefault(x => x.Value.Equals(state.FilterContinentId, StringComparison.OrdinalIgnoreCase)) ?? ContinentFilterOptions.FirstOrDefault();
                        var countryItems = new List<OptionItem<string>>(countriesForCont.Count + 1)
                        {
                            new(string.Empty, _loc["Filter_All"])
                        };
                        foreach (var c in countriesForCont)
                        {
                            var val = !string.IsNullOrWhiteSpace(c.CountryCode) ? c.CountryCode : c.Key;
                            countryItems.Add(new OptionItem<string>(val, $"{c.DisplayName} ({c.Count:N0})"));
                        }
                        CountryFilterOptions.ReplaceRange(countryItems);
                        SelectedCountryFilter = CountryFilterOptions.FirstOrDefault(x => x.Value.Equals(state.FilterCountryCode, StringComparison.OrdinalIgnoreCase)) ?? CountryFilterOptions.FirstOrDefault();
                        _suppressFilterReload = false;
                    });
                }
                else if (!string.IsNullOrWhiteSpace(state.FilterCountryCode))
                {
                    RunOnUi(() =>
                    {
                        _suppressFilterReload = true;
                        SelectedCountryFilter = CountryFilterOptions.FirstOrDefault(x => x.Value.Equals(state.FilterCountryCode, StringComparison.OrdinalIgnoreCase)) ?? CountryFilterOptions.FirstOrDefault();
                        _suppressFilterReload = false;
                    });
                }

                if (!string.IsNullOrWhiteSpace(state.FilterCityKey))
                {
                    var cc = string.IsNullOrWhiteSpace(state.FilterCountryCode) ? null : CountryLocalizationService.NormalizeCountryCode(state.FilterCountryCode, state.FilterCountryCode);
                    var citiesForCountry = await _db.GetCitiesAsync(country: string.IsNullOrEmpty(cc) ? state.FilterCountryCode : null, limit: 600, countryCode: cc);
                    RunOnUi(() =>
                    {
                        _suppressFilterReload = true;
                        var cityItems = new List<OptionItem<string>>(citiesForCountry.Count + 1)
                        {
                            new(string.Empty, _loc["Filter_All"])
                        };
                        foreach (var c in citiesForCountry)
                            cityItems.Add(new OptionItem<string>(c.Key, $"{c.DisplayName} ({c.Count:N0})"));
                        CityFilterOptions.ReplaceRange(cityItems);
                        SelectedCityFilter = CityFilterOptions.FirstOrDefault(x => x.Value.Equals(state.FilterCityKey, StringComparison.OrdinalIgnoreCase)) ?? CityFilterOptions.FirstOrDefault();
                        _suppressFilterReload = false;
                    });
                }
            }

            if (state.LastSection == NavigationSection.Home)
            {
                return;
            }

            var navItem = NavigationItems.FirstOrDefault(n => n.Section == state.LastSection);
            if (navItem is null)
                return;

            _pendingRestoreStationUuid = state.LastStationUuid;
            _pendingRestoreStationIndex = Math.Max(0, state.LastStationIndex);
            _pendingRestoreCountryIndex = Math.Max(0, state.LastCountryIndex);
            _pendingRestorePrimaryIndex = state.LastSection switch
            {
                NavigationSection.Countries => Math.Max(0, state.LastCountryIndex),
                NavigationSection.Cities => Math.Max(0, state.LastCityIndex),
                _ => Math.Max(0, state.LastPrimaryFacetIndex)
            };

            string? restorePrimary = state.LastSection switch
            {
                NavigationSection.Continents => state.LastContinentId,
                NavigationSection.Countries => !string.IsNullOrWhiteSpace(state.LastCountryCode) ? state.LastCountryCode : state.LastCountryKey,
                NavigationSection.Cities => state.LastCityKey,
                _ => state.LastPrimaryFacetKey
            };

            string? restoreSecondary = state.LastSection == NavigationSection.Continents
                ? (!string.IsNullOrWhiteSpace(state.LastCountryCode) ? state.LastCountryCode : state.LastCountryKey)
                : null;

            RunOnUi(() =>
            {
                ActiveSection = state.LastSection;
                _suppressFacetReload = true;
                SelectedNavItem = navItem;
                SectionHeaderTitle = navItem.Title;
                _suppressFacetReload = false;
                NotifySectionVisibilities();
            });

            await LoadActiveSectionAsync(restorePrimary, restoreSecondary);

            if (state.LastPage > 1 && state.LastPage <= TotalPages && IsPaginationVisible)
            {
                _pendingRestoreStationUuid = state.LastStationUuid;
                _pendingRestoreStationIndex = Math.Max(0, state.LastStationIndex);
                CurrentPage = state.LastPage;
                if (ActiveSection == NavigationSection.Popular)
                    await QueryPopularStationsAsync();
                else
                    await QueryStationsCurrentViewAsync(announceCount: false);
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not restore saved navigation state; staying on default section.", ex);
        }
        finally
        {
            _isRestoringNavigationState = false;
        }
    }

    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (CurrentPage <= 1) return;
        CurrentPage--;
        if (ActiveSection == NavigationSection.Popular)
            await QueryPopularStationsAsync();
        else
            await QueryStationsCurrentViewAsync();
        _a11y.Announce(PageSummaryText);
        FocusStationListRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (CurrentPage >= TotalPages) return;
        CurrentPage++;
        if (ActiveSection == NavigationSection.Popular)
            await QueryPopularStationsAsync();
        else
            await QueryStationsCurrentViewAsync();
        _a11y.Announce(PageSummaryText);
        FocusStationListRequested?.Invoke(this, EventArgs.Empty);
    }

    // ==================== HOME DASHBOARD ====================

    public async Task RefreshStatsAndHomeAsync()
    {
        var stats = await _db.GetStatsAsync();
        var popular = await _db.QueryStationsAsync(new StationQuery { SortBy = StationSortBy.Popularity, Page = 1, PageSize = 15 });
        var recent = await _db.GetRecentlyPlayedStationsAsync(15);
        var favs = await _db.GetFavoritesAsync(null, _settings.Current.FavoriteSortMode);

        if (_isPlayingFavoritesQueue)
        {
            _activePlaybackQueue = favs.ToList();
        }

        RunOnUi(() =>
        {
            TotalStationsCount = stats.TotalStations;
            TotalCountriesCount = stats.TotalCountries;
            TotalFavoritesCount = stats.TotalFavorites;
            LastSyncDisplay = stats.LastSyncUtc.HasValue
                ? stats.LastSyncUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")
                : _loc["Home_Never"];

            foreach (var s in popular.Items) SyncStationPlayingState(s);
            HomePopularStations.ReplaceRange(popular.Items);

            foreach (var s in recent) SyncStationPlayingState(s);
            HomeRecentStations.ReplaceRange(recent);

            var topFavs = favs.Take(30).ToList();
            foreach (var s in topFavs) SyncStationPlayingState(s);
            HomeFavoriteStations.ReplaceRange(topFavs);
        });
    }

    // ==================== FAVORITES & CATEGORIES ====================

    private async Task LoadFavoriteCategoriesAsync()
    {
        var cats = await _db.GetFavoriteCategoriesAsync();
        RunOnUi(() =>
        {
            _suppressFavoriteCategoryReload = true;
            try
            {
                var prevId = SelectedFavoriteCategory?.Id;
                FavoriteCategories.Clear();
                AssignableCategories.Clear();

                var allCat = new FavoriteCategory
                {
                    Id = string.Empty,
                    Name = _loc["Favorites_AllCategories"],
                    StationCount = cats.Sum(c => c.StationCount)
                };
                FavoriteCategories.Add(allCat);

                foreach (var c in cats)
                {
                    if (string.Equals(c.Id, "default", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(c.Name, "Opšte", StringComparison.OrdinalIgnoreCase))
                    {
                        var localizedDefault = _loc["Favorites_DefaultCategory"];
                        if (!string.IsNullOrWhiteSpace(localizedDefault) && localizedDefault != "Favorites_DefaultCategory")
                        {
                            c.Name = localizedDefault;
                        }
                    }
                    FavoriteCategories.Add(c);
                    AssignableCategories.Add(c);
                }

                SelectedFavoriteCategory = FavoriteCategories.FirstOrDefault(c => c.Id == prevId) ?? FavoriteCategories[0];
                TargetAssignCategory = AssignableCategories.FirstOrDefault();
            }
            finally
            {
                _suppressFavoriteCategoryReload = false;
            }
        });
    }

    partial void OnSelectedFavoriteCategoryChanged(FavoriteCategory? value)
    {
        if (!_suppressFavoriteCategoryReload && ActiveSection == NavigationSection.Favorites && value is not null)
        {
            _ = LoadFavoritesListAsync();
        }
    }

    private async Task LoadFavoritesListAsync(string? selectStationUuid = null)
    {
        var loadId = Interlocked.Increment(ref _favoritesLoadVersion);
        var catId = SelectedFavoriteCategory?.Id;
        var favs = await _db.GetFavoritesAsync(
            string.IsNullOrWhiteSpace(catId) ? null : catId,
            _settings.Current.FavoriteSortMode);
        if (Volatile.Read(ref _favoritesLoadVersion) != loadId) return;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var normQuery = CountryLocalizationService.NormalizeSearchFieldText(SearchText);
            var terms = normQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            favs = favs.Where(s =>
            {
                var blob = CountryLocalizationService.BuildSearchBlob(
                    s.Name, s.CountryCode, s.Country, s.City, s.State, s.Continent, s.Tags, s.Language, s.Codec);
                return terms.All(t =>
                {
                    var variants = DatabaseService.ExpandDiacriticSearchVariants(t);
                    return variants.Any(v => blob.Contains(v, StringComparison.Ordinal));
                });
            }).ToList();
        }

        RunOnUi(() =>
        {
            if (Volatile.Read(ref _favoritesLoadVersion) != loadId) return;

            var preserveUuid = selectStationUuid ?? SelectedStation?.StationUuid;
            foreach (var s in favs)
            {
                s.IsFavorite = true;
                SyncStationPlayingState(s);
            }
            Stations.ReplaceRange(favs);
            TotalMatchingStations = favs.Count;
            PageSummaryText = $"{favs.Count}";
            SelectedStation = (!string.IsNullOrWhiteSpace(preserveUuid)
                ? Stations.FirstOrDefault(s => string.Equals(s.StationUuid, preserveUuid, StringComparison.OrdinalIgnoreCase))
                : null) ?? Stations.FirstOrDefault();
        });
        await LoadDeletedFavoritesAsync();
    }

    public async Task LoadDeletedFavoritesAsync()
    {
        var deleted = await _db.GetDeletedFavoritesHistoryAsync(100);
        RunOnUi(() =>
        {
            DeletedFavorites.Clear();
            foreach (var d in deleted) DeletedFavorites.Add(d);
            SelectedDeletedFavorite = DeletedFavorites.FirstOrDefault();
            OnPropertyChanged(nameof(HasDeletedFavorites));
        });
    }

    [RelayCommand]
    private void ToggleDeletedFavoritesHistory()
    {
        IsDeletedFavoritesPanelVisible = !IsDeletedFavoritesPanelVisible;
        if (IsDeletedFavoritesPanelVisible)
        {
            _ = LoadDeletedFavoritesAsync();
        }
    }

    [RelayCommand]
    public async Task RestoreDeletedFavoriteAsync(DeletedFavoriteEntry? entry)
    {
        var target = entry ?? SelectedDeletedFavorite;
        if (target is null) return;

        var restored = await _db.RestoreDeletedFavoriteAsync(target.Id);
        if (restored is not null)
        {
            SyncFavoriteStateInMemory(restored, isFavorite: true);
            await LoadFavoriteCategoriesAsync();
            await RefreshStatsAndHomeAsync();
            await LoadFavoritesListAsync(restored.StationUuid);
            var msg = _loc.Format("Fav_DeletedHistory_Restored", restored.Name);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
    }

    [RelayCommand]
    public async Task PermanentlyDeleteFavoriteHistoryAsync(DeletedFavoriteEntry? entry)
    {
        var target = entry ?? SelectedDeletedFavorite;
        if (target is null) return;

        if (ConfirmRequested is not null && !ConfirmRequested.Invoke($"{_loc["Fav_DeletedHistory_PermDeleteConfirm"]}\n\n{target.Name}"))
            return;

        await _db.PermanentlyDeleteFavoriteHistoryAsync(target.Id);
        await LoadDeletedFavoritesAsync();
        var msg = _loc.Format("Fav_DeletedHistory_PermDeleted", target.Name);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void OpenSubmitStation()
    {
        OpenSubmitStationRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void OpenEqualizer()
    {
        OpenEqualizerDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    public async Task PlayStationFromSubmissionAsync(StationSubmissionItem item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.StreamUrl)) return;
        var st = new RadioStation
        {
            StationUuid = $"preview-gh-{item.IssueNumber}",
            Name = item.StationName,
            Url = item.StreamUrl,
            UrlResolved = item.StreamUrl,
            Homepage = item.Website,
            Country = item.Country,
            City = item.City,
            Tags = item.Genre
        };
        await PlayStationAsync(st);
    }

    private void SyncFavoriteStateInMemory(RadioStation target, bool isFavorite)
    {
        var targetUuid = target.StationUuid;
        var targetUrlKey = RadioBrowserApiService.NormalizeStreamUrlKey(target.EffectiveStreamUrl);

        bool Matches(RadioStation? s)
        {
            if (s is null) return false;
            if (!string.IsNullOrWhiteSpace(targetUuid) &&
                string.Equals(s.StationUuid, targetUuid, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrWhiteSpace(targetUrlKey) &&
                string.Equals(RadioBrowserApiService.NormalizeStreamUrlKey(s.EffectiveStreamUrl), targetUrlKey, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        RunOnUi(() =>
        {
            target.IsFavorite = isFavorite;
            foreach (var s in Stations) { if (Matches(s)) s.IsFavorite = isFavorite; }
            foreach (var s in CustomStations) { if (Matches(s)) s.IsFavorite = isFavorite; }
            foreach (var s in HomePopularStations) { if (Matches(s)) s.IsFavorite = isFavorite; }
            foreach (var s in HomeRecentStations) { if (Matches(s)) s.IsFavorite = isFavorite; }
            foreach (var s in HomeFavoriteStations) { if (Matches(s)) s.IsFavorite = isFavorite; }
            if (Matches(CurrentStation))
            {
                CurrentStation!.IsFavorite = isFavorite;
                IsCurrentStationFavorite = isFavorite;
            }
        });
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(RadioStation? station)
    {
        var target = station
            ?? (ActiveSection == NavigationSection.MyStations ? SelectedCustomStation : null)
            ?? SelectedStation
            ?? CurrentStation;
        if (target is null) return;

        var currentlyFavorite = await _db.IsFavoriteAsync(target.StationUuid, target.EffectiveStreamUrl);

        if (currentlyFavorite)
        {
            if (ConfirmRequested is not null && _settings.Current.ConfirmBeforeRemoveFavorite)
            {
                var confirmPrompt = _loc["Favorites_RemoveConfirm"];
                if (string.IsNullOrWhiteSpace(confirmPrompt) || confirmPrompt == "Favorites_RemoveConfirm")
                {
                    confirmPrompt = _loc.Format("Msg_FavoriteRemoveConfirm", target.Name);
                }
                else
                {
                    confirmPrompt = $"{confirmPrompt}\n\n{target.Name}";
                }
                if (!ConfirmRequested.Invoke(confirmPrompt))
                    return;
            }

            await _db.RemoveFavoriteAsync(target.StationUuid, target.EffectiveStreamUrl);
            SyncFavoriteStateInMemory(target, isFavorite: false);
            var msg = _loc.Format("Msg_FavoriteRemoved", target.Name);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        else
        {
            // Only assign to a filtered custom category when the user is actively inside Favorites;
            // otherwise always place into the default category so the newly added station is never hidden.
            var catId = ActiveSection == NavigationSection.Favorites &&
                        SelectedFavoriteCategory is not null &&
                        !string.IsNullOrWhiteSpace(SelectedFavoriteCategory.Id)
                ? SelectedFavoriteCategory.Id
                : "default";

            await _db.AddFavoriteAsync(target, catId);
            SyncFavoriteStateInMemory(target, isFavorite: true);
            var msg = _loc.Format("Msg_FavoriteAdded", target.Name);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }

        await LoadFavoriteCategoriesAsync();
        await RefreshStatsAndHomeAsync();
        if (ActiveSection == NavigationSection.Favorites)
        {
            await LoadFavoritesListAsync(currentlyFavorite ? null : target.StationUuid);
        }
        TriggerAutoCloudSyncIfEnabled();
    }

    public void TriggerAutoCloudSyncIfEnabled()
    {
        if (_cloudSync is null || !_cloudSync.IsSignedIn || !_settings.Current.AutoSyncFavoritesOnChange)
            return;
        _cloudSync.ScheduleAutoSync(
            includeCategoriesAndCustom: _settings.Current.SyncIncludeCategoriesAndCustom,
            syncDeletions: _settings.Current.SyncDeletionsAcrossDevices);
    }

    private async Task RunStartupCloudSyncAsync()
    {
        if (_cloudSync is null || !_cloudSync.IsSignedIn) return;
        try
        {
            var res = await _cloudSync.SyncNowAsync(
                includeCategoriesAndCustom: _settings.Current.SyncIncludeCategoriesAndCustom,
                syncDeletions: _settings.Current.SyncDeletionsAcrossDevices);
            if (res.Success && (res.ImportedCount > 0 || res.RemovedCount > 0))
            {
                await LoadFavoriteCategoriesAsync();
                await LoadFavoritesListAsync();
                await RefreshStatsAndHomeAsync();
                if (_settings.Current.NotifyOnCloudSyncComplete)
                {
                    var msg = _loc.Format("FavSync_Status_SyncResult", res.ImportedCount, res.UploadedCount);
                    ShowNotification(msg, isError: false);
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"Startup cloud sync failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ToggleCurrentFavoriteAsync() => await ToggleFavoriteAsync(CurrentStation);

    // ==================== BULK STATION CHECKBOX SELECTION ====================

    private void NotifyCheckedStateChanged()
    {
        RunOnUi(() =>
        {
            OnPropertyChanged(nameof(CheckedStationsCount));
            OnPropertyChanged(nameof(HasCheckedStations));
            OnPropertyChanged(nameof(CheckedStationsSummaryText));
            foreach (var s in Stations) s.IsChecked = _checkedStations.ContainsKey(s.StationUuid);
            foreach (var s in CustomStations) s.IsChecked = _checkedStations.ContainsKey(s.StationUuid);
            foreach (var s in HomePopularStations) s.IsChecked = _checkedStations.ContainsKey(s.StationUuid);
            foreach (var s in HomeRecentStations) s.IsChecked = _checkedStations.ContainsKey(s.StationUuid);
            foreach (var s in HomeFavoriteStations) s.IsChecked = _checkedStations.ContainsKey(s.StationUuid);
        });
    }

    [RelayCommand]
    public void ToggleStationChecked(RadioStation? station)
    {
        var target = station
            ?? (ActiveSection == NavigationSection.MyStations ? SelectedCustomStation : null)
            ?? SelectedStation;
        if (target is null || string.IsNullOrWhiteSpace(target.StationUuid)) return;

        bool nowChecked;
        if (_checkedStations.ContainsKey(target.StationUuid))
        {
            _checkedStations.Remove(target.StationUuid);
            nowChecked = false;
        }
        else
        {
            _checkedStations[target.StationUuid] = target;
            nowChecked = true;
        }

        NotifyCheckedStateChanged();
        var stateKey = nowChecked ? "Bulk_StationCheckedAnnounce" : "Bulk_StationUncheckedAnnounce";
        _a11y.Announce(_loc.Format(stateKey, target.Name, _checkedStations.Count));
    }

    [RelayCommand]
    public void SelectAllVisibleStations()
    {
        IEnumerable<RadioStation> source = ActiveSection == NavigationSection.MyStations
            ? CustomStations
            : Stations;

        var added = 0;
        foreach (var st in source)
        {
            if (string.IsNullOrWhiteSpace(st.StationUuid)) continue;
            if (_checkedStations.TryAdd(st.StationUuid, st))
                added++;
        }

        NotifyCheckedStateChanged();
        var msg = _loc.Format("Bulk_SelectAllAnnounce", _checkedStations.Count);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void ClearStationSelection()
    {
        if (_checkedStations.Count == 0) return;
        _checkedStations.Clear();
        NotifyCheckedStateChanged();
        var msg = _loc["Bulk_ClearSelectionAnnounce"];
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task BulkAddCheckedToFavoritesAsync()
    {
        if (_checkedStations.Count == 0)
        {
            var emptyMsg = _loc["Bulk_NoStationsSelected"];
            ShowNotification(emptyMsg, isError: false);
            _a11y.Announce(emptyMsg);
            return;
        }

        var selectedList = _checkedStations.Values.ToList();
        var catId = ActiveSection == NavigationSection.Favorites &&
                    SelectedFavoriteCategory is not null &&
                    !string.IsNullOrWhiteSpace(SelectedFavoriteCategory.Id)
            ? SelectedFavoriteCategory.Id
            : "default";

        var addedCount = await _db.BulkAddFavoritesAsync(selectedList, catId);
        foreach (var st in selectedList)
            SyncFavoriteStateInMemory(st, isFavorite: true);

        _checkedStations.Clear();
        NotifyCheckedStateChanged();

        await LoadFavoriteCategoriesAsync();
        await RefreshStatsAndHomeAsync();
        if (ActiveSection == NavigationSection.Favorites)
        {
            await LoadFavoritesListAsync();
        }

        var msg = _loc.Format("Bulk_AddedToFavoritesAnnounce", addedCount, selectedList.Count);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task BulkRemoveCheckedFromFavoritesAsync()
    {
        if (_checkedStations.Count == 0)
        {
            var emptyMsg = _loc["Bulk_NoStationsSelected"];
            ShowNotification(emptyMsg, isError: false);
            _a11y.Announce(emptyMsg);
            return;
        }

        var selectedList = _checkedStations.Values.ToList();
        if (ConfirmRequested is not null)
        {
            var prompt = _loc.Format("Bulk_RemoveFavoritesConfirm", selectedList.Count);
            if (!ConfirmRequested.Invoke(prompt))
                return;
        }

        var removedCount = await _db.BulkRemoveFavoritesAsync(selectedList);
        foreach (var st in selectedList)
            SyncFavoriteStateInMemory(st, isFavorite: false);

        _checkedStations.Clear();
        NotifyCheckedStateChanged();

        await LoadFavoriteCategoriesAsync();
        await RefreshStatsAndHomeAsync();
        if (ActiveSection == NavigationSection.Favorites)
        {
            await LoadFavoritesListAsync();
        }

        var msg = _loc.Format("Bulk_RemovedFromFavoritesAnnounce", removedCount);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task ClearAllFavoritesAsync()
    {
        var existing = await _db.GetFavoritesAsync();
        if (existing.Count == 0)
        {
            var emptyMsg = _loc["Fav_EmptyMessage"];
            ShowNotification(emptyMsg, isError: false);
            _a11y.Announce(emptyMsg);
            return;
        }

        if (ConfirmRequested is not null)
        {
            var prompt = _loc.Format("Fav_ClearAllConfirm", existing.Count);
            if (!ConfirmRequested.Invoke(prompt))
                return;
        }

        var removed = await _db.ClearAllFavoritesAsync();
        RunOnUi(() =>
        {
            foreach (var s in Stations) s.IsFavorite = false;
            foreach (var s in CustomStations) s.IsFavorite = false;
            foreach (var s in HomePopularStations) s.IsFavorite = false;
            foreach (var s in HomeRecentStations) s.IsFavorite = false;
            HomeFavoriteStations.Clear();
            if (CurrentStation is not null)
            {
                CurrentStation.IsFavorite = false;
                IsCurrentStationFavorite = false;
            }
        });

        await LoadFavoriteCategoriesAsync();
        await RefreshStatsAndHomeAsync();
        if (ActiveSection == NavigationSection.Favorites)
        {
            await LoadFavoritesListAsync();
        }

        var msg = _loc.Format("Fav_ClearAllDone", removed);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    private void SwitchFavoritesSortToManual()
    {
        if (_settings.Current.FavoriteSortMode != FavoriteSortMode.Manual)
        {
            _settings.Current.FavoriteSortMode = FavoriteSortMode.Manual;
            try { _settings.Save(_settings.Current); } catch { }
        }
        var manualOpt = FavoriteSortOptions.FirstOrDefault(o => o.Value == FavoriteSortMode.Manual);
        if (manualOpt is not null && SelectedFavoriteSortOption?.Value != FavoriteSortMode.Manual)
        {
            _suppressFavoriteCategoryReload = true;
            SelectedFavoriteSortOption = manualOpt;
            _suppressFavoriteCategoryReload = false;
        }
    }

    [RelayCommand]
    private async Task MoveFavoriteToTopAsync()
    {
        if (ActiveSection != NavigationSection.Favorites || SelectedStation is null) return;
        var idx = Stations.IndexOf(SelectedStation);
        if (idx <= 0) return;

        SwitchFavoritesSortToManual();
        var st = SelectedStation;
        Stations.Move(idx, 0);
        SelectedStation = st;
        await _db.ReorderFavoritesAsync(Stations.Select(s => s.StationUuid).ToList());
        await RefreshStatsAndHomeAsync();
        _a11y.Announce($"{_loc["Btn_MoveToTop"]}: {st.Name}");
    }

    [RelayCommand]
    private async Task MoveFavoriteUpAsync()
    {
        if (ActiveSection != NavigationSection.Favorites || SelectedStation is null) return;
        var idx = Stations.IndexOf(SelectedStation);
        if (idx <= 0) return;

        SwitchFavoritesSortToManual();
        var st = SelectedStation;
        Stations.Move(idx, idx - 1);
        SelectedStation = st;
        await _db.ReorderFavoritesAsync(Stations.Select(s => s.StationUuid).ToList());
        await RefreshStatsAndHomeAsync();
        _a11y.Announce($"{_loc["Btn_MoveUp"]}: {st.Name}");
    }

    [RelayCommand]
    private async Task MoveFavoriteDownAsync()
    {
        if (ActiveSection != NavigationSection.Favorites || SelectedStation is null) return;
        var idx = Stations.IndexOf(SelectedStation);
        if (idx < 0 || idx >= Stations.Count - 1) return;

        SwitchFavoritesSortToManual();
        var st = SelectedStation;
        Stations.Move(idx, idx + 1);
        SelectedStation = st;
        await _db.ReorderFavoritesAsync(Stations.Select(s => s.StationUuid).ToList());
        await RefreshStatsAndHomeAsync();
        _a11y.Announce($"{_loc["Btn_MoveDown"]}: {st.Name}");
    }

    [RelayCommand]
    private async Task MoveFavoriteToBottomAsync()
    {
        if (ActiveSection != NavigationSection.Favorites || SelectedStation is null) return;
        var idx = Stations.IndexOf(SelectedStation);
        if (idx < 0 || idx >= Stations.Count - 1) return;

        SwitchFavoritesSortToManual();
        var st = SelectedStation;
        Stations.Move(idx, Stations.Count - 1);
        SelectedStation = st;
        await _db.ReorderFavoritesAsync(Stations.Select(s => s.StationUuid).ToList());
        await RefreshStatsAndHomeAsync();
        _a11y.Announce($"{_loc["Btn_MoveToBottom"]}: {st.Name}");
    }

    [RelayCommand]
    private async Task CreateFavoriteCategoryAsync()
    {
        var name = TextPromptRequested?.Invoke(_loc["Btn_NewCategory"], _loc["Favorites_CategoryPrompt"]);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            await _db.AddFavoriteCategoryAsync(name);
            await LoadFavoriteCategoriesAsync();
            _a11y.Announce($"{_loc["Btn_NewCategory"]}: {name}");
        }
        catch (Exception ex)
        {
            _log.Error("Could not create favorite category.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
        }
    }

    [RelayCommand]
    private async Task RenameFavoriteCategoryAsync()
    {
        if (SelectedFavoriteCategory is null || string.IsNullOrWhiteSpace(SelectedFavoriteCategory.Id)) return;
        var name = TextPromptRequested?.Invoke(_loc["Btn_RenameCategory"], _loc["Favorites_CategoryPrompt"]);
        if (string.IsNullOrWhiteSpace(name)) return;

        try
        {
            await _db.RenameFavoriteCategoryAsync(SelectedFavoriteCategory.Id, name);
            await LoadFavoriteCategoriesAsync();
            await LoadFavoritesListAsync();
            _a11y.Announce($"{_loc["Btn_RenameCategory"]}: {name}");
        }
        catch (Exception ex)
        {
            _log.Error("Could not rename favorite category.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
        }
    }

    [RelayCommand]
    private async Task DeleteFavoriteCategoryAsync()
    {
        if (SelectedFavoriteCategory is null || string.IsNullOrWhiteSpace(SelectedFavoriteCategory.Id) || SelectedFavoriteCategory.Id == "default")
            return;

        if (ConfirmRequested is not null && !ConfirmRequested.Invoke($"{_loc["Btn_DeleteCategory"]}: {SelectedFavoriteCategory.Name}?"))
            return;

        try
        {
            var removedName = SelectedFavoriteCategory.Name;
            await _db.DeleteFavoriteCategoryAsync(SelectedFavoriteCategory.Id);
            await LoadFavoriteCategoriesAsync();
            await LoadFavoritesListAsync();
            _a11y.Announce($"{_loc["Btn_DeleteCategory"]}: {removedName}");
        }
        catch (Exception ex)
        {
            _log.Error("Could not delete favorite category.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
        }
    }

    [RelayCommand]
    private async Task AssignSelectedFavoriteCategoryAsync()
    {
        if (SelectedStation is null || TargetAssignCategory is null) return;
        try
        {
            var stName = SelectedStation.Name;
            var catName = TargetAssignCategory.Name;
            await _db.UpdateFavoriteCategoryAsync(SelectedStation.StationUuid, TargetAssignCategory.Id);
            await LoadFavoriteCategoriesAsync();
            await LoadFavoritesListAsync(SelectedStation.StationUuid);
            _a11y.Announce($"{stName} -> {catName}");
        }
        catch (Exception ex)
        {
            _log.Error("Could not assign favorite category.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
        }
    }

    [RelayCommand]
    public async Task ExportFavoritesAsync()
    {
        try
        {
            var favs = await _db.GetFavoritesAsync();
            var cats = await _db.GetFavoriteCategoriesAsync();
            var defaultName = $"DareWorldRadio_Favorites_{DateTime.Now:yyyy-MM-dd}.json";
            var path = SaveFavoritesFileRequested?.Invoke(defaultName);
            if (string.IsNullOrWhiteSpace(path)) return;

            var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            string content = ext switch
            {
                ".csv" => FavoritesTransferService.ExportToCsv(favs),
                ".m3u" or ".m3u8" => FavoritesTransferService.ExportToM3u(favs),
                ".pls" => FavoritesTransferService.ExportToPls(favs),
                ".txt" => FavoritesTransferService.ExportToTxt(favs),
                ".xml" => FavoritesTransferService.ExportToXml(cats, favs),
                _ => FavoritesTransferService.ExportToJson(cats, favs)
            };

            var enc = ext == ".csv"
                ? new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
                : new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            await System.IO.File.WriteAllTextAsync(path, content, enc);

            var msg = _loc.Format("Favorites_ExportSuccess", favs.Count);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Error("Could not export favorites.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
            _a11y.AnnounceError(_loc["Msg_SaveError"]);
        }
    }

    [RelayCommand]
    public async Task ImportFavoritesAsync()
    {
        try
        {
            var paths = OpenStationFilesRequested?.Invoke();
            if (paths is null || paths.Length == 0)
            {
                var singlePath = OpenFavoritesFileRequested?.Invoke();
                if (string.IsNullOrWhiteSpace(singlePath)) return;
                paths = [singlePath];
            }

            var validFiles = new List<(string FileName, string Content)>();
            foreach (var p in paths.Where(p => !string.IsNullOrWhiteSpace(p) && System.IO.File.Exists(p)))
            {
                var text = await Task.Run(() => FavoritesTransferService.ReadFileTextSafe(p));
                validFiles.Add((p, text));
            }
            if (validFiles.Count == 0) return;

            var existing = await _db.GetFavoritesAsync();
            var preview = validFiles.Count == 1
                ? FavoritesTransferService.ParseImportContent(validFiles[0].Content, validFiles[0].FileName, existing)
                : FavoritesTransferService.ParseMultipleFiles(validFiles, existing);

            if (preview.StationsToImport.Count == 0)
            {
                var errSuffix = preview.ErrorMessages.Count > 0 ? " " + preview.ErrorMessages[0] : string.Empty;
                var emptyMsg = _loc.Format("Favorites_ImportNoneNew", preview.DuplicateCount, preview.InvalidUrlCount) + errSuffix;
                ShowNotification(emptyMsg, isError: preview.ErrorMessages.Count > 0 && preview.DuplicateCount == 0);
                _a11y.Announce(emptyMsg);
                return;
            }

            List<RadioStation> selectedToImport;
            if (ShowImportPreviewRequested is not null)
            {
                var chosen = ShowImportPreviewRequested.Invoke(preview);
                if (chosen is null || chosen.Count == 0) return;
                selectedToImport = chosen;
            }
            else if (ConfirmRequested is not null)
            {
                var prompt = _loc.Format(
                    "Favorites_ImportConfirm",
                    preview.StationsToImport.Count,
                    preview.DuplicateCount,
                    preview.InvalidUrlCount);
                if (!ConfirmRequested.Invoke(prompt)) return;
                selectedToImport = preview.StationsToImport;
            }
            else
            {
                selectedToImport = preview.StationsToImport;
            }

            var existingCats = await _db.GetFavoriteCategoriesAsync();
            var existingCatIds = new HashSet<string>(existingCats.Select(c => c.Id), StringComparer.OrdinalIgnoreCase);
            var existingCatsByName = existingCats
                .GroupBy(c => c.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var importedCatIdMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var cat in preview.Categories)
            {
                if (string.IsNullOrWhiteSpace(cat.Id)) continue;
                if (existingCatIds.Contains(cat.Id))
                {
                    importedCatIdMap[cat.Id] = cat.Id;
                }
                else if (existingCatsByName.TryGetValue(cat.Name.Trim(), out var matchedId))
                {
                    importedCatIdMap[cat.Id] = matchedId;
                }
                else
                {
                    try
                    {
                        var created = await _db.AddFavoriteCategoryAsync(cat.Name);
                        existingCatIds.Add(created.Id);
                        existingCatsByName[created.Name.Trim()] = created.Id;
                        importedCatIdMap[cat.Id] = created.Id;
                    }
                    catch { }
                }
            }

            var imported = 0;
            foreach (var st in selectedToImport)
            {
                var mappedCatId = !string.IsNullOrWhiteSpace(st.FavoriteCategoryId) && importedCatIdMap.TryGetValue(st.FavoriteCategoryId, out var cid)
                    ? cid
                    : (!string.IsNullOrWhiteSpace(st.FavoriteCategoryId) && existingCatIds.Contains(st.FavoriteCategoryId)
                        ? st.FavoriteCategoryId
                        : "default");
                await _db.AddFavoriteAsync(st, mappedCatId);
                imported++;
            }

            await LoadFavoriteCategoriesAsync();
            await RefreshStatsAndHomeAsync();
            if (ActiveSection == NavigationSection.Favorites)
            {
                await LoadFavoritesListAsync();
            }

            var msg = _loc.Format("Favorites_ImportSuccess", imported, preview.DuplicateCount);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Error("Could not import favorites.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
            _a11y.AnnounceError(_loc["Msg_SaveError"]);
        }
    }

    // ==================== RECENTLY PLAYED & HISTORY ====================

    private async Task LoadRecentlyPlayedAsync()
    {
        var list = await _db.GetRecentlyPlayedStationsAsync(80);
        RunOnUi(() =>
        {
            Stations.Clear();
            foreach (var s in list) { SyncStationPlayingState(s); Stations.Add(s); }
            TotalMatchingStations = list.Count;
            SelectedStation = Stations.FirstOrDefault();
        });
    }

    private async Task LoadHistoryAsync()
    {
        var entries = await _db.GetHistoryAsync(300);
        RunOnUi(() =>
        {
            HistoryEntries.Clear();
            foreach (var e in entries) HistoryEntries.Add(e);
            SelectedHistoryEntry = HistoryEntries.FirstOrDefault();
        });
    }

    partial void OnSaveListeningHistoryChanged(bool value)
    {
        if (_settings.Current.SaveListeningHistory == value) return;
        _settings.Current.SaveListeningHistory = value;
        _settings.Save(_settings.Current);
    }

    [RelayCommand]
    private async Task PlayHistoryEntryAsync(ListeningHistoryEntry? entry)
    {
        var target = entry ?? SelectedHistoryEntry;
        if (target is null) return;

        var existing = await _db.GetStationByUuidAsync(target.StationUuid);
        var station = existing ?? new RadioStation
        {
            StationUuid = target.StationUuid,
            Name = target.StationName,
            Url = target.StreamUrl,
            UrlResolved = target.StreamUrl,
            Country = target.Country,
            City = target.City,
            Tags = target.Tags,
            Codec = target.Codec,
            Bitrate = target.Bitrate
        };

        await PlayStationAsync(station);
    }

    [RelayCommand]
    private async Task DeleteHistoryEntryAsync(ListeningHistoryEntry? entry)
    {
        var target = entry ?? SelectedHistoryEntry;
        if (target is null) return;
        await _db.DeleteHistoryEntryAsync(target.Id);
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task ClearAllHistoryAsync()
    {
        var confirmed = ConfirmRequested?.Invoke(_loc["Confirm_ClearHistory"]) ?? true;
        if (!confirmed) return;

        await _db.ClearHistoryAsync();
        await LoadHistoryAsync();
        await RefreshStatsAndHomeAsync();
        ShowNotification(_loc["Msg_HistoryCleared"], isError: false);
        _a11y.Announce(_loc["Msg_HistoryCleared"]);
    }

    // ==================== MY RADIO STATIONS (CUSTOM CRUD) ====================

    private async Task LoadCustomStationsAsync()
    {
        var result = await _db.QueryStationsAsync(new StationQuery { CustomOnly = true, Page = 1, PageSize = 500, SortBy = StationSortBy.Name });
        RunOnUi(() =>
        {
            CustomStations.Clear();
            foreach (var s in result.Items) { SyncStationPlayingState(s); CustomStations.Add(s); }
        });
    }

    partial void OnSelectedCustomStationChanged(RadioStation? value)
    {
        NotifyPlayStopButtonStateChanged();
        if (value is null) return;
        CustomEditUuid = value.StationUuid;
        CustomName = value.Name;
        CustomUrl = value.Url;
        CustomCountry = value.Country;
        CustomCity = value.City;
        CustomGenre = value.Tags;
        CustomLanguage = value.Language;
        StreamTestStatus = string.Empty;
    }

    [RelayCommand]
    private void NewCustomStationForm()
    {
        SelectedCustomStation = null;
        CustomEditUuid = string.Empty;
        CustomName = string.Empty;
        CustomUrl = string.Empty;
        CustomCountry = string.Empty;
        CustomCity = string.Empty;
        CustomGenre = string.Empty;
        CustomLanguage = string.Empty;
        StreamTestStatus = string.Empty;
    }

    [RelayCommand]
    private async Task SaveCustomStationAsync()
    {
        if (string.IsNullOrWhiteSpace(CustomName) || !RadioBrowserApiService.IsValidStreamUrl(CustomUrl))
        {
            ShowNotification(_loc["Err_RequiredFields"], isError: true);
            _a11y.AnnounceError(_loc["Err_RequiredFields"]);
            return;
        }

        try
        {
            var station = new RadioStation
            {
                StationUuid = string.IsNullOrWhiteSpace(CustomEditUuid) ? "custom-" + Guid.NewGuid().ToString("N") : CustomEditUuid,
                Name = CustomName.Trim(),
                Url = CustomUrl.Trim(),
                UrlResolved = CustomUrl.Trim(),
                Country = CustomCountry.Trim(),
                City = CustomCity.Trim(),
                Tags = CustomGenre.Trim(),
                Language = CustomLanguage.Trim(),
                IsCustom = true
            };

            await _db.SaveCustomStationAsync(station);
            await LoadCustomStationsAsync();
            await LoadFilterDropdownsAsync();
            await RefreshStatsAndHomeAsync();

            var msg = _loc.Format("Msg_CustomSaved", station.Name);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
            NewCustomStationForm();
        }
        catch (Exception ex)
        {
            _log.Error("Failed to save custom station.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
        }
    }

    [RelayCommand]
    public async Task ImportLocalStationsAsync()
    {
        try
        {
            var paths = OpenStationFilesRequested?.Invoke();
            if (paths is null || paths.Length == 0)
            {
                var singlePath = OpenFavoritesFileRequested?.Invoke();
                if (string.IsNullOrWhiteSpace(singlePath)) return;
                paths = [singlePath];
            }

            var validFiles = new List<(string FileName, string Content)>();
            foreach (var p in paths.Where(p => !string.IsNullOrWhiteSpace(p) && System.IO.File.Exists(p)))
            {
                var text = await Task.Run(() => FavoritesTransferService.ReadFileTextSafe(p));
                validFiles.Add((p, text));
            }
            if (validFiles.Count == 0) return;

            var existingCustom = await _db.QueryStationsAsync(new StationQuery { CustomOnly = true, Page = 1, PageSize = 2000, SortBy = StationSortBy.Name, OnlyWorking = false });
            var preview = validFiles.Count == 1
                ? FavoritesTransferService.ParseImportContent(validFiles[0].Content, validFiles[0].FileName, existingCustom.Items)
                : FavoritesTransferService.ParseMultipleFiles(validFiles, existingCustom.Items);

            if (preview.StationsToImport.Count == 0)
            {
                var errSuffix = preview.ErrorMessages.Count > 0 ? " " + preview.ErrorMessages[0] : string.Empty;
                var emptyMsg = _loc.Format("Favorites_ImportNoneNew", preview.DuplicateCount, preview.InvalidUrlCount) + errSuffix;
                ShowNotification(emptyMsg, isError: preview.ErrorMessages.Count > 0 && preview.DuplicateCount == 0);
                _a11y.Announce(emptyMsg);
                return;
            }

            List<RadioStation> selectedToImport;
            if (ShowImportPreviewRequested is not null)
            {
                var chosen = ShowImportPreviewRequested.Invoke(preview);
                if (chosen is null || chosen.Count == 0) return;
                selectedToImport = chosen;
            }
            else if (ConfirmRequested is not null)
            {
                var prompt = _loc.Format("ImportStations_Confirm", preview.StationsToImport.Count, preview.DuplicateCount, preview.InvalidUrlCount);
                if (!ConfirmRequested.Invoke(prompt)) return;
                selectedToImport = preview.StationsToImport;
            }
            else
            {
                selectedToImport = preview.StationsToImport;
            }

            var imported = 0;
            foreach (var st in selectedToImport)
            {
                st.StationUuid = "custom-" + Guid.NewGuid().ToString("N");
                st.IsCustom = true;
                await _db.SaveCustomStationAsync(st);
                imported++;
            }

            await LoadCustomStationsAsync();
            await LoadFilterDropdownsAsync();
            await RefreshStatsAndHomeAsync();
            var msg = _loc.Format("ImportStations_Success", imported, preview.DuplicateCount);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Error("Could not import local stations.", ex);
            ShowNotification(_loc["Msg_SaveError"], isError: true);
            _a11y.AnnounceError(_loc["Msg_SaveError"]);
        }
    }

    [RelayCommand]
    private async Task DeleteCustomStationAsync()
    {
        if (SelectedCustomStation is null) return;
        var name = SelectedCustomStation.Name;
        if (ConfirmRequested is not null && !ConfirmRequested.Invoke($"{_loc["MyStations_DeleteConfirm"]}\n\n{name}"))
            return;
        await _db.DeleteCustomStationAsync(SelectedCustomStation.StationUuid);
        NewCustomStationForm();
        await LoadCustomStationsAsync();
        await RefreshStatsAndHomeAsync();

        var msg = _loc.Format("Msg_CustomDeleted", name);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    partial void OnSelectedDiscoveredStreamChanged(DiscoveredAudioStream? value)
    {
        if (value is not null)
        {
            CustomUrl = value.Url;
        }
    }

    [RelayCommand]
    private async Task DiscoverWebsiteStreamsAsync()
    {
        if (string.IsNullOrWhiteSpace(CustomUrl))
        {
            StreamTestStatus = _loc["Err_InvalidStreamUrl"];
            _a11y.AnnounceError(StreamTestStatus);
            return;
        }

        IsDiscoveringWebsiteStreams = true;
        StreamTestStatus = _loc["WebDiscovery_Searching"];
        _a11y.Announce(StreamTestStatus);
        try
        {
            var result = await WebsiteStreamDiscoveryService.DiscoverAsync(CustomUrl);
            RunOnUi(() =>
            {
                DiscoveredWebsiteStreams.Clear();
                foreach (var st in result.Streams)
                {
                    DiscoveredWebsiteStreams.Add(st);
                }
                OnPropertyChanged(nameof(HasMultipleDiscoveredStreams));
            });

            if (result.Success)
            {
                var first = result.Streams[0];
                RunOnUi(() =>
                {
                    SelectedDiscoveredStream = first;
                    CustomUrl = first.Url;
                    if (string.IsNullOrWhiteSpace(CustomName) && !string.IsNullOrWhiteSpace(result.SuggestedStationName))
                    {
                        CustomName = result.SuggestedStationName;
                    }
                });

                StreamTestStatus = result.Streams.Count == 1
                    ? _loc.Format("WebDiscovery_FoundSingle", first.FormatLabel)
                    : _loc.Format("WebDiscovery_FoundMultiple", result.Streams.Count);
                _a11y.Announce(StreamTestStatus);
            }
            else
            {
                StreamTestStatus = _loc["WebDiscovery_NotFound"];
                _a11y.AnnounceError(StreamTestStatus);
            }
        }
        finally
        {
            IsDiscoveringWebsiteStreams = false;
        }
    }

    [RelayCommand]
    private async Task TestCustomStreamAsync()
    {
        if (!RadioBrowserApiService.IsValidStreamUrl(CustomUrl))
        {
            StreamTestStatus = _loc["Err_InvalidStreamUrl"];
            _a11y.AnnounceError(StreamTestStatus);
            return;
        }

        IsTestingStream = true;
        StreamTestStatus = _loc["Status_Connecting"];
        try
        {
            var result = await _api.TestStreamAsync(CustomUrl);
            if (result.Success)
            {
                var detail = string.IsNullOrWhiteSpace(result.ContentType)
                    ? _loc["Msg_StreamTestOk"]
                    : $"{_loc["Msg_StreamTestOk"]} ({result.ContentType}{(result.BitrateKbps > 0 ? $", {result.BitrateKbps} kbps" : string.Empty)})";
                StreamTestStatus = detail;
                _a11y.Announce(detail);
            }
            else
            {
                StreamTestStatus = _loc["Msg_StreamTestFail"];
                _a11y.AnnounceError(StreamTestStatus);
            }
        }
        finally
        {
            IsTestingStream = false;
        }
    }

    // ==================== PLAYBACK CONTROLS ====================

    public bool IsAnyPlaybackActive =>
        IsPlaying || _player.Status is PlaybackStatus.Playing
            or PlaybackStatus.Connecting
            or PlaybackStatus.Buffering
            or PlaybackStatus.Reconnecting;

    private RadioStation? ResolveActiveTargetStation()
    {
        return ActiveSection == NavigationSection.MyStations
            ? SelectedCustomStation ?? CurrentStation
            : SelectedStation ?? CurrentStation;
    }

    public bool IsPlayStopButtonActive
    {
        get
        {
            if (ActiveSection == NavigationSection.Recordings && SelectedRecording is not null)
            {
                return IsAnyPlaybackActive &&
                       string.Equals(_player.CurrentLocalFilePath, SelectedRecording.FilePath, StringComparison.OrdinalIgnoreCase);
            }

            if (ActiveSection == NavigationSection.History && SelectedHistoryEntry is not null)
            {
                return IsAnyPlaybackActive &&
                       CurrentStation is not null &&
                       string.Equals(CurrentStation.StationUuid, SelectedHistoryEntry.StationUuid, StringComparison.OrdinalIgnoreCase);
            }

            var target = ResolveActiveTargetStation();
            return target is not null && IsStationCurrentlyActive(target);
        }
    }

    public string PlayStopButtonText => IsPlayStopButtonActive ? _loc["Btn_Stop"] : _loc["Btn_Play"];

    public string PlayStopButtonItemStatus => IsPlayStopButtonActive ? PlaybackStatusText : _loc["Status_Stopped"];

    public string PlayStopButtonAccessibleName
    {
        get
        {
            var targetName = ActiveSection switch
            {
                NavigationSection.Recordings => SelectedRecording?.DisplayName ?? CurrentStation?.Name ?? string.Empty,
                NavigationSection.History => SelectedHistoryEntry?.StationName ?? CurrentStation?.Name ?? string.Empty,
                _ => ResolveActiveTargetStation()?.Name ?? string.Empty
            };

            if (IsPlayStopButtonActive)
            {
                return string.IsNullOrWhiteSpace(targetName)
                    ? $"{_loc["Btn_Stop"]} ({PlaybackStatusText})"
                    : $"{_loc["Btn_Stop"]} — {targetName} ({PlaybackStatusText})";
            }

            return string.IsNullOrWhiteSpace(targetName)
                ? _loc["Btn_Play"]
                : $"{_loc["Btn_Play"]} — {targetName}";
        }
    }

    public void NotifyPlayStopButtonStateChanged()
    {
        OnPropertyChanged(nameof(IsAnyPlaybackActive));
        OnPropertyChanged(nameof(IsAudioEqualizerActive));
        OnPropertyChanged(nameof(IsPlayStopButtonActive));
        OnPropertyChanged(nameof(PlayStopButtonText));
        OnPropertyChanged(nameof(PlayStopButtonItemStatus));
        OnPropertyChanged(nameof(PlayStopButtonAccessibleName));
    }

    [RelayCommand]
    public void OpenNowPlaying()
    {
        OpenNowPlayingDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void ToggleCompactMode()
    {
        IsCompactMode = !IsCompactMode;
        _settings.Current.CompactMode = IsCompactMode;
        try { _settings.Save(_settings.Current); } catch { }
        _a11y.Announce(CompactModeButtonText);
    }

    /// <summary>
    /// Unified playback toggle shared by BOTH the Play/Stop mouse button AND the keyboard Enter key:
    /// - If the selected station (or active current station) is already playing/connecting, stops playback.
    /// - If another station is selected while one is playing, stops the previous and plays the new one.
    /// - If playback is stopped/paused, starts or resumes playback cleanly without double-triggering.
    /// </summary>
    [RelayCommand]
    public async Task ToggleOrPlaySelectedAsync()
    {
        if (ActiveSection == NavigationSection.Recordings && SelectedRecording is not null)
        {
            if (IsAnyPlaybackActive &&
                string.Equals(_player.CurrentLocalFilePath, SelectedRecording.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                await StopPlaybackAsync();
                return;
            }
            if (CurrentStation is not null &&
                string.Equals(_player.CurrentLocalFilePath, SelectedRecording.FilePath, StringComparison.OrdinalIgnoreCase) &&
                _player.Status == PlaybackStatus.Paused)
            {
                await _player.PauseOrResumeAsync();
                return;
            }
            await PlaySelectedRecordingAsync(SelectedRecording);
            return;
        }

        if (ActiveSection == NavigationSection.History && SelectedHistoryEntry is not null)
        {
            await ToggleOrPlayHistoryEntryAsync(SelectedHistoryEntry);
            return;
        }

        var target = ResolveActiveTargetStation();
        if (target is null)
        {
            if (IsAnyPlaybackActive)
            {
                await StopPlaybackAsync();
                return;
            }
            var msg = _loc["Msg_NoStationSelected"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
            return;
        }

        if (CurrentStation is not null &&
            IsSameStation(CurrentStation, target) &&
            _player.Status == PlaybackStatus.Paused)
        {
            await _player.PauseOrResumeAsync();
            return;
        }

        await ToggleOrPlayStationAsync(target);
    }

    [RelayCommand]
    public async Task PlaySelectedAsync()
    {
        if (ActiveSection == NavigationSection.Recordings && SelectedRecording is not null)
        {
            if (CurrentStation is not null &&
                string.Equals(_player.CurrentLocalFilePath, SelectedRecording.FilePath, StringComparison.OrdinalIgnoreCase) &&
                _player.Status == PlaybackStatus.Paused)
            {
                await _player.PauseOrResumeAsync();
                return;
            }
            await PlaySelectedRecordingAsync(SelectedRecording);
            return;
        }

        if (ActiveSection == NavigationSection.History && SelectedHistoryEntry is not null)
        {
            await PlayHistoryEntryAsync(SelectedHistoryEntry);
            return;
        }

        var target = ResolveActiveTargetStation();

        if (target is null)
        {
            var msg = _loc["Msg_NoStationSelected"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
            return;
        }

        if (CurrentStation is not null &&
            CurrentStation.StationUuid == target.StationUuid &&
            _player.Status == PlaybackStatus.Paused)
        {
            await _player.PauseOrResumeAsync();
            return;
        }

        await PlayStationAsync(target);
    }

    [RelayCommand]
    public async Task PlayRandomStationAsync()
    {
        var scope = IsStationBrowseView ? BuildBaseQuery() : null;
        var station = await _db.GetRandomStationAsync(scope, CurrentStation?.StationUuid);
        if (station is null)
        {
            var msg = _loc["Msg_NoStationsInDatabase"];
            ShowNotification(msg, isError: true);
            _a11y.AnnounceError(msg);
            return;
        }

        var country = station.LocalizedCountry;
        var announcement = string.IsNullOrWhiteSpace(country)
            ? _loc.Format("Msg_RandomStationSelectedNoCountry", station.Name)
            : _loc.Format("Msg_RandomStationSelected", station.Name, country);
        ShowNotification(announcement, isError: false);
        _a11y.Announce(announcement);

        await PlayStationAsync(station);
    }

    [RelayCommand]
    public void CopyStationUrl(object? parameter = null)
    {
        string? url = null;
        string stationName = string.Empty;

        if (parameter is RadioStation paramStation)
        {
            stationName = paramStation.Name;
            url = ResolveBestCopyableStreamUrl(paramStation);
        }
        else if (parameter is ListeningHistoryEntry paramHistory)
        {
            stationName = paramHistory.StationName;
            url = paramHistory.StreamUrl;
        }
        else if (ActiveSection == NavigationSection.MyStations && SelectedCustomStation is not null)
        {
            stationName = SelectedCustomStation.Name;
            url = ResolveBestCopyableStreamUrl(SelectedCustomStation);
        }
        else if (ActiveSection == NavigationSection.History && SelectedHistoryEntry is not null)
        {
            stationName = SelectedHistoryEntry.StationName;
            url = SelectedHistoryEntry.StreamUrl;
        }
        else
        {
            var target = SelectedStation ?? CurrentStation;
            if (target is not null && !target.StationUuid.StartsWith("recording-", StringComparison.OrdinalIgnoreCase))
            {
                stationName = target.Name;
                url = ResolveBestCopyableStreamUrl(target);
            }
        }

        if (string.IsNullOrWhiteSpace(url) || !RadioBrowserApiService.IsValidStreamUrl(url))
        {
            var err = _loc["Msg_StreamUrlUnavailable"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        var trimmedUrl = url.Trim();
        if (!TryCopyTextToClipboard(trimmedUrl))
        {
            var err = _loc["Msg_CopyUrlFailed"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        var msg = string.IsNullOrWhiteSpace(stationName)
            ? _loc["Msg_StreamUrlCopiedGeneric"]
            : _loc.Format("Msg_StreamUrlCopied", stationName);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void ShareStation(object? parameter = null)
    {
        RadioStation? target = null;
        if (parameter is RadioStation paramStation)
        {
            target = paramStation;
        }
        else if (parameter is ListeningHistoryEntry paramHistory && !string.IsNullOrWhiteSpace(paramHistory.StreamUrl))
        {
            target = new RadioStation
            {
                StationUuid = paramHistory.StationUuid,
                Name = paramHistory.StationName,
                Url = paramHistory.StreamUrl,
                UrlResolved = paramHistory.StreamUrl,
                Country = paramHistory.Country
            };
        }
        else if (ActiveSection == NavigationSection.MyStations && SelectedCustomStation is not null)
        {
            target = SelectedCustomStation;
        }
        else if (ActiveSection == NavigationSection.History && SelectedHistoryEntry is not null && !string.IsNullOrWhiteSpace(SelectedHistoryEntry.StreamUrl))
        {
            target = new RadioStation
            {
                StationUuid = SelectedHistoryEntry.StationUuid,
                Name = SelectedHistoryEntry.StationName,
                Url = SelectedHistoryEntry.StreamUrl,
                UrlResolved = SelectedHistoryEntry.StreamUrl,
                Country = SelectedHistoryEntry.Country
            };
        }
        else
        {
            target = SelectedStation ?? CurrentStation;
        }

        if (target is null ||
            target.StationUuid.StartsWith("recording-", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(StationShareService.GetEffectiveUrl(target)))
        {
            var err = _loc["Msg_StreamUrlUnavailable"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        ShareStationRequested?.Invoke(target);
    }

    public async Task OpenDeepLinkAsync(string? rawUri)
    {
        var parsed = StationShareService.TryParseDeepLink(rawUri);
        if (parsed is null) return;

        RadioStation? resolved = null;
        if (!string.IsNullOrWhiteSpace(parsed.StationUuid))
        {
            resolved = await _db.GetStationByUuidAsync(parsed.StationUuid);
        }
        var stationToPlay = resolved ?? parsed;
        await PlayStationAsync(stationToPlay);
        var msg = _loc.Format("Share_Msg_DeepLinkOpened", stationToPlay.Name);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    private string? ResolveBestCopyableStreamUrl(RadioStation station)
    {
        if (CurrentStation is not null &&
            string.Equals(CurrentStation.StationUuid, station.StationUuid, StringComparison.OrdinalIgnoreCase) &&
            RadioBrowserApiService.IsValidStreamUrl(_player.ActiveResolvedStreamUrl))
        {
            return _player.ActiveResolvedStreamUrl;
        }

        if (RadioBrowserApiService.IsValidStreamUrl(station.UrlResolved))
            return station.UrlResolved;

        if (RadioBrowserApiService.IsValidStreamUrl(station.Url))
            return station.Url;

        if (RadioBrowserApiService.IsValidStreamUrl(station.BackupUrl1))
            return station.BackupUrl1;

        if (RadioBrowserApiService.IsValidStreamUrl(station.BackupUrl2))
            return station.BackupUrl2;

        return null;
    }

    private bool TryCopyTextToClipboard(string text)
    {
        if (CopyToClipboardAction is not null)
        {
            CopyToClipboardAction(text);
            return true;
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetText(text);
                return true;
            }
            catch (Exception ex)
            {
                _log.Warn($"Clipboard copy attempt {attempt + 1} failed.", ex);
                Thread.Sleep(40);
            }
        }
        return false;
    }

    public static bool IsSameStation(RadioStation? a, RadioStation? b)
    {
        if (a is null || b is null) return false;
        if (!string.IsNullOrWhiteSpace(a.StationUuid) &&
            !string.IsNullOrWhiteSpace(b.StationUuid) &&
            string.Equals(a.StationUuid, b.StationUuid, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var urlA = RadioBrowserApiService.NormalizeStreamUrlKey(a.EffectiveStreamUrl);
        var urlB = RadioBrowserApiService.NormalizeStreamUrlKey(b.EffectiveStreamUrl);
        return !string.IsNullOrEmpty(urlA) && string.Equals(urlA, urlB, StringComparison.OrdinalIgnoreCase);
    }

    public bool IsStationCurrentlyActive(RadioStation? station)
    {
        if (station is null || CurrentStation is null) return false;
        if (!IsSameStation(CurrentStation, station)) return false;

        return IsPlaying || _player.Status is PlaybackStatus.Playing
            or PlaybackStatus.Connecting
            or PlaybackStatus.Buffering
            or PlaybackStatus.Reconnecting;
    }

    /// <summary>
    /// Handles Enter key playback toggle on a selected radio station:
    /// - If the selected station is already active, stops playback.
    /// - If another station is active, stops it and starts the newly selected station.
    /// - If no station is active, starts playback of the selected station.
    /// - Safely ignores null selection, concurrent calls, and rapid double-triggers.
    /// </summary>
    [RelayCommand]
    public async Task ToggleOrPlayStationAsync(RadioStation? station)
    {
        if (station is null) return;

        var key = !string.IsNullOrWhiteSpace(station.StationUuid)
            ? station.StationUuid
            : RadioBrowserApiService.NormalizeStreamUrlKey(station.EffectiveStreamUrl);

        if (Interlocked.CompareExchange(ref _enterToggleInFlight, 1, 0) != 0)
            return;

        try
        {
            var now = DateTime.UtcNow;
            if (!string.IsNullOrEmpty(key) &&
                string.Equals(key, _lastEnterToggleKey, StringComparison.OrdinalIgnoreCase) &&
                (now - _lastEnterToggleUtc).TotalMilliseconds < 250)
            {
                return;
            }

            _lastEnterToggleKey = key;
            _lastEnterToggleUtc = now;

            if (IsStationCurrentlyActive(station))
            {
                await StopPlaybackAsync();
                _lastEnterToggleUtc = DateTime.UtcNow;
                return;
            }

            await PlayStationAsync(station);
            _lastEnterToggleUtc = DateTime.UtcNow;
        }
        finally
        {
            Volatile.Write(ref _enterToggleInFlight, 0);
        }
    }

    [RelayCommand]
    public async Task ToggleOrPlayHistoryEntryAsync(ListeningHistoryEntry? entry)
    {
        var target = entry ?? SelectedHistoryEntry;
        if (target is null) return;

        var station = await _db.GetStationByUuidAsync(target.StationUuid) ?? new RadioStation
        {
            StationUuid = target.StationUuid,
            Name = target.StationName,
            Country = target.Country,
            City = target.City,
            Url = target.StreamUrl,
            UrlResolved = target.StreamUrl,
            Tags = target.Tags,
            Codec = target.Codec,
            Bitrate = target.Bitrate
        };

        await ToggleOrPlayStationAsync(station);
    }

    /// <summary>
    /// Starts playback of a station using ALL favorites across all countries and folders as a single
    /// unlimited playback queue (zero 50/100/etc. cap).
    /// </summary>
    public async Task PlayFromFavoritesAsync(RadioStation? station)
    {
        if (station is null) return;
        _autoSkipCoordinator.Reset();
        var allFavs = PlaybackQueueNavigator.DeduplicateByUuid(
            await _db.GetFavoritesAsync(null, _settings.Current.FavoriteSortMode));
        if (allFavs.Count > 0)
        {
            _activePlaybackQueue = allFavs;
            _isPlayingFavoritesQueue = true;
        }
        await PlayStationInternalAsync(station, preserveQueue: true);
    }

    [RelayCommand]
    public async Task PlayStationAsync(RadioStation? station)
    {
        if (station is null) return;
        _autoSkipCoordinator.Reset();

        if (ActiveSection == NavigationSection.Favorites)
        {
            await PlayFromFavoritesAsync(station);
            return;
        }

        // Capture the active list as playback queue when playing outside Favorites
        IReadOnlyList<RadioStation> contextList = ActiveSection switch
        {
            NavigationSection.MyStations when CustomStations.Count > 0 => CustomStations,
            NavigationSection.Home when HomeFavoriteStations.Any(s => IsSameStation(s, station)) =>
                await _db.GetFavoritesAsync(null, _settings.Current.FavoriteSortMode),
            NavigationSection.Home when HomePopularStations.Count > 0 => HomePopularStations,
            _ when Stations.Count > 0 => Stations,
            _ => [station]
        };

        var fromHomeFavs = ActiveSection == NavigationSection.Home &&
                           HomeFavoriteStations.Any(s => IsSameStation(s, station));
        _isPlayingFavoritesQueue = fromHomeFavs;
        _activePlaybackQueue = PlaybackQueueNavigator.DeduplicateByUuid(contextList);

        await PlayStationInternalAsync(station, preserveQueue: true);
    }

    private async Task TryAutoPlayLastStationAsync()
    {
        try
        {
            RadioStation? last = null;
            if (!string.IsNullOrWhiteSpace(_settings.Current.LastPlayedStationUuid))
            {
                last = await _db.GetStationByUuidAsync(_settings.Current.LastPlayedStationUuid);
            }

            if (last is null && RadioBrowserApiService.IsValidStreamUrl(_settings.Current.LastPlayedStationUrl))
            {
                last = new RadioStation
                {
                    StationUuid = string.IsNullOrWhiteSpace(_settings.Current.LastPlayedStationUuid)
                        ? $"last-{Guid.NewGuid():N}"
                        : _settings.Current.LastPlayedStationUuid,
                    Name = string.IsNullOrWhiteSpace(_settings.Current.LastPlayedStationName)
                        ? _loc["Player_NoStation"]
                        : _settings.Current.LastPlayedStationName,
                    Url = _settings.Current.LastPlayedStationUrl,
                    UrlResolved = _settings.Current.LastPlayedStationUrl,
                    Country = _settings.Current.LastPlayedStationCountry,
                    City = _settings.Current.LastPlayedStationCity
                };
            }

            if (last is null) return;

            if (_settings.Current.LastPlayedWasFavoritesQueue)
            {
                await PlayFromFavoritesAsync(last);
            }
            else
            {
                await PlayStationAsync(last);
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not auto-play last listened station on startup.", ex);
            var err = _loc["Err_StreamUnavailable"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    private async Task PlayStationInternalAsync(RadioStation station, bool preserveQueue)
    {
        UpdateCurrentStationDisplay(station, deferPlaybackSideEffects: true);

        _settings.Current.LastPlayedStationUuid = station.StationUuid;
        _settings.Current.LastPlayedStationName = station.Name;
        _settings.Current.LastPlayedStationUrl = station.EffectiveStreamUrl;
        _settings.Current.LastPlayedStationCountry = station.Country ?? string.Empty;
        _settings.Current.LastPlayedStationCity = station.City ?? string.Empty;
        _settings.Current.LastPlayedWasFavoritesQueue = _isPlayingFavoritesQueue || ActiveSection == NavigationSection.Favorites;
        // Persist last-played station off the WPF UI thread so starting playback never blocks
        // UIA/NVDA queries on disk I/O or Windows Registry access.
        var settingsSnapshot = _settings.Current.Clone();
        _ = Task.Run(() =>
        {
            try { _settings.Save(settingsSnapshot, updateStartupRegistry: false); }
            catch { }
        });

        if (_settings.Current.SaveListeningHistory)
        {
            _ = Task.Run(async () =>
            {
                try { await _db.RecordListeningHistoryAsync(station); }
                catch (Exception ex) { _log.Warn("Could not record history.", ex); }
            });
        }

        // Respect Radio Browser click tracking in background
        _ = Task.Run(() => _api.RegisterStationClickAsync(station.StationUuid));

        await _player.PlayStationAsync(station);
    }

    [RelayCommand]
    public async Task PlayPauseAsync()
    {
        if (CurrentStation is null)
        {
            await PlaySelectedAsync();
            return;
        }
        await _player.PauseOrResumeAsync();
    }

    [RelayCommand]
    public async Task StopPlaybackAsync()
    {
        _autoSkipCoordinator.Reset();
        await _player.StopAsync();
    }

    /// <summary>4.3.5: stops playback with a guaranteed smooth volume fade-out (used by the sleep timer).</summary>
    public async Task StopPlaybackWithFadeAsync()
    {
        await _player.StopAsync(forceFade: true);
    }

    partial void OnVolumeChanged(int value)
    {
        _player.SetVolume(value);
        _settings.Current.LastVolume = value;
    }

    [RelayCommand]
    public void VolumeUp()
    {
        Volume = Math.Min(100, Volume + 5);
        _a11y.Announce(_loc.Format("Msg_VolumeChanged", Volume));
    }

    [RelayCommand]
    public void VolumeDown()
    {
        Volume = Math.Max(0, Volume - 5);
        _a11y.Announce(_loc.Format("Msg_VolumeChanged", Volume));
    }

    [RelayCommand]
    public void ToggleMute()
    {
        _player.ToggleMute();
        _a11y.Announce(_player.IsMuted ? _loc["Msg_Muted"] : _loc["Msg_Unmuted"]);
    }

    public void SetMuteState(bool mute)
    {
        if (_player.IsMuted != mute)
        {
            _player.ToggleMute();
        }
        var msg = mute ? _loc["Msg_Muted"] : _loc["Msg_Unmuted"];
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task PlayNextStationAsync()
    {
        _autoSkipCoordinator.Reset();
        await PlayAdjacentStationAsync(step: +1);
    }

    [RelayCommand]
    public async Task PlayPreviousStationAsync()
    {
        _autoSkipCoordinator.Reset();
        await PlayAdjacentStationAsync(step: -1);
    }

    private async Task<List<RadioStation>> LoadCatalogFallbackPoolAsync(RadioStation? referenceStation)
    {
        var pool = new List<RadioStation>();

        // First prefer working stations from the same country when available
        if (!string.IsNullOrWhiteSpace(referenceStation?.Country))
        {
            var sameCountry = await _db.QueryStationsAsync(new StationQuery
            {
                Country = referenceStation.Country,
                OnlyWorking = OnlyWorkingStations,
                Page = 1,
                PageSize = 50
            });
            pool.AddRange(sameCountry.Items);
        }

        var working = await _db.QueryStationsAsync(new StationQuery
        {
            OnlyWorking = OnlyWorkingStations,
            Page = 1,
            PageSize = 100
        });
        pool.AddRange(working.Items);

        if (PlaybackQueueNavigator.DeduplicateByUuid(pool).Count <= 1 && OnlyWorkingStations)
        {
            var all = await _db.QueryStationsAsync(new StationQuery
            {
                OnlyWorking = false,
                Page = 1,
                PageSize = 100
            });
            pool.AddRange(all.Items);
        }

        return PlaybackQueueNavigator.DeduplicateByUuid(pool);
    }

    private async Task PlayAdjacentStationAsync(int step)
    {
        var allFavs = (_isPlayingFavoritesQueue || ActiveSection == NavigationSection.Favorites)
            ? await _db.GetFavoritesAsync(null, _settings.Current.FavoriteSortMode)
            : (IReadOnlyList<RadioStation>)[];

        IReadOnlyList<RadioStation> sectionList = ActiveSection switch
        {
            NavigationSection.MyStations when CustomStations.Count > 0 => CustomStations,
            NavigationSection.Home when HomePopularStations.Count > 0 => HomePopularStations,
            _ when Stations.Count > 0 => Stations,
            _ when HomePopularStations.Count > 0 => HomePopularStations,
            _ => []
        };

        var needsCatalog = allFavs.Count <= 1 &&
                           PlaybackQueueNavigator.DeduplicateByUuid(_activePlaybackQueue).Count <= 1 &&
                           PlaybackQueueNavigator.DeduplicateByUuid(sectionList).Count <= 1;
        // Also prepare catalog fallback whenever playing a single favorite (e.g. only AVAZ Radio in Favorites)
        if (allFavs.Count == 1 && (_isPlayingFavoritesQueue || ActiveSection == NavigationSection.Favorites))
        {
            needsCatalog = true;
        }

        var catalogFallback = needsCatalog
            ? await LoadCatalogFallbackPoolAsync(CurrentStation ?? SelectedStation)
            : (IReadOnlyList<RadioStation>)[];

        var nav = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: step,
            currentStation: CurrentStation,
            selectedStation: SelectedStation,
            isPlayingFavoritesQueue: _isPlayingFavoritesQueue,
            isInFavoritesSection: ActiveSection == NavigationSection.Favorites,
            allFavorites: allFavs,
            activePlaybackQueue: _activePlaybackQueue,
            sectionList: sectionList,
            catalogFallback: catalogFallback);

        if (nav.TargetStation is null)
        {
            var err = _loc["Msg_NoStationsInDatabase"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        _activePlaybackQueue = nav.UpdatedQueue.ToList();
        _isPlayingFavoritesQueue = nav.IsFavoritesQueue;

        var target = nav.TargetStation;
        RunOnUi(() =>
        {
            if (ActiveSection == NavigationSection.MyStations)
                SelectedCustomStation = target;
            else
                SelectedStation = target;
        });

        if (nav.SwitchedFromSingleFavoriteToCatalog)
        {
            var notice = _loc.Format("Msg_SingleFavoriteSwitchedToCatalog", target.Name);
            ShowNotification(notice, isError: false);
            _a11y.AnnouncePlayback(notice);
        }

        await PlayStationInternalAsync(target, preserveQueue: true);
    }

    private async Task TryAutoSkipBrokenStationAsync(RadioStation? failedStation, string? errorMessageKey)
    {
        var decision = _autoSkipCoordinator.TryBeginAutoSkip(
            autoSkipEnabled: _settings.Current.AutoSkipBrokenStation,
            isNetworkAvailable: RadioPlayerService.IsNetworkCurrentlyAvailable(),
            errorMessageKey: errorMessageKey,
            failedStation: failedStation);

        if (decision == AutoSkipDecision.LimitReached)
        {
            var limitMsg = _loc.Format("Msg_AutoSkipStoppedLimit", _autoSkipCoordinator.MaxConsecutiveSkips);
            RunOnUi(() =>
            {
                ShowNotification(limitMsg, isError: true);
                _a11y.AnnounceError(limitMsg);
            });
            return;
        }

        if (decision != AutoSkipDecision.Proceed)
            return;

        var skipGeneration = _autoSkipCoordinator.Generation;
        try
        {
            // Small breather so error UI/screen reader state stays clean before opening the next stream
            await Task.Delay(350);
            if (!_autoSkipCoordinator.IsCurrentGeneration(skipGeneration)) return;

            var preferredQueue = _isPlayingFavoritesQueue
                ? (IReadOnlyList<RadioStation>)await _db.GetFavoritesAsync(null, _settings.Current.FavoriteSortMode)
                : _activePlaybackQueue;

            var catalogFallback = await LoadCatalogFallbackPoolAsync(failedStation);
            if (!_autoSkipCoordinator.IsCurrentGeneration(skipGeneration)) return;

            var pick = _autoSkipCoordinator.SelectNextCandidate(
                failedStation: failedStation,
                isPlayingFavoritesQueue: _isPlayingFavoritesQueue,
                preferredQueue: preferredQueue,
                catalogFallback: catalogFallback);

            if (pick.TargetStation is null)
            {
                var noStationMsg = _loc["Msg_AutoSkipNoWorkingStation"];
                RunOnUi(() =>
                {
                    ShowNotification(noStationMsg, isError: true);
                    _a11y.AnnounceError(noStationMsg);
                });
                return;
            }

            _activePlaybackQueue = pick.UpdatedQueue.ToList();
            _isPlayingFavoritesQueue = pick.IsFavoritesQueue;

            var nextTarget = pick.TargetStation;
            var failedName = failedStation?.Name ?? _loc["Player_NoStation"];
            var skipMsg = _loc.Format("Msg_AutoSkippingBrokenStation", failedName, nextTarget.Name);
            _log.Info($"Auto-skipping broken station '{failedName}' -> '{nextTarget.Name}' (attempt {_autoSkipCoordinator.ConsecutiveSkipCount}/{_autoSkipCoordinator.MaxConsecutiveSkips}, catalogFallback={pick.UsedCatalogFallback}).");

            RunOnUi(() =>
            {
                if (ActiveSection == NavigationSection.MyStations)
                    SelectedCustomStation = nextTarget;
                else
                    SelectedStation = nextTarget;
                ShowNotification(skipMsg, isError: false);
                _a11y.AnnouncePlayback(skipMsg);
            });

            await PlayStationInternalAsync(nextTarget, preserveQueue: true);
        }
        catch (Exception ex)
        {
            _log.Warn("Auto-skip broken station failed.", ex);
        }
        finally
        {
            _autoSkipCoordinator.EndSkipAttempt();
        }
    }

    [RelayCommand]
    private async Task VoteSelectedStationAsync()
    {
        var st = SelectedStation ?? CurrentStation;
        if (st is null) return;
        var ok = await _api.VoteStationAsync(st.StationUuid);
        if (ok)
        {
            ShowNotification(_loc["Msg_VoteSent"], isError: false);
            _a11y.Announce(_loc["Msg_VoteSent"]);
        }
    }

    [RelayCommand]
    private async Task ReportBrokenSelectedStationAsync()
    {
        var st = SelectedStation ?? CurrentStation;
        if (st is null) return;
        await _api.ReportBrokenStationAsync(st.StationUuid);
        ShowNotification(_loc["Msg_ReportSent"], isError: false);
        _a11y.Announce(_loc["Msg_ReportSent"]);
    }

    [RelayCommand]
    private void DismissNotification()
    {
        HasNotification = false;
        NotificationMessage = string.Empty;
    }

    public void RequestFocusSearch() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);

    public void ApplyUpdatedSettings(bool applyDefaultVolume = false)
    {
        var s = _settings.Current;
        SaveListeningHistory = s.SaveListeningHistory;
        OnlyWorkingStations = s.OnlyWorkingStations;
        if (applyDefaultVolume)
        {
            Volume = Math.Clamp(s.DefaultVolume, 0, 100);
        }
        var voiceOpt = VoiceLanguageOptions.FirstOrDefault(v => v.Code.Equals(s.VoiceRecognitionLanguage, StringComparison.OrdinalIgnoreCase))
                       ?? VoiceLanguageOptions[0];
        if (SelectedVoiceLanguage?.Code != voiceOpt.Code)
        {
            SelectedVoiceLanguage = voiceOpt;
        }
        _voice.SetLanguage(voiceOpt.Code);
        RecordingDirectory = _recorder.GetEffectiveRecordingsDirectory();
        _loc.SetLanguage(s.LanguageCode);
        RebuildRecordingOptions();
        _theme.ApplyThemeById(s.ThemeId, s.Theme, s.FontSize, s.HighContrastMode);
        EnableVisualAnimations = s.EnableVisualAnimations;
        IsCompactMode = s.CompactMode;
        OnPropertyChanged(nameof(CompactModeButtonText));
        OnPropertyChanged(nameof(IsAudioEqualizerActive));
        ApplyVersion400Settings(s);
        _player.ApplyVolumeNormalizationSetting(s.VolumeNormalizationEnabled);
        StartAutoRefreshTimer();
        RefreshRecordings();
        ShowNotification(_loc["Msg_SettingsSaved"], isError: false);
        _a11y.Announce(_loc["Msg_SettingsSaved"]);
    }

    // ==================== VOICE COMMANDS ====================

    [RelayCommand]
    public void ToggleVoicePanel()
    {
        IsVoicePanelVisible = !IsVoicePanelVisible;
        var msg = IsVoicePanelVisible ? _loc["Voice_PanelOpened"] : _loc["Voice_PanelClosed"];
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task ToggleVoiceListeningAsync()
    {
        if (IsVoiceListening)
        {
            StopVoiceListening();
        }
        else
        {
            await StartVoiceListeningAsync();
        }
    }

    [RelayCommand]
    public async Task StartVoiceListeningAsync()
    {
        if (!IsVoicePanelVisible)
        {
            IsVoicePanelVisible = true;
        }

        var langCode = SelectedVoiceLanguage?.Code ?? _settings.Current.VoiceRecognitionLanguage;
        var (started, errKey) = await _voice.StartListeningAsync(langCode);
        if (!started)
        {
            var errMsg = !string.IsNullOrWhiteSpace(errKey) ? _loc[errKey] : _loc["Voice_Err_Unavailable"];
            ShowNotification(errMsg, isError: true);
            _a11y.AnnounceError(errMsg);
            return;
        }

        var langName = SelectedVoiceLanguage?.DisplayName ?? langCode;
        var okMsg = _loc.Format("Voice_Msg_Started", langName);
        ShowNotification(okMsg, isError: false);
        _a11y.Announce(okMsg);
    }

    [RelayCommand]
    public void StopVoiceListening()
    {
        if (!_voice.IsListening && !IsVoiceListening) return;
        _voice.StopListening();
        var msg = _loc["Voice_Msg_Stopped"];
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task ExecuteManualVoiceCommandAsync()
    {
        var input = ManualVoiceCommandInput?.Trim();
        if (string.IsNullOrWhiteSpace(input)) return;

        var parsed = VoiceCommandParser.Parse(input);
        ManualVoiceCommandInput = string.Empty;
        await ExecuteVoiceCommandAsync(parsed);
    }

    partial void OnSelectedVoiceLanguageChanged(VoiceLanguageOption? value)
    {
        if (value is null) return;
        _voice.SetLanguage(value.Code);
        if (!_isInitializing && !string.Equals(_settings.Current.VoiceRecognitionLanguage, value.Code, StringComparison.OrdinalIgnoreCase))
        {
            _settings.Current.VoiceRecognitionLanguage = value.Code;
            try { _settings.Save(_settings.Current); } catch { }
            _a11y.Announce(_loc.Format("Voice_Msg_LanguageChanged", value.DisplayName));
        }
    }

    private void OnVoiceStatusChanged(object? sender, VoiceStatusChangedEventArgs e)
    {
        RunOnUi(() =>
        {
            IsVoiceListening = _voice.IsListening;
            UpdateVoiceStatusLocalization(e.Status, e.MessageKey);
        });
    }

    private void UpdateVoiceStatusLocalization(VoiceRecognitionStatus status, string? keyOverride = null)
    {
        var key = keyOverride ?? status switch
        {
            VoiceRecognitionStatus.DownloadingModel => "Voice_Status_DownloadingModel",
            VoiceRecognitionStatus.Initializing => "Voice_Status_Initializing",
            VoiceRecognitionStatus.Listening => "Voice_Status_Listening",
            VoiceRecognitionStatus.Processing => "Voice_Status_Processing",
            VoiceRecognitionStatus.Unavailable => "Voice_Err_Unavailable",
            VoiceRecognitionStatus.Error => "Voice_Err_Unavailable",
            _ => "Voice_Status_Off"
        };
        VoiceStatusText = _loc[key];
    }

    private void OnVoiceCommandRecognized(object? sender, VoiceCommandParseResult parsed)
    {
        _ = RunOnUiAsync(() => ExecuteVoiceCommandAsync(parsed));
    }

    public async Task ExecuteVoiceCommandAsync(VoiceCommandParseResult parsed)
    {
        LastVoiceCommandText = parsed.RawText;

        switch (parsed.Action)
        {
            case VoiceCommandAction.PlayRadio:
                if (CurrentStation is not null && _player.Status == PlaybackStatus.Paused)
                {
                    await PlayPauseAsync();
                }
                else if (SelectedStation is not null || CurrentStation is not null)
                {
                    await PlaySelectedAsync();
                }
                else
                {
                    await PlayNextStationAsync();
                }
                break;

            case VoiceCommandAction.StopRadio:
                await StopPlaybackAsync();
                break;

            case VoiceCommandAction.PausePlayback:
                if (_player.Status == PlaybackStatus.Playing)
                {
                    await PlayPauseAsync();
                }
                else
                {
                    _a11y.Announce(_loc["Msg_PlaybackPaused"]);
                }
                break;

            case VoiceCommandAction.VolumeUp:
                VolumeUp();
                ShowNotification(_loc.Format("Msg_VolumeChanged", Volume), isError: false);
                break;

            case VoiceCommandAction.VolumeDown:
                VolumeDown();
                ShowNotification(_loc.Format("Msg_VolumeChanged", Volume), isError: false);
                break;

            case VoiceCommandAction.Mute:
                SetMuteState(true);
                break;

            case VoiceCommandAction.Unmute:
                SetMuteState(false);
                break;

            case VoiceCommandAction.NextStation:
                await PlayNextStationAsync();
                break;

            case VoiceCommandAction.PreviousStation:
                await PlayPreviousStationAsync();
                break;

            case VoiceCommandAction.PlayNamedStation:
                var query = parsed.TargetStationQuery ?? string.Empty;
                var match = await _db.FindBestStationByVoiceQueryAsync(query);
                if (match is null)
                {
                    var notFound = _loc.Format("Voice_Err_StationNotFound", query);
                    ShowNotification(notFound, isError: true);
                    _a11y.AnnounceError(notFound);
                }
                else
                {
                    var foundMsg = _loc.Format("Voice_Msg_PlayingStation", match.Name);
                    ShowNotification(foundMsg, isError: false);
                    _a11y.Announce(foundMsg);
                    await PlayStationAsync(match);
                }
                break;

            case VoiceCommandAction.OpenFavorites:
                NavigateToSection(NavigationSection.Favorites);
                _a11y.Announce(_loc["Nav_Favorites"]);
                break;

            case VoiceCommandAction.OpenSettings:
                _a11y.Announce(_loc["Nav_Settings"]);
                OpenSettingsDialogRequested?.Invoke(this, EventArgs.Empty);
                break;

            case VoiceCommandAction.CloseApplication:
                _a11y.Announce(_loc["Voice_Msg_ClosingApp"]);
                StopVoiceListening();
                StopRecordingSafelyForShutdown();
                ExitApplicationRequested?.Invoke(this, EventArgs.Empty);
                break;

            default:
                if (!string.IsNullOrWhiteSpace(parsed.RawText))
                {
                    var unknownMsg = _loc.Format("Voice_Err_CommandNotRecognized", parsed.RawText);
                    ShowNotification(unknownMsg, isError: false);
                    _a11y.Announce(unknownMsg);
                }
                break;
        }
    }

    // ==================== RADIO RECORDING ====================

    [RelayCommand]
    public async Task StartRecordingAsync()
    {
        var target = CurrentStation ?? (ActiveSection == NavigationSection.MyStations ? SelectedCustomStation : SelectedStation);
        if (target is null || target.StationUuid.StartsWith("recording-", StringComparison.OrdinalIgnoreCase))
        {
            var err = _loc["Rec_Err_NoStationSelected"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        if (_recorder.IsRecordingStation(target))
        {
            var dupMsg = _loc.Format("Rec_Err_AlreadyRecordingSameStation", target.Name);
            ShowNotification(dupMsg, isError: true);
            _a11y.AnnounceError(dupMsg);
            return;
        }

        var format = SelectedRecordingFormat?.Value ?? _settings.Current.RecordingFormat;
        var mode = SelectedRecordingMode?.Value ?? _settings.Current.RecordingMode;
        var bitrate = SelectedRecordingBitrate?.Value ?? _settings.Current.RecordingBitrateKbps;
        var segmentMinutes = SelectedRecordingSegment?.Value ?? _settings.Current.RecordingSegmentMinutes;
        var customName = string.IsNullOrWhiteSpace(CustomRecordingName) ? null : CustomRecordingName.Trim();
        var isCurrentPlaying = CurrentStation is not null && IsSameStation(CurrentStation, target);
        var resolvedUrl = isCurrentPlaying ? _player.ActiveResolvedStreamUrl : null;
        var initialTrack = isCurrentPlaying && mode == RecordingMode.SplitByTrack ? NowPlayingText : null;

        var result = await _recorder.StartRecordingAsync(
            target,
            format,
            bitrate,
            customName,
            overrideDirectory: null,
            ct: default,
            segmentMinutes: segmentMinutes,
            resolvedStreamUrl: resolvedUrl,
            mode: mode,
            initialTrackTitle: initialTrack);
        if (!result.Success)
        {
            var errText = ResolveRecordingMessage(result.ErrorKey, result.ErrorDetail);
            ShowNotification(errText, isError: true);
            _a11y.AnnounceError(errText);
            return;
        }

        RunOnUi(() => CustomRecordingName = string.Empty);
    }

    [RelayCommand]
    public async Task TogglePauseRecordingAsync()
    {
        if (_recorder.IsPaused)
        {
            await _recorder.ResumeRecordingAsync();
        }
        else if (_recorder.IsRecording)
        {
            await _recorder.PauseRecordingAsync();
            RefreshRecordings();
        }
    }

    [RelayCommand]
    public async Task StopRecordingAsync()
    {
        if (!_recorder.IsSessionActive) return;
        await _recorder.StopRecordingAsync();
        RefreshRecordings();
    }

    [RelayCommand]
    public async Task ToggleRecordingAsync()
    {
        if (_recorder.IsSessionActive)
        {
            await StopRecordingAsync();
        }
        else
        {
            await StartRecordingAsync();
        }
    }

    public void StopRecordingSafelyForShutdown()
    {
        if (_recorder.IsSessionActive)
        {
            _recorder.StopRecordingSafelyForShutdown();
        }
    }

    [RelayCommand]
    public void RefreshRecordings()
    {
        var dir = _recorder.GetEffectiveRecordingsDirectory();
        var list = _recorder.ListRecordings(dir);
        RunOnUi(() =>
        {
            RecordingDirectory = dir;
            Recordings.Clear();
            foreach (var item in list) Recordings.Add(item);
            if (SelectedRecording is null || !Recordings.Any(r => r.FilePath == SelectedRecording.FilePath))
            {
                SelectedRecording = Recordings.FirstOrDefault();
            }
        });
    }

    [RelayCommand]
    private void BrowseRecordingFolder()
    {
        var chosen = BrowseFolderRequested?.Invoke(RecordingDirectory);
        if (string.IsNullOrWhiteSpace(chosen)) return;

        _settings.Current.RecordingDirectory = chosen;
        try { _settings.Save(_settings.Current); } catch { }
        RecordingDirectory = _recorder.GetEffectiveRecordingsDirectory();
        RefreshRecordings();

        var msg = _loc.Format("Rec_Msg_FolderChanged", RecordingDirectory);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    private void OpenRecordingsFolder()
    {
        if (!_recorder.OpenRecordingsFolder(RecordingDirectory))
        {
            ShowNotification(_loc["Rec_Err_OpenFolderFailed"], isError: true);
            _a11y.AnnounceError(_loc["Rec_Err_OpenFolderFailed"]);
        }
    }

    [RelayCommand]
    private void OpenScheduledRecording()
    {
        if (_scheduledRecorder is null) return;
        var initialStation = CurrentStation ?? SelectedStation;
        var win = new Views.ScheduledRecordingWindow(_db, _scheduledRecorder, _settings, _loc, initialStation)
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };
        win.ShowDialog();
        RefreshRecordings();
    }

    [RelayCommand]
    public void OpenFavoritesSync()
    {
        if (_cloudSync is null) return;
        var win = new Views.FavoritesSyncWindow(_cloudSync, _settings, async () =>
        {
            await LoadFavoriteCategoriesAsync();
            await LoadFavoritesListAsync();
            await RefreshStatsAndHomeAsync();
        }, _loc, _a11y)
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };
        win.ShowDialog();
    }

    [RelayCommand]
    public async Task PlaySelectedRecordingAsync(RecordingItem? item)
    {
        var target = item ?? SelectedRecording;
        if (target is null) return;
        await _player.PlayLocalFileAsync(target.FilePath, target.DisplayName);
    }

    [RelayCommand]
    private async Task RenameSelectedRecordingAsync(RecordingItem? item)
    {
        var target = item ?? SelectedRecording;
        if (target is null) return;

        var newName = TextPromptWithDefaultRequested?.Invoke(
            _loc["Rec_Btn_Rename"],
            _loc["Rec_RenamePrompt"],
            target.DisplayName);
        if (string.IsNullOrWhiteSpace(newName)) return;

        // If this recording is currently playing in LibVLC, stop playback first to unlock file
        if (string.Equals(_player.CurrentLocalFilePath, target.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            await _player.StopAsync();
            await Task.Delay(150);
        }

        var (ok, newPath, errKey) = _recorder.RenameRecording(target.FilePath, newName);
        if (!ok)
        {
            var err = !string.IsNullOrWhiteSpace(errKey) ? _loc[errKey] : _loc["Rec_Err_RenameFailed"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        RefreshRecordings();
        var msg = _loc.Format("Rec_Msg_Renamed", System.IO.Path.GetFileName(newPath ?? newName));
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    private async Task DeleteSelectedRecordingAsync(RecordingItem? item)
    {
        var target = item ?? SelectedRecording;
        if (target is null) return;

        var confirmed = ConfirmRequested?.Invoke(_loc.Format("Rec_Confirm_Delete", target.FileName)) ?? true;
        if (!confirmed) return;

        if (string.Equals(_player.CurrentLocalFilePath, target.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            await _player.StopAsync();
            await Task.Delay(150);
        }

        var (ok, errKey) = _recorder.DeleteRecording(target.FilePath);
        if (!ok)
        {
            var err = !string.IsNullOrWhiteSpace(errKey) ? _loc[errKey] : _loc["Rec_Err_DeleteFailed"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
            return;
        }

        RefreshRecordings();
        var msg = _loc.Format("Rec_Msg_Deleted", target.FileName);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    private void OnRecorderStateChanged(object? sender, RecordingStateChangedEventArgs e)
    {
        RunOnUi(() =>
        {
            IsRecording = e.Status is RecordingStatus.Probing or RecordingStatus.Recording;
            IsRecordingPaused = e.Status == RecordingStatus.Paused;
            RecordingStationName = IsRecordingSessionActive ? e.StationName : string.Empty;

            static string FormatLabel(RecordingFormat format, int bitrateKbps) => format switch
            {
                RecordingFormat.Avi => "AVI",
                RecordingFormat.Wav => "WAV",
                RecordingFormat.Aac => $"AAC/M4A {bitrateKbps} kbps",
                RecordingFormat.Ogg => $"OGG {bitrateKbps} kbps",
                _ => $"MP3 {bitrateKbps} kbps"
            };

            if (e.Status == RecordingStatus.Probing)
            {
                RecordingStatusText = _loc["Rec_Status_ProbingVideo"];
                _a11y.Announce(RecordingStatusText);
            }
            else if (e.Status == RecordingStatus.Recording)
            {
                var fmt = FormatLabel(e.Format, e.BitrateKbps);
                RecordingStatusText = _loc.Format("Rec_Status_RecordingActive", e.StationName, fmt);
                if (string.Equals(e.MessageKey, "Rec_Msg_SegmentRotated", StringComparison.Ordinal) ||
                    string.Equals(e.MessageKey, "Rec_Msg_TrackSplit", StringComparison.Ordinal))
                {
                    var rotMsg = ResolveRecordingMessage(e.MessageKey, e.Detail);
                    ShowNotification(rotMsg, isError: false);
                    _a11y.Announce(rotMsg);
                    RefreshRecordings();
                }
                else if (string.Equals(e.MessageKey, "Rec_Msg_Resumed", StringComparison.Ordinal))
                {
                    var resMsg = ResolveRecordingMessage(e.MessageKey, e.Detail);
                    ShowNotification(resMsg, isError: false);
                    _a11y.Announce(resMsg);
                }
                else
                {
                    RecordingDurationText = "00:00:00";
                    RecordingFileSizeText = "0 KB";
                    var msg = _loc.Format("Rec_Msg_Started", e.StationName, fmt);
                    ShowNotification(msg, isError: false);
                    _a11y.Announce(msg);
                }
            }
            else if (e.Status == RecordingStatus.Paused)
            {
                RecordingStatusText = _loc.Format("Rec_Status_Paused", e.StationName);
                var msg = ResolveRecordingMessage(e.MessageKey ?? "Rec_Msg_Paused", e.Detail);
                ShowNotification(msg, isError: false);
                _a11y.Announce(msg);
                RefreshRecordings();
            }
            else if (e.Status == RecordingStatus.Completed)
            {
                RecordingStatusText = _loc["Rec_Status_Idle"];
                RecordingDurationText = "00:00:00";
                RecordingFileSizeText = string.Empty;
                var msg = ResolveRecordingMessage(e.MessageKey, e.Detail);
                ShowNotification(msg, isError: false);
                _a11y.Announce(msg);
                RefreshRecordings();
            }
            else if (e.Status == RecordingStatus.Interrupted)
            {
                RecordingStatusText = _loc["Rec_Status_Idle"];
                RecordingDurationText = "00:00:00";
                RecordingFileSizeText = string.Empty;
                var msg = ResolveRecordingMessage(e.MessageKey, e.Detail);
                ShowNotification(msg, isError: true);
                _a11y.AnnounceError(msg);
                RefreshRecordings();
            }
            else if (e.Status == RecordingStatus.Error)
            {
                RecordingStatusText = _loc["Rec_Status_Idle"];
                RecordingDurationText = "00:00:00";
                RecordingFileSizeText = string.Empty;
                var msg = ResolveRecordingMessage(e.MessageKey, e.Detail);
                ShowNotification(msg, isError: true);
                _a11y.AnnounceError(msg);
            }
            else
            {
                RecordingStatusText = _loc["Rec_Status_Idle"];
                RecordingDurationText = "00:00:00";
                RecordingFileSizeText = string.Empty;
            }
        });
    }

    private void OnRecorderProgressUpdated(object? sender, (TimeSpan Elapsed, long FileSizeBytes) progress)
    {
        RunOnUi(() =>
        {
            RecordingDurationText = progress.Elapsed.ToString(@"hh\:mm\:ss");
            RecordingFileSizeText = progress.FileSizeBytes < 1024 * 1024
                ? $"{progress.FileSizeBytes / 1024.0:0.0} KB"
                : $"{progress.FileSizeBytes / (1024.0 * 1024.0):0.00} MB";
        });
    }

    private string ResolveRecordingMessage(string? key, string? detail)
    {
        if (string.IsNullOrWhiteSpace(key)) return _loc["Rec_Err_Generic"];
        var template = _loc[key];
        if (!string.IsNullOrWhiteSpace(detail) && template.Contains("{0}", StringComparison.Ordinal))
        {
            return _loc.Format(key, detail);
        }
        return template;
    }

    // ==================== AUTO-UPDATE (GITHUB RELEASES) ====================

    private async Task<UpdateCheckResult> SafePrefetchStartupUpdateCheckAsync()
    {
        try
        {
            return await _updater.CheckForUpdatesAsync();
        }
        catch (Exception ex)
        {
            _log.Warn("Startup update prefetch skipped due to error.", ex);
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = _updater.CurrentVersion,
                ErrorKey = "Update_Err_CheckFailed",
                ErrorDetail = ex.Message
            };
        }
    }

    public Task CheckForUpdatesStartupAsync() => CheckForUpdatesStartupAsync(prefetchedTask: null);

    public async Task CheckForUpdatesStartupAsync(Task<UpdateCheckResult>? prefetchedTask)
    {
        if (IsCheckingUpdates || _isUpdateDialogOpen) return;
        IsCheckingUpdates = true;
        try
        {
            var result = prefetchedTask is not null
                ? await prefetchedTask
                : await _updater.CheckForUpdatesAsync();

            if (result.Success && result.IsUpdateAvailable && result.LatestRelease is not null)
            {
                RunOnUi(() => PresentStartupUpdatePrompt(result.LatestRelease));
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Startup update check skipped due to error.", ex);
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    public void PromptPendingStartupUpdate(UpdateReleaseInfo release)
    {
        RunOnUi(() => PresentStartupUpdatePrompt(release));
    }

    private void PresentStartupUpdatePrompt(UpdateReleaseInfo release)
    {
        _availableUpdateRelease = release;
        UpdateAvailableBannerText = _loc.Format("Update_Banner_Available", release.Version);

        // Immediately show accessible modal Yes/No popup over MainWindow (no Tab hunting required)
        if (!_isUpdateDialogOpen && PromptUpdateAvailableRequested is not null)
        {
            _isUpdateDialogOpen = true;
            bool wantsUpdateNow;
            try
            {
                wantsUpdateNow = PromptUpdateAvailableRequested.Invoke(release);
            }
            finally
            {
                _isUpdateDialogOpen = false;
            }

            if (wantsUpdateNow)
            {
                HasUpdateAvailable = true;
                OpenUpdateDialogInternal(autoStartDownload: true);
            }
            else
            {
                HasUpdateAvailable = false;
            }
        }
        else if (!_isUpdateDialogOpen)
        {
            HasUpdateAvailable = true;
            _a11y.Announce(_loc.Format("Update_A11y_Available", release.Version));
        }
    }

    [RelayCommand]
    public async Task CheckForUpdatesManualAsync()
    {
        if (IsCheckingUpdates || _isUpdateDialogOpen)
        {
            var busyMsg = _loc["Update_Status_AlreadyRunning"];
            ShowNotification(busyMsg, isError: false);
            _a11y.Announce(busyMsg);
            return;
        }

        IsCheckingUpdates = true;
        try
        {
            var checkingMsg = _loc["Update_Status_Checking"];
            ShowNotification(checkingMsg, isError: false);
            _a11y.Announce(checkingMsg);

            var result = await _updater.CheckForUpdatesAsync();
            if (!result.Success)
            {
                var errKey = result.ErrorKey ?? "Update_Err_CheckFailed";
                var errMsg = _loc[errKey];
                ShowNotification(errMsg, isError: true);
                _a11y.AnnounceError(errMsg);
                return;
            }

            if (result.IsUpdateAvailable && result.LatestRelease is not null)
            {
                RunOnUi(() =>
                {
                    _availableUpdateRelease = result.LatestRelease;
                    UpdateAvailableBannerText = _loc.Format("Update_Banner_Available", result.LatestRelease.Version);
                    HasUpdateAvailable = true;
                    OpenUpdateDialog();
                });
            }
            else
            {
                var upToDateMsg = _loc.Format("Update_Msg_UpToDate", _updater.CurrentVersion);
                ShowNotification(upToDateMsg, isError: false);
                _a11y.Announce(upToDateMsg);
            }
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    [RelayCommand]
    public void OpenUpdateDialog() => OpenUpdateDialogInternal(autoStartDownload: false);

    public void OpenUpdateDialogInternal(bool autoStartDownload)
    {
        if (_availableUpdateRelease is null || _isUpdateDialogOpen) return;
        _isUpdateDialogOpen = true;
        try
        {
            var shouldExit = autoStartDownload && OpenUpdateDialogWithAutoStartRequested is not null
                ? OpenUpdateDialogWithAutoStartRequested.Invoke(_availableUpdateRelease, true)
                : OpenUpdateDialogRequested?.Invoke(_availableUpdateRelease) ?? false;
            if (shouldExit)
            {
                StopRecordingSafelyForShutdown();
                ExitApplicationRequested?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            _isUpdateDialogOpen = false;
        }
    }

    [RelayCommand]
    private void DismissUpdateBanner()
    {
        HasUpdateAvailable = false;
    }

    [RelayCommand]
    public void OpenManualDownloadPage()
    {
        if (_updater.OpenManualDownloadPage(OpenExternalUrlAction))
        {
            var msg = _loc["Update_Msg_ManualPageOpened"];
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        else
        {
            var err = _loc["Update_Err_ManualPageFailed"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    [RelayCommand]
    public void OpenAboutDialog()
    {
        OpenAboutDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void OpenLicenseDialog()
    {
        OpenLicenseDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void OpenDonationDialog()
    {
        OpenDonationDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void OpenCommunityDialog()
    {
        OpenCommunityDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    // ==================== SLEEP TIMER (4.2.5) ====================
    private System.Timers.Timer? _sleepTimer;
    private DateTime? _sleepTimerEndUtc;
    public event EventHandler? SleepTimerStateChanged;

    public bool IsSleepTimerActive => _sleepTimerEndUtc.HasValue && _sleepTimerEndUtc.Value > DateTime.UtcNow;

    public string GetSleepTimerStatusDisplay()
    {
        if (!_sleepTimerEndUtc.HasValue) return _loc["Timer_SleepInactive"];
        var remaining = _sleepTimerEndUtc.Value - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero) return _loc["Timer_SleepInactive"];
        var mins = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
        return _loc.Format("Timer_SleepActiveFormat", mins, _sleepTimerEndUtc.Value.ToLocalTime().ToString("HH:mm"));
    }

    public void StartSleepTimer(int minutes)
    {
        var clamped = Math.Clamp(minutes, 1, 240);
        CancelSleepTimer(announce: false);
        _sleepTimerEndUtc = DateTime.UtcNow.AddMinutes(clamped);
        _sleepTimer = new System.Timers.Timer(15_000) { AutoReset = true };
        _sleepTimer.Elapsed += (_, _) =>
        {
            if (_sleepTimerEndUtc.HasValue && DateTime.UtcNow >= _sleepTimerEndUtc.Value)
            {
                RunOnUi(() =>
                {
                    var action = _settings.Current.SleepTimerEndAction;
                    CancelSleepTimer(announce: false);
                    // 4.3.5: optionally fade out audio smoothly before the sleep timer stops playback.
                    _ = _settings.Current.FadeOutBeforeSleepTimer
                        ? StopPlaybackWithFadeAsync()
                        : StopPlaybackAsync();
                    var msg = _loc["Timer_SleepExpired"];
                    ShowNotification(msg, isError: false);
                    _a11y.Announce(msg);
                    if (action == TimerEndAction.ExitApplication)
                    {
                        System.Windows.Application.Current?.Shutdown();
                    }
                });
            }
            else
            {
                RunOnUi(() => SleepTimerStateChanged?.Invoke(this, EventArgs.Empty));
            }
        };
        _sleepTimer.Start();
        var started = GetSleepTimerStatusDisplay();
        ShowNotification(started, isError: false);
        _a11y.Announce(started);
        SleepTimerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void CancelSleepTimer(bool announce = true)
    {
        if (_sleepTimer is not null)
        {
            try { _sleepTimer.Stop(); _sleepTimer.Dispose(); } catch { }
            _sleepTimer = null;
        }
        var wasActive = _sleepTimerEndUtc.HasValue;
        _sleepTimerEndUtc = null;
        if (announce && wasActive)
        {
            var msg = _loc["Timer_SleepCancelled"];
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        SleepTimerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void TriggerTestNotification()
    {
        var msg = _loc["Notif_TestMessage"];
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    // ==================== PLAYER EVENT HANDLERS ====================

    private PlaybackStatus _lastUiPlaybackStatus = PlaybackStatus.Stopped;
    private string? _lastUiPlaybackStationUuid;

    private void OnPlayerStateChanged(object? sender, PlaybackStateChangedEventArgs e)
    {
        RunOnUi(() =>
        {
            var prevStatus = _lastUiPlaybackStatus;
            var prevUuid = _lastUiPlaybackStationUuid;
            var nextUuid = e.Station?.StationUuid;
            var statusChanged = prevStatus != e.Status;
            var stationChanged = !string.Equals(prevUuid, nextUuid, StringComparison.Ordinal);

            if (e.Station is not null && (CurrentStation is null || CurrentStation.StationUuid != e.Station.StationUuid))
            {
                UpdateCurrentStationDisplay(e.Station, deferPlaybackSideEffects: true);
            }

            _lastUiPlaybackStatus = e.Status;
            _lastUiPlaybackStationUuid = nextUuid;

            IsPlaying = e.Status == PlaybackStatus.Playing;
            IsPaused = e.Status == PlaybackStatus.Paused;

            UpdatePlaybackStatusLocalization(e.Status, e.MessageKey, e.Detail);
            // Avoid mutating focused ListBoxItem AutomationProperties.Name on transient Connecting -> Buffering
            // transitions or buffering percentage ticks (reduces WPF UIA event churn for NVDA).
            var shouldRefreshListIndicators = stationChanged ||
                (statusChanged && e.Status != PlaybackStatus.Buffering);
            if (shouldRefreshListIndicators)
            {
                RefreshPlayingIndicatorsInLists();
                NotifyPlayStopButtonStateChanged();
            }
            else if (statusChanged)
            {
                NotifyPlayStopButtonStateChanged();
            }

            if (e.Status == PlaybackStatus.Playing && e.Station is not null && (statusChanged || stationChanged))
            {
                _autoSkipCoordinator.Reset();
                if (_wasPausedBeforeResume)
                {
                    _wasPausedBeforeResume = false;
                    var resumed = _loc["Msg_PlaybackResumed"];
                    _a11y.AnnouncePlayback(resumed);
                    ShowNotification(resumed, isError: false);
                }
                else
                {
                    var locCountry = e.Station.LocalizedCountry;
                    var displayTarget = string.IsNullOrWhiteSpace(locCountry)
                        ? e.Station.Name
                        : $"{e.Station.Name}, {locCountry}";
                    var msg = _loc.Format("Msg_StationStarted", displayTarget);
                    _a11y.AnnouncePlayback(msg);
                    ShowNotification(msg, isError: false);
                }
            }
            else if (e.Status == PlaybackStatus.Paused && statusChanged)
            {
                _wasPausedBeforeResume = true;
                _a11y.AnnouncePlayback(_loc["Msg_PlaybackPaused"]);
            }
            else if (e.Status == PlaybackStatus.Stopped && statusChanged)
            {
                _wasPausedBeforeResume = false;
                _a11y.AnnouncePlayback(_loc["Msg_PlaybackStopped"]);
            }
            else if (e.Status == PlaybackStatus.Connecting && (statusChanged || stationChanged))
            {
                _wasPausedBeforeResume = false;
                if (e.Station is not null)
                {
                    var locCountry = e.Station.LocalizedCountry;
                    var displayTarget = string.IsNullOrWhiteSpace(locCountry)
                        ? e.Station.Name
                        : $"{e.Station.Name}, {locCountry}";
                    _a11y.AnnouncePlayback($"{_loc["Status_Connecting"]} {displayTarget}");
                }
            }
            else if (e.Status == PlaybackStatus.Reconnecting && statusChanged)
            {
                var statusMsg = string.IsNullOrWhiteSpace(e.MessageKey) ? _loc["Status_Reconnecting"] : _loc[e.MessageKey];
                _a11y.AnnouncePlayback(statusMsg);
            }
            else if (e.Status == PlaybackStatus.Error)
            {
                _wasPausedBeforeResume = false;
                var err = string.IsNullOrWhiteSpace(e.MessageKey) ? _loc["Err_StreamUnavailable"] : _loc[e.MessageKey];
                ShowNotification(err, isError: true);
                _a11y.AnnounceError(err);

                if (_settings.Current.AutoSkipBrokenStation &&
                    PlaybackQueueNavigator.IsAutoSkipEligibleError(e.MessageKey))
                {
                    var failedStation = e.Station ?? CurrentStation;
                    _ = TryAutoSkipBrokenStationAsync(failedStation, e.MessageKey);
                }
            }

            if (statusChanged || stationChanged)
            {
                // Skip transient Buffering SMTC/Tray updates when already in Connecting for the same station
                if (!(e.Status == PlaybackStatus.Buffering && prevStatus == PlaybackStatus.Connecting && !stationChanged))
                {
                    NotifySystemMediaDisplay(e.Status);
                }
            }
        });
    }

    private void OnPlayerAudioQualityChanged(object? sender, LiveAudioQualityInfo info)
    {
        RunOnUi(() =>
        {
            var summary = info.FormatDisplaySummary();
            if (info.ActiveStreamSlot > 0 && !string.IsNullOrWhiteSpace(summary))
            {
                summary = $"{summary} • {_loc.Format("Player_BackupStreamSlot", info.ActiveStreamSlot)}";
            }

            if (!string.IsNullOrWhiteSpace(summary))
            {
                CurrentStationFormat = summary;
                CurrentAudioQualityAccessibleLabel = $"{_loc["Player_AudioQuality"]}: {summary}";
            }
            else if (CurrentStation is not null)
            {
                CurrentStationFormat = CurrentStation.DisplayFormat;
                CurrentAudioQualityAccessibleLabel = string.IsNullOrWhiteSpace(CurrentStation.DisplayFormat)
                    ? string.Empty
                    : $"{_loc["Player_AudioQuality"]}: {CurrentStation.DisplayFormat}";
            }
            else
            {
                CurrentStationFormat = string.Empty;
                CurrentAudioQualityAccessibleLabel = string.Empty;
            }
        });
    }

    private void OnPlayerNowPlayingChanged(object? sender, string nowPlaying)
    {
        if (!string.IsNullOrWhiteSpace(nowPlaying) &&
            _recorder.IsRecording &&
            _recorder.ActiveMode == RecordingMode.SplitByTrack &&
            CurrentStation is not null &&
            _recorder.IsRecordingStation(CurrentStation))
        {
            _recorder.NotifyTrackMetadataChanged(nowPlaying);
        }

        RunOnUi(() =>
        {
            NowPlayingText = nowPlaying;
            if (string.IsNullOrWhiteSpace(nowPlaying))
            {
                NowPlayingArtist = string.Empty;
                NowPlayingSongTitle = string.Empty;
                NowPlayingAccessibleLabel = string.Empty;
                NotifySystemMediaDisplay(_player.Status);
            }
            else
            {
                NowPlayingAccessibleLabel = $"{_loc["Player_NowPlaying"]}: {nowPlaying}";
                _a11y.AnnounceSong(NowPlayingAccessibleLabel);
                // Structured Artist/Title SMTC update is dispatched by OnPlayerNowPlayingInfoChanged immediately after
            }
            RefreshMetadataUnavailableBindings();
        });
    }

    private void OnPlayerMetadataAvailabilityChanged(object? sender, bool unavailable)
    {
        RunOnUi(() =>
        {
            IsMetadataUnavailable = unavailable;
            RefreshMetadataUnavailableBindings();
        });
    }

    private void OnPlayerNowPlayingInfoChanged(object? sender, ParsedNowPlaying parsed)
    {
        RunOnUi(() =>
        {
            NowPlayingArtist = parsed.Artist;
            NowPlayingSongTitle = parsed.Title;
            OnPropertyChanged(nameof(HasSeparateArtistAndSong));
            if (parsed.HasTrackInfo)
            {
                RecordTrackHistoryEntry(CurrentStation?.Name ?? string.Empty, parsed.Artist, parsed.Title);
            }
            NowPlayingAccessibleLabel = parsed.HasTrackInfo
                ? (!string.IsNullOrWhiteSpace(parsed.Artist)
                    ? $"{_loc["Player_Artist"]}: {parsed.Artist}, {_loc["Player_Song"]}: {parsed.Title}"
                    : $"{_loc["Player_NowPlaying"]}: {parsed.Title}")
                : string.Empty;
            NotifySystemMediaDisplay(_player.Status);
            RefreshMetadataUnavailableBindings();
        });
    }

    private void NotifySystemMediaDisplay(PlaybackStatus status)
    {
        MediaDisplayChanged?.Invoke(
            CurrentStation?.Name,
            NowPlayingArtist,
            NowPlayingSongTitle,
            status);
    }

    private void OnPlayerElapsedChanged(object? sender, TimeSpan elapsed)
    {
        RunOnUi(() =>
        {
            ElapsedTimeText = elapsed.ToString(@"hh\:mm\:ss");
            UpdateSessionPlaybackMetrics(elapsed);
        });
    }

    private void OnPlayerVolumeChanged(object? sender, int vol)
    {
        RunOnUi(() =>
        {
            if (Volume != vol) Volume = vol;
        });
    }

    private void OnPlayerMuteChanged(object? sender, bool muted)
    {
        RunOnUi(() => IsMuted = muted);
    }

    private void UpdateCurrentStationDisplay(RadioStation station, bool deferPlaybackSideEffects = false)
    {
        CurrentStation = station;
        CurrentStationName = station.Name;
        CurrentStationLocation = station.DisplayLocation;
        CurrentStationGenre = station.DisplayGenre;
        CurrentStationFormat = station.DisplayFormat;
        CurrentAudioQualityAccessibleLabel = string.IsNullOrWhiteSpace(station.DisplayFormat)
            ? string.Empty
            : $"{_loc["Player_AudioQuality"]}: {station.DisplayFormat}";
        IsCurrentStationFavorite = station.IsFavorite;
        NowPlayingText = string.Empty;
        NowPlayingArtist = string.Empty;
        NowPlayingSongTitle = string.Empty;
        IsMetadataUnavailable = false;
        OnPropertyChanged(nameof(HasSeparateArtistAndSong));
        RefreshMetadataUnavailableBindings();
        CurrentTrackDurationText = string.Empty;
        NowPlayingAccessibleLabel = string.Empty;
        if (!deferPlaybackSideEffects)
        {
            RefreshPlayingIndicatorsInLists();
            NotifySystemMediaDisplay(_player.Status);
        }
    }

    private void UpdatePlaybackStatusLocalization(PlaybackStatus status, string? keyOverride = null, string? detail = null)
    {
        var key = keyOverride ?? status switch
        {
            PlaybackStatus.Connecting => "Status_Connecting",
            PlaybackStatus.Buffering => "Status_Buffering",
            PlaybackStatus.Playing => "Status_Playing",
            PlaybackStatus.Paused => "Status_Paused",
            PlaybackStatus.Reconnecting => "Status_Reconnecting",
            PlaybackStatus.Error => "Status_Error",
            _ => "Status_Stopped"
        };

        var text = _loc[key];
        PlaybackStatusText = string.IsNullOrWhiteSpace(detail) ? text : $"{text} ({detail})";
    }

    private void RefreshPlayingIndicatorsInLists()
    {
        var activeUuid = CurrentStation?.StationUuid;
        foreach (var s in Stations) SyncStationPlayingState(s, activeUuid);
        foreach (var s in HomePopularStations) SyncStationPlayingState(s, activeUuid);
        foreach (var s in HomeRecentStations) SyncStationPlayingState(s, activeUuid);
        foreach (var s in HomeFavoriteStations) SyncStationPlayingState(s, activeUuid);
        foreach (var s in CustomStations) SyncStationPlayingState(s, activeUuid);
    }

    private void SyncStationPlayingState(RadioStation st, string? activeUuid = null)
    {
        var targetUuid = activeUuid ?? CurrentStation?.StationUuid;
        var status = _player.Status;
        var active = !string.IsNullOrEmpty(targetUuid) && st.StationUuid == targetUuid && status != PlaybackStatus.Stopped && status != PlaybackStatus.Error;
        st.IsPlaying = active;
        // Expose a clean, stable playback status in ListBoxItem AccessibleLabel (never rapid buffering percentages)
        // so NVDA does not receive repeated UIA NameProperty changes on the focused list item while starting a station.
        st.PlaybackStatusText = active
            ? status switch
            {
                PlaybackStatus.Playing => _loc["Status_Playing"],
                PlaybackStatus.Paused => _loc["Status_Paused"],
                PlaybackStatus.Reconnecting => _loc["Status_Reconnecting"],
                _ => _loc["Status_Connecting"]
            }
            : string.Empty;
        st.IsChecked = _checkedStations.ContainsKey(st.StationUuid);
    }

    public void ShowNotification(string message, bool isError)
    {
        RunOnUi(() =>
        {
            NotificationMessage = message;
            IsNotificationError = isError;
            HasNotification = !string.IsNullOrWhiteSpace(message);
        });
    }

    private void RunOnUi(Action action)
    {
        if (ForceSynchronousUiUpdates)
        {
            action();
            return;
        }
        var app = System.Windows.Application.Current;
        if (app is null || app.Dispatcher.CheckAccess() || !app.Dispatcher.Thread.IsAlive || app.Dispatcher.HasShutdownStarted)
        {
            action();
        }
        else
        {
            app.Dispatcher.BeginInvoke(action);
        }
    }

    private Task RunOnUiAsync(Func<Task> action)
    {
        if (ForceSynchronousUiUpdates)
        {
            return action();
        }
        var app = System.Windows.Application.Current;
        if (app is null || app.Dispatcher.CheckAccess() || !app.Dispatcher.Thread.IsAlive || app.Dispatcher.HasShutdownStarted)
        {
            return action();
        }
        return app.Dispatcher.InvokeAsync(action).Task.Unwrap();
    }

    private async Task CheckCentralCatalogUpdateBackgroundAsync()
    {
        try
        {
            var result = await _centralCatalogSync.SyncUnifiedCatalogAsync(forceApply: false);
            if (result.AppliedUpdate && (result.TotalStationsSynced > 0 || result.RemovedCount > 0))
            {
                await LoadFilterDropdownsAsync();
                await RefreshStatsAndHomeAsync();
                if (ActiveSection != NavigationSection.Home)
                {
                    await LoadActiveSectionAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"Background central catalog check skipped: {ex.Message}");
        }
    }

    public void Dispose()
    {
        try { SaveNavigationStateNow(); } catch { }
        _navStateSaveTimer?.Dispose();
        _syncCts?.Cancel();
        _syncCts?.Dispose();
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
        _facetLoadCts?.Cancel();
        _facetLoadCts?.Dispose();
        _queryCts?.Cancel();
        _queryCts?.Dispose();
        _autoRefreshTimer?.Dispose();
        if (_ownsCentralCatalogSync)
        {
            try { _centralCatalogSync.Dispose(); } catch { }
        }
        if (_ownsAdminService && _adminService is not null)
        {
            try { _adminService.Dispose(); } catch { }
        }

        _player.StateChanged -= OnPlayerStateChanged;
        _player.AudioQualityChanged -= OnPlayerAudioQualityChanged;
        _player.NowPlayingChanged -= OnPlayerNowPlayingChanged;
        _player.NowPlayingInfoChanged -= OnPlayerNowPlayingInfoChanged;
        _player.MetadataAvailabilityChanged -= OnPlayerMetadataAvailabilityChanged;
        _player.ElapsedChanged -= OnPlayerElapsedChanged;
        _player.VolumeChanged -= OnPlayerVolumeChanged;
        _player.MuteChanged -= OnPlayerMuteChanged;
        _recorder.StateChanged -= OnRecorderStateChanged;
        _recorder.ProgressUpdated -= OnRecorderProgressUpdated;
        _voice.StatusChanged -= OnVoiceStatusChanged;
        _voice.CommandRecognized -= OnVoiceCommandRecognized;
        _loc.LanguageChanged -= OnLanguageChanged;
    }
}
