// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net.Http;
using System.Net.NetworkInformation;
using DareWorldRadio.Models;
using LibVLCSharp.Shared;

namespace DareWorldRadio.Services;

public sealed class PlaybackStateChangedEventArgs : EventArgs
{
    public PlaybackStatus Status { get; init; }
    public RadioStation? Station { get; init; }
    public string? MessageKey { get; init; }
    public string? Detail { get; init; }
}

public sealed record LiveAudioQualityInfo(
    string Codec,
    int BitrateKbps,
    int SampleRateHz,
    int Channels,
    string StreamType,
    string ActiveDecoder,
    int ActiveStreamSlot,
    PlaybackStatus Status)
{
    public static LiveAudioQualityInfo Empty { get; } = new(
        string.Empty, 0, 0, 0, string.Empty, string.Empty, 0, PlaybackStatus.Stopped);

    public string ChannelLayoutLabel => Channels switch
    {
        1 => "Mono",
        2 => "Stereo",
        > 2 => $"{Channels}ch",
        _ => string.Empty
    };

    public string SampleRateLabel => SampleRateHz > 0
        ? (SampleRateHz % 1000 == 0
            ? $"{SampleRateHz / 1000} kHz"
            : $"{(SampleRateHz / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} kHz")
        : string.Empty;

    /// <summary>
    /// Formats ONLY genuinely detected fields (never fabricates bitrate, codec, sample rate, or channel layout).
    /// </summary>
    public string FormatDisplaySummary()
    {
        var parts = new List<string>(6);
        if (!string.IsNullOrWhiteSpace(Codec)) parts.Add(Codec);
        if (BitrateKbps > 0) parts.Add($"{BitrateKbps} kbps");
        if (!string.IsNullOrEmpty(SampleRateLabel)) parts.Add(SampleRateLabel);
        if (!string.IsNullOrEmpty(ChannelLayoutLabel)) parts.Add(ChannelLayoutLabel);
        if (!string.IsNullOrWhiteSpace(StreamType)) parts.Add(StreamType);
        if (!string.IsNullOrWhiteSpace(ActiveDecoder)) parts.Add(ActiveDecoder);
        return string.Join(" • ", parts);
    }
}

public sealed record PlaybackDiagnosticsSnapshot(
    string StationName,
    string StreamUrl,
    string TransportMode,
    int CachingMs,
    int PlayedAudioBuffers,
    int LostAudioBuffers,
    int DecodedAudio,
    int DemuxCorrupted,
    int DemuxDiscontinuity,
    double InputBitrateKbps,
    int MidStreamRebufferCount,
    int LibVlcAudioWarningCount,
    bool EqualizerEnabled,
    TimeSpan Elapsed);

public sealed class RadioPlayerService : IDisposable
{
    private const int MaxLibVlcWarningsLoggedPerSession = 20;

    private readonly LogService _log;
    private readonly DatabaseService _database;
    private readonly SettingsService _settings;
    private readonly string? _libVlcDirectory;
    private readonly SemaphoreSlim _opLock = new(1, 1);
    private readonly HttpClient _resolveHttp;
    private readonly AudioEqualizerEngine _eqEngine;
    private readonly LocalStreamProxyService _streamProxy;

    private LibVLC? _libVlc;
    private MediaPlayer? _mediaPlayer;
    private Media? _currentMedia;
    private CancellationTokenSource? _reconnectCts;
    private CancellationTokenSource? _connectWatchdogCts;
    private CancellationTokenSource? _icyPollerCts;
    private CancellationTokenSource? _activeOpCts;
    private readonly object _activeOpCtsLock = new();
    private readonly object _vlcCallbackLock = new();
    private readonly Queue<Action> _vlcCallbackQueue = new();
    private bool _vlcCallbackDrainScheduled;
    private int _elapsedMetadataTickCounter;
    private bool _icyPollerDeliveredMetadata;
    private System.Threading.Timer? _elapsedTimer;
    private DateTime _playbackStartedUtc;
    private DateTime _sessionRequestedUtc;
    private TimeSpan _accumulatedElapsed = TimeSpan.Zero;
    private int _reconnectAttempt;
    private long _playbackSessionId;
    private long _mediaAttemptId;
    private long _suppressUnexpectedStopForAttemptId;
    private int _dropHandlingActive;
    private HashSet<string> _triedStreamUrls = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _bridgedStreamUrls = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _hlsBridgeFailedUrls = new(StringComparer.OrdinalIgnoreCase);
    private bool _useBridgeForActiveUrl;
    private bool _useHlsBridgeForActiveUrl;
    private string _activeTransportMode = "Direct";
    private int _activeCachingMs = 2500;
    private int _activeStreamSlot;
    private string _pendingAudioDeviceId = string.Empty;
    private bool _pendingMonoOutput;
    private bool _lastAppliedVolumeNormalization;
    private bool _userStopped;
    private bool _userPausedLiveStream;
    private bool _hasReachedPlayingInSession;
    private bool _hasCompletedInitialBufferingInSession;
    private bool _hasAppliedPostPlayForSession;
    private bool _inMidStreamRebufferEpisode;
    private int _midStreamRebufferCount;
    private int _libVlcWarningsLoggedInSession;
    private int _libVlcAudioWarningCount;
    private DateTime _lastBufferingUiRaiseUtc = DateTime.MinValue;
    private int _lastBufferingUiPercent = -1;
    private bool _isLocalFile;
    private bool _disposed;

    public RadioStation? CurrentStation { get; private set; }
    public string? CurrentLocalFilePath { get; private set; }
    public string? ActiveResolvedStreamUrl { get; private set; }
    public int ActiveStreamSlot => Volatile.Read(ref _activeStreamSlot);
    public LiveAudioQualityInfo CurrentAudioQuality { get; private set; } = LiveAudioQualityInfo.Empty;
    public PlaybackStatus Status { get; private set; } = PlaybackStatus.Stopped;
    public string NowPlaying { get; private set; } = string.Empty;
    public string NowPlayingArtist { get; private set; } = string.Empty;
    public string NowPlayingTitle { get; private set; } = string.Empty;
    public ParsedNowPlaying CurrentTrackInfo { get; private set; } = ParsedNowPlaying.Empty;
    public bool IsMetadataUnavailable { get; private set; }
    public int Volume { get; private set; } = 70;
    public int AppliedLibVlcVolume => _mediaPlayer?.Volume ?? MapUiVolumeToLibVlcVolume(Volume, _settings.Current.VolumeBoost);
    public bool IsMuted { get; private set; }
    internal LocalStreamProxyService StreamProxy => _streamProxy;
    public TimeSpan Elapsed { get; private set; } = TimeSpan.Zero;
    public bool IsEngineReady => _libVlc is not null && _mediaPlayer is not null;
    public int MidStreamRebufferCount => Volatile.Read(ref _midStreamRebufferCount);
    public int LibVlcAudioWarningCount => Volatile.Read(ref _libVlcAudioWarningCount);

    public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;
    public event EventHandler<LiveAudioQualityInfo>? AudioQualityChanged;
    public event EventHandler<string>? NowPlayingChanged;
    public event EventHandler<ParsedNowPlaying>? NowPlayingInfoChanged;
    public event EventHandler<bool>? MetadataAvailabilityChanged;
    public event EventHandler<TimeSpan>? ElapsedChanged;
    public event EventHandler<int>? VolumeChanged;
    public event EventHandler<bool>? MuteChanged;

    public static string StreamUserAgent =>
        $"{LocalStreamProxyService.BrowserUserAgent} DareWorldRadio/{LicenseContentProvider.AppVersion}";

    public static string[] BuildLibVlcInitOptions() =>
    [
        "--no-video",
        "--verbose=1",
        "--network-caching=2500",
        "--live-caching=2500",
        "--http-reconnect",
        "--no-audio-time-stretch",
        "--aout=mmdevice",
        "--audio-resampler=speex_resampler",
        "--speex-resampler-quality=5",
        "--stereo-mode=1",
        "--audio-replay-gain-mode=none",
        "--no-volume-save",
        "--mmdevice-passthrough=0",
        $"--http-user-agent={StreamUserAgent}"
    ];

    /// <summary>
    /// Selects optimal caching without blindly inflating latency:
    /// - HLS (.m3u8) segmented playlists: 4000 ms
    /// - AAC / AAC+ / HE-AAC (bursty ADTS frames + SBR sample-rate doubling): 3000 ms
    /// - Standard MP3 / OGG / HTTP live streams: 2500 ms
    /// </summary>
    public static int GetRecommendedCachingMs(string streamUrl, string? codec = null)
    {
        if (IsHlsStreamUrl(streamUrl)) return 4000;
        var normCodec = codec?.Trim() ?? string.Empty;
        if (normCodec.Contains("FLAC", StringComparison.OrdinalIgnoreCase) ||
            streamUrl.Contains(".flac", StringComparison.OrdinalIgnoreCase))
        {
            return 3500;
        }
        if (normCodec.Contains("AAC", StringComparison.OrdinalIgnoreCase) ||
            normCodec.Contains("OPUS", StringComparison.OrdinalIgnoreCase) ||
            normCodec.Contains("WMA", StringComparison.OrdinalIgnoreCase) ||
            streamUrl.Contains(".aac", StringComparison.OrdinalIgnoreCase) ||
            streamUrl.Contains(".m4a", StringComparison.OrdinalIgnoreCase) ||
            streamUrl.Contains(".opus", StringComparison.OrdinalIgnoreCase) ||
            streamUrl.Contains(".wma", StringComparison.OrdinalIgnoreCase))
        {
            return 3000;
        }
        return 2500;
    }

    public PlaybackDiagnosticsSnapshot GetPlaybackDiagnostics()
    {
        int playedABuf = 0, lostABuf = 0, decAud = 0, demuxCorrupt = 0, demuxDisc = 0;
        double inKbps = 0;
        try
        {
            var media = _currentMedia;
            if (media is not null)
            {
                var st = media.Statistics;
                playedABuf = st.PlayedAudioBuffers;
                lostABuf = st.LostAudioBuffers;
                decAud = st.DecodedAudio;
                demuxCorrupt = st.DemuxCorrupted;
                demuxDisc = st.DemuxDiscontinuity;
                inKbps = Math.Round(st.InputBitrate * 8000.0, 1);
            }
        }
        catch { }

        return new PlaybackDiagnosticsSnapshot(
            StationName: CurrentStation?.Name ?? string.Empty,
            StreamUrl: ActiveResolvedStreamUrl ?? CurrentLocalFilePath ?? string.Empty,
            TransportMode: _activeTransportMode,
            CachingMs: _activeCachingMs,
            PlayedAudioBuffers: playedABuf,
            LostAudioBuffers: lostABuf,
            DecodedAudio: decAud,
            DemuxCorrupted: demuxCorrupt,
            DemuxDiscontinuity: demuxDisc,
            InputBitrateKbps: inKbps,
            MidStreamRebufferCount: Volatile.Read(ref _midStreamRebufferCount),
            LibVlcAudioWarningCount: Volatile.Read(ref _libVlcAudioWarningCount),
            EqualizerEnabled: _settings.Current.Equalizer.Enabled,
            Elapsed: Elapsed);
    }

    public const double PerceptualVolumeExponent = 1.45;
    public const int MaxClipSafeBoostedLibVlcVolume = 115;

