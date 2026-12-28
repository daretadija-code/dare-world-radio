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

    // Playback (4.6.5: default volume 70% with calibrated perceptual LibVLC curve; saved user volume is always preserved)
    public int DefaultVolume { get; set; } = 70;
    public int LastVolume { get; set; } = 70;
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

    // 4.6.4 Cross-Device Cloud Sync & All 30 Tabs Expansion (150 new options across 30 tabs)
    public string SyncProvider { get; set; } = "github_gist";
    public bool AutoSyncFavoritesOnChange { get; set; } = true;
    public bool AutoSyncFavoritesOnStartup { get; set; } = true;
    public bool SyncIncludeCategoriesAndCustom { get; set; } = true;
    public bool SyncDeletionsAcrossDevices { get; set; } = true;

    // Tab 01 General
    public bool SingleClickPlayStation { get; set; } = false;
    public bool PauseOnSystemLock { get; set; } = false;
    public bool ShowStationCountryCode { get; set; } = true;
    public bool AutoFocusSearchOnStartup { get; set; } = false;
    public bool ConfirmBeforeResetSettings { get; set; } = true;

    // Tab 02 Playback
    public int CrossfadeDurationSeconds { get; set; } = 0;
    public bool PreferHttpsStreams { get; set; } = true;
    public bool AutoSkipOnSilence { get; set; } = false;
    public bool RememberFavoritesQueueIndex { get; set; } = true;

    // Tab 03 Radio Database
    public bool PreferHighBitrateInSearch { get; set; } = false;
    public bool HideDuplicateStationNames { get; set; } = false;
    public bool RememberLastBrowseFilter { get; set; } = true;

    // Tab 04 Appearance
    public string StationListRowDensity { get; set; } = "Standard";
    public bool ShowBitrateBadgeInPlayer { get; set; } = true;
    public bool HighlightPlayingStationRow { get; set; } = true;
    public bool ShowStationLocationSubtitle { get; set; } = true;
    public bool UseRoundedCardCorners { get; set; } = true;

    // Tab 05 Accessibility
    public bool AnnounceVolumeChanges { get; set; } = true;
    public bool AnnounceFavoriteChanges { get; set; } = true;
    public bool AnnounceBufferingStatus { get; set; } = true;
    public bool KeepFocusOnPlaybackToggle { get; set; } = true;
    public bool PlayAudioCueOnRecording { get; set; } = true;

    // Tab 06 Privacy
    public bool AutoClearHistoryOnExit { get; set; } = false;
    public bool AnonymizeDiagnosticLogs { get; set; } = true;
    public bool DisableSearchHistoryMemory { get; set; } = false;
    public bool MaskSyncAccountInUi { get; set; } = false;

    // Tab 07 Recording
    public bool EmbedMetadataInRecordings { get; set; } = true;
    public bool AutoStopRecordingOnDisconnect { get; set; } = false;
    public int MinFreeDiskSpaceMb { get; set; } = 500;
    public bool SkipShortTrackRecordings { get; set; } = true;

    // Tab 08 Updates
    public string UpdateCheckInterval { get; set; } = "Startup";
    public bool ShowUpdateNotificationBanner { get; set; } = true;
    public bool VerifyUpdateSha256Strict { get; set; } = true;
    public bool KeepPreUpdateBackup { get; set; } = true;

    // Tab 09 Help
    public bool ShowShortcutHintsInTooltips { get; set; } = true;
    public bool ShowQuickTipsOnHome { get; set; } = true;

    // Tab 10 Keyboard Shortcuts
    public bool EnableMediaKeys { get; set; } = true;
    public bool EnableQuickFunctionKeys { get; set; } = true;
    public bool ConfirmShortcutReset { get; set; } = true;

    // Tab 11 Submit Stations
    public bool AutoFillCurrentStationInProposal { get; set; } = true;
    public bool ValidateStreamBeforeSubmit { get; set; } = true;

    // Tab 12 Admin Proposals
    public bool AutoRefreshProposalsOnOpen { get; set; } = true;
    public bool FilterPendingProposalsByDefault { get; set; } = false;
    public bool AutoCheckDuplicateProposals { get; set; } = true;

    // Tab 13 What's New
    public bool ShowWhatsNewAfterUpdate { get; set; } = true;
    public bool ShowUnifiedChangelogByDefault { get; set; } = true;
    public bool AutoExpandLatestRelease { get; set; } = true;

    // Tab 14 Download Stats
    public bool AutoLoadDownloadStats { get; set; } = true;
    public bool IncludePrereleasesInStats { get; set; } = false;
    public bool ShowCombinedPlatformStatsFirst { get; set; } = true;

    // Tab 15 Equalizer
    public bool AutoEnableEqOnPresetChange { get; set; } = true;
    public bool EqAutoLimiterEnabled { get; set; } = true;
    public bool EqRememberPerGenre { get; set; } = false;

    // Tab 16 Import & Export
    public bool ImportSkipDuplicates { get; set; } = true;
    public bool ExportIncludeCategories { get; set; } = true;
    public bool ExportIncludeExtendedMetadata { get; set; } = true;
    public bool BackupBeforeSettingsImport { get; set; } = true;

    // Tab 17 Menu Layout
    public bool ShowNavItemCounts { get; set; } = true;
    public bool ShowBottomStatusBar { get; set; } = true;
    public bool ShowHomeQuickCards { get; set; } = true;
    public bool ShowSyncButtonInToolbar { get; set; } = true;

    // Tab 18 Alarm & Timer
    public bool AnnounceSleepTimerRemaining { get; set; } = true;
    public bool StopRecordingOnSleepTimer { get; set; } = true;

    // Tab 19 Notifications
    public bool NotifyOnCloudSyncComplete { get; set; } = true;
    public bool NotifyOnScheduledRecording { get; set; } = true;
    public bool NotifyOnCatalogUpdate { get; set; } = true;
    public bool SilentNotificationsMode { get; set; } = false;

    // Tab 21 Favorites & Collections
    public bool KeepDeletedFavorites30Days { get; set; } = true;

    // Tab 22 Audio Devices & Sound
    public bool FollowSystemDefaultAudioDevice { get; set; } = true;
    public bool AudioDuckingEnabled { get; set; } = true;
    public bool HighVolumeSoftLimiter { get; set; } = true;

    // Tab 23 Personalization
    public bool ShowRecentOnHome { get; set; } = true;
    public bool ShowFavoritesOnHome { get; set; } = true;
    public bool ShowRadioNetworksOnHome { get; set; } = true;
    public bool ShowCatalogStatsOnHome { get; set; } = true;
    public bool ConfirmBeforeClearHistory { get; set; } = true;

    // Tab 24 Network & Connection Quality
    public bool LowBandwidthMode { get; set; } = false;
    public int ReconnectDelaySeconds { get; set; } = 3;
    public bool AutoResolvePlaylistRedirects { get; set; } = true;
    public bool TrackSessionDataUsage { get; set; } = true;

    // Tab 25 Audio Output & Volume Control
    public int VolumeStepPercent { get; set; } = 5;
    public bool SafeStartupVolumeCapEnabled { get; set; } = false;
    public bool SmoothMuteFadeEnabled { get; set; } = true;

    // Tab 26 Background Operation & Power
    public bool PreventSleepWhileRecording { get; set; } = true;
    public bool AutoResumeAfterWake { get; set; } = false;
    public bool LowCpuBackgroundMode { get; set; } = true;
    public bool PauseOnLowBattery { get; set; } = false;

    // Tab 27 Storage, Cache & Space
    public bool AutoCleanTempFiles { get; set; } = true;
    public bool CacheStationFavicons { get; set; } = true;
    public int LogRetentionDays { get; set; } = 7;

    // Tab 29 Privacy & Permissions
    public bool ConfirmBeforeExternalLinks { get; set; } = false;
    public bool StrictEncryptedTokenStorage { get; set; } = true;
    public bool RestrictDiagnosticMetadata { get; set; } = false;

    // Tab 30 Diagnostics & Reporting
    public bool VerboseDiagnosticLogging { get; set; } = false;
    public bool IncludeSyncStatusInDiagnostics { get; set; } = true;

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
            PreferredProposalEmailClient = PreferredProposalEmailClient,
            SyncProvider = SyncProvider,
            AutoSyncFavoritesOnChange = AutoSyncFavoritesOnChange,
            AutoSyncFavoritesOnStartup = AutoSyncFavoritesOnStartup,
            SyncIncludeCategoriesAndCustom = SyncIncludeCategoriesAndCustom,
            SyncDeletionsAcrossDevices = SyncDeletionsAcrossDevices,
            SingleClickPlayStation = SingleClickPlayStation,
            PauseOnSystemLock = PauseOnSystemLock,
            ShowStationCountryCode = ShowStationCountryCode,
            AutoFocusSearchOnStartup = AutoFocusSearchOnStartup,
            ConfirmBeforeResetSettings = ConfirmBeforeResetSettings,
            CrossfadeDurationSeconds = CrossfadeDurationSeconds,
            PreferHttpsStreams = PreferHttpsStreams,
            AutoSkipOnSilence = AutoSkipOnSilence,
            RememberFavoritesQueueIndex = RememberFavoritesQueueIndex,
            PreferHighBitrateInSearch = PreferHighBitrateInSearch,
            HideDuplicateStationNames = HideDuplicateStationNames,
            RememberLastBrowseFilter = RememberLastBrowseFilter,
            StationListRowDensity = StationListRowDensity,
            ShowBitrateBadgeInPlayer = ShowBitrateBadgeInPlayer,
            HighlightPlayingStationRow = HighlightPlayingStationRow,
            ShowStationLocationSubtitle = ShowStationLocationSubtitle,
            UseRoundedCardCorners = UseRoundedCardCorners,
            AnnounceVolumeChanges = AnnounceVolumeChanges,
            AnnounceFavoriteChanges = AnnounceFavoriteChanges,
            AnnounceBufferingStatus = AnnounceBufferingStatus,
            KeepFocusOnPlaybackToggle = KeepFocusOnPlaybackToggle,
            PlayAudioCueOnRecording = PlayAudioCueOnRecording,
            AutoClearHistoryOnExit = AutoClearHistoryOnExit,
            AnonymizeDiagnosticLogs = AnonymizeDiagnosticLogs,
            DisableSearchHistoryMemory = DisableSearchHistoryMemory,
            MaskSyncAccountInUi = MaskSyncAccountInUi,
            EmbedMetadataInRecordings = EmbedMetadataInRecordings,
            AutoStopRecordingOnDisconnect = AutoStopRecordingOnDisconnect,
            MinFreeDiskSpaceMb = MinFreeDiskSpaceMb,
            SkipShortTrackRecordings = SkipShortTrackRecordings,
            UpdateCheckInterval = UpdateCheckInterval,
            ShowUpdateNotificationBanner = ShowUpdateNotificationBanner,
            VerifyUpdateSha256Strict = VerifyUpdateSha256Strict,
            KeepPreUpdateBackup = KeepPreUpdateBackup,
            ShowShortcutHintsInTooltips = ShowShortcutHintsInTooltips,
            ShowQuickTipsOnHome = ShowQuickTipsOnHome,
            EnableMediaKeys = EnableMediaKeys,
            EnableQuickFunctionKeys = EnableQuickFunctionKeys,
            ConfirmShortcutReset = ConfirmShortcutReset,
            AutoFillCurrentStationInProposal = AutoFillCurrentStationInProposal,
            ValidateStreamBeforeSubmit = ValidateStreamBeforeSubmit,
            AutoRefreshProposalsOnOpen = AutoRefreshProposalsOnOpen,
            FilterPendingProposalsByDefault = FilterPendingProposalsByDefault,
            AutoCheckDuplicateProposals = AutoCheckDuplicateProposals,
            ShowWhatsNewAfterUpdate = ShowWhatsNewAfterUpdate,
            ShowUnifiedChangelogByDefault = ShowUnifiedChangelogByDefault,
            AutoExpandLatestRelease = AutoExpandLatestRelease,
            AutoLoadDownloadStats = AutoLoadDownloadStats,
            IncludePrereleasesInStats = IncludePrereleasesInStats,
            ShowCombinedPlatformStatsFirst = ShowCombinedPlatformStatsFirst,
            AutoEnableEqOnPresetChange = AutoEnableEqOnPresetChange,
            EqAutoLimiterEnabled = EqAutoLimiterEnabled,
            EqRememberPerGenre = EqRememberPerGenre,
            ImportSkipDuplicates = ImportSkipDuplicates,
            ExportIncludeCategories = ExportIncludeCategories,
            ExportIncludeExtendedMetadata = ExportIncludeExtendedMetadata,
            BackupBeforeSettingsImport = BackupBeforeSettingsImport,
            ShowNavItemCounts = ShowNavItemCounts,
            ShowBottomStatusBar = ShowBottomStatusBar,
            ShowHomeQuickCards = ShowHomeQuickCards,
            ShowSyncButtonInToolbar = ShowSyncButtonInToolbar,
            AnnounceSleepTimerRemaining = AnnounceSleepTimerRemaining,
            StopRecordingOnSleepTimer = StopRecordingOnSleepTimer,
            NotifyOnCloudSyncComplete = NotifyOnCloudSyncComplete,
            NotifyOnScheduledRecording = NotifyOnScheduledRecording,
            NotifyOnCatalogUpdate = NotifyOnCatalogUpdate,
            SilentNotificationsMode = SilentNotificationsMode,
            KeepDeletedFavorites30Days = KeepDeletedFavorites30Days,
            FollowSystemDefaultAudioDevice = FollowSystemDefaultAudioDevice,
            AudioDuckingEnabled = AudioDuckingEnabled,
            HighVolumeSoftLimiter = HighVolumeSoftLimiter,
            ShowRecentOnHome = ShowRecentOnHome,
            ShowFavoritesOnHome = ShowFavoritesOnHome,
            ShowRadioNetworksOnHome = ShowRadioNetworksOnHome,
            ShowCatalogStatsOnHome = ShowCatalogStatsOnHome,
            ConfirmBeforeClearHistory = ConfirmBeforeClearHistory,
            LowBandwidthMode = LowBandwidthMode,
            ReconnectDelaySeconds = ReconnectDelaySeconds,
            AutoResolvePlaylistRedirects = AutoResolvePlaylistRedirects,
            TrackSessionDataUsage = TrackSessionDataUsage,
            VolumeStepPercent = VolumeStepPercent,
            SafeStartupVolumeCapEnabled = SafeStartupVolumeCapEnabled,
            SmoothMuteFadeEnabled = SmoothMuteFadeEnabled,
            PreventSleepWhileRecording = PreventSleepWhileRecording,
            AutoResumeAfterWake = AutoResumeAfterWake,
            LowCpuBackgroundMode = LowCpuBackgroundMode,
            PauseOnLowBattery = PauseOnLowBattery,
            AutoCleanTempFiles = AutoCleanTempFiles,
            CacheStationFavicons = CacheStationFavicons,
            LogRetentionDays = LogRetentionDays,
            ConfirmBeforeExternalLinks = ConfirmBeforeExternalLinks,
            StrictEncryptedTokenStorage = StrictEncryptedTokenStorage,
            RestrictDiagnosticMetadata = RestrictDiagnosticMetadata,
            VerboseDiagnosticLogging = VerboseDiagnosticLogging,
            IncludeSyncStatusInDiagnostics = IncludeSyncStatusInDiagnostics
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
        if (string.IsNullOrWhiteSpace(SyncProvider)) SyncProvider = "github_gist";
        if (CrossfadeDurationSeconds < 0 || CrossfadeDurationSeconds > 5) CrossfadeDurationSeconds = 0;
        if (StationListRowDensity is not ("Compact" or "Standard" or "Comfortable")) StationListRowDensity = "Standard";
        if (MinFreeDiskSpaceMb < 100 || MinFreeDiskSpaceMb > 2000) MinFreeDiskSpaceMb = 500;
        if (UpdateCheckInterval is not ("Startup" or "Daily" or "Weekly")) UpdateCheckInterval = "Startup";
        if (ReconnectDelaySeconds < 1 || ReconnectDelaySeconds > 15) ReconnectDelaySeconds = 3;
        if (VolumeStepPercent is not (1 or 5 or 10)) VolumeStepPercent = 5;
        if (LogRetentionDays is not (3 or 7 or 14 or 30)) LogRetentionDays = 7;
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
