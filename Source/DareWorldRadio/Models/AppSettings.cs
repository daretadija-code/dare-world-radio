// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

namespace DareWorldRadio.Models;

public sealed class ShortcutActionNames
{
    public const string FocusSearch = "FocusSearch";
    public const string PlayPause = "PlayPause";
    public const string Stop = "Stop";
    public const string VolumeUp = "VolumeUp";
    public const string VolumeDown = "VolumeDown";
    public const string ToggleMute = "ToggleMute";
    public const string ToggleFavorite = "ToggleFavorite";
    public const string RefreshDatabase = "RefreshDatabase";
    public const string OpenHistory = "OpenHistory";
    public const string OpenFavorites = "OpenFavorites";
    public const string ToggleRecording = "ToggleRecording";
    public const string OpenRecordings = "OpenRecordings";
    public const string CopyStreamUrl = "CopyStreamUrl";
    public const string PlayRandomStation = "PlayRandomStation";
    public const string CheckUpdates = "CheckUpdates";
    public const string ToggleVoiceCommands = "ToggleVoiceCommands";
    public const string NextStation = "NextStation";
    public const string PreviousStation = "PreviousStation";
    // 4.0.0 TapinRadio-aligned shortcuts
    public const string QuickPlayStop = "QuickPlayStop";
    public const string QuickRecord = "QuickRecord";
    public const string RecordSingleSong = "RecordSingleSong";
    public const string QuickAddFavorite = "QuickAddFavorite";
    public const string ToggleAutoVolume = "ToggleAutoVolume";
    public const string AnnounceNowPlaying = "AnnounceNowPlaying";
    public const string AnnounceStreamInfo = "AnnounceStreamInfo";
    public const string ToggleCompactWindow = "ToggleCompactWindow";
    public const string OpenPreferences = "OpenPreferences";
    public const string OpenScheduledRecordings = "OpenScheduledRecordings";
    public const string MinimizeToTray = "MinimizeToTray";
    public const string PasteAndPlayUrl = "PasteAndPlayUrl";
    public const string OpenLocalFiles = "OpenLocalFiles";
    public const string ToggleMonoOutput = "ToggleMonoOutput";
    public const string CycleVolumeBoost = "CycleVolumeBoost";
}

