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

public sealed class RadioPlayerService : IDisposable
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);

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
    private CancellationTokenSource? _activeOpCts;
    private readonly object _activeOpCtsLock = new();
    private System.Threading.Timer? _elapsedTimer;
    private DateTime _playbackStartedUtc;
    private TimeSpan _accumulatedElapsed = TimeSpan.Zero;
    private int _reconnectAttempt;
    private long _playbackSessionId;
    private HashSet<string> _triedStreamUrls = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _bridgedStreamUrls = new(StringComparer.OrdinalIgnoreCase);
    private bool _userStopped;
    private bool _userPausedLiveStream;
    private bool _hasReachedPlayingInSession;
    private bool _isLocalFile;
    private bool _disposed;

    public RadioStation? CurrentStation { get; private set; }
    public string? CurrentLocalFilePath { get; private set; }
    public string? ActiveResolvedStreamUrl { get; private set; }
    public PlaybackStatus Status { get; private set; } = PlaybackStatus.Stopped;
    public string NowPlaying { get; private set; } = string.Empty;
    public string NowPlayingArtist { get; private set; } = string.Empty;
    public string NowPlayingTitle { get; private set; } = string.Empty;
    public ParsedNowPlaying CurrentTrackInfo { get; private set; } = ParsedNowPlaying.Empty;
    public int Volume { get; private set; } = 75;
    public bool IsMuted { get; private set; }
    public TimeSpan Elapsed { get; private set; } = TimeSpan.Zero;
    public bool IsEngineReady => _libVlc is not null && _mediaPlayer is not null;

    public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;
    public event EventHandler<string>? NowPlayingChanged;
    public event EventHandler<ParsedNowPlaying>? NowPlayingInfoChanged;
    public event EventHandler<TimeSpan>? ElapsedChanged;
    public event EventHandler<int>? VolumeChanged;
    public event EventHandler<bool>? MuteChanged;

    public static string StreamUserAgent =>
        $"{LocalStreamProxyService.BrowserUserAgent} DareWorldRadio/{LicenseContentProvider.AppVersion}";

    public static string[] BuildLibVlcInitOptions() =>
    [
        "--no-video",
        "--quiet",
        "--network-caching=2500",
        "--live-caching=2500",
        "--http-reconnect",
        "--no-audio-time-stretch",
        "--aout=mmdevice",
        "--audio-resampler=speex_resampler",
        "--speex-resampler-quality=10",
        "--stereo-mode=1",
        "--audio-replay-gain-mode=none",
        "--no-volume-save",
        "--mmdevice-passthrough=0",
        $"--http-user-agent={StreamUserAgent}"
    ];

    public RadioPlayerService(LogService log, DatabaseService database, SettingsService settings, string? libVlcDirectory = null)
    {
        _log = log;
        _database = database;
        _settings = settings;
        _libVlcDirectory = libVlcDirectory;
        _eqEngine = new AudioEqualizerEngine(log);
        _streamProxy = new LocalStreamProxyService(log);
        _streamProxy.IcyMetadataReceived += OnBridgeIcyMetadataReceived;
        Volume = Math.Clamp(settings.Current.LastVolume, 0, 100);

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 6,
            ConnectTimeout = TimeSpan.FromSeconds(5)
        };
        _resolveHttp = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(6)
        };
        _resolveHttp.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", StreamUserAgent);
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
                _mediaPlayer = new MediaPlayer(_libVlc)
                {
                    Volume = Volume,
                    Mute = IsMuted
                };
                _eqEngine.ApplyLive(_mediaPlayer, _settings.Current.Equalizer);

                _mediaPlayer.Opening += OnMediaOpening;
                _mediaPlayer.Buffering += OnMediaBuffering;
                _mediaPlayer.Playing += OnMediaPlaying;
                _mediaPlayer.Paused += OnMediaPaused;
                _mediaPlayer.Stopped += OnMediaStopped;
                _mediaPlayer.EndReached += OnMediaEndReached;
                _mediaPlayer.EncounteredError += OnMediaEncounteredError;

                _elapsedTimer = new System.Threading.Timer(OnElapsedTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
                _log.Info($"LibVLC initialized successfully (version {_libVlc.Version}).");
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
            var sessionId = Interlocked.Increment(ref _playbackSessionId);
            _userStopped = false;
            _userPausedLiveStream = false;
            _hasReachedPlayingInSession = false;
            _isLocalFile = false;
            CurrentLocalFilePath = null;
            _reconnectAttempt = 0;
            _triedStreamUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { primaryUrl };
            _bridgedStreamUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CurrentStation = station;
            ActiveResolvedStreamUrl = primaryUrl;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetParsedNowPlaying(ParsedNowPlaying.Empty);

            RaiseState(PlaybackStatus.Connecting, station, "Status_Connecting");

            var playableUrl = await ResolvePlayableStreamUrlAsync(primaryUrl, opCt);
            if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped || _disposed || opCt.IsCancellationRequested)
                return;

            ActiveResolvedStreamUrl = playableUrl;
            if (!string.Equals(playableUrl, primaryUrl, StringComparison.OrdinalIgnoreCase))
            {
                _triedStreamUrls.Add(playableUrl);
                _log.Info($"Resolved stream URL for '{station.Name}': {primaryUrl} -> {playableUrl}");
            }

            await StartMediaInternalAsync(playableUrl, opCt);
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
        CancelActiveOperationCts();

        await _opLock.WaitAsync(ct);
        try
        {
            Interlocked.Increment(ref _playbackSessionId);
            _userStopped = false;
            _userPausedLiveStream = false;
            _hasReachedPlayingInSession = false;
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
                _eqEngine.ConfigureMediaOptions(media, _settings.Current.Equalizer);
                media.MetaChanged += OnMediaMetaChanged;
                _currentMedia = media;

                _mediaPlayer.Volume = Volume;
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
                    if (_isLocalFile || _mediaPlayer.CanPause)
                    {
                        _userPausedLiveStream = false;
                        await Task.Run(() => _mediaPlayer.SetPause(true), ct);
                    }
                    else
                    {
                        // Live stream does not support native pause — stop cleanly and reconnect on resume
                        _userPausedLiveStream = true;
                        Interlocked.Increment(ref _playbackSessionId);
                        CancelConnectWatchdog();
                        await Task.Run(StopMediaPlayerSafe, ct);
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
                    await Task.Run(() => _mediaPlayer.SetPause(false), ct);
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

    public async Task StopAsync(CancellationToken ct = default)
    {
        if (_disposed) return;
        CancelPendingReconnect();
        CancelConnectWatchdog();
        CancelActiveOperationCts();

        await _opLock.WaitAsync(ct);
        try
        {
            Interlocked.Increment(ref _playbackSessionId);
            _userStopped = true;
            _userPausedLiveStream = false;
            _hasReachedPlayingInSession = false;
            _isLocalFile = false;
            CurrentLocalFilePath = null;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetNowPlaying(string.Empty);

            if (_mediaPlayer is not null)
            {
                await Task.Run(StopMediaPlayerSafe, ct);
            }

            DisposeCurrentMedia();
            RaiseState(PlaybackStatus.Stopped, CurrentStation, "Status_Stopped");
        }
        finally
        {
            _opLock.Release();
        }
    }

    public void SetVolume(int volume)
    {
        var clamped = Math.Clamp(volume, 0, 100);
        Volume = clamped;
        if (_mediaPlayer is not null)
        {
            try
            {
                _mediaPlayer.Volume = clamped;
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
            using var req = new HttpRequestMessage(HttpMethod.Get, trimmed);
            using var resp = await _resolveHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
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
            using var req = new HttpRequestMessage(HttpMethod.Get, pageUrl);
            req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml");
            using var resp = await _resolveHttp.SendAsync(req, HttpCompletionOption.ResponseContentRead, timeoutCts.Token);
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

    private static string GetBestInitialUrl(RadioStation station)
    {
        if (RadioBrowserApiService.IsValidStreamUrl(station.UrlResolved))
            return station.UrlResolved.Trim();
        if (RadioBrowserApiService.IsValidStreamUrl(station.Url))
            return station.Url.Trim();
        return station.EffectiveStreamUrl?.Trim() ?? string.Empty;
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

    private void StopMediaPlayerSafe()
    {
        if (_mediaPlayer is null) return;
        try
        {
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

    private async Task StartMediaInternalAsync(string streamUrl, CancellationToken ct)
    {
        if (_libVlc is null || _mediaPlayer is null) return;

        await Task.Run(() =>
        {
            StopMediaPlayerSafe();
            DisposeCurrentMedia();

            var isHls = IsHlsStreamUrl(streamUrl);
            var cachingMs = isHls ? 4000 : 2500;

            var media = new Media(_libVlc, streamUrl, FromType.FromLocation);
            media.AddOption($":network-caching={cachingMs}");
            media.AddOption($":live-caching={cachingMs}");
            media.AddOption(":http-reconnect");
            media.AddOption($":http-user-agent={StreamUserAgent}");
            media.AddOption(":http-forward-cookies");
            if (isHls)
            {
                media.AddOption(":adaptive-logic=highest");
            }
            _eqEngine.ConfigureMediaOptions(media, _settings.Current.Equalizer);
            media.MetaChanged += OnMediaMetaChanged;
            _currentMedia = media;

            _mediaPlayer.Volume = Volume;
            _mediaPlayer.Mute = IsMuted;
            _eqEngine.ApplyLive(_mediaPlayer, _settings.Current.Equalizer);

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

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(ConnectTimeout, token);
                if (token.IsCancellationRequested || _disposed || _userStopped) return;
                if (Volatile.Read(ref _playbackSessionId) != sessionId) return;
                if (Status is PlaybackStatus.Connecting or PlaybackStatus.Buffering)
                {
                    _log.Warn($"Connection timeout ({ConnectTimeout.TotalSeconds:0}s) while opening '{station.Name}'.");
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

    private void OnMediaOpening(object? sender, EventArgs e)
    {
        if (_userStopped || _userPausedLiveStream) return;
        RaiseState(PlaybackStatus.Connecting, CurrentStation, "Status_Connecting");
    }

    private void OnMediaBuffering(object? sender, MediaPlayerBufferingEventArgs e)
    {
        if (_userStopped || _userPausedLiveStream) return;
        if (e.Cache < 100f && Status != PlaybackStatus.Playing)
        {
            RaiseState(PlaybackStatus.Buffering, CurrentStation, "Status_Buffering", $"{(int)e.Cache}%");
        }
    }

    private void OnMediaPlaying(object? sender, EventArgs e)
    {
        if (_userStopped || _userPausedLiveStream) return;
        CancelConnectWatchdog();
        var sessionId = Volatile.Read(ref _playbackSessionId);
        _hasReachedPlayingInSession = true;
        _reconnectAttempt = 0;
        _playbackStartedUtc = DateTime.UtcNow;
        RaiseState(PlaybackStatus.Playing, CurrentStation, "Status_Playing");
        ReadCurrentMetadata();

        // LibVLC 3.0 forbids re-entrant SetEqualizer/SetChannel calls on native event callback threads.
        // Dispatch off-thread immediately and once more after WASAPI render session opens.
        var eqSnapshot = _settings.Current.Equalizer.Clone();
        _ = Task.Run(async () =>
        {
            if (_disposed || Volatile.Read(ref _playbackSessionId) != sessionId) return;
            _eqEngine.ApplyLive(_mediaPlayer, eqSnapshot);
            await Task.Delay(200);
            if (_disposed || _userStopped || Volatile.Read(ref _playbackSessionId) != sessionId) return;
            _eqEngine.ApplyLive(_mediaPlayer, _settings.Current.Equalizer);
        });
    }

    public void ApplyEqualizerSettings(EqualizerSettings settings)
    {
        if (_disposed) return;
        var needsRestart = _eqEngine.NeedsMediaFilterRestart(settings);
        _eqEngine.ApplyLive(_mediaPlayer, settings);

        if (needsRestart && Status == PlaybackStatus.Playing && CurrentStation is not null && !_userStopped)
        {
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
    }

    private void OnMediaPaused(object? sender, EventArgs e)
    {
        if (_userStopped) return;
        RaiseState(PlaybackStatus.Paused, CurrentStation, "Status_Paused");
    }

    private void OnMediaStopped(object? sender, EventArgs e)
    {
        if (_userStopped)
        {
            RaiseState(PlaybackStatus.Stopped, CurrentStation, "Status_Stopped");
        }
    }

    private void OnMediaEndReached(object? sender, EventArgs e)
    {
        if (_userStopped || _userPausedLiveStream || _disposed) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);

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

        _log.Warn($"Stream ended unexpectedly for '{CurrentStation?.Name}'.");
        _ = Task.Run(() => HandleStreamDropAsync(sessionId, timedOut: false));
    }

    private void OnMediaEncounteredError(object? sender, EventArgs e)
    {
        if (_userStopped || _userPausedLiveStream || _disposed) return;
        var sessionId = Volatile.Read(ref _playbackSessionId);

        if (_isLocalFile)
        {
            _userStopped = true;
            CurrentLocalFilePath = null;
            _isLocalFile = false;
            RaiseState(PlaybackStatus.Error, CurrentStation, "Rec_Err_PlaybackFailed");
            return;
        }

        _log.Warn($"LibVLC encountered playback error for '{CurrentStation?.Name}'.");
        _ = Task.Run(() => HandleStreamDropAsync(sessionId, timedOut: false));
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
        if (e.MetadataType is MetadataType.NowPlaying or MetadataType.Title or MetadataType.Artist)
        {
            ReadCurrentMetadata();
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
                SetParsedNowPlaying(parsed);
            }
            else if (!_streamProxy.IsBridgeUrl(media.Mrl))
            {
                // Clear stale track info when the station stops broadcasting track metadata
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

        // General compatibility bridge: if LibVLC failed before playback started on an HTTP/HTTPS non-HLS stream
        // (e.g. SHOUTcast v1 "ICY 200 OK" over HTTPS/TLS or GnuTLS incompatibility), transparently relay via
        // our local Schannel HTTP/ICY bridge so LibVLC receives clean HTTP/1.0 200 OK audio + live ICY metadata.
        var currentActiveUrl = ActiveResolvedStreamUrl;
        if (!_hasReachedPlayingInSession &&
            !string.IsNullOrWhiteSpace(currentActiveUrl) &&
            !_streamProxy.IsBridgeUrl(currentActiveUrl) &&
            !IsHlsStreamUrl(currentActiveUrl) &&
            (currentActiveUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
             currentActiveUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) &&
            _bridgedStreamUrls.Add(currentActiveUrl))
        {
            _log.Info($"Direct LibVLC connection failed for '{station.Name}'; switching to local HTTP/ICY compatibility bridge for {currentActiveUrl}");
            RaiseState(PlaybackStatus.Reconnecting, station, "Status_Reconnecting");
            try
            {
                var bridgeUrl = _streamProxy.CreateBridgeUrl(currentActiveUrl, sessionId);
                await _opLock.WaitAsync();
                try
                {
                    if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;
                    await StartMediaInternalAsync(bridgeUrl, CancellationToken.None);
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
                _log.Warn($"Local HTTP/ICY bridge failed for '{station.Name}': {ex.Message}");
            }
        }

        // Before burning reconnect attempts, try secondary station.Url if different from UrlResolved
        if (!string.IsNullOrWhiteSpace(station.Url) &&
            RadioBrowserApiService.IsValidStreamUrl(station.Url) &&
            !_triedStreamUrls.Contains(station.Url.Trim()))
        {
            var fallbackUrl = station.Url.Trim();
            _triedStreamUrls.Add(fallbackUrl);
            _log.Info($"Primary stream failed for '{station.Name}', trying original station URL: {fallbackUrl}");
            RaiseState(PlaybackStatus.Reconnecting, station, "Status_Reconnecting");

            try
            {
                var resolvedFallback = await ResolvePlayableStreamUrlAsync(fallbackUrl, CancellationToken.None);
                if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;

                await _opLock.WaitAsync();
                try
                {
                    if (Volatile.Read(ref _playbackSessionId) != sessionId || _userStopped) return;
                    ActiveResolvedStreamUrl = resolvedFallback;
                    await StartMediaInternalAsync(resolvedFallback, CancellationToken.None);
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
                _log.Warn($"Fallback station URL also failed for '{station.Name}'.", ex);
            }
        }

        var maxAttempts = _settings.Current.AutoReconnect ? Math.Clamp(_settings.Current.MaxReconnectAttempts, 1, 10) : 0;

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
                var retryUrl = Uri.TryCreate(initialUrl, UriKind.Absolute, out var initUri) && IsMrtPlayLiveUrl(initUri)
                    ? await ResolvePlayableStreamUrlAsync(initialUrl, token)
                    : (ActiveResolvedStreamUrl ?? initialUrl);
                if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                ActiveResolvedStreamUrl = retryUrl;
                await _opLock.WaitAsync(token);
                try
                {
                    if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                    await StartMediaInternalAsync(retryUrl, token);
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
                    CurrentStation = candidate;
                    _log.Info($"Switching to alternate stream for '{station.Name}': {candidateUrl}");
                    RaiseState(PlaybackStatus.Reconnecting, candidate, "Status_SwitchingAlternateStream");

                    var resolvedAlt = await ResolvePlayableStreamUrlAsync(candidateUrl, token);
                    if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;

                    await _opLock.WaitAsync(token);
                    try
                    {
                        if (_userStopped || token.IsCancellationRequested || Volatile.Read(ref _playbackSessionId) != sessionId) return;
                        ActiveResolvedStreamUrl = resolvedAlt;
                        await StartMediaInternalAsync(resolvedAlt, token);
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
    }

    private void SetParsedNowPlaying(ParsedNowPlaying parsed)
    {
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
        CancelActiveOperationCts();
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
                    try { vlcToDispose?.Dispose(); } catch { }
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
