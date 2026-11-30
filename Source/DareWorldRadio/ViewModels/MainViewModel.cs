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
}

public sealed record OptionItem<T>(T Value, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly DatabaseService _db;
    private readonly RadioBrowserApiService _api;
    private readonly RadioPlayerService _player;
    private readonly SettingsService _settings;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly ThemeService _theme;
    private readonly LogService _log;

    private CancellationTokenSource? _syncCts;
    private CancellationTokenSource? _searchDebounceCts;
    private System.Threading.Timer? _autoRefreshTimer;
    private readonly Stack<NavigationSection> _navHistory = new();
    private bool _suppressFilterReload;
    private bool _isInitializing = true;

    public LocalizationService Loc => _loc;
    public SettingsService SettingsService => _settings;
    public DatabaseService DatabaseService => _db;
    public RadioBrowserApiService ApiService => _api;
    public AccessibilityService AccessibilityService => _a11y;
    public ThemeService ThemeService => _theme;
    public LogService LogService => _log;

    public event EventHandler? FocusSearchRequested;
    public event EventHandler? FocusStationListRequested;
    public event EventHandler? OpenSettingsDialogRequested;
    public event EventHandler? OpenAboutDialogRequested;
    public event EventHandler? OpenLicenseDialogRequested;
    public event Func<string, string, string?>? TextPromptRequested;
    public event Func<string, bool>? ConfirmRequested;

    public ObservableCollection<NavigationItem> NavigationItems { get; } = new();
    public ObservableCollection<RadioStation> Stations { get; } = new();
    public ObservableCollection<FacetCount> PrimaryFacets { get; } = new();
    public ObservableCollection<FacetCount> SecondaryFacets { get; } = new();

    // Home dashboard quick collections
    public ObservableCollection<RadioStation> HomePopularStations { get; } = new();
    public ObservableCollection<RadioStation> HomeRecentStations { get; } = new();
    public ObservableCollection<RadioStation> HomeFavoriteStations { get; } = new();

    // Filter dropdown sources
    public ObservableCollection<OptionItem<string>> ContinentFilterOptions { get; } = new();
    public ObservableCollection<OptionItem<string>> CountryFilterOptions { get; } = new();
    public ObservableCollection<OptionItem<string>> CityFilterOptions { get; } = new();
    public ObservableCollection<OptionItem<string>> GenreFilterOptions { get; } = new();
    public ObservableCollection<OptionItem<string>> LanguageFilterOptions { get; } = new();
    public ObservableCollection<OptionItem<StationSortBy>> SortOptions { get; } = new();
    public ObservableCollection<int> PageSizeOptions { get; } = new([100, 250, 500, 1000]);

    // Favorites
    public ObservableCollection<FavoriteCategory> FavoriteCategories { get; } = new();
    public ObservableCollection<FavoriteCategory> AssignableCategories { get; } = new();

    // History
    public ObservableCollection<ListeningHistoryEntry> HistoryEntries { get; } = new();

    // Custom stations
    public ObservableCollection<RadioStation> CustomStations { get; } = new();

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

    // Search & Filters
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private OptionItem<string>? _selectedContinentFilter;
    [ObservableProperty] private OptionItem<string>? _selectedCountryFilter;
    [ObservableProperty] private OptionItem<string>? _selectedCityFilter;
    [ObservableProperty] private OptionItem<string>? _selectedGenreFilter;
    [ObservableProperty] private OptionItem<string>? _selectedLanguageFilter;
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

    // Sync / Status / Banner
    [ObservableProperty] private bool _isSyncing;
    [ObservableProperty] private string _syncProgressText = string.Empty;
    [ObservableProperty] private string _notificationMessage = string.Empty;
    [ObservableProperty] private bool _isNotificationError;
    [ObservableProperty] private bool _hasNotification;

    // Player UI properties
    [ObservableProperty] private RadioStation? _currentStation;
    [ObservableProperty] private string _currentStationName = string.Empty;
    [ObservableProperty] private string _currentStationLocation = string.Empty;
    [ObservableProperty] private string _currentStationGenre = string.Empty;
    [ObservableProperty] private string _currentStationFormat = string.Empty;
    [ObservableProperty] private string _nowPlayingText = string.Empty;
    [ObservableProperty] private string _playbackStatusText = string.Empty;
    [ObservableProperty] private string _elapsedTimeText = "00:00:00";
    [ObservableProperty] private int _volume = 75;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private bool _isCurrentStationFavorite;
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

    // View layout visibility helpers
    public bool IsHomeView => ActiveSection == NavigationSection.Home;
    public bool IsStationBrowseView => ActiveSection is NavigationSection.AllStations
        or NavigationSection.Countries
        or NavigationSection.Continents
        or NavigationSection.Cities
        or NavigationSection.Genres
        or NavigationSection.Languages
        or NavigationSection.Popular
        or NavigationSection.Favorites
        or NavigationSection.RecentlyPlayed;
    public bool IsFacetPaneVisible => ActiveSection is NavigationSection.Countries
        or NavigationSection.Continents
        or NavigationSection.Cities
        or NavigationSection.Genres
        or NavigationSection.Languages;
    public bool IsSecondaryFacetPaneVisible => ActiveSection == NavigationSection.Continents;
    public bool IsPopularTabsVisible => ActiveSection == NavigationSection.Popular;
    public bool IsFavoritesToolbarVisible => ActiveSection == NavigationSection.Favorites;
    public bool IsPaginationVisible => ActiveSection is NavigationSection.AllStations
        or NavigationSection.Countries
        or NavigationSection.Continents
        or NavigationSection.Cities
        or NavigationSection.Genres
        or NavigationSection.Languages
        or NavigationSection.Popular;
    public bool IsMyStationsView => ActiveSection == NavigationSection.MyStations;
    public bool IsHistoryView => ActiveSection == NavigationSection.History;

    public MainViewModel(
        DatabaseService db,
        RadioBrowserApiService api,
        RadioPlayerService player,
        SettingsService settings,
        LocalizationService loc,
        AccessibilityService a11y,
        ThemeService theme,
        LogService log)
    {
        _db = db;
        _api = api;
        _player = player;
        _settings = settings;
        _loc = loc;
        _a11y = a11y;
        _theme = theme;
        _log = log;

        _volume = Math.Clamp(_settings.Current.LastVolume, 0, 100);
        _saveListeningHistory = _settings.Current.SaveListeningHistory;
        _currentStationName = _loc["Player_NoStation"];
        _playbackStatusText = _loc["Status_Stopped"];

        BuildNavigationItems();
        RebuildSortOptions();
        SelectedNavItem = NavigationItems[0];

        _player.StateChanged += OnPlayerStateChanged;
        _player.NowPlayingChanged += OnPlayerNowPlayingChanged;
        _player.ElapsedChanged += OnPlayerElapsedChanged;
        _player.VolumeChanged += OnPlayerVolumeChanged;
        _player.MuteChanged += OnPlayerMuteChanged;
        _loc.LanguageChanged += OnLanguageChanged;
    }

    public async Task InitializeAsync()
    {
        try
        {
            await _db.InitializeAsync();
            _ = Task.Run(async () =>
            {
                try { await _player.InitializeAsync(); }
                catch (Exception ex) { _log.Error("Background LibVLC initialization failed.", ex); }
            });

            await LoadFilterDropdownsAsync();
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

            if (_settings.Current.AutoConnectLastStation &&
                !string.IsNullOrWhiteSpace(_settings.Current.LastPlayedStationUuid))
            {
                var last = await _db.GetStationByUuidAsync(_settings.Current.LastPlayedStationUuid);
                if (last is not null)
                {
                    await PlayStationAsync(last);
                }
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
            (NavigationSection.Countries, "🌍", "Nav_Countries"),
            (NavigationSection.Continents, "🧭", "Nav_Continents"),
            (NavigationSection.Cities, "🏙", "Nav_Cities"),
            (NavigationSection.Genres, "🎵", "Nav_Genres"),
            (NavigationSection.Languages, "🗣", "Nav_Languages"),
            (NavigationSection.Popular, "🔥", "Nav_Popular"),
            (NavigationSection.Favorites, "★", "Nav_Favorites"),
            (NavigationSection.RecentlyPlayed, "⏱", "Nav_RecentlyPlayed"),
            (NavigationSection.MyStations, "➕", "Nav_MyStations"),
            (NavigationSection.History, "📜", "Nav_History"),
            (NavigationSection.Settings, "⚙", "Nav_Settings"),
            (NavigationSection.About, "ℹ", "Nav_About"),
            (NavigationSection.License, "⚖", "Nav_License")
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

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            foreach (var item in NavigationItems)
                item.Title = _loc[item.TitleKey];

            var activeNav = NavigationItems.FirstOrDefault(n => n.Section == ActiveSection);
            if (activeNav is not null) SectionHeaderTitle = activeNav.Title;

            RebuildSortOptions();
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
            PageSummaryText = _loc.Format("Page_Format", CurrentPage, TotalPages, $"{TotalMatchingStations:N0}");
            _ = LoadFilterDropdownsAsync();
            _ = RefreshStatsAndHomeAsync();
            if (ActiveSection is NavigationSection.Countries or NavigationSection.Continents or NavigationSection.Cities)
            {
                _ = LoadActiveSectionAsync();
            }
        });
    }

    partial void OnSelectedNavItemChanged(NavigationItem? value)
    {
        if (value is null) return;

        if (value.Section == NavigationSection.Settings)
        {
            OpenSettingsDialogRequested?.Invoke(this, EventArgs.Empty);
            // Restore selection to current active section so sidebar stays consistent
            var restore = NavigationItems.FirstOrDefault(n => n.Section == ActiveSection);
            if (restore is not null && restore != value)
            {
                RunOnUi(() => SelectedNavItem = restore);
            }
            return;
        }

        if (value.Section == NavigationSection.About)
        {
            OpenAboutDialogRequested?.Invoke(this, EventArgs.Empty);
            var restore = NavigationItems.FirstOrDefault(n => n.Section == ActiveSection);
            if (restore is not null && restore != value)
            {
                RunOnUi(() => SelectedNavItem = restore);
            }
            return;
        }

        if (value.Section == NavigationSection.License)
        {
            OpenLicenseDialogRequested?.Invoke(this, EventArgs.Empty);
            var restore = NavigationItems.FirstOrDefault(n => n.Section == ActiveSection);
            if (restore is not null && restore != value)
            {
                RunOnUi(() => SelectedNavItem = restore);
            }
            return;
        }

        if (ActiveSection != value.Section)
        {
            _navHistory.Push(ActiveSection);
        }

        ActiveSection = value.Section;
        SectionHeaderTitle = value.Title;
        NotifySectionVisibilities();

        if (!_isInitializing)
        {
            _ = LoadActiveSectionAsync();
        }
    }

    public void NavigateToSection(NavigationSection section)
    {
        var item = NavigationItems.FirstOrDefault(n => n.Section == section);
        if (item is not null)
        {
            SelectedNavItem = item;
        }
    }

    public bool NavigateBack()
    {
        if (_navHistory.Count == 0) return false;
        var prev = _navHistory.Pop();
        var item = NavigationItems.FirstOrDefault(n => n.Section == prev);
        if (item is null) return false;
        ActiveSection = prev;
        SelectedNavItem = item;
        SectionHeaderTitle = item.Title;
        NotifySectionVisibilities();
        _ = LoadActiveSectionAsync();
        return true;
    }

    private void NotifySectionVisibilities()
    {
        OnPropertyChanged(nameof(IsHomeView));
        OnPropertyChanged(nameof(IsStationBrowseView));
        OnPropertyChanged(nameof(IsFacetPaneVisible));
        OnPropertyChanged(nameof(IsSecondaryFacetPaneVisible));
        OnPropertyChanged(nameof(IsPopularTabsVisible));
        OnPropertyChanged(nameof(IsFavoritesToolbarVisible));
        OnPropertyChanged(nameof(IsPaginationVisible));
        OnPropertyChanged(nameof(IsMyStationsView));
        OnPropertyChanged(nameof(IsHistoryView));
    }

    public async Task LoadActiveSectionAsync()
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
                    await QueryStationsCurrentViewAsync();
                    break;

                case NavigationSection.Countries:
                    await LoadCountriesFacetAsync();
                    break;

                case NavigationSection.Continents:
                    await LoadContinentsFacetAsync();
                    break;

                case NavigationSection.Cities:
                    await LoadCitiesFacetAsync();
                    break;

                case NavigationSection.Genres:
                    await LoadGenresFacetAsync();
                    break;

                case NavigationSection.Languages:
                    await LoadLanguagesFacetAsync();
                    break;

                case NavigationSection.Popular:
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

                case NavigationSection.History:
                    await LoadHistoryAsync();
                    break;
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load section {ActiveSection}.", ex);
        }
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
                RunOnUi(() => SyncProgressText = p.StatusMessage);
            });

            var downloaded = await _api.FetchAllStationsAsync(
                progress,
                ct,
                count => _loc.Format("Status_SyncDownloaded", $"{count:N0}"));
            var (upserted, _) = await _db.SyncRadioBrowserStationsAsync(downloaded, ct);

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
            countryCode = SelectedPrimaryFacet.CountryCode;
            countryDisplay = SelectedPrimaryFacet.DisplayName;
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
                RunOnUi(() => SyncProgressText = p.StatusMessage);
            });

            var stations = await _api.FetchStationsByCountryAsync(
                countryCode,
                progress,
                count => _loc.Format("Status_SyncDownloaded", $"{count:N0}"),
                ct);

            var upserted = await _db.UpsertStationsForCountryAsync(countryCode, stations, ct);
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

    partial void OnSelectedContinentFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        _ = OnContinentFilterChangedAsync();
    }

    private async Task OnContinentFilterChangedAsync()
    {
        var continentCode = SelectedContinentFilter?.Value;
        var countries = await _db.GetCountriesAsync(string.IsNullOrEmpty(continentCode) ? null : continentCode);
        RunOnUi(() =>
        {
            _suppressFilterReload = true;
            CountryFilterOptions.Clear();
            CountryFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var c in countries)
            {
                var filterVal = !string.IsNullOrWhiteSpace(c.CountryCode) ? c.CountryCode : c.Key;
                CountryFilterOptions.Add(new OptionItem<string>(filterVal, $"{c.DisplayName} ({c.Count:N0})"));
            }
            SelectedCountryFilter = CountryFilterOptions[0];
            _suppressFilterReload = false;
        });

        CurrentPage = 1;
        await ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedCountryFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        _ = OnCountryFilterChangedAsync();
    }

    private async Task OnCountryFilterChangedAsync()
    {
        var countryVal = SelectedCountryFilter?.Value;
        var cc = string.IsNullOrWhiteSpace(countryVal)
            ? null
            : CountryLocalizationService.NormalizeCountryCode(countryVal, countryVal);
        var cities = await _db.GetCitiesAsync(
            country: string.IsNullOrEmpty(cc) ? countryVal : null,
            limit: 600,
            countryCode: cc);

        RunOnUi(() =>
        {
            _suppressFilterReload = true;
            CityFilterOptions.Clear();
            CityFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var c in cities)
                CityFilterOptions.Add(new OptionItem<string>(c.Key, $"{c.DisplayName} ({c.Count:N0})"));
            SelectedCityFilter = CityFilterOptions[0];
            _suppressFilterReload = false;
        });

        CurrentPage = 1;
        await ExecuteSearchInternalAsync(focusResults: false);
    }

    partial void OnSelectedCityFilterChanged(OptionItem<string>? value)
    {
        if (_suppressFilterReload) return;
        CurrentPage = 1;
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
                await Task.Delay(260, ct);
                if (ct.IsCancellationRequested) return;
                await RunOnUiAsync(async () =>
                {
                    if (!IsStationBrowseView)
                    {
                        NavigateToSection(NavigationSection.AllStations);
                    }
                    CurrentPage = 1;
                    await QueryStationsCurrentViewAsync(announceCount: false);
                });
            }
            catch (OperationCanceledException) { }
        }, ct);
    }

    [RelayCommand]
    public async Task ExecuteSearchAsync()
    {
        _searchDebounceCts?.Cancel();
        if (!IsStationBrowseView)
        {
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
        SelectedContinentFilter = ContinentFilterOptions.FirstOrDefault();
        SelectedCountryFilter = CountryFilterOptions.FirstOrDefault();
        SelectedCityFilter = CityFilterOptions.FirstOrDefault();
        SelectedGenreFilter = GenreFilterOptions.FirstOrDefault();
        SelectedLanguageFilter = LanguageFilterOptions.FirstOrDefault();
        SelectedSortOption = SortOptions.FirstOrDefault();
        _suppressFilterReload = false;

        CurrentPage = 1;
        await LoadFilterDropdownsAsync();
        await LoadActiveSectionAsync();
        _a11y.Announce(_loc["Search_Clear"]);
    }

    private async Task LoadFilterDropdownsAsync()
    {
        var countries = await _db.GetCountriesAsync();
        var cities = await _db.GetCitiesAsync(limit: 500);
        var genres = await _db.GetGenresAsync(200);
        var languages = await _db.GetLanguagesAsync(150);

        RunOnUi(() =>
        {
            _suppressFilterReload = true;

            var prevCont = SelectedContinentFilter?.Value ?? string.Empty;
            var prevCountry = SelectedCountryFilter?.Value ?? string.Empty;
            var prevCity = SelectedCityFilter?.Value ?? string.Empty;
            var prevGenre = SelectedGenreFilter?.Value ?? string.Empty;
            var prevLang = SelectedLanguageFilter?.Value ?? string.Empty;

            ContinentFilterOptions.Clear();
            ContinentFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var c in ContinentMapper.OrderedContinents)
            {
                ContinentFilterOptions.Add(new OptionItem<string>(c, _loc[ContinentMapper.GetLocalizationKey(c)]));
            }
            SelectedContinentFilter = ContinentFilterOptions.FirstOrDefault(x => x.Value == prevCont) ?? ContinentFilterOptions[0];

            CountryFilterOptions.Clear();
            CountryFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var c in countries)
            {
                var filterVal = !string.IsNullOrWhiteSpace(c.CountryCode) ? c.CountryCode : c.Key;
                CountryFilterOptions.Add(new OptionItem<string>(filterVal, $"{c.DisplayName} ({c.Count:N0})"));
            }
            SelectedCountryFilter = CountryFilterOptions.FirstOrDefault(x => x.Value == prevCountry) ?? CountryFilterOptions[0];

            CityFilterOptions.Clear();
            CityFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var c in cities)
                CityFilterOptions.Add(new OptionItem<string>(c.Key, $"{c.DisplayName} ({c.Count:N0})"));
            SelectedCityFilter = CityFilterOptions.FirstOrDefault(x => x.Value == prevCity) ?? CityFilterOptions[0];

            GenreFilterOptions.Clear();
            GenreFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var g in genres)
                GenreFilterOptions.Add(new OptionItem<string>(g.Key, $"{g.DisplayName} ({g.Count:N0})"));
            SelectedGenreFilter = GenreFilterOptions.FirstOrDefault(x => x.Value == prevGenre) ?? GenreFilterOptions[0];

            LanguageFilterOptions.Clear();
            LanguageFilterOptions.Add(new OptionItem<string>(string.Empty, _loc["Filter_All"]));
            foreach (var l in languages)
                LanguageFilterOptions.Add(new OptionItem<string>(l.Key, $"{l.DisplayName} ({l.Count:N0})"));
            SelectedLanguageFilter = LanguageFilterOptions.FirstOrDefault(x => x.Value == prevLang) ?? LanguageFilterOptions[0];

            _suppressFilterReload = false;
        });
    }

    // ==================== FACETS & PAGINATION ====================

    private async Task LoadCountriesFacetAsync()
    {
        var list = await _db.GetCountriesAsync();
        RunOnUi(() =>
        {
            PrimaryFacets.Clear();
            SecondaryFacets.Clear();
            foreach (var item in list) PrimaryFacets.Add(item);
            SelectedPrimaryFacet = PrimaryFacets.FirstOrDefault();
        });
    }

    private async Task LoadContinentsFacetAsync()
    {
        var list = await _db.GetContinentCountsAsync();
        RunOnUi(() =>
        {
            PrimaryFacets.Clear();
            SecondaryFacets.Clear();
            foreach (var item in list)
            {
                item.DisplayName = _loc[ContinentMapper.GetLocalizationKey(item.Key)];
                PrimaryFacets.Add(item);
            }
            SelectedPrimaryFacet = PrimaryFacets.FirstOrDefault();
        });
    }

    private async Task LoadCitiesFacetAsync()
    {
        var list = await _db.GetCitiesAsync(limit: 2000);
        RunOnUi(() =>
        {
            PrimaryFacets.Clear();
            SecondaryFacets.Clear();
            foreach (var item in list) PrimaryFacets.Add(item);
            SelectedPrimaryFacet = PrimaryFacets.FirstOrDefault();
        });
    }

    private async Task LoadGenresFacetAsync()
    {
        var list = await _db.GetGenresAsync(300);
        RunOnUi(() =>
        {
            PrimaryFacets.Clear();
            SecondaryFacets.Clear();
            foreach (var item in list) PrimaryFacets.Add(item);
            SelectedPrimaryFacet = PrimaryFacets.FirstOrDefault();
        });
    }

    private async Task LoadLanguagesFacetAsync()
    {
        var list = await _db.GetLanguagesAsync(250);
        RunOnUi(() =>
        {
            PrimaryFacets.Clear();
            SecondaryFacets.Clear();
            foreach (var item in list) PrimaryFacets.Add(item);
            SelectedPrimaryFacet = PrimaryFacets.FirstOrDefault();
        });
    }

    partial void OnSelectedPrimaryFacetChanged(FacetCount? value)
    {
        if (value is null) return;
        CurrentPage = 1;

        if (ActiveSection == NavigationSection.Continents)
        {
            _ = LoadCountriesForContinentAsync(value.Key);
        }
        else
        {
            _ = QueryStationsCurrentViewAsync();
        }
    }

    private async Task LoadCountriesForContinentAsync(string continentKey)
    {
        var countries = await _db.GetCountriesAsync(continentKey);
        RunOnUi(() =>
        {
            SecondaryFacets.Clear();
            SecondaryFacets.Add(new FacetCount
            {
                Key = string.Empty,
                DisplayName = _loc["Filter_All"],
                Count = countries.Sum(c => c.Count)
            });
            foreach (var c in countries) SecondaryFacets.Add(c);
            SelectedSecondaryFacet = SecondaryFacets.FirstOrDefault();
        });
    }

    partial void OnSelectedSecondaryFacetChanged(FacetCount? value)
    {
        if (ActiveSection != NavigationSection.Continents || value is null) return;
        CurrentPage = 1;
        _ = QueryStationsCurrentViewAsync();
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

        var q = new StationQuery
        {
            SearchText = SearchText,
            Continent = SelectedContinentFilter?.Value,
            CountryCode = isIsoCode ? selectedCountryVal : null,
            Country = isIsoCode ? null : selectedCountryVal,
            City = SelectedCityFilter?.Value,
            Genre = SelectedGenreFilter?.Value,
            Language = SelectedLanguageFilter?.Value,
            SortBy = SelectedSortOption?.Value ?? StationSortBy.Popularity,
            Page = CurrentPage,
            PageSize = Math.Clamp(SelectedPageSize, 50, 1000)
        };

        switch (ActiveSection)
        {
            case NavigationSection.Countries when SelectedPrimaryFacet is not null:
                if (!string.IsNullOrWhiteSpace(SelectedPrimaryFacet.CountryCode))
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
        }

        return q;
    }

    private async Task QueryStationsCurrentViewAsync(bool announceCount = false)
    {
        var q = BuildBaseQuery();
        await ExecutePagedQueryAsync(q, announceCount);
    }

    private async Task ExecutePagedQueryAsync(StationQuery query, bool announceCount)
    {
        var result = await _db.QueryStationsAsync(query);
        RunOnUi(() =>
        {
            Stations.Clear();
            foreach (var st in result.Items)
            {
                SyncStationPlayingState(st);
                Stations.Add(st);
            }

            CurrentPage = result.Page;
            TotalPages = result.TotalPages;
            TotalMatchingStations = result.TotalCount;
            CanGoPreviousPage = CurrentPage > 1;
            CanGoNextPage = CurrentPage < TotalPages;
            PageSummaryText = _loc.Format("Page_Format", CurrentPage, TotalPages, $"{TotalMatchingStations:N0}");
            SelectedStation = Stations.FirstOrDefault();
        });

        if (announceCount)
        {
            _a11y.Announce(_loc.Format("Search_ResultsFound", $"{result.TotalCount:N0}"));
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
        var favs = await _db.GetFavoritesAsync();

        RunOnUi(() =>
        {
            TotalStationsCount = stats.TotalStations;
            TotalCountriesCount = stats.TotalCountries;
            TotalFavoritesCount = stats.TotalFavorites;
            LastSyncDisplay = stats.LastSyncUtc.HasValue
                ? stats.LastSyncUtc.Value.ToLocalTime().ToString("dd.MM.yyyy. HH:mm")
                : _loc["Home_Never"];

            HomePopularStations.Clear();
            foreach (var s in popular.Items) { SyncStationPlayingState(s); HomePopularStations.Add(s); }

            HomeRecentStations.Clear();
            foreach (var s in recent) { SyncStationPlayingState(s); HomeRecentStations.Add(s); }

            HomeFavoriteStations.Clear();
            foreach (var s in favs.Take(15)) { SyncStationPlayingState(s); HomeFavoriteStations.Add(s); }
        });
    }

    // ==================== FAVORITES & CATEGORIES ====================

    private async Task LoadFavoriteCategoriesAsync()
    {
        var cats = await _db.GetFavoriteCategoriesAsync();
        RunOnUi(() =>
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
                FavoriteCategories.Add(c);
                AssignableCategories.Add(c);
            }

            SelectedFavoriteCategory = FavoriteCategories.FirstOrDefault(c => c.Id == prevId) ?? FavoriteCategories[0];
            TargetAssignCategory = AssignableCategories.FirstOrDefault();
        });
    }

    partial void OnSelectedFavoriteCategoryChanged(FavoriteCategory? value)
    {
        if (ActiveSection == NavigationSection.Favorites && value is not null)
        {
            _ = LoadFavoritesListAsync();
        }
    }

    private async Task LoadFavoritesListAsync()
    {
        var catId = SelectedFavoriteCategory?.Id;
        var favs = await _db.GetFavoritesAsync(string.IsNullOrWhiteSpace(catId) ? null : catId);
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var q = SearchText.Trim();
            favs = favs.Where(s =>
                s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Country.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Tags.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        RunOnUi(() =>
        {
            Stations.Clear();
            foreach (var s in favs) { SyncStationPlayingState(s); Stations.Add(s); }
            TotalMatchingStations = favs.Count;
            PageSummaryText = $"{favs.Count}";
            SelectedStation = Stations.FirstOrDefault();
        });
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null) return;

        if (target.IsFavorite)
        {
            await _db.RemoveFavoriteAsync(target.StationUuid);
            target.IsFavorite = false;
            var msg = _loc.Format("Msg_FavoriteRemoved", target.Name);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        else
        {
            var catId = SelectedFavoriteCategory is not null && !string.IsNullOrWhiteSpace(SelectedFavoriteCategory.Id)
                ? SelectedFavoriteCategory.Id
                : "default";
            await _db.AddFavoriteAsync(target, catId);
            target.IsFavorite = true;
            var msg = _loc.Format("Msg_FavoriteAdded", target.Name);
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }

        if (CurrentStation is not null && CurrentStation.StationUuid == target.StationUuid)
        {
            CurrentStation.IsFavorite = target.IsFavorite;
            IsCurrentStationFavorite = target.IsFavorite;
        }

        await LoadFavoriteCategoriesAsync();
        await RefreshStatsAndHomeAsync();
        if (ActiveSection == NavigationSection.Favorites)
        {
            await LoadFavoritesListAsync();
        }
    }

    [RelayCommand]
    private async Task ToggleCurrentFavoriteAsync() => await ToggleFavoriteAsync(CurrentStation);

    [RelayCommand]
    private async Task MoveFavoriteUpAsync()
    {
        if (ActiveSection != NavigationSection.Favorites || SelectedStation is null) return;
        var idx = Stations.IndexOf(SelectedStation);
        if (idx <= 0) return;

        var st = SelectedStation;
        Stations.Move(idx, idx - 1);
        SelectedStation = st;
        await _db.ReorderFavoritesAsync(Stations.Select(s => s.StationUuid).ToList());
    }

    [RelayCommand]
    private async Task MoveFavoriteDownAsync()
    {
        if (ActiveSection != NavigationSection.Favorites || SelectedStation is null) return;
        var idx = Stations.IndexOf(SelectedStation);
        if (idx < 0 || idx >= Stations.Count - 1) return;

        var st = SelectedStation;
        Stations.Move(idx, idx + 1);
        SelectedStation = st;
        await _db.ReorderFavoritesAsync(Stations.Select(s => s.StationUuid).ToList());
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

        await _db.RenameFavoriteCategoryAsync(SelectedFavoriteCategory.Id, name);
        await LoadFavoriteCategoriesAsync();
        await LoadFavoritesListAsync();
    }

    [RelayCommand]
    private async Task DeleteFavoriteCategoryAsync()
    {
        if (SelectedFavoriteCategory is null || string.IsNullOrWhiteSpace(SelectedFavoriteCategory.Id) || SelectedFavoriteCategory.Id == "default")
            return;

        await _db.DeleteFavoriteCategoryAsync(SelectedFavoriteCategory.Id);
        await LoadFavoriteCategoriesAsync();
        await LoadFavoritesListAsync();
    }

    [RelayCommand]
    private async Task AssignSelectedFavoriteCategoryAsync()
    {
        if (SelectedStation is null || TargetAssignCategory is null) return;
        await _db.UpdateFavoriteCategoryAsync(SelectedStation.StationUuid, TargetAssignCategory.Id);
        await LoadFavoriteCategoriesAsync();
        await LoadFavoritesListAsync();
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
    private async Task DeleteCustomStationAsync()
    {
        if (SelectedCustomStation is null) return;
        var name = SelectedCustomStation.Name;
        await _db.DeleteCustomStationAsync(SelectedCustomStation.StationUuid);
        NewCustomStationForm();
        await LoadCustomStationsAsync();
        await RefreshStatsAndHomeAsync();

        var msg = _loc.Format("Msg_CustomDeleted", name);
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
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

    [RelayCommand]
    public async Task PlaySelectedAsync()
    {
        var target = ActiveSection == NavigationSection.MyStations ? SelectedCustomStation : SelectedStation;
        if (target is not null)
        {
            await PlayStationAsync(target);
        }
    }

    [RelayCommand]
    public async Task PlayStationAsync(RadioStation? station)
    {
        if (station is null) return;

        UpdateCurrentStationDisplay(station);

        _settings.Current.LastPlayedStationUuid = station.StationUuid;
        try { _settings.Save(_settings.Current); } catch { }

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
        await _player.StopAsync();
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

    public void ApplyUpdatedSettings()
    {
        var s = _settings.Current;
        SaveListeningHistory = s.SaveListeningHistory;
        _loc.SetLanguage(s.LanguageCode);
        _theme.ApplyTheme(s.Theme, s.FontSize, s.HighContrastMode);
        StartAutoRefreshTimer();
        ShowNotification(_loc["Msg_SettingsSaved"], isError: false);
        _a11y.Announce(_loc["Msg_SettingsSaved"]);
    }

    // ==================== PLAYER EVENT HANDLERS ====================

    private void OnPlayerStateChanged(object? sender, PlaybackStateChangedEventArgs e)
    {
        RunOnUi(() =>
        {
            if (e.Station is not null && (CurrentStation is null || CurrentStation.StationUuid != e.Station.StationUuid))
            {
                UpdateCurrentStationDisplay(e.Station);
            }

            IsPlaying = e.Status == PlaybackStatus.Playing;
            IsPaused = e.Status == PlaybackStatus.Paused;

            UpdatePlaybackStatusLocalization(e.Status, e.MessageKey, e.Detail);
            RefreshPlayingIndicatorsInLists();

            if (e.Status == PlaybackStatus.Playing && e.Station is not null)
            {
                var locCountry = e.Station.LocalizedCountry;
                var displayTarget = string.IsNullOrWhiteSpace(locCountry)
                    ? e.Station.Name
                    : $"{e.Station.Name}, {locCountry}";
                var msg = _loc.Format("Msg_StationStarted", displayTarget);
                _a11y.AnnouncePlayback(msg);
                ShowNotification(msg, isError: false);
            }
            else if (e.Status == PlaybackStatus.Paused)
            {
                _a11y.AnnouncePlayback(_loc["Msg_PlaybackPaused"]);
            }
            else if (e.Status == PlaybackStatus.Stopped)
            {
                _a11y.AnnouncePlayback(_loc["Msg_PlaybackStopped"]);
            }
            else if (e.Status == PlaybackStatus.Reconnecting)
            {
                var statusMsg = string.IsNullOrWhiteSpace(e.MessageKey) ? _loc["Status_Reconnecting"] : _loc[e.MessageKey];
                _a11y.AnnouncePlayback(statusMsg);
            }
            else if (e.Status == PlaybackStatus.Error)
            {
                var err = string.IsNullOrWhiteSpace(e.MessageKey) ? _loc["Err_StreamUnavailable"] : _loc[e.MessageKey];
                ShowNotification(err, isError: true);
                _a11y.AnnounceError(err);
            }
        });
    }

    private void OnPlayerNowPlayingChanged(object? sender, string nowPlaying)
    {
        RunOnUi(() =>
        {
            NowPlayingText = nowPlaying;
            if (!string.IsNullOrWhiteSpace(nowPlaying))
            {
                _a11y.AnnounceSong($"{_loc["Player_NowPlaying"]}: {nowPlaying}");
            }
        });
    }

    private void OnPlayerElapsedChanged(object? sender, TimeSpan elapsed)
    {
        RunOnUi(() => ElapsedTimeText = elapsed.ToString(@"hh\:mm\:ss"));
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

    private void UpdateCurrentStationDisplay(RadioStation station)
    {
        CurrentStation = station;
        CurrentStationName = station.Name;
        CurrentStationLocation = station.DisplayLocation;
        CurrentStationGenre = station.DisplayGenre;
        CurrentStationFormat = station.DisplayFormat;
        IsCurrentStationFavorite = station.IsFavorite;
        NowPlayingText = string.Empty;
        RefreshPlayingIndicatorsInLists();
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
        var active = !string.IsNullOrEmpty(targetUuid) && st.StationUuid == targetUuid && _player.Status != PlaybackStatus.Stopped;
        st.IsPlaying = active;
        st.PlaybackStatusText = active ? PlaybackStatusText : string.Empty;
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

    private static void RunOnUi(Action action)
    {
        var app = System.Windows.Application.Current;
        if (app is null || app.Dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            app.Dispatcher.BeginInvoke(action);
        }
    }

    private static Task RunOnUiAsync(Func<Task> action)
    {
        var app = System.Windows.Application.Current;
        if (app is null || app.Dispatcher.CheckAccess())
        {
            return action();
        }
        return app.Dispatcher.InvokeAsync(action).Task.Unwrap();
    }

    public void Dispose()
    {
        _syncCts?.Cancel();
        _syncCts?.Dispose();
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
        _autoRefreshTimer?.Dispose();

        _player.StateChanged -= OnPlayerStateChanged;
        _player.NowPlayingChanged -= OnPlayerNowPlayingChanged;
        _player.ElapsedChanged -= OnPlayerElapsedChanged;
        _player.VolumeChanged -= OnPlayerVolumeChanged;
        _player.MuteChanged -= OnPlayerMuteChanged;
        _loc.LanguageChanged -= OnLanguageChanged;
    }
}