public sealed class AppSettings
{
    // General
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool RememberWindowBounds { get; set; } = true;
    public bool RememberNavigationPosition { get; set; } = true;
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 820;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; }
    public string LanguageCode { get; set; } = "en";

    // Playback (4.6.0: safe default volume 50% for new installations; saved user volume is always preserved)
    public int DefaultVolume { get; set; } = 50;
    public int LastVolume { get; set; } = 50;
    public bool AutoConnectLastStation { get; set; }
    public string LastPlayedStationUuid { get; set; } = string.Empty;
    public string LastPlayedStationName { get; set; } = string.Empty;
    public string LastPlayedStationUrl { get; set; } = string.Empty;
    public string LastPlayedStationCountry { get; set; } = string.Empty;
    public string LastPlayedStationCity { get; set; } = string.Empty;
    public bool LastPlayedWasFavoritesQueue { get; set; }
    public bool AutoReconnect { get; set; } = true;
    public int MaxReconnectAttempts { get; set; } = 4;
    public bool AutoFallbackStream { get; set; } = true;
    public bool VolumeNormalizationEnabled { get; set; } = false;
    public CloseBehavior CloseBehavior { get; set; } = CloseBehavior.ExitApplication;
    public MinimizeBehavior MinimizeBehavior { get; set; } = MinimizeBehavior.MinimizeToTaskbar;
    public bool ShowSongMetadata { get; set; } = true;
    public FavoriteSortMode FavoriteSortMode { get; set; } = FavoriteSortMode.AddedNewestFirst;
    public EqualizerSettings Equalizer { get; set; } = new();
    // 4.0.0 Playback & Audio enhancements
    public string SelectedAudioDeviceId { get; set; } = string.Empty;
    public bool MonoOutputEnabled { get; set; } = false;
    public VolumeBoostLevel VolumeBoost { get; set; } = VolumeBoostLevel.Off;
    public bool FadeOnPlayStopEnabled { get; set; } = false;
    public bool PerStationVolumeEnabled { get; set; } = false;
    public Dictionary<string, int> StationVolumes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool AlwaysOnTop { get; set; } = false;
    public bool MuteOnLeftTrayClick { get; set; } = false;
    public TimerEndAction SleepTimerEndAction { get; set; } = TimerEndAction.StopPlayback;

    // Database
    public bool AutoRefreshDatabase { get; set; } = true;
    public AutoRefreshInterval RefreshInterval { get; set; } = AutoRefreshInterval.Weekly;
    public DateTime? LastDatabaseRefreshUtc { get; set; }
    public bool OnlyWorkingStations { get; set; } = true;

    // Voice Commands
    public string VoiceRecognitionLanguage { get; set; } = "sr-RS";

    // Appearance
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public string ThemeId { get; set; } = "midnight-broadcast";
    public double FontSize { get; set; } = 14;
    public bool HighContrastMode { get; set; }
    public bool EnableVisualAnimations { get; set; } = true;
    public bool ShowSplashOnStartup { get; set; } = true;
    public bool CompactMode { get; set; } = false;
    public MenuLayoutMode MenuLayoutMode { get; set; } = MenuLayoutMode.LegacySidebar;
    public bool MenuLayout404Initialized { get; set; } = false;
    public bool MenuLayout405SidebarDefaultInitialized { get; set; } = false;

    // Accessibility
    public bool AnnouncePlaybackChanges { get; set; } = true;
    public bool AnnounceSongChanges { get; set; } = true;
    public bool AccessibleNotificationsEnabled { get; set; } = true;
    public Dictionary<string, string> Shortcuts { get; set; } = CreateDefaultShortcuts();

    // Privacy
    public bool SaveListeningHistory { get; set; } = true;

    // Recording
    public string RecordingDirectory { get; set; } = string.Empty;
    public RecordingFormat RecordingFormat { get; set; } = RecordingFormat.Mp3;
    public RecordingMode RecordingMode { get; set; } = RecordingMode.SingleFile;
    public int RecordingBitrateKbps { get; set; } = 192;
    public int RecordingSegmentMinutes { get; set; } = 0;
    // 4.0.0 Recording enhancements (Wishlist, Exclude, Folder per Station, Auto-M3U, Pre-Record Buffer)
    public bool OrganizeRecordingsByStationFolder { get; set; } = true;
    public bool AutoCreateRecordingPlaylist { get; set; } = true;
    public bool OverwriteSameRecordingFile { get; set; } = false;
    public int RecordingBufferSeconds { get; set; } = 30;
    public bool RecordingWishlistEnabled { get; set; } = false;
    public List<string> RecordingWishlistKeywords { get; set; } = [];
    public List<string> RecordingExcludeKeywords { get; set; } = ["Reklame", "Commercial", "Jingle", "Promo"];
    public TimerEndAction ScheduledRecordingEndAction { get; set; } = TimerEndAction.StopRecording;

    // Updates
    public bool CheckUpdatesOnStartup { get; set; } = true;

    // Central Problem Report Relay (optional; empty = zero-secret serverless GitHub Issue Form)
    public string ReportRelayUrl { get; set; } = string.Empty;
    public string SyncServerUrl { get; set; } = string.Empty;

    // 23-Category Enhancements (Categories 18-23 + Playback Engine tuning)
    public int PlaybackBufferMs { get; set; } = 1500;
    public bool AutoSkipBrokenStation { get; set; } = false;
    public int DefaultSleepTimerMinutes { get; set; } = 30;
    public bool TrayNotificationsEnabled { get; set; } = true;
    public bool ShowSongInTrayTooltip { get; set; } = true;
    public string StartupScreen { get; set; } = "Home";

    // 4.2.5 All-23-Tab Practical Enhancements
    public bool ConfirmBeforeExit { get; set; } = false;
    public bool RestoreLastVolumeOnStartup { get; set; } = true;
    public bool ShowTechnicalBadgesInList { get; set; } = true;
    public bool EnhancedFocusIndicator { get; set; } = false;
    public bool AnnounceExtendedStationDetails { get; set; } = false;
    public int MaxHistoryItems { get; set; } = 250;
    public string RecordingFilenameTemplate { get; set; } = "Station_Date_Time";
    public bool NotifyOnStreamError { get; set; } = true;
    public int StereoBalance { get; set; } = 0;
    public bool RememberLastSettingsTab { get; set; } = false;
    public int LastSettingsTabIndex { get; set; } = 0;

    // 4.3.5 Playback, Timer & Favorites Enhancements
    public int StreamConnectTimeoutSeconds { get; set; } = 15;
    public bool FadeOutBeforeSleepTimer { get; set; } = true;
    // Default true preserves the 4.2.x behavior where removing a favorite always asked for confirmation.
    public bool ConfirmBeforeRemoveFavorite { get; set; } = true;

    // 4.6.3 Station Proposal Email Client Selection
    public ProposalEmailClient PreferredProposalEmailClient { get; set; } = ProposalEmailClient.DefaultWindows;

    public static Dictionary<string, string> CreateDefaultShortcuts() => new(StringComparer.OrdinalIgnoreCase)
    {
        [ShortcutActionNames.FocusSearch] = "Ctrl+F",
        [ShortcutActionNames.PlayPause] = "Ctrl+P",
        [ShortcutActionNames.Stop] = "Ctrl+S",
        [ShortcutActionNames.VolumeUp] = "Ctrl+Up",
        [ShortcutActionNames.VolumeDown] = "Ctrl+Down",
        [ShortcutActionNames.ToggleMute] = "Ctrl+M",
        [ShortcutActionNames.ToggleFavorite] = "Ctrl+D",
        [ShortcutActionNames.RefreshDatabase] = "Ctrl+R",
        [ShortcutActionNames.OpenHistory] = "Ctrl+H",
        [ShortcutActionNames.OpenFavorites] = "Ctrl+O",
        [ShortcutActionNames.ToggleRecording] = "Ctrl+Shift+R",
        [ShortcutActionNames.OpenRecordings] = "Ctrl+E",
        [ShortcutActionNames.CopyStreamUrl] = "Ctrl+Shift+C",
        [ShortcutActionNames.PlayRandomStation] = "Ctrl+L",
        [ShortcutActionNames.CheckUpdates] = "Ctrl+U",
        [ShortcutActionNames.ToggleVoiceCommands] = "Ctrl+Shift+V",
        [ShortcutActionNames.NextStation] = "Ctrl+Right",
        [ShortcutActionNames.PreviousStation] = "Ctrl+Left",
        // 4.0.0 TapinRadio-aligned shortcuts
        [ShortcutActionNames.QuickPlayStop] = "F2",
        [ShortcutActionNames.QuickRecord] = "F3",
        [ShortcutActionNames.RecordSingleSong] = "F4",
        [ShortcutActionNames.QuickAddFavorite] = "Shift+F5",
        [ShortcutActionNames.ToggleAutoVolume] = "Ctrl+Shift+A",
        [ShortcutActionNames.AnnounceNowPlaying] = "F11",
        [ShortcutActionNames.AnnounceStreamInfo] = "Shift+F11",
        [ShortcutActionNames.ToggleCompactWindow] = "F12",
        [ShortcutActionNames.OpenPreferences] = "Ctrl+Shift+P",
        [ShortcutActionNames.OpenScheduledRecordings] = "Ctrl+Shift+Q",
        [ShortcutActionNames.MinimizeToTray] = "Ctrl+B",
        [ShortcutActionNames.PasteAndPlayUrl] = "Ctrl+Alt+V",
        [ShortcutActionNames.OpenLocalFiles] = "Ctrl+Shift+O",
        [ShortcutActionNames.ToggleMonoOutput] = "Ctrl+Shift+M",
        [ShortcutActionNames.CycleVolumeBoost] = "Ctrl+Shift+B"
    };

    public AppSettings Clone()
    {
        return new AppSettings
        {
            StartWithWindows = StartWithWindows,
            StartMinimized = StartMinimized,
            RememberWindowBounds = RememberWindowBounds,
            RememberNavigationPosition = RememberNavigationPosition,
            WindowWidth = WindowWidth,
            WindowHeight = WindowHeight,
            WindowLeft = WindowLeft,
            WindowTop = WindowTop,
            WindowMaximized = WindowMaximized,
            LanguageCode = LanguageCode,
            DefaultVolume = DefaultVolume,
            LastVolume = LastVolume,
            AutoConnectLastStation = AutoConnectLastStation,
            LastPlayedStationUuid = LastPlayedStationUuid,
            LastPlayedStationName = LastPlayedStationName,
            LastPlayedStationUrl = LastPlayedStationUrl,
            LastPlayedStationCountry = LastPlayedStationCountry,
            LastPlayedStationCity = LastPlayedStationCity,
            LastPlayedWasFavoritesQueue = LastPlayedWasFavoritesQueue,
            AutoReconnect = AutoReconnect,
            MaxReconnectAttempts = MaxReconnectAttempts,
            AutoFallbackStream = AutoFallbackStream,
            VolumeNormalizationEnabled = VolumeNormalizationEnabled,
            CloseBehavior = CloseBehavior,
            MinimizeBehavior = MinimizeBehavior,
            ShowSongMetadata = ShowSongMetadata,
            FavoriteSortMode = FavoriteSortMode,
            Equalizer = Equalizer?.Clone() ?? new EqualizerSettings(),
            SelectedAudioDeviceId = SelectedAudioDeviceId,
            MonoOutputEnabled = MonoOutputEnabled,
            VolumeBoost = VolumeBoost,
            FadeOnPlayStopEnabled = FadeOnPlayStopEnabled,
            PerStationVolumeEnabled = PerStationVolumeEnabled,
            StationVolumes = new Dictionary<string, int>(StationVolumes ?? new(), StringComparer.OrdinalIgnoreCase),
            AlwaysOnTop = AlwaysOnTop,
            MuteOnLeftTrayClick = MuteOnLeftTrayClick,
            SleepTimerEndAction = SleepTimerEndAction,
            AutoRefreshDatabase = AutoRefreshDatabase,
            RefreshInterval = RefreshInterval,
            LastDatabaseRefreshUtc = LastDatabaseRefreshUtc,
            OnlyWorkingStations = OnlyWorkingStations,
            VoiceRecognitionLanguage = VoiceRecognitionLanguage,
            Theme = Theme,
            ThemeId = ThemeId,
            FontSize = FontSize,
            HighContrastMode = HighContrastMode,
            EnableVisualAnimations = EnableVisualAnimations,
            ShowSplashOnStartup = ShowSplashOnStartup,
            CompactMode = CompactMode,
            MenuLayoutMode = MenuLayoutMode,
            MenuLayout404Initialized = MenuLayout404Initialized,
            MenuLayout405SidebarDefaultInitialized = MenuLayout405SidebarDefaultInitialized,
            AnnouncePlaybackChanges = AnnouncePlaybackChanges,
            AnnounceSongChanges = AnnounceSongChanges,
            AccessibleNotificationsEnabled = AccessibleNotificationsEnabled,
            Shortcuts = new Dictionary<string, string>(Shortcuts, StringComparer.OrdinalIgnoreCase),
            SaveListeningHistory = SaveListeningHistory,
            RecordingDirectory = RecordingDirectory,
            RecordingFormat = RecordingFormat,
            RecordingMode = RecordingMode,
            RecordingBitrateKbps = RecordingBitrateKbps,
            RecordingSegmentMinutes = RecordingSegmentMinutes,
            OrganizeRecordingsByStationFolder = OrganizeRecordingsByStationFolder,
            AutoCreateRecordingPlaylist = AutoCreateRecordingPlaylist,
            OverwriteSameRecordingFile = OverwriteSameRecordingFile,
            RecordingBufferSeconds = RecordingBufferSeconds,
            RecordingWishlistEnabled = RecordingWishlistEnabled,
            RecordingWishlistKeywords = [.. (RecordingWishlistKeywords ?? [])],
            RecordingExcludeKeywords = [.. (RecordingExcludeKeywords ?? [])],
            ScheduledRecordingEndAction = ScheduledRecordingEndAction,
            CheckUpdatesOnStartup = CheckUpdatesOnStartup,
            ReportRelayUrl = ReportRelayUrl,
            SyncServerUrl = SyncServerUrl,
            PlaybackBufferMs = PlaybackBufferMs,
            AutoSkipBrokenStation = AutoSkipBrokenStation,
            DefaultSleepTimerMinutes = DefaultSleepTimerMinutes,
            TrayNotificationsEnabled = TrayNotificationsEnabled,
            ShowSongInTrayTooltip = ShowSongInTrayTooltip,
            StartupScreen = StartupScreen,
            ConfirmBeforeExit = ConfirmBeforeExit,
            RestoreLastVolumeOnStartup = RestoreLastVolumeOnStartup,
            ShowTechnicalBadgesInList = ShowTechnicalBadgesInList,
            EnhancedFocusIndicator = EnhancedFocusIndicator,
            AnnounceExtendedStationDetails = AnnounceExtendedStationDetails,
            MaxHistoryItems = MaxHistoryItems,
            RecordingFilenameTemplate = RecordingFilenameTemplate,
            NotifyOnStreamError = NotifyOnStreamError,
            StereoBalance = StereoBalance,
            RememberLastSettingsTab = RememberLastSettingsTab,
            LastSettingsTabIndex = LastSettingsTabIndex,
            StreamConnectTimeoutSeconds = StreamConnectTimeoutSeconds,
            FadeOutBeforeSleepTimer = FadeOutBeforeSleepTimer,
            ConfirmBeforeRemoveFavorite = ConfirmBeforeRemoveFavorite,
            PreferredProposalEmailClient = PreferredProposalEmailClient
        };
    }

    public void EnsureValidDefaults()
    {
        if (DefaultVolume < 0 || DefaultVolume > 100) DefaultVolume = 50;
        if (LastVolume < 0 || LastVolume > 100) LastVolume = DefaultVolume;
        if (FontSize < 11 || FontSize > 26) FontSize = 14;
        if (MaxReconnectAttempts < 1 || MaxReconnectAttempts > 10) MaxReconnectAttempts = 4;
        if (PlaybackBufferMs < 500 || PlaybackBufferMs > 5000) PlaybackBufferMs = 1500;
        if (StreamConnectTimeoutSeconds < 5 || StreamConnectTimeoutSeconds > 30) StreamConnectTimeoutSeconds = 15;
        if (DefaultSleepTimerMinutes < 5 || DefaultSleepTimerMinutes > 240) DefaultSleepTimerMinutes = 30;
        if (string.IsNullOrWhiteSpace(StartupScreen)) StartupScreen = "Home";
        if (MaxHistoryItems is not (0 or 50 or 100 or 250 or 500)) MaxHistoryItems = 250;
        if (RecordingFilenameTemplate is not ("Station_Date_Time" or "Station_Track" or "Date_Station_Track"))
            RecordingFilenameTemplate = "Station_Date_Time";
        if (StereoBalance < -100 || StereoBalance > 100) StereoBalance = 0;
        if (LastSettingsTabIndex < 0 || LastSettingsTabIndex > 29) LastSettingsTabIndex = 0;
        if (string.IsNullOrWhiteSpace(LanguageCode)) LanguageCode = "en";
        if (string.IsNullOrWhiteSpace(VoiceRecognitionLanguage)) VoiceRecognitionLanguage = "sr-RS";
        if (RecordingBitrateKbps is not (64 or 128 or 192 or 320)) RecordingBitrateKbps = 128;
        if (RecordingSegmentMinutes is not (0 or 30 or 60 or 120)) RecordingSegmentMinutes = 0;
        if (RecordingDirectory is null) RecordingDirectory = string.Empty;
        if (RecordingBufferSeconds < 0 || RecordingBufferSeconds > 180) RecordingBufferSeconds = 30;
        if (string.IsNullOrWhiteSpace(ThemeId)) ThemeId = "midnight-broadcast";
        if (!Enum.IsDefined(typeof(ProposalEmailClient), PreferredProposalEmailClient))
            PreferredProposalEmailClient = ProposalEmailClient.DefaultWindows;
        // 4.0.5: Restore LegacySidebar (left navigation ListBox with Up/Down arrow navigation for NVDA/JAWS)
        // as default on fresh install and upgrade from 4.0.4; subsequent user switches to
        // "Alternativni meni – klasična gornja traka" (ClassicMenu) stay persisted across restarts.
        if (!MenuLayout405SidebarDefaultInitialized)
        {
            MenuLayoutMode = MenuLayoutMode.LegacySidebar;
            MenuLayout404Initialized = true;
            MenuLayout405SidebarDefaultInitialized = true;
        }
        else if (MenuLayoutMode is not (MenuLayoutMode.ClassicMenu or MenuLayoutMode.LegacySidebar))
        {
            MenuLayoutMode = MenuLayoutMode.LegacySidebar;
        }
        SelectedAudioDeviceId ??= string.Empty;
        StationVolumes ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        RecordingWishlistKeywords ??= [];
        RecordingExcludeKeywords ??= ["Reklame", "Commercial", "Jingle", "Promo"];
        Equalizer ??= new EqualizerSettings();
        Equalizer.EnsureValidDefaults();
        if (Shortcuts is null) Shortcuts = CreateDefaultShortcuts();
        // 4.0.2: Migrate conflicting F6 (reserved for pane cycling) on ToggleAutoVolume to Ctrl+Shift+A
        if (Shortcuts.TryGetValue(ShortcutActionNames.ToggleAutoVolume, out var autoVolShortcut) &&
            string.Equals(autoVolShortcut?.Trim(), "F6", StringComparison.OrdinalIgnoreCase))
        {
            Shortcuts[ShortcutActionNames.ToggleAutoVolume] = "Ctrl+Shift+A";
        }
        foreach (var pair in CreateDefaultShortcuts())
        {
            if (!Shortcuts.ContainsKey(pair.Key) || string.IsNullOrWhiteSpace(Shortcuts[pair.Key]))
                Shortcuts[pair.Key] = pair.Value;
        }
    }
}
