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
    private readonly LogService _log;
    private readonly DatabaseService _database;
    private readonly SettingsService _settings;
    private readonly string? _libVlcDirectory;
    private readonly SemaphoreSlim _opLock = new(1, 1);

    private LibVLC? _libVlc;
    private MediaPlayer? _mediaPlayer;
    private Media? _currentMedia;
    private CancellationTokenSource? _reconnectCts;
    private System.Threading.Timer? _elapsedTimer;
    private DateTime _playbackStartedUtc;
    private TimeSpan _accumulatedElapsed = TimeSpan.Zero;
    private int _reconnectAttempt;
    private HashSet<string> _triedStreamUrls = new(StringComparer.OrdinalIgnoreCase);
    private bool _userStopped;
    private bool _isLocalFile;
    private bool _disposed;

    public RadioStation? CurrentStation { get; private set; }
    public string? CurrentLocalFilePath { get; private set; }
    public PlaybackStatus Status { get; private set; } = PlaybackStatus.Stopped;
    public string NowPlaying { get; private set; } = string.Empty;
    public int Volume { get; private set; } = 75;
    public bool IsMuted { get; private set; }
    public TimeSpan Elapsed { get; private set; } = TimeSpan.Zero;
    public bool IsEngineReady => _libVlc is not null && _mediaPlayer is not null;

    public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;
    public event EventHandler<string>? NowPlayingChanged;
    public event EventHandler<TimeSpan>? ElapsedChanged;
    public event EventHandler<int>? VolumeChanged;
    public event EventHandler<bool>? MuteChanged;

    public RadioPlayerService(LogService log, DatabaseService database, SettingsService settings, string? libVlcDirectory = null)
    {
        _log = log;
        _database = database;
        _settings = settings;
        _libVlcDirectory = libVlcDirectory;
        Volume = Math.Clamp(settings.Current.LastVolume, 0, 100);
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
                _libVlc = new LibVLC(
                    "--no-video",
                    "--quiet",
                    "--network-caching=1500",
                    "--http-reconnect",
                    "--audio-resampler=soxr"
                );
                _mediaPlayer = new MediaPlayer(_libVlc)
                {
                    Volume = Volume,
                    Mute = IsMuted
                };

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

        if (!RadioBrowserApiService.IsValidStreamUrl(station.EffectiveStreamUrl))
        {
            RaiseState(PlaybackStatus.Error, station, "Err_InvalidStreamUrl", station.EffectiveStreamUrl);
            return;
        }

        await InitializeAsync(ct);

        CancelPendingReconnect();

        await _opLock.WaitAsync(ct);
        try
        {
            _userStopped = false;
            _isLocalFile = false;
            CurrentLocalFilePath = null;
            _reconnectAttempt = 0;
            _triedStreamUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { station.EffectiveStreamUrl };
            CurrentStation = station;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetNowPlaying(string.Empty);

            RaiseState(PlaybackStatus.Connecting, station, "Status_Connecting");
            await StartMediaInternalAsync(station.EffectiveStreamUrl, ct);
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

        await InitializeAsync(ct);
        CancelPendingReconnect();

        await _opLock.WaitAsync(ct);
        try
        {
            _userStopped = false;
            _isLocalFile = true;
            CurrentLocalFilePath = filePath;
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
                try
                {
                    if (_mediaPlayer.IsPlaying || _mediaPlayer.State == VLCState.Buffering || _mediaPlayer.State == VLCState.Opening)
                    {
                        _mediaPlayer.Stop();
                    }
                }
                catch { }

                DisposeCurrentMedia();

                var media = new Media(_libVlc, filePath, FromType.FromPath);
                media.MetaChanged += OnMediaMetaChanged;
                _currentMedia = media;

                _mediaPlayer.Volume = Volume;
                _mediaPlayer.Mute = IsMuted;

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
                if (_mediaPlayer is not null && _mediaPlayer.IsPlaying)
                {
                    await Task.Run(() => _mediaPlayer.SetPause(true), ct);
                    _accumulatedElapsed += DateTime.UtcNow - _playbackStartedUtc;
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
            await _opLock.WaitAsync(ct);
            try
            {
                if (_mediaPlayer is not null)
                {
                    await Task.Run(() => _mediaPlayer.SetPause(false), ct);
                    _playbackStartedUtc = DateTime.UtcNow;
                    RaiseState(PlaybackStatus.Playing, CurrentStation, "Status_Playing");
                }
            }
            finally
            {
                _opLock.Release();
            }
        }
        else
        {
            await PlayStationAsync(CurrentStation, ct);
        }
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        if (_disposed) return;
        CancelPendingReconnect();

        await _opLock.WaitAsync(ct);
        try
        {
            _userStopped = true;
            _isLocalFile = false;
            CurrentLocalFilePath = null;
            _accumulatedElapsed = TimeSpan.Zero;
            Elapsed = TimeSpan.Zero;
            ElapsedChanged?.Invoke(this, Elapsed);
            SetNowPlaying(string.Empty);

            if (_mediaPlayer is not null)
            {
                await Task.Run(() =>
                {
                    try { _mediaPlayer.Stop(); } catch { }
                }, ct);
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

    private async Task StartMediaInternalAsync(string streamUrl, CancellationToken ct)
    {
        if (_libVlc is null || _mediaPlayer is null) return;

        await Task.Run(() =>
        {
            try
            {
                if (_mediaPlayer.IsPlaying || _mediaPlayer.State == VLCState.Buffering || _mediaPlayer.State == VLCState.Opening)
                {
                    _mediaPlayer.Stop();
                }
            }
            catch { }

            DisposeCurrentMedia();

            var media = new Media(_libVlc, new Uri(streamUrl));
            media.AddOption(":network-caching=1500");
            media.AddOption(":http-reconnect");
            media.MetaChanged += OnMediaMetaChanged;
            _currentMedia = media;

            _mediaPlayer.Volume = Volume;
            _mediaPlayer.Mute = IsMuted;

            if (!_mediaPlayer.Play(media))
            {
                throw new InvalidOperationException($"LibVLC could not start stream: {streamUrl}");
            }
        }, ct);
    }

    private void OnMediaOpening(object? sender, EventArgs e)
    {
        if (_userStopped) return;
        RaiseState(PlaybackStatus.Connecting, CurrentStation, "Status_Connecting");
    }

    private void OnMediaBuffering(object? sender, MediaPlayerBufferingEventArgs e)
    {
        if (_userStopped) return;
        if (e.Cache < 100f && Status != PlaybackStatus.Playing)
        {
            RaiseState(PlaybackStatus.Buffering, CurrentStation, "Status_Buffering", $"{(int)e.Cache}%");
        }
    }

    private void OnMediaPlaying(object? sender, EventArgs e)
    {
        if (_userStopped) return;
        _reconnectAttempt = 0;
        _playbackStartedUtc = DateTime.UtcNow;
        RaiseState(PlaybackStatus.Playing, CurrentStation, "Status_Playing");
        ReadCurrentMetadata();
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
        if (_userStopped || _disposed) return;
        if (_isLocalFile)
        {
            _userStopped = true;
            CurrentLocalFilePath = null;
            _isLocalFile = false;
            RaiseState(PlaybackStatus.Stopped, CurrentStation, "Status_Stopped");
            return;
        }
        _log.Warn($"Stream ended unexpectedly for '{CurrentStation?.Name}'.");
        _ = Task.Run(HandleStreamDropAsync);
    }

    private void OnMediaEncounteredError(object? sender, EventArgs e)
    {
        if (_userStopped || _disposed) return;
        if (_isLocalFile)
        {
            _userStopped = true;
            CurrentLocalFilePath = null;
            _isLocalFile = false;
            RaiseState(PlaybackStatus.Error, CurrentStation, "Rec_Err_PlaybackFailed");
            return;
        }
        _log.Warn($"LibVLC encountered playback error for '{CurrentStation?.Name}'.");
        _ = Task.Run(HandleStreamDropAsync);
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

            var nowPlaying = media.Meta(MetadataType.NowPlaying)?.Trim();
            if (!string.IsNullOrWhiteSpace(nowPlaying))
            {
                SetNowPlaying(nowPlaying);
                return;
            }

            var artist = media.Meta(MetadataType.Artist)?.Trim();
            var title = media.Meta(MetadataType.Title)?.Trim();

            if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title))
            {
                SetNowPlaying($"{artist} - {title}");
            }
            else if (!string.IsNullOrWhiteSpace(title) &&
                     !title.Equals(CurrentStation?.Name, StringComparison.OrdinalIgnoreCase) &&
                     !title.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                SetNowPlaying(title);
            }
        }
        catch
        {
            // Ignore transient metadata read errors
        }
    }

    private async Task HandleStreamDropAsync()
    {
        if (_userStopped || _disposed || CurrentStation is null) return;

        var station = CurrentStation;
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
                var delaySeconds = Math.Min(8, _reconnectAttempt * 2);
                RaiseState(PlaybackStatus.Reconnecting, station, "Status_Reconnecting", $"{_reconnectAttempt}/{maxAttempts}");
                _log.Info($"Reconnecting to '{station.Name}' (attempt {_reconnectAttempt}/{maxAttempts}) in {delaySeconds}s...");

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), token);
                if (_userStopped || token.IsCancellationRequested) return;

                await _opLock.WaitAsync(token);
                try
                {
                    if (_userStopped || token.IsCancellationRequested) return;
                    await StartMediaInternalAsync(station.EffectiveStreamUrl, token);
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
                    _triedStreamUrls.Add(candidate.EffectiveStreamUrl);
                    _reconnectAttempt = 0;
                    CurrentStation = candidate;
                    _log.Info($"Switching to alternate stream for '{station.Name}': {candidate.EffectiveStreamUrl}");
                    RaiseState(PlaybackStatus.Reconnecting, candidate, "Status_SwitchingAlternateStream");

                    await _opLock.WaitAsync(token);
                    try
                    {
                        if (_userStopped || token.IsCancellationRequested) return;
                        await StartMediaInternalAsync(candidate.EffectiveStreamUrl, token);
                    }
                    finally
                    {
                        _opLock.Release();
                    }
                    return;
                }
            }

            RaiseState(PlaybackStatus.Error, station, "Err_StreamUnavailable");
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation
        }
        catch (Exception ex)
        {
            _log.Error($"Reconnect/fallback failed for '{station.Name}'.", ex);
            RaiseState(PlaybackStatus.Error, station, "Err_StreamUnavailable");
        }
    }

    private void OnElapsedTick(object? state)
    {
        if (_disposed || Status != PlaybackStatus.Playing) return;
        var current = _accumulatedElapsed + (DateTime.UtcNow - _playbackStartedUtc);
        Elapsed = current;
        ElapsedChanged?.Invoke(this, current);
    }

    private void SetNowPlaying(string value)
    {
        if (string.Equals(NowPlaying, value, StringComparison.Ordinal)) return;
        NowPlaying = value;
        NowPlayingChanged?.Invoke(this, value);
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _userStopped = true;

        CancelPendingReconnect();
        try { _elapsedTimer?.Dispose(); } catch { }

        try
        {
            if (_mediaPlayer is not null)
            {
                _mediaPlayer.Opening -= OnMediaOpening;
                _mediaPlayer.Buffering -= OnMediaBuffering;
                _mediaPlayer.Playing -= OnMediaPlaying;
                _mediaPlayer.Paused -= OnMediaPaused;
                _mediaPlayer.Stopped -= OnMediaStopped;
                _mediaPlayer.EndReached -= OnMediaEndReached;
                _mediaPlayer.EncounteredError -= OnMediaEncounteredError;
                try { _mediaPlayer.Stop(); } catch { }
                _mediaPlayer.Dispose();
            }
        }
        catch { }

        DisposeCurrentMedia();

        try { _libVlc?.Dispose(); } catch { }
        try { _opLock.Dispose(); } catch { }
    }
}