    public RadioPlayerService(LogService log, DatabaseService database, SettingsService settings, string? libVlcDirectory = null)
    {
        _log = log;
        _database = database;
        _settings = settings;
        _libVlcDirectory = libVlcDirectory;
        _eqEngine = new AudioEqualizerEngine(log);
        _streamProxy = new LocalStreamProxyService(log);
        _streamProxy.IcyMetadataReceived += OnBridgeIcyMetadataReceived;
        var startupVol = settings.Current.RestoreLastVolumeOnStartup
            ? settings.Current.LastVolume
            : settings.Current.DefaultVolume;
        Volume = Math.Clamp(startupVol, 0, 100);

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(5)
        };
        _resolveHttp = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(6)
        };
        _resolveHttp.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", StreamUserAgent);
        _lastAppliedVolumeNormalization = settings.Current.VolumeNormalizationEnabled;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (IsEngineReady) return;

        await _opLock.WaitAsync(ct);
        try
        {
            if (IsEngineReady) return;

            await Task.Run(() =>
            {
                if (!string.IsNullOrWhiteSpace(_libVlcDirectory) && System.IO.Directory.Exists(_libVlcDirectory))
                {
                    Core.Initialize(_libVlcDirectory);
                }
                else
                {
                    Core.Initialize();
                }

                _libVlc = new LibVLC(BuildLibVlcInitOptions());
                _libVlc.Log += OnLibVlcLog;
                _eqEngine.ResetAppliedState();
                // Do not write Volume/Mute eagerly before Play() — StartMediaInternalAsync / PlayLocalFileAsync
                // apply calibrated volume & mute right when playback begins without prematurely poking WASAPI.
                _mediaPlayer = new MediaPlayer(_libVlc);
                if (!string.IsNullOrEmpty(_pendingAudioDeviceId))
                {
                    try { _mediaPlayer.SetOutputDevice(_pendingAudioDeviceId); } catch { }
                }
                if (_pendingMonoOutput)
                {
                    try { _mediaPlayer.SetChannel(AudioOutputChannel.Left); } catch { }
                }
                if (AudioEqualizerEngine.RequiresPostPlayApply(_settings.Current.Equalizer))
                {
                    _eqEngine.ApplyLive(_mediaPlayer, _settings.Current.Equalizer);
                }

                _mediaPlayer.Opening += OnMediaOpening;
                _mediaPlayer.Buffering += OnMediaBuffering;
                _mediaPlayer.Playing += OnMediaPlaying;
                _mediaPlayer.Paused += OnMediaPaused;
                _mediaPlayer.Stopped += OnMediaStopped;
                _mediaPlayer.EndReached += OnMediaEndReached;
                _mediaPlayer.EncounteredError += OnMediaEncounteredError;

                _elapsedTimer = new System.Threading.Timer(OnElapsedTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
                _log.Info($"LibVLC initialized successfully (version {_libVlc.Version}, aout=mmdevice, resampler=speex_q5).");
            }, ct);
        }
        catch (Exception ex)
        {
            _log.Error("Failed to initialize LibVLC engine.", ex);
            throw;
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task PlayStationAsync(RadioStation station, CancellationToken ct = default)
    {
        if (_disposed) return;

        var primaryUrl = GetBestInitialUrl(station);
        if (!RadioBrowserApiService.IsValidStreamUrl(primaryUrl))
        {
            RaiseState(PlaybackStatus.Error, station, "Err_InvalidStreamUrl", primaryUrl);
            return;
        }

        if (!IsNetworkAvailableSafe(primaryUrl))
        {
            CurrentStation = station;
            RaiseState(PlaybackStatus.Error, station, "Err_NoInternet");
            return;
        }

        try
        {
            await InitializeAsync(ct);
        }
        catch (Exception ex)
        {
            _log.Error($"Audio engine failed to initialize for '{station.Name}'.", ex);
            CurrentStation = station;
            RaiseState(PlaybackStatus.Error, station, "Err_AudioEngineInit");
            return;
        }

        CancelPendingReconnect();
        CancelConnectWatchdog();
        CancelIcyMetadataPoller();
        SetMetadataUnavailable(false);
        var opCts = ReplaceActiveOperationCts(ct);
        var opCt = opCts.Token;

        try
        {
            await _opLock.WaitAsync(opCt);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        try
        {
            LogSessionSummaryIfActive("switch");
            var sessionId = Interlocked.Increment(ref _playbackSessionId);
            _streamProxy.CancelSessionsExcept(sessionId);
            _userStopped = false;
            _userPausedLiveStream = false;
            ResetSessionDiagnostics();
            _useBridgeForActiveUrl = false;
            _useHlsBridgeForActiveUrl = false;
            _isLocalFile = false;
            Interlocked.Exchange(ref _activeStreamSlot, 0);
            UpdateAudioQuality(LiveAudioQualityInfo.Empty with { Status = PlaybackStatus.Connecting });
            CurrentLocalFilePath = null;
            _reconnectAttempt = 0;
            _triedStreamUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { primaryUrl };
            _bridgedStreamUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _hlsBridgeFailedUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CurrentStation = station;
            ActiveResolvedStreamUrl = primaryUrl;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetParsedNowPlaying(ParsedNowPlaying.Empty);

            RaiseState(PlaybackStatus.Connecting, station, "Status_Connecting");

            var playableUrl = SanitizeStreamUrl(await ResolvePlayableStreamUrlAsync(primaryUrl, opCt));
            if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped || _disposed || opCt.IsCancellationRequested)
                return;

            ActiveResolvedStreamUrl = playableUrl;
            if (!string.Equals(playableUrl, primaryUrl, StringComparison.OrdinalIgnoreCase))
            {
                _triedStreamUrls.Add(playableUrl);
                _log.Info($"Resolved stream URL for '{station.Name}': {primaryUrl} -> {playableUrl}");
            }

            var mediaUrlToPlay = PrepareMediaTargetUrl(playableUrl, sessionId);
            await StartMediaInternalAsync(mediaUrlToPlay, opCt, station.Codec);
            StartConnectWatchdog(sessionId, station);
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer action
        }
        catch (Exception ex)
        {
            _log.Error($"Error starting playback for station '{station.Name}'.", ex);
            RaiseState(PlaybackStatus.Error, station, "Err_StreamUnavailable");
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task PlayLocalFileAsync(string filePath, string displayTitle, CancellationToken ct = default)
    {
        if (_disposed) return;

        if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
        {
            RaiseState(PlaybackStatus.Error, null, "Rec_Err_FileNotFound", filePath);
            return;
        }

        try
        {
            await InitializeAsync(ct);
        }
        catch (Exception ex)
        {
            _log.Error($"Audio engine failed to initialize for local file '{filePath}'.", ex);
            RaiseState(PlaybackStatus.Error, null, "Err_AudioEngineInit");
            return;
        }

        CancelPendingReconnect();
        CancelConnectWatchdog();
        CancelIcyMetadataPoller();
        SetMetadataUnavailable(false);
        CancelActiveOperationCts();

        await _opLock.WaitAsync(ct);
        try
        {
            LogSessionSummaryIfActive("local_file");
            Interlocked.Increment(ref _playbackSessionId);
            _streamProxy.CancelAllSessions();
            _userStopped = false;
            _userPausedLiveStream = false;
            ResetSessionDiagnostics();
            _useBridgeForActiveUrl = false;
            _activeTransportMode = "LocalFile";
            _activeCachingMs = 1000;
            _isLocalFile = true;
            CurrentLocalFilePath = filePath;
            ActiveResolvedStreamUrl = null;
            _reconnectAttempt = 0;
            _triedStreamUrls.Clear();

            var ext = System.IO.Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant();
            var localStation = new RadioStation
            {
                StationUuid = "recording-" + filePath,
                Name = displayTitle,
                Url = filePath,
                UrlResolved = filePath,
                Codec = string.IsNullOrWhiteSpace(ext) ? "MP3" : ext,
                Country = string.Empty,
                City = string.Empty
            };

            CurrentStation = localStation;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetNowPlaying(string.Empty);

            RaiseState(PlaybackStatus.Connecting, localStation, "Status_Connecting");

            await Task.Run(() =>
            {
                if (_libVlc is null || _mediaPlayer is null) return;
                StopMediaPlayerSafe();
                DisposeCurrentMedia();

                var media = new Media(_libVlc, filePath, FromType.FromPath);
                _lastAppliedVolumeNormalization = _settings.Current.VolumeNormalizationEnabled;
                _eqEngine.ConfigureMediaOptions(media, _settings.Current.Equalizer, _lastAppliedVolumeNormalization);
                media.MetaChanged += OnMediaMetaChanged;
                _currentMedia = media;

                _mediaPlayer.Volume = GetEffectiveLibVlcVolume();
                _mediaPlayer.Mute = IsMuted;
                _eqEngine.ApplyLive(_mediaPlayer, _settings.Current.Equalizer);

                if (!_mediaPlayer.Play(media))
                {
                    throw new InvalidOperationException($"LibVLC could not play local recording: {filePath}");
                }
            }, ct);
        }
        catch (Exception ex)
        {
            _log.Error($"Error playing local recording '{filePath}'.", ex);
            RaiseState(PlaybackStatus.Error, CurrentStation, "Rec_Err_PlaybackFailed");
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task PauseOrResumeAsync(CancellationToken ct = default)
    {
        if (_disposed) return;
        if (CurrentStation is null) return;

        if (Status == PlaybackStatus.Playing)
        {
            await _opLock.WaitAsync(ct);
            try
            {
                if (_mediaPlayer is not null && Status == PlaybackStatus.Playing)
                {
                    _accumulatedElapsed += DateTime.UtcNow - _playbackStartedUtc;
                    if (_isLocalFile)
                    {
                        _userPausedLiveStream = false;
                        await Task.Run(() => _mediaPlayer.SetPause(true), ct);
                        _log.Info($"Paused local recording '{CurrentStation.Name}'.");
                    }
                    else
                    {
                        // Live internet radio streams must NEVER be frozen with SetPause(true):
                        // holding an HTTP/ICY socket open while paused causes remote servers to drop the client
                        // and triggers stale-buffer stuttering on resume. Stop cleanly and reconnect live on resume.
                        LogSessionSummaryIfActive("pause_live");
                        _userPausedLiveStream = true;
                        Interlocked.Increment(ref _playbackSessionId);
                        CancelConnectWatchdog();
                        CancelIcyMetadataPoller();
                        _streamProxy.CancelAllSessions();
                        await Task.Run(StopMediaPlayerSafe, ct);
                        DisposeCurrentMedia();
                        _log.Info($"Paused live radio stream '{CurrentStation.Name}' (clean disconnect; will reconnect live on resume).");
                    }
                    RaiseState(PlaybackStatus.Paused, CurrentStation, "Status_Paused");
                }
            }
            finally
            {
                _opLock.Release();
            }
        }
        else if (Status == PlaybackStatus.Paused)
        {
            if (!_isLocalFile && (_userPausedLiveStream || _mediaPlayer?.State != VLCState.Paused))
            {
                var station = CurrentStation;
                var savedElapsed = _accumulatedElapsed;
                await PlayStationAsync(station, ct);
                _accumulatedElapsed = savedElapsed;
                return;
            }

            var needsReconnect = false;
            await _opLock.WaitAsync(ct);
            try
            {
                if (_mediaPlayer is not null && _mediaPlayer.State == VLCState.Paused)
                {
                    await Task.Run(() =>
                    {
                        _mediaPlayer.SetPause(false);
                        ApplyVolumeAndMuteToPlayer();
                    }, ct);
                    _playbackStartedUtc = DateTime.UtcNow;
                    RaiseState(PlaybackStatus.Playing, CurrentStation, "Status_Playing");
                }
                else
                {
                    needsReconnect = true;
                }
            }
            finally
            {
                _opLock.Release();
            }

            if (needsReconnect)
            {
                if (_isLocalFile && !string.IsNullOrWhiteSpace(CurrentLocalFilePath))
                {
                    await PlayLocalFileAsync(CurrentLocalFilePath, CurrentStation.Name, ct);
                }
                else
                {
                    await PlayStationAsync(CurrentStation, ct);
                }
            }
        }
        else if (Status is PlaybackStatus.Connecting or PlaybackStatus.Buffering or PlaybackStatus.Reconnecting)
        {
            await StopAsync(ct);
        }
        else
        {
            if (_isLocalFile && !string.IsNullOrWhiteSpace(CurrentLocalFilePath))
            {
                await PlayLocalFileAsync(CurrentLocalFilePath, CurrentStation.Name, ct);
            }
            else
            {
                await PlayStationAsync(CurrentStation, ct);
            }
        }
    }

    public async Task StopAsync(CancellationToken ct = default, bool forceFade = false)
    {
        if (_disposed) return;
        CancelPendingReconnect();
        CancelConnectWatchdog();
        CancelIcyMetadataPoller();
        SetMetadataUnavailable(false);
        CancelActiveOperationCts();

        await _opLock.WaitAsync(ct);
        try
        {
            LogSessionSummaryIfActive("stop");
            Interlocked.Increment(ref _playbackSessionId);
            _streamProxy.CancelAllSessions();
            _userStopped = true;
            _userPausedLiveStream = false;
            ResetSessionDiagnostics();
            _useBridgeForActiveUrl = false;
            _useHlsBridgeForActiveUrl = false;
            _isLocalFile = false;
            Interlocked.Exchange(ref _activeStreamSlot, 0);
            UpdateAudioQuality(LiveAudioQualityInfo.Empty);
            CurrentLocalFilePath = null;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetNowPlaying(string.Empty);

            if (_mediaPlayer is not null)
            {
                if ((_settings.Current.FadeOnPlayStopEnabled || forceFade) && !IsMuted)
                {
                    await FadeVolumeAsync(_mediaPlayer, _mediaPlayer.Volume, 0, steps: forceFade ? 10 : 6, stepDelayMs: 35, ct);
                }
                await Task.Run(StopMediaPlayerSafe, ct);
                try { _mediaPlayer.Volume = GetEffectiveLibVlcVolume(); } catch { }
            }

            DisposeCurrentMedia();
            RaiseState(PlaybackStatus.Stopped, CurrentStation, "Status_Stopped");
        }
        finally
        {
            _opLock.Release();
        }
    }

    /// <summary>
    /// Converts the UI volume slider (0..100) + optional VolumeBoostLevel into the exact LibVLC
    /// MediaPlayer.Volume integer so real Windows WASAPI output follows a natural, clip-free
    /// perceptual curve instead of LibVLC mmdevice's steep cubic (v/100)^3 attenuation.
    ///
    /// Why this is required in LibVLC 3.x (--aout=mmdevice):
    /// LibVLC's mmdevice module cubes the normalized volume before calling WASAPI
    /// ISimpleAudioVolume::SetMasterVolume (gain = (vlcVol / 100)^3). Passing raw UI 50% produces
    /// only 0.125 amplitude (-18.1 dB) and raw UI 70% produces only 0.343 amplitude (-9.3 dB).
    /// Compensating with target linear gain = (ui / 100)^1.45 produces:
    ///   - UI 0   -> LibVLC 0   (0.000, silent)
    ///   - UI 30  -> LibVLC 56  (0.176, -15.1 dB — cleanly quiet)
    ///   - UI 50  -> LibVLC 72  (0.373, -8.6 dB  — comfortable medium)
    ///   - UI 70  -> LibVLC 84  (0.593, -4.5 dB  — normal, full, clear volume)
    ///   - UI 100 -> LibVLC 100 (1.000,  0.0 dB  — exact unity gain, zero digital clipping)
    /// Optional VolumeBoost applies gentle dB gain capped at LibVLC 115 (+3.6 dB) to prevent clipping/crackling.
    /// </summary>
    public static int MapUiVolumeToLibVlcVolume(int uiVolume, VolumeBoostLevel boost = VolumeBoostLevel.Off)
    {
        var clamped = Math.Clamp(uiVolume, 0, 100);
        if (clamped == 0) return 0;

        // Desired perceptual WASAPI linear amplitude (0..1 at unity)
        var targetLinearGain = Math.Pow(clamped / 100.0, PerceptualVolumeExponent);

        // Gentle, clip-safe amplitude multiplier when user explicitly enables Volume Boost
        var boostMultiplier = boost switch
        {
            VolumeBoostLevel.Low => 1.15,    // ~+1.2 dB
            VolumeBoostLevel.Medium => 1.32, // ~+2.4 dB
            VolumeBoostLevel.High => 1.50,   // ~+3.5 dB (safe ceiling; avoids +10.6 dB crackling at VLC 150)
            _ => 1.0
        };

        var boostedGain = targetLinearGain * boostMultiplier;
        // Invert LibVLC mmdevice's cubic curve: vlcNormalized = cbrt(boostedGain)
        var vlcVol = (int)Math.Round(100.0 * Math.Cbrt(boostedGain), MidpointRounding.AwayFromZero);
        var maxAllowed = boost == VolumeBoostLevel.Off ? 100 : MaxClipSafeBoostedLibVlcVolume;
        return Math.Clamp(vlcVol, 1, maxAllowed);
    }

    /// <summary>
    /// Computes the actual linear WASAPI amplitude gain produced by LibVLC 3.x mmdevice for a given LibVLC volume value.
    /// </summary>
    public static double EstimateLibVlcLinearGain(int libVlcVolume)
    {
        if (libVlcVolume <= 0) return 0.0;
        var norm = libVlcVolume / 100.0;
        return norm * norm * norm;
    }

    public static int ComputeEffectiveBoostedVolume(int baseVolume, VolumeBoostLevel boost) =>
        MapUiVolumeToLibVlcVolume(baseVolume, boost);

    private int GetEffectiveLibVlcVolume() =>
        MapUiVolumeToLibVlcVolume(Volume, _settings.Current.VolumeBoost);

    public static IReadOnlyList<int> ComputeFadeSteps(int fromVolume, int toVolume, int steps)
    {
        if (steps <= 1) return [Math.Clamp(toVolume, 0, MaxClipSafeBoostedLibVlcVolume)];
        var result = new int[steps];
        for (var i = 1; i <= steps; i++)
        {
            var ratio = (double)i / steps;
            result[i - 1] = Math.Clamp((int)Math.Round(fromVolume + (toVolume - fromVolume) * ratio), 0, MaxClipSafeBoostedLibVlcVolume);
        }
        return result;
    }

    private static async Task FadeVolumeAsync(MediaPlayer player, int fromVolume, int toVolume, int steps, int stepDelayMs, CancellationToken ct)
    {
        try
        {
            foreach (var v in ComputeFadeSteps(fromVolume, toVolume, steps))
            {
                if (ct.IsCancellationRequested) break;
                player.Volume = v;
                await Task.Delay(stepDelayMs, ct);
            }
        }
        catch { }
    }

    public sealed record AudioOutputDeviceInfo(string DeviceId, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    public IReadOnlyList<AudioOutputDeviceInfo> GetAvailableAudioOutputDevices()
    {
        var devices = new List<AudioOutputDeviceInfo>
        {
            new(string.Empty, "Default")
        };
        try
        {
            using var enumerator = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            foreach (var dev in enumerator.EnumerateAudioEndPoints(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active))
            {
                if (!string.IsNullOrWhiteSpace(dev.ID))
                    devices.Add(new AudioOutputDeviceInfo(dev.ID, dev.FriendlyName));
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Failed to enumerate Windows audio output devices.", ex);
        }
        return devices;
    }

    public void SetAudioOutputDevice(string? deviceId)
    {
        var id = deviceId?.Trim() ?? string.Empty;
        _pendingAudioDeviceId = id;
        if (_mediaPlayer is null) return;
        try
        {
            if (string.IsNullOrEmpty(id))
            {
                _mediaPlayer.SetOutputDevice(string.Empty);
            }
            else
            {
                _mediaPlayer.SetOutputDevice(id);
            }
            _log.Info($"Audio output device set to: {(string.IsNullOrEmpty(id) ? "Default" : id)}");
        }
        catch (Exception ex)
        {
            _log.Warn($"Failed to switch LibVLC audio output device to '{id}'.", ex);
        }
    }

    public void ApplyMonoOutput(bool enabled)
    {
        _pendingMonoOutput = enabled;
        if (_mediaPlayer is null) return;
        try
        {
            // LibVLC: --stereo-mode=5 (Mono) vs 1 (Stereo) via SetChannel (AudioOutputChannel: 1=Stereo, 3/5=Mono/Left)
            _mediaPlayer.SetChannel(enabled ? AudioOutputChannel.Left : AudioOutputChannel.Stereo);
        }
        catch (Exception ex)
        {
            _log.Warn("Failed to apply mono output mode.", ex);
        }
    }

    public void ApplyVolumeBoost(VolumeBoostLevel boost)
    {
        if (_mediaPlayer is null) return;
        try
        {
            _mediaPlayer.Volume = ComputeEffectiveBoostedVolume(Volume, boost);
        }
        catch (Exception ex)
        {
            _log.Warn("Failed to apply volume boost.", ex);
        }
    }

    public void SetVolume(int volume)
    {
        var clamped = Math.Clamp(volume, 0, 100);
        Volume = clamped;
        if (_settings.Current.PerStationVolumeEnabled && CurrentStation is not null && !string.IsNullOrWhiteSpace(CurrentStation.StationUuid))
        {
            _settings.Current.StationVolumes[CurrentStation.StationUuid] = clamped;
        }
        if (_mediaPlayer is not null)
        {
            try
            {
                _mediaPlayer.Volume = ComputeEffectiveBoostedVolume(clamped, _settings.Current.VolumeBoost);
                if (clamped > 0 && IsMuted)
                {
                    IsMuted = false;
                    _mediaPlayer.Mute = false;
                    MuteChanged?.Invoke(this, false);
                }
            }
            catch (Exception ex)
            {
                _log.Warn("Failed to set LibVLC volume.", ex);
            }
        }
        VolumeChanged?.Invoke(this, clamped);
    }

    public void AdjustVolume(int delta) => SetVolume(Volume + delta);

    public void ToggleMute()
    {
        IsMuted = !IsMuted;
        if (_mediaPlayer is not null)
        {
            try { _mediaPlayer.Mute = IsMuted; }
            catch (Exception ex) { _log.Warn("Failed to toggle LibVLC mute.", ex); }
        }
        MuteChanged?.Invoke(this, IsMuted);
    }

    /// <summary>
    /// Resolves HTTP redirects and M3U/PLS/ASX/XSPF playlists to a direct playable stream URL.
    /// Falls back safely to the original URL if the server uses non-standard ICY responses or non-HTTP schemes.
    /// </summary>
    public async Task<string> ResolvePlayableStreamUrlAsync(string streamUrl, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(streamUrl)) return streamUrl;
        var trimmed = streamUrl.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)) return trimmed;
        if (uri.Scheme is not ("http" or "https")) return trimmed;

        // Dynamic official broadcaster web players that issue short-lived signed HLS tokens (e.g. MRT Play — Makedonsko Radio Sat)
        if (IsMrtPlayLiveUrl(uri))
        {
            return await ResolveMrtPlayLiveStreamUrlAsync(trimmed, ct);
        }

        // HLS (.m3u8) is played natively by LibVLC — do not strip its manifest
        if (uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var looksLikePlaylist =
            uri.AbsolutePath.EndsWith(".pls", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath.EndsWith(".asx", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath.EndsWith(".xspf", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath.EndsWith(".ram", StringComparison.OrdinalIgnoreCase);

        if (!looksLikePlaylist)
        {
            // Fast path: let LibVLC connect directly to standard audio streams unless it's a known playlist extension
            return trimmed;
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
            using var resp = await LocalStreamProxyService.GetWithCrossProtocolRedirectsAsync(
                _resolveHttp, trimmed, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            if (!resp.IsSuccessStatusCode) return trimmed;

            var contentType = resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? string.Empty;
            var finalUrl = resp.RequestMessage?.RequestUri?.ToString() ?? trimmed;

            if (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) &&
                !contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) &&
                !contentType.Contains("scpls", StringComparison.OrdinalIgnoreCase))
            {
                return finalUrl;
            }

            // Read at most 32 KB of playlist text to avoid hanging on infinite audio streams
            await using var stream = await resp.Content.ReadAsStreamAsync(timeoutCts.Token);
            var buffer = new byte[32768];
            var totalRead = 0;
            while (totalRead < buffer.Length)
            {
                var n = await stream.ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), timeoutCts.Token);
                if (n <= 0) break;
                totalRead += n;
            }

            var body = System.Text.Encoding.UTF8.GetString(buffer, 0, totalRead);
            var extracted = RadioBrowserApiService.ExtractFirstStreamFromPlaylist(body);
            if (!string.IsNullOrWhiteSpace(extracted) && RadioBrowserApiService.IsValidStreamUrl(extracted))
            {
                return extracted;
            }

            return finalUrl;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _log.Warn($"Playlist URL resolution fell back to original URL for '{trimmed}': {ex.Message}");
            return trimmed;
        }
    }

    public static bool IsMrtPlayLiveUrl(Uri uri) =>
        uri.Host.Equals("play.mrt.com.mk", StringComparison.OrdinalIgnoreCase) &&
        uri.AbsolutePath.StartsWith("/live/", StringComparison.OrdinalIgnoreCase);

    public static string? ExtractMrtPlayHlsUrl(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            @"https?:\\?/\\?/[^\s""'<>]+?\.m3u8(?:\?[^\s""'<>]+)?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        var url = match.Value.Replace(@"\/", "/").Replace("&amp;", "&").Trim();
        return RadioBrowserApiService.IsValidStreamUrl(url) ? url : null;
    }

    private async Task<string> ResolveMrtPlayLiveStreamUrlAsync(string pageUrl, CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(6));
            using var resp = await LocalStreamProxyService.GetWithCrossProtocolRedirectsAsync(
                _resolveHttp, pageUrl, HttpCompletionOption.ResponseContentRead, timeoutCts.Token);
            if (!resp.IsSuccessStatusCode) return pageUrl;

            var html = await resp.Content.ReadAsStringAsync(timeoutCts.Token);
            var hlsUrl = ExtractMrtPlayHlsUrl(html);
            if (!string.IsNullOrWhiteSpace(hlsUrl))
            {
                return hlsUrl;
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _log.Warn($"Dynamic MRT Play stream resolution failed for '{pageUrl}': {ex.Message}");
        }
        return pageUrl;
    }

    /// <summary>
    /// Cleans up common catalog URL defects at playback time:
    /// - Unescapes accidental literal "\u0026" or "&amp;" query separators
    /// - Strips disruptive StreamTheWorld "burst-time=" parameters that cause 15s initial TCP bursts
    ///   followed by abrupt rate throttling in LibVLC 3.0.x
    /// </summary>
    public static string SanitizeStreamUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return url;
        var clean = url.Trim()
            .Replace(@"\u0026", "&", StringComparison.OrdinalIgnoreCase)
            .Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase);

        if (clean.Contains("burst-time=", StringComparison.OrdinalIgnoreCase))
        {
            clean = System.Text.RegularExpressions.Regex.Replace(
                clean,
                @"([?&])burst-time=\d+&?",
                m => m.Groups[1].Value == "?" ? "?" : "",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            clean = clean.TrimEnd('?', '&');
        }
        return clean;
    }

    private string PrepareMediaTargetUrl(string playableUrl, long sessionId)
    {
        if (IsHlsStreamUrl(playableUrl) &&
            !_streamProxy.IsBridgeUrl(playableUrl) &&
            !_hlsBridgeFailedUrls.Contains(playableUrl))
        {
            _useHlsBridgeForActiveUrl = true;
            return _streamProxy.CreateHlsBridgeUrl(playableUrl, sessionId);
        }
        _useHlsBridgeForActiveUrl = false;
        return playableUrl;
    }

    private static string GetBestInitialUrl(RadioStation station)
    {
        if (RadioBrowserApiService.IsValidStreamUrl(station.UrlResolved))
            return SanitizeStreamUrl(station.UrlResolved);
        if (RadioBrowserApiService.IsValidStreamUrl(station.Url))
            return SanitizeStreamUrl(station.Url);
        return SanitizeStreamUrl(station.EffectiveStreamUrl ?? string.Empty);
    }

    private static bool IsNetworkAvailableSafe(string url)
    {
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsLoopback)
                return true;
            return NetworkInterface.GetIsNetworkAvailable();
        }
        catch
        {
            return true;
        }
    }

    public static bool IsNetworkCurrentlyAvailable() => IsNetworkAvailableSafe(string.Empty);

    private void StopMediaPlayerSafe()
    {
        if (_mediaPlayer is null) return;
        try
        {
            Interlocked.Exchange(ref _suppressUnexpectedStopForAttemptId, Volatile.Read(ref _mediaAttemptId));
            var state = _mediaPlayer.State;
            if (state is VLCState.Playing or VLCState.Paused or VLCState.Buffering or VLCState.Opening)
            {
                _mediaPlayer.Stop();
            }
        }
        catch { }
    }

    private static bool IsHlsStreamUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);

    private async Task StartMediaInternalAsync(string streamUrl, CancellationToken ct, string? codecHint = null)
    {
        if (_libVlc is null || _mediaPlayer is null) return;

        await Task.Run(() =>
        {
            StopMediaPlayerSafe();
            DisposeCurrentMedia();
            Interlocked.Increment(ref _mediaAttemptId);

            var isHls = IsHlsStreamUrl(streamUrl);
            var isHlsBridge = _streamProxy.IsHlsBridgeUrl(streamUrl);
            var isBridge = _streamProxy.IsBridgeUrl(streamUrl);
            var effectiveCodec = codecHint ?? CurrentStation?.Codec ?? string.Empty;
            var isAacLike = isHlsBridge ||
                            effectiveCodec.Contains("AAC", StringComparison.OrdinalIgnoreCase) ||
                            streamUrl.Contains(".aac", StringComparison.OrdinalIgnoreCase) ||
                            streamUrl.Contains(".m4a", StringComparison.OrdinalIgnoreCase);
            var cachingMs = isHlsBridge
                ? 3000
                : GetRecommendedCachingMs(streamUrl, effectiveCodec);
            _activeTransportMode = isHlsBridge ? "HlsBridge" : (isBridge ? "LocalBridge" : (isHls ? "HLS" : "Direct"));
            _activeCachingMs = cachingMs;
            _hasCompletedInitialBufferingInSession = false;
            _hasAppliedPostPlayForSession = false;
            _inMidStreamRebufferEpisode = false;
            _lastBufferingUiRaiseUtc = DateTime.MinValue;
            _lastBufferingUiPercent = -1;

            var media = new Media(_libVlc, streamUrl, FromType.FromLocation);
            media.AddOption($":network-caching={cachingMs}");
            media.AddOption($":live-caching={cachingMs}");
            media.AddOption(":http-reconnect");
            media.AddOption($":http-user-agent={StreamUserAgent}");
            media.AddOption(":http-forward-cookies");
            if (isAacLike)
            {
                // Prefer FFmpeg avcodec over legacy faad for HE-AAC/AAC+ SBR & HLS ADTS streams
                // to avoid mid-stream sample-rate renegotiation dropouts in WASAPI.
                media.AddOption(":codec=avcodec,any");
            }
            if (isHls)
            {
                media.AddOption(":adaptive-logic=highest");
            }
            _lastAppliedVolumeNormalization = _settings.Current.VolumeNormalizationEnabled;
            _eqEngine.ConfigureMediaOptions(media, _settings.Current.Equalizer, _lastAppliedVolumeNormalization);
            media.MetaChanged += OnMediaMetaChanged;
            _currentMedia = media;

            _mediaPlayer.Volume = GetEffectiveLibVlcVolume();
            _mediaPlayer.Mute = IsMuted;
            // ApplyLive is a no-op when EQ was already configured via ConfigureMediaOptions or disabled with Balance=0
            _eqEngine.ApplyLive(_mediaPlayer, _settings.Current.Equalizer);

            _log.Info($"Starting stream: station='{CurrentStation?.Name}', mode={_activeTransportMode}, slot={ActiveStreamSlot}, codec='{effectiveCodec}', caching={cachingMs}ms, eq={_settings.Current.Equalizer.Enabled}, normVol={_lastAppliedVolumeNormalization}, uiVol={Volume}%, vlcVol={GetEffectiveLibVlcVolume()}, url='{streamUrl}'");

            if (!_mediaPlayer.Play(media))
            {
                throw new InvalidOperationException($"LibVLC could not start stream: {streamUrl}");
            }
        }, ct);
    }

    private void StartConnectWatchdog(long sessionId, RadioStation station)
    {
        CancelConnectWatchdog();
        var cts = new CancellationTokenSource();
        _connectWatchdogCts = cts;
        var token = cts.Token;

        var timeoutSeconds = Math.Clamp(_settings.Current.StreamConnectTimeoutSeconds, 5, 30);
        var connectTimeout = TimeSpan.FromSeconds(timeoutSeconds);

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(connectTimeout, token);
                if (token.IsCancellationRequested || _disposed || _userStopped) return;
                if (Volatile.Read(ref _playbackSessionId) != sessionId) return;
                if (Status is PlaybackStatus.Connecting or PlaybackStatus.Buffering)
                {
                    _log.Warn($"Connection timeout ({connectTimeout.TotalSeconds:0}s) while opening '{station.Name}'.");
                    await HandleStreamDropAsync(sessionId, timedOut: true);
                }
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private void CancelConnectWatchdog()
    {
        try
        {
            _connectWatchdogCts?.Cancel();
            _connectWatchdogCts?.Dispose();
        }
        catch { }
        _connectWatchdogCts = null;
    }

    /// <summary>
    /// Serializes work off LibVLC's native libvlc_event_manager callback thread in strict FIFO order.
    /// Calling LibVLC native APIs (Volume, Mute, Meta, Tracks, Statistics, SubItems) or external UI/WASAPI
    /// listeners synchronously inside LibVLC callbacks can deadlock LibVLC/WASAPI/NVDA audio sessions.
    /// </summary>
    private void EnqueueLibVlcCallbackWork(Action work)
    {
        if (_disposed) return;
        var shouldSchedule = false;
        lock (_vlcCallbackLock)
        {
            if (_disposed) return;
            _vlcCallbackQueue.Enqueue(work);
            if (!_vlcCallbackDrainScheduled)
            {
                _vlcCallbackDrainScheduled = true;
                shouldSchedule = true;
            }
        }

        if (shouldSchedule)
        {
            ThreadPool.UnsafeQueueUserWorkItem(static state => ((RadioPlayerService)state!).DrainLibVlcCallbackQueue(), this);
        }
    }

    private void DrainLibVlcCallbackQueue()
    {
        while (true)
        {
            Action? next;
            lock (_vlcCallbackLock)
            {
                if (_disposed || _vlcCallbackQueue.Count == 0)
                {
                    _vlcCallbackQueue.Clear();
                    _vlcCallbackDrainScheduled = false;
                    return;
                }
                next = _vlcCallbackQueue.Dequeue();
            }

            try
            {
                next();
            }
            catch (Exception ex)
            {
                _log.Warn($"Error in deferred LibVLC playback event handler: {ex.Message}");
            }
        }
    }

    private void OnMediaOpening(object? sender, EventArgs e)
    {
        if (_disposed || _userStopped || _userPausedLiveStream) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);
        EnqueueLibVlcCallbackWork(() =>
        {
            if (_disposed || _userStopped || _userPausedLiveStream || Volatile.Read(ref _playbackSessionId) != sessionId) return;
            RaiseState(PlaybackStatus.Connecting, CurrentStation, "Status_Connecting");
        });
    }

    private void OnMediaBuffering(object? sender, MediaPlayerBufferingEventArgs e)
    {
        if (_disposed || _userStopped || _userPausedLiveStream) return;

        var pct = (int)Math.Clamp(e.Cache, 0f, 100f);
        var sessionId = Volatile.Read(ref _playbackSessionId);
        EnqueueLibVlcCallbackWork(() =>
        {
            if (_disposed || _userStopped || _userPausedLiveStream || Volatile.Read(ref _playbackSessionId) != sessionId) return;

            if (pct >= 100)
            {
                if (!_hasCompletedInitialBufferingInSession)
                {
                    _hasCompletedInitialBufferingInSession = true;
                    var startupMs = _sessionRequestedUtc == DateTime.MinValue
                        ? 0
                        : (int)(DateTime.UtcNow - _sessionRequestedUtc).TotalMilliseconds;
                    _log.Info($"Playback buffer ready for '{CurrentStation?.Name}' ({_activeTransportMode}, {startupMs} ms).");
                }
                else if (_inMidStreamRebufferEpisode)
                {
                    _inMidStreamRebufferEpisode = false;
                    _log.Info($"Playback recovered from mid-stream rebuffer for '{CurrentStation?.Name}'.");
                }
                return;
            }

            if (_hasCompletedInitialBufferingInSession)
            {
                // Genuine mid-stream underrun / rebuffer after playback was already established
                if (!_inMidStreamRebufferEpisode)
                {
                    _inMidStreamRebufferEpisode = true;
                    var count = Interlocked.Increment(ref _midStreamRebufferCount);
                    var diag = GetPlaybackDiagnostics();
                    _log.Warn($"Mid-stream rebuffer #{count} on '{diag.StationName}' ({diag.TransportMode}, cache={pct}%, playedABuf={diag.PlayedAudioBuffers}, lostABuf={diag.LostAudioBuffers}, inKbps={diag.InputBitrateKbps:0.0}, demuxDisc={diag.DemuxDiscontinuity}).");
                }
                return;
            }

            // Initial buffering: throttle UI updates so LibVLC's 50-120 rapid buffering callbacks never flood the WPF UI thread or SMTC
            if (Status != PlaybackStatus.Playing)
            {
                var now = DateTime.UtcNow;
                if (_lastBufferingUiPercent < 0 ||
                    Math.Abs(pct - _lastBufferingUiPercent) >= 15 ||
                    (now - _lastBufferingUiRaiseUtc).TotalMilliseconds >= 250)
                {
                    _lastBufferingUiPercent = pct;
                    _lastBufferingUiRaiseUtc = now;
                    RaiseState(PlaybackStatus.Buffering, CurrentStation, "Status_Buffering", $"{pct}%");
                }
            }
        });
    }

    private void ApplyVolumeAndMuteToPlayer()
    {
        var mp = _mediaPlayer;
        if (mp is null || _disposed) return;
        try
        {
            // Only write WASAPI volume/mute when LibVLC actually drifted from the target value
            // so we avoid redundant ISimpleAudioVolume notifications during NVDA audio ducking.
            var targetVol = GetEffectiveLibVlcVolume();
            var currentVol = mp.Volume;
            if (currentVol != targetVol)
            {
                mp.Volume = targetVol;
            }
            if (mp.Mute != IsMuted)
            {
                mp.Mute = IsMuted;
            }
        }
        catch { }
    }

    private void OnMediaPlaying(object? sender, EventArgs e)
    {
        if (_disposed || _userStopped || _userPausedLiveStream) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);

        // Return immediately from LibVLC's native event thread; run all LibVLC native API calls
        // (Volume, Mute, Meta, Tracks, Statistics) and state notifications on the serialized worker queue.
        EnqueueLibVlcCallbackWork(() =>
        {
            if (_disposed || _userStopped || _userPausedLiveStream || Volatile.Read(ref _playbackSessionId) != sessionId) return;

            CancelConnectWatchdog();
            // Re-apply user volume & mute once LibVLC's WASAPI/mmdevice output is active (off native callback thread).
            ApplyVolumeAndMuteToPlayer();

            var wasAlreadyPlaying = _hasReachedPlayingInSession;
            _hasReachedPlayingInSession = true;
            _reconnectAttempt = 0;
            if (!wasAlreadyPlaying)
            {
                _playbackStartedUtc = DateTime.UtcNow;
                var connectMs = _sessionRequestedUtc == DateTime.MinValue
                    ? 0
                    : (int)(DateTime.UtcNow - _sessionRequestedUtc).TotalMilliseconds;
                _log.Info($"Playback entered Playing state: station='{CurrentStation?.Name}', mode={_activeTransportMode}, connectMs={connectMs}ms, volume={Volume}%, muted={IsMuted}.");
            }
            RaiseState(PlaybackStatus.Playing, CurrentStation, "Status_Playing");
            if (_settings.Current.FadeOnPlayStopEnabled && !IsMuted && _mediaPlayer is not null)
            {
                var targetVol = ComputeEffectiveBoostedVolume(Volume, _settings.Current.VolumeBoost);
                var playerRef = _mediaPlayer;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        playerRef.Volume = 0;
                        await FadeVolumeAsync(playerRef, 0, targetVol, steps: 8, stepDelayMs: 35, CancellationToken.None);
                    }
                    catch { }
                });
            }
            // Defer initial metadata read slightly on new playback start so NVDA/JAWS cleanly announces
            // "Station started" and WASAPI audio settles before any "Now Playing" live-region announcement fires.
            if (!wasAlreadyPlaying)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(450);
                        if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                        ReadCurrentMetadata();
                    }
                    catch { }
                });
            }
            else
            {
                ReadCurrentMetadata();
            }
            RefreshLiveAudioQualityFromMedia(sessionId);

            // 4.0.5: Start lightweight live ICY metadata poller during normal playback (without requiring recording)
            // when playing an HTTP/HTTPS direct stream with ShowSongMetadata enabled.
            if (!wasAlreadyPlaying &&
                !_isLocalFile &&
                _settings.Current.ShowSongMetadata &&
                !string.IsNullOrWhiteSpace(ActiveResolvedStreamUrl) &&
                !_streamProxy.IsBridgeUrl(ActiveResolvedStreamUrl) &&
                !IsHlsStreamUrl(ActiveResolvedStreamUrl))
            {
                StartLiveIcyMetadataPoller(sessionId, ActiveResolvedStreamUrl);
            }

            // Re-inspect LibVLC decoded audio tracks after 1.5s once demuxer & decoder finalize format headers
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(1500);
                    if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                    RefreshLiveAudioQualityFromMedia(sessionId);
                }
                catch { }
            });

            // Re-assert user volume & mute (and optional WASAPI left/right balance) after WASAPI/Bluetooth
            // session initialization completes, so station switching never jumps volume to 100%.
            if (!_hasAppliedPostPlayForSession)
            {
                _hasAppliedPostPlayForSession = true;
                var eqSnapshot = _settings.Current.Equalizer.Clone();
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(250);
                        if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                        ApplyVolumeAndMuteToPlayer();
                        if (eqSnapshot.Balance != 0)
                        {
                            _eqEngine.SyncPostPlayWasapiBalanceOnly(_settings.Current.Equalizer);
                        }

                        // Second guard for slower Bluetooth A2DP WASAPI endpoint handshakes
                        await Task.Delay(550);
                        if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                        ApplyVolumeAndMuteToPlayer();
                    }
                    catch { }
                });
            }
        });
    }

    public void ApplyEqualizerSettings(EqualizerSettings settings)
    {
        if (_disposed) return;
        var normVol = _settings.Current.VolumeNormalizationEnabled;
        var needsRestart = _eqEngine.NeedsMediaFilterRestart(settings, _lastAppliedVolumeNormalization, normVol);
        _eqEngine.ApplyLive(_mediaPlayer, settings);

        if (needsRestart && Status == PlaybackStatus.Playing && CurrentStation is not null && !_userStopped)
        {
            RestartActiveMediaForFilterChange();
        }
    }

    public void ApplyVolumeNormalizationSetting(bool enabled)
    {
        if (_disposed) return;
        var eq = _settings.Current.Equalizer;
        var needsRestart = _eqEngine.NeedsMediaFilterRestart(eq, _lastAppliedVolumeNormalization, enabled);
        _lastAppliedVolumeNormalization = enabled;
        if (needsRestart && Status == PlaybackStatus.Playing && CurrentStation is not null && !_userStopped)
        {
            RestartActiveMediaForFilterChange();
        }
    }

    private void RestartActiveMediaForFilterChange()
    {
        if (CurrentStation is null) return;
        var st = CurrentStation;
        var localPath = CurrentLocalFilePath;
        var isLocal = _isLocalFile;
        _ = Task.Run(async () =>
        {
            try
            {
                if (isLocal && !string.IsNullOrWhiteSpace(localPath))
                    await PlayLocalFileAsync(localPath, st.Name);
                else
                    await PlayStationAsync(st);
            }
            catch (Exception ex)
            {
                _log.Warn("Could not reapply audio filter to active stream.", ex);
            }
        });
    }

    /// <summary>
    /// Converts a LibVLC 32-bit FourCC audio codec identifier into a clean user-facing format name.
    /// Returns empty string if unrecognized (never fabricates a codec name).
    /// </summary>
    public static string DecodeFourCcCodec(uint fourCc)
    {
        if (fourCc == 0) return string.Empty;
        Span<char> chars = stackalloc char[4];
        chars[0] = (char)(fourCc & 0xFF);
        chars[1] = (char)((fourCc >> 8) & 0xFF);
        chars[2] = (char)((fourCc >> 16) & 0xFF);
        chars[3] = (char)((fourCc >> 24) & 0xFF);
        var raw = new string(chars).Trim().ToLowerInvariant();
        return raw switch
        {
            "mpga" or "mp3" or "mp2" or "mp1" => "MP3",
            "mp4a" or "aac" or "adts" => "AAC",
            "aacp" or "heac" => "HE-AAC",
            "vorb" => "OGG Vorbis",
            "opus" => "Opus",
            "flac" => "FLAC",
            "s16l" or "s16b" or "s24l" or "s32l" or "fl32" or "f32l" or "u8" or "araw" => "WAV / PCM",
            "wma2" or "wmap" => "WMA",
            _ => raw.All(c => char.IsLetterOrDigit(c)) && raw.Length >= 2 ? raw.ToUpperInvariant() : string.Empty
        };
    }

    private void RefreshLiveAudioQualityFromMedia(long sessionId)
    {
        if (_disposed || Volatile.Read(ref _playbackSessionId) != sessionId) return;
        try
        {
            var media = _currentMedia;
            var station = CurrentStation;
            if (media is null || station is null) return;

            var codec = string.Empty;
            var bitrateKbps = 0;
            var sampleRateHz = 0;
            var channels = 0;

            var tracks = media.Tracks;
            if (tracks is not null)
            {
                foreach (var track in tracks)
                {
                    if (track.TrackType != TrackType.Audio) continue;
                    codec = DecodeFourCcCodec(track.Codec);
                    if (string.IsNullOrEmpty(codec))
                        codec = DecodeFourCcCodec(track.OriginalFourcc);
                    if (track.Bitrate > 0)
                        bitrateKbps = (int)Math.Round(track.Bitrate / 1000.0);
                    if (track.Data.Audio.Rate > 0)
                        sampleRateHz = (int)track.Data.Audio.Rate;
                    if (track.Data.Audio.Channels > 0)
                        channels = (int)track.Data.Audio.Channels;
                    break;
                }
            }

            if (bitrateKbps <= 0)
            {
                var inputKbps = media.Statistics.InputBitrate * 8000.0;
                if (inputKbps >= 16 && inputKbps <= 2000)
                {
                    bitrateKbps = (int)Math.Round(inputKbps);
                }
                else if (station.Bitrate > 0)
                {
                    bitrateKbps = station.Bitrate;
                }
            }

            if (string.IsNullOrWhiteSpace(codec) && !string.IsNullOrWhiteSpace(station.Codec))
            {
                codec = station.Codec.Trim().ToUpperInvariant();
            }
            if (sampleRateHz <= 0 && station.SampleRate > 0)
            {
                sampleRateHz = station.SampleRate;
            }
            if (channels <= 0 && station.Channels > 0)
            {
                channels = station.Channels;
            }

            var streamType = _isLocalFile
                ? "Local"
                : ((_activeTransportMode is "HLS" or "HlsBridge" || IsHlsStreamUrl(ActiveResolvedStreamUrl ?? string.Empty))
                    ? "HLS"
                    : "HTTP/ICY");
            var decoder = _activeTransportMode switch
            {
                "HlsBridge" => "LibVLC (HLS Bridge)",
                "LocalBridge" => "LibVLC (HTTP/ICY Bridge)",
                "HLS" => "LibVLC (HLS)",
                "LocalFile" => "LibVLC",
                _ => "LibVLC"
            };

            UpdateAudioQuality(new LiveAudioQualityInfo(
                Codec: codec,
                BitrateKbps: bitrateKbps,
                SampleRateHz: sampleRateHz,
                Channels: channels,
                StreamType: streamType,
                ActiveDecoder: decoder,
                ActiveStreamSlot: ActiveStreamSlot,
                Status: Status));
        }
        catch
        {
            // Ignore transient LibVLC track inspection errors
        }
    }

    private void UpdateAudioQuality(LiveAudioQualityInfo info)
    {
        if (Equals(CurrentAudioQuality, info)) return;
        CurrentAudioQuality = info;
        AudioQualityChanged?.Invoke(this, info);
    }

    private void OnMediaPaused(object? sender, EventArgs e)
    {
        if (_disposed || _userStopped) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);
        EnqueueLibVlcCallbackWork(() =>
        {
            if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
            RaiseState(PlaybackStatus.Paused, CurrentStation, "Status_Paused");
        });
    }

    private void OnMediaStopped(object? sender, EventArgs e)
    {
        if (_disposed) return;
        if (_userStopped)
        {
            EnqueueLibVlcCallbackWork(() =>
            {
                if (_disposed || !_userStopped) return;
                RaiseState(PlaybackStatus.Stopped, CurrentStation, "Status_Stopped");
            });
            return;
        }

        if (_userPausedLiveStream || _isLocalFile) return;

        var sessionId = Volatile.Read(ref _playbackSessionId);
        var attemptId = Volatile.Read(ref _mediaAttemptId);
        if (Volatile.Read(ref _suppressUnexpectedStopForAttemptId) == attemptId) return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(250);
                if (_disposed || _userStopped || _userPausedLiveStream || _isLocalFile) return;
                if (Volatile.Read(ref _playbackSessionId) != sessionId) return;
                if (Volatile.Read(ref _mediaAttemptId) != attemptId) return;
                if (Volatile.Read(ref _suppressUnexpectedStopForAttemptId) == attemptId) return;
                if (Status is PlaybackStatus.Error or PlaybackStatus.Stopped or PlaybackStatus.Reconnecting) return;

                _log.Warn($"LibVLC stopped unexpectedly for '{CurrentStation?.Name}' (status={Status}). Triggering stream drop recovery.");
                await HandleStreamDropAsync(sessionId, timedOut: false);
            }
            catch { }
        });
    }

    private void OnMediaEndReached(object? sender, EventArgs e)
    {
        if (_userStopped || _userPausedLiveStream || _disposed) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);

        EnqueueLibVlcCallbackWork(() =>
        {
            if (_userStopped || _userPausedLiveStream || _disposed || Volatile.Read(ref _playbackSessionId) != sessionId) return;

            if (_isLocalFile)
            {
                _userStopped = true;
                CurrentLocalFilePath = null;
                _isLocalFile = false;
                RaiseState(PlaybackStatus.Stopped, CurrentStation, "Status_Stopped");
                return;
            }

            // If LibVLC parsed a playlist into SubItems without ever playing, automatically try the first subitem
            if (!_hasReachedPlayingInSession && TryExtractSubItemUrl(out var subItemUrl) &&
                !string.IsNullOrWhiteSpace(subItemUrl) && !_triedStreamUrls.Contains(subItemUrl))
            {
                _log.Info($"LibVLC playlist yielded subitem URL for '{CurrentStation?.Name}': {subItemUrl}");
                _ = Task.Run(() => TryPlayDirectUrlInSessionAsync(sessionId, subItemUrl));
                return;
            }

            LogSessionSummaryIfActive("stream_ended");
            _log.Warn($"Stream ended unexpectedly for '{CurrentStation?.Name}'.");
            _ = Task.Run(() => HandleStreamDropAsync(sessionId, timedOut: false));
        });
    }

    private void OnMediaEncounteredError(object? sender, EventArgs e)
    {
        if (_userStopped || _userPausedLiveStream || _disposed) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);

        EnqueueLibVlcCallbackWork(() =>
        {
            if (_userStopped || _userPausedLiveStream || _disposed || Volatile.Read(ref _playbackSessionId) != sessionId) return;

            if (_isLocalFile)
            {
                _userStopped = true;
                CurrentLocalFilePath = null;
                _isLocalFile = false;
                RaiseState(PlaybackStatus.Error, CurrentStation, "Rec_Err_PlaybackFailed");
                return;
            }

            LogSessionSummaryIfActive("playback_error");
            _log.Warn($"LibVLC encountered playback error for '{CurrentStation?.Name}'.");
            _ = Task.Run(() => HandleStreamDropAsync(sessionId, timedOut: false));
        });
    }

    private bool TryExtractSubItemUrl(out string? subUrl)
    {
        subUrl = null;
        try
        {
            var media = _currentMedia;
            if (media?.SubItems is null) return false;
            using var subItems = media.SubItems;
            if (subItems.Count == 0) return false;
            for (var i = 0; i < subItems.Count; i++)
            {
                var item = subItems[i];
                if (item is not null && RadioBrowserApiService.IsValidStreamUrl(item.Mrl))
                {
                    subUrl = item.Mrl;
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    private async Task TryPlayDirectUrlInSessionAsync(long sessionId, string directUrl)
    {
        if (_userStopped || _disposed || Volatile.Read(ref _playbackSessionId) != sessionId) return;

        await _opLock.WaitAsync();
        try
        {
            if (_userStopped || _disposed || Volatile.Read(ref _playbackSessionId) != sessionId) return;
            _triedStreamUrls.Add(directUrl);
            ActiveResolvedStreamUrl = directUrl;
            await StartMediaInternalAsync(directUrl, CancellationToken.None);
            if (CurrentStation is not null)
            {
                StartConnectWatchdog(sessionId, CurrentStation);
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"Subitem playback failed for '{directUrl}'.", ex);
            _ = Task.Run(() => HandleStreamDropAsync(sessionId, timedOut: false));
        }
        finally
        {
            _opLock.Release();
        }
    }

    private void OnBridgeIcyMetadataReceived(object? sender, string rawStreamTitle)
    {
        if (_disposed || _userStopped || !_settings.Current.ShowSongMetadata) return;
        var parsed = NowPlayingMetadataParser.Parse(rawStreamTitle, stationName: CurrentStation?.Name);
        SetParsedNowPlaying(parsed);
    }

    private void OnMediaMetaChanged(object? sender, MediaMetaChangedEventArgs e)
    {
        if (_disposed || _userStopped) return;
        if (e.MetadataType is MetadataType.NowPlaying or MetadataType.Title or MetadataType.Artist)
        {
            var sessionId = Volatile.Read(ref _playbackSessionId);
            EnqueueLibVlcCallbackWork(() =>
            {
                if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                ReadCurrentMetadata();
            });
        }
    }

    private void ReadCurrentMetadata()
    {
        if (!_settings.Current.ShowSongMetadata) return;
        try
        {
            var media = _currentMedia;
            if (media is null) return;

            // For local HTTP/ICY bridged streams, real ICY metadata is pushed directly by LocalStreamProxyService
            if (_streamProxy.IsBridgeUrl(media.Mrl))
            {
                var bridgeNowPlaying = media.Meta(MetadataType.NowPlaying)?.Trim();
                if (!string.IsNullOrWhiteSpace(bridgeNowPlaying))
                {
                    var bridgeParsed = NowPlayingMetadataParser.Parse(bridgeNowPlaying, stationName: CurrentStation?.Name);
                    if (bridgeParsed.HasTrackInfo) SetParsedNowPlaying(bridgeParsed);
                }
                return;
            }

            var nowPlaying = media.Meta(MetadataType.NowPlaying)?.Trim();
            var artist = media.Meta(MetadataType.Artist)?.Trim();
            var title = media.Meta(MetadataType.Title)?.Trim();

            var parsed = NowPlayingMetadataParser.Parse(nowPlaying, artist, title, CurrentStation?.Name);
            if (parsed.HasTrackInfo)
            {
                SetMetadataUnavailable(false);
                SetParsedNowPlaying(parsed);
            }
            else if (!_streamProxy.IsBridgeUrl(media.Mrl) && !_icyPollerDeliveredMetadata)
            {
                // Clear stale track info when the station stops broadcasting track metadata
                // (do not overwrite valid live ICY poller metadata when LibVLC itself reports empty)
                SetParsedNowPlaying(ParsedNowPlaying.Empty);
            }
        }
        catch
        {
            // Ignore transient metadata read errors
        }
    }

    private async Task HandleStreamDropAsync(long sessionId, bool timedOut)
    {
        if (_userStopped || _userPausedLiveStream || _disposed || CurrentStation is null) return;
        if (Volatile.Read(ref _playbackSessionId) != sessionId) return;
        if (Interlocked.CompareExchange(ref _dropHandlingActive, 1, 0) != 0) return;

        try
        {
            await HandleStreamDropCoreAsync(sessionId, timedOut);
        }
        finally
        {
            Interlocked.Exchange(ref _dropHandlingActive, 0);
        }
    }

    private async Task HandleStreamDropCoreAsync(long sessionId, bool timedOut)
    {
        if (_userStopped || _userPausedLiveStream || _disposed || CurrentStation is null) return;
        if (Volatile.Read(ref _playbackSessionId) != sessionId) return;

        CancelConnectWatchdog();
        var station = CurrentStation;

        if (!IsNetworkAvailableSafe(station.EffectiveStreamUrl))
        {
            await _opLock.WaitAsync();
            try { StopMediaPlayerSafe(); } finally { _opLock.Release(); }
            if (Volatile.Read(ref _playbackSessionId) == sessionId && !_userStopped)
            {
                RaiseState(PlaybackStatus.Error, station, "Err_NoInternet");
            }
            return;
        }

        // If HLS-to-audio bridge declined or failed before delivering audio (e.g. encrypted AES-128 or fMP4 HLS),
        // seamlessly fall back to LibVLC's native adaptive HLS demuxer for this URL.
        var deliveredRealAudio = HasDeliveredRealAudio();
        var currentActiveUrl = ActiveResolvedStreamUrl;
        if (_useHlsBridgeForActiveUrl &&
            !deliveredRealAudio &&
            !string.IsNullOrWhiteSpace(currentActiveUrl) &&
            IsHlsStreamUrl(currentActiveUrl) &&
            _hlsBridgeFailedUrls.Add(currentActiveUrl))
        {
            _useHlsBridgeForActiveUrl = false;
            _log.Info($"HLS-to-audio bridge did not deliver audio for '{station.Name}'; falling back to native LibVLC HLS for {currentActiveUrl}");
            RaiseState(PlaybackStatus.Reconnecting, station, "Status_Reconnecting");
            await _opLock.WaitAsync();
            try
            {
                if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;
                await StartMediaInternalAsync(currentActiveUrl, CancellationToken.None, station.Codec);
                StartConnectWatchdog(sessionId, station);
            }
            finally
            {
                _opLock.Release();
            }
            return;
        }

        // General compatibility bridge: if LibVLC failed before delivering real audio on an HTTP/HTTPS non-HLS stream
        // (e.g. SHOUTcast v1 "ICY 200 OK" over HTTPS/TLS, SHOUTcast HTML status-page trap on "/", or GnuTLS incompatibility),
        // transparently relay via our local Schannel HTTP/ICY bridge so LibVLC receives clean HTTP/1.0 200 OK audio + live ICY metadata.
        if (!deliveredRealAudio &&
            !string.IsNullOrWhiteSpace(currentActiveUrl) &&
            !_streamProxy.IsBridgeUrl(currentActiveUrl) &&
            !IsHlsStreamUrl(currentActiveUrl) &&
            (currentActiveUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
             currentActiveUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) &&
            _bridgedStreamUrls.Add(currentActiveUrl))
        {
            _log.Info($"Direct LibVLC connection did not deliver audio for '{station.Name}' (playedReached={_hasReachedPlayingInSession}); switching to local HTTP/ICY compatibility bridge for {currentActiveUrl}");
            RaiseState(PlaybackStatus.Reconnecting, station, "Status_Reconnecting");
            try
            {
                _useBridgeForActiveUrl = true;
                var bridgeUrl = _streamProxy.CreateBridgeUrl(currentActiveUrl, sessionId);
                await _opLock.WaitAsync();
                try
                {
                    if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;
                    await StartMediaInternalAsync(bridgeUrl, CancellationToken.None, station.Codec);
                    StartConnectWatchdog(sessionId, station);
                }
                finally
                {
                    _opLock.Release();
                }
                return;
            }
            catch (Exception ex)
            {
                _useBridgeForActiveUrl = false;
                _log.Warn($"Local HTTP/ICY bridge failed for '{station.Name}': {ex.Message}");
            }
        }

        // Controlled multi-stream failover: try station's own alternate/backup URLs (Url -> BackupUrl1 -> BackupUrl2)
        // in strict order without ever revisiting an already-tried URL (zero infinite loops, zero duplicate playback).
        var orderedCandidates = station.GetOrderedFallbackUrls();
        foreach (var (rawCandidate, nextSlot) in orderedCandidates)
        {
            var fallbackUrl = SanitizeStreamUrl(rawCandidate);
            if (!RadioBrowserApiService.IsValidStreamUrl(fallbackUrl)) continue;
            if (_triedStreamUrls.Contains(fallbackUrl)) continue;

            _triedStreamUrls.Add(fallbackUrl);
            Interlocked.Exchange(ref _activeStreamSlot, nextSlot);
            _useBridgeForActiveUrl = false;
            _useHlsBridgeForActiveUrl = false;
            _hasReachedPlayingInSession = false;

            var slotDetail = nextSlot > 0 ? $"Rezervni strim {nextSlot}" : null;
            _log.Info($"Primary/current stream failed for '{station.Name}', switching to fallback slot {nextSlot}: {fallbackUrl}");
            RaiseState(PlaybackStatus.Reconnecting, station, "Status_SwitchingAlternateStream", slotDetail);

            try
            {
                var resolvedFallback = SanitizeStreamUrl(await ResolvePlayableStreamUrlAsync(fallbackUrl, CancellationToken.None));
                if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;
                _triedStreamUrls.Add(resolvedFallback);

                await _opLock.WaitAsync();
                try
                {
                    if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;
                    ActiveResolvedStreamUrl = resolvedFallback;
                    await StartMediaInternalAsync(PrepareMediaTargetUrl(resolvedFallback, sessionId), CancellationToken.None, station.Codec);
                    StartConnectWatchdog(sessionId, station);
                }
                finally
                {
                    _opLock.Release();
                }
                return;
            }
            catch (Exception ex)
            {
                _log.Warn($"Fallback slot {nextSlot} URL failed for '{station.Name}': {fallbackUrl}", ex);
            }
        }

        // When AutoSkipBrokenStation is enabled and the station has NEVER delivered audio in this session
        // (dead server / DNS failure / HTTP 404 / connection timeout after bridge & backup URL checks),
        // avoid burning 5 long reconnect cycles so auto-skip advances promptly to a working station.
        // If the station WAS playing normally and experienced a mid-stream drop, honor full AutoReconnect first.
        var maxAttempts = _settings.Current.AutoReconnect
            ? ((!deliveredRealAudio && _settings.Current.AutoSkipBrokenStation)
                ? 0
                : Math.Clamp(_settings.Current.MaxReconnectAttempts, 1, 10))
            : 0;

        CancelPendingReconnect();
        var cts = new CancellationTokenSource();
        _reconnectCts = cts;
        var token = cts.Token;

        try
        {
            if (_reconnectAttempt < maxAttempts)
            {
                _reconnectAttempt++;
                var delaySeconds = Math.Min(6, _reconnectAttempt * 2);
                RaiseState(PlaybackStatus.Reconnecting, station, "Status_Reconnecting", $"{_reconnectAttempt}/{maxAttempts}");
                _log.Info($"Reconnecting to '{station.Name}' (attempt {_reconnectAttempt}/{maxAttempts}) in {delaySeconds}s...");

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), token);
                if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;

                var initialUrl = GetBestInitialUrl(station);
                var retryUrl = SanitizeStreamUrl(
                    Uri.TryCreate(initialUrl, UriKind.Absolute, out var initUri) && IsMrtPlayLiveUrl(initUri)
                        ? await ResolvePlayableStreamUrlAsync(initialUrl, token)
                        : (ActiveResolvedStreamUrl ?? initialUrl));
                if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                ActiveResolvedStreamUrl = retryUrl;
                var targetMediaUrl = _useBridgeForActiveUrl && !IsHlsStreamUrl(retryUrl) && !_streamProxy.IsBridgeUrl(retryUrl)
                    ? _streamProxy.CreateBridgeUrl(retryUrl, sessionId)
                    : PrepareMediaTargetUrl(retryUrl, sessionId);
                await _opLock.WaitAsync(token);
                try
                {
                    if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                    await StartMediaInternalAsync(targetMediaUrl, token, station.Codec);
                    StartConnectWatchdog(sessionId, station);
                }
                finally
                {
                    _opLock.Release();
                }
                return;
            }

            // Reconnect attempts exhausted — try automatic alternate stream if enabled
            if (_settings.Current.AutoFallbackStream)
            {
                var alternates = await _database.FindAlternateStreamsAsync(station, token);
                var candidate = alternates.FirstOrDefault(a =>
                    RadioBrowserApiService.IsValidStreamUrl(a.EffectiveStreamUrl) &&
                    !_triedStreamUrls.Contains(a.EffectiveStreamUrl));

                if (candidate is not null)
                {
                    var candidateUrl = GetBestInitialUrl(candidate);
                    _triedStreamUrls.Add(candidateUrl);
                    _reconnectAttempt = 0;
                    _hasReachedPlayingInSession = false;
                    _useBridgeForActiveUrl = false;
                    _useHlsBridgeForActiveUrl = false;
                    CurrentStation = candidate;
                    _log.Info($"Switching to alternate stream for '{station.Name}': {candidateUrl}");
                    RaiseState(PlaybackStatus.Reconnecting, candidate, "Status_SwitchingAlternateStream");

                    var resolvedAlt = SanitizeStreamUrl(await ResolvePlayableStreamUrlAsync(candidateUrl, token));
                    if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;

                    await _opLock.WaitAsync(token);
                    try
                    {
                        if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                        ActiveResolvedStreamUrl = resolvedAlt;
                        await StartMediaInternalAsync(PrepareMediaTargetUrl(resolvedAlt, sessionId), token, candidate.Codec);
                        StartConnectWatchdog(sessionId, candidate);
                    }
                    finally
                    {
                        _opLock.Release();
                    }
                    return;
                }
            }

            await _opLock.WaitAsync(token);
            try { StopMediaPlayerSafe(); } finally { _opLock.Release(); }

            if (Volatile.Read(ref _playbackSessionId) == sessionId && !_userStopped)
            {
                RaiseState(PlaybackStatus.Error, station, timedOut ? "Err_ConnectionTimeout" : "Err_StreamUnavailable");
            }
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation
        }
        catch (Exception ex)
        {
            _log.Error($"Reconnect/fallback failed for '{station.Name}'.", ex);
            if (Volatile.Read(ref _playbackSessionId) == sessionId && !_userStopped)
            {
                RaiseState(PlaybackStatus.Error, station, "Err_StreamUnavailable");
            }
        }
    }

    private void OnElapsedTick(object? state)
    {
        if (_disposed || Status != PlaybackStatus.Playing) return;
        var current = _accumulatedElapsed + (DateTime.UtcNow - _playbackStartedUtc);
        Elapsed = current;
        ElapsedChanged?.Invoke(this, current);

        // 4.0.5: Periodically re-check LibVLC media metadata every 3 seconds during normal playback
        // so streams that update Meta(NowPlaying) lazily without firing MetaChanged are always displayed.
        if (_settings.Current.ShowSongMetadata && Interlocked.Increment(ref _elapsedMetadataTickCounter) % 3 == 0)
        {
            ReadCurrentMetadata();
        }
    }

    private void SetMetadataUnavailable(bool unavailable)
    {
        if (IsMetadataUnavailable == unavailable) return;
        IsMetadataUnavailable = unavailable;
        MetadataAvailabilityChanged?.Invoke(this, unavailable);
    }

    private void CancelIcyMetadataPoller()
    {
        _icyPollerDeliveredMetadata = false;
        try
        {
            _icyPollerCts?.Cancel();
            _icyPollerCts?.Dispose();
        }
        catch { }
        _icyPollerCts = null;
    }

    /// <summary>
    /// Lightweight background ICY metadata poller for normal HTTP/HTTPS playback (without requiring recording).
    /// Sends "Icy-MetaData: 1", reads a single ICY metadata frame (~16 KB), closes the socket immediately,
    /// and re-polls every 12 seconds while the same playback session remains active.
    /// If the server does not return an icy-metaint header, marks metadata as unavailable and stops polling.
    /// </summary>
    private void StartLiveIcyMetadataPoller(long sessionId, string streamUrl)
    {
        CancelIcyMetadataPoller();
        if (!Uri.TryCreate(streamUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _icyPollerCts = cts;
        var ct = cts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                // Short delay so direct LibVLC connection establishes first
                await Task.Delay(1200, ct);

                while (!ct.IsCancellationRequested &&
                       !_disposed &&
                       !_userStopped &&
                       !_userPausedLiveStream &&
                       Volatile.Read(ref _playbackSessionId) == sessionId &&
                       _settings.Current.ShowSongMetadata)
                {
                    var probe = await ProbeSingleIcyMetadataAsync(streamUrl, ct);
                    if (ct.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;

                    if (!probe.HasIcyMetaInt)
                    {
                        // Server does not advertise icy-metaint; if LibVLC also has no track metadata, inform UI
                        if (!CurrentTrackInfo.HasTrackInfo)
                        {
                            SetMetadataUnavailable(true);
                        }
                        return;
                    }

                    if (!string.IsNullOrWhiteSpace(probe.StreamTitle))
                    {
                        var parsed = NowPlayingMetadataParser.Parse(probe.StreamTitle, stationName: CurrentStation?.Name);
                        if (parsed.HasTrackInfo)
                        {
                            _icyPollerDeliveredMetadata = true;
                            SetMetadataUnavailable(false);
                            SetParsedNowPlaying(parsed);
                        }
                        else if (!CurrentTrackInfo.HasTrackInfo)
                        {
                            SetMetadataUnavailable(true);
                        }
                    }
                    else if (!CurrentTrackInfo.HasTrackInfo)
                    {
                        SetMetadataUnavailable(true);
                    }

                    await Task.Delay(12000, ct);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _log.Warn($"Live ICY metadata poller stopped for '{CurrentStation?.Name}': {ex.Message}");
            }
        }, ct);
    }

    public static async Task<(bool HasIcyMetaInt, string StreamTitle)> ProbeSingleIcyMetadataAsync(
        HttpClient httpClient,
        string streamUrl,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, streamUrl);
        req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");
        req.Headers.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linkedCts.CancelAfter(TimeSpan.FromSeconds(8));

        using var resp = await httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token);
        if (!resp.IsSuccessStatusCode) return (false, string.Empty);

        int metaInt = 0;
        if (resp.Headers.TryGetValues("icy-metaint", out var values))
        {
            foreach (var v in values)
            {
                if (int.TryParse(v.Trim(), out var parsed) && parsed > 0)
                {
                    metaInt = parsed;
                    break;
                }
            }
        }

        if (metaInt <= 0 || metaInt > 1024 * 1024)
        {
            return (false, string.Empty);
        }

        await using var stream = await resp.Content.ReadAsStreamAsync(linkedCts.Token);
        var skipBuf = new byte[Math.Min(16384, metaInt)];
        var remaining = metaInt;
        while (remaining > 0)
        {
            var n = await stream.ReadAsync(skipBuf.AsMemory(0, Math.Min(skipBuf.Length, remaining)), linkedCts.Token);
            if (n <= 0) return (true, string.Empty);
            remaining -= n;
        }

        var lenBuf = new byte[1];
        var lenRead = await stream.ReadAsync(lenBuf.AsMemory(0, 1), linkedCts.Token);
        if (lenRead <= 0) return (true, string.Empty);

        var metaLen = lenBuf[0] * 16;
        if (metaLen <= 0) return (true, string.Empty);

        var metaBuf = new byte[metaLen];
        var offset = 0;
        while (offset < metaLen)
        {
            var n = await stream.ReadAsync(metaBuf.AsMemory(offset, metaLen - offset), linkedCts.Token);
            if (n <= 0) break;
            offset += n;
        }

        if (offset <= 0) return (true, string.Empty);
        var payload = NowPlayingMetadataParser.DecodeIcyBytes(metaBuf, 0, offset);
        var streamTitle = NowPlayingMetadataParser.ExtractStreamTitleFromIcyPayload(payload);
        return (true, streamTitle);
    }

    private Task<(bool HasIcyMetaInt, string StreamTitle)> ProbeSingleIcyMetadataAsync(string streamUrl, CancellationToken ct) =>
        ProbeSingleIcyMetadataAsync(_resolveHttp, streamUrl, ct);

    private void SetParsedNowPlaying(ParsedNowPlaying parsed)
    {
        if (parsed.HasTrackInfo)
        {
            SetMetadataUnavailable(false);
        }
        var changed = !string.Equals(NowPlaying, parsed.DisplayText, StringComparison.Ordinal) ||
                      !string.Equals(NowPlayingArtist, parsed.Artist, StringComparison.Ordinal) ||
                      !string.Equals(NowPlayingTitle, parsed.Title, StringComparison.Ordinal);
        if (!changed) return;

        CurrentTrackInfo = parsed;
        NowPlayingArtist = parsed.Artist;
        NowPlayingTitle = parsed.Title;
        NowPlaying = parsed.DisplayText;
        NowPlayingChanged?.Invoke(this, parsed.DisplayText);
        NowPlayingInfoChanged?.Invoke(this, parsed);
    }

    private void SetNowPlaying(string value)
    {
        var parsed = string.IsNullOrWhiteSpace(value)
            ? ParsedNowPlaying.Empty
            : NowPlayingMetadataParser.Parse(value, stationName: CurrentStation?.Name);
        SetParsedNowPlaying(parsed);
    }

    private static int ResolveStreamSlotIndex(RadioStation station, string candidateUrl)
    {
        if (!string.IsNullOrWhiteSpace(station.BackupUrl2) &&
            string.Equals(SanitizeStreamUrl(station.BackupUrl2), candidateUrl, StringComparison.OrdinalIgnoreCase))
            return 2;
        if (!string.IsNullOrWhiteSpace(station.BackupUrl1) &&
            string.Equals(SanitizeStreamUrl(station.BackupUrl1), candidateUrl, StringComparison.OrdinalIgnoreCase))
            return 1;
        return 0;
    }

    private void RaiseState(PlaybackStatus status, RadioStation? station, string? messageKey = null, string? detail = null)
    {
        Status = status;
        StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs
        {
            Status = status,
            Station = station,
            MessageKey = messageKey,
            Detail = detail
        });
    }

    private void ResetSessionDiagnostics()
    {
        _sessionRequestedUtc = DateTime.UtcNow;
        _hasReachedPlayingInSession = false;
        _hasCompletedInitialBufferingInSession = false;
        _hasAppliedPostPlayForSession = false;
        _inMidStreamRebufferEpisode = false;
        Interlocked.Exchange(ref _midStreamRebufferCount, 0);
        Interlocked.Exchange(ref _libVlcWarningsLoggedInSession, 0);
        Interlocked.Exchange(ref _libVlcAudioWarningCount, 0);
        _lastBufferingUiRaiseUtc = DateTime.MinValue;
        _lastBufferingUiPercent = -1;
    }

    private bool HasDeliveredRealAudio()
    {
        try
        {
            var media = _currentMedia;
            if (media is not null && media.Statistics.PlayedAudioBuffers > 0)
                return true;
        }
        catch { }

        return _hasReachedPlayingInSession &&
               _playbackStartedUtc != DateTime.MinValue &&
               (DateTime.UtcNow - _playbackStartedUtc).TotalSeconds >= 4.0;
    }

    private void LogSessionSummaryIfActive(string reason)
    {
        if (!_hasReachedPlayingInSession || CurrentStation is null) return;
        try
        {
            var diag = GetPlaybackDiagnostics();
            _log.Info(
                $"Playback session summary ({reason}): station='{diag.StationName}', mode={diag.TransportMode}, " +
                $"caching={diag.CachingMs}ms, elapsed={diag.Elapsed:hh\\:mm\\:ss}, playedABuf={diag.PlayedAudioBuffers}, " +
                $"lostABuf={diag.LostAudioBuffers}, decAud={diag.DecodedAudio}, inKbps={diag.InputBitrateKbps:0.0}, " +
                $"demuxCorrupt={diag.DemuxCorrupted}, demuxDisc={diag.DemuxDiscontinuity}, " +
                $"midRebuffers={diag.MidStreamRebufferCount}, vlcAudioWarns={diag.LibVlcAudioWarningCount}, eq={diag.EqualizerEnabled}");
        }
        catch { }
    }

    private void OnLibVlcLog(object? sender, LogEventArgs e)
    {
        if (_disposed) return;
        if (e.Level < LogLevel.Warning) return;

        var msg = e.Message;
        if (string.IsNullOrWhiteSpace(msg)) return;
        var mod = e.Module ?? string.Empty;

        // Ignore harmless LibVLC startup plugins.dat notice & OGG granulepos clock-offset notice
        if (msg.Contains("plugins.dat", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("Consider increasing access caching variable", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var isAudioOrSync =
            mod.Equals("wasapi", StringComparison.OrdinalIgnoreCase) ||
            mod.Equals("mmdevice", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("audio", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("playback way too", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("flushing buffers", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("starving", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("drift", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("resampl", StringComparison.OrdinalIgnoreCase);

        if (isAudioOrSync)
        {
            Interlocked.Increment(ref _libVlcAudioWarningCount);
        }

        var logged = Interlocked.Increment(ref _libVlcWarningsLoggedInSession);
        if (logged > MaxLibVlcWarningsLoggedPerSession) return;

        var prefix = $"LibVLC [{e.Level}/{mod}]";
        if (e.Level >= LogLevel.Error)
            _log.Warn($"{prefix}: {msg}");
        else if (isAudioOrSync)
            _log.Warn($"{prefix}: {msg}");
    }

    private void CancelPendingReconnect()
    {
        try
        {
            _reconnectCts?.Cancel();
            _reconnectCts?.Dispose();
        }
        catch { }
        _reconnectCts = null;
    }

    private void DisposeCurrentMedia()
    {
        if (_currentMedia is null) return;
        try
        {
            _currentMedia.MetaChanged -= OnMediaMetaChanged;
            _currentMedia.Dispose();
        }
        catch { }
        _currentMedia = null;
    }

    private CancellationTokenSource ReplaceActiveOperationCts(CancellationToken externalCt)
    {
        var next = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        CancellationTokenSource? previous;
        lock (_activeOpCtsLock)
        {
            previous = _activeOpCts;
            _activeOpCts = next;
        }
        try { previous?.Cancel(); } catch { }
        try { previous?.Dispose(); } catch { }
        return next;
    }

    private void CancelActiveOperationCts()
    {
        CancellationTokenSource? previous;
        lock (_activeOpCtsLock)
        {
            previous = _activeOpCts;
            _activeOpCts = null;
        }
        try { previous?.Cancel(); } catch { }
        try { previous?.Dispose(); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _userStopped = true;
        Interlocked.Increment(ref _playbackSessionId);

        CancelPendingReconnect();
        CancelConnectWatchdog();
        CancelIcyMetadataPoller();
        SetMetadataUnavailable(false);
        CancelActiveOperationCts();
        lock (_vlcCallbackLock)
        {
            _vlcCallbackQueue.Clear();
        }
        try { _elapsedTimer?.Dispose(); } catch { }

        // LibVLC MediaPlayer.Stop/Dispose can deadlock if invoked synchronously on the WPF UI thread
        // while a stream callback is active or hang waiting on an unreachable HTTP socket.
        // Run native LibVLC teardown off-thread with a strict bounded timeout so shutdown NEVER hangs.
        var playerToDispose = _mediaPlayer;
        var vlcToDispose = _libVlc;
        _mediaPlayer = null;
        _libVlc = null;
        if (playerToDispose is not null || vlcToDispose is not null)
        {
            try
            {
                var teardown = Task.Run(() =>
                {
                    if (playerToDispose is not null)
                    {
                        try
                        {
                            playerToDispose.Opening -= OnMediaOpening;
                            playerToDispose.Buffering -= OnMediaBuffering;
                            playerToDispose.Playing -= OnMediaPlaying;
                            playerToDispose.Paused -= OnMediaPaused;
                            playerToDispose.Stopped -= OnMediaStopped;
                            playerToDispose.EndReached -= OnMediaEndReached;
                            playerToDispose.EncounteredError -= OnMediaEncounteredError;
                            try { playerToDispose.Stop(); } catch { }
                            playerToDispose.Dispose();
                        }
                        catch { }
                    }

                    DisposeCurrentMedia();
                    try { _eqEngine.Dispose(); } catch { }
                    if (vlcToDispose is not null)
                    {
                        try { vlcToDispose.Log -= OnLibVlcLog; } catch { }
                        try { vlcToDispose.Dispose(); } catch { }
                    }
                });
                teardown.Wait(TimeSpan.FromMilliseconds(1500));
            }
            catch { }
        }
        else
        {
            DisposeCurrentMedia();
            try { _eqEngine.Dispose(); } catch { }
        }

        try { _streamProxy.IcyMetadataReceived -= OnBridgeIcyMetadataReceived; } catch { }
        try { _streamProxy.Dispose(); } catch { }
        try { _resolveHttp.Dispose(); } catch { }
        try { _opLock.Dispose(); } catch { }
    }
}
