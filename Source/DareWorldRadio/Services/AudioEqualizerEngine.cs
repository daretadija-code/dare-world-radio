// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Globalization;
using System.Runtime.InteropServices;
using DareWorldRadio.Models;
using LibVLCSharp.Shared;
using NAudio.CoreAudioApi;

namespace DareWorldRadio.Services;

/// <summary>
/// Real-time Windows audio DSP controller for Dare World Radio:
/// - True 10-band LibVLC Equalizer mapped accurately from UI octave bands (31 Hz..16 kHz)
///   onto LibVLC's ISO bands (60 Hz..16 kHz) using log-frequency interpolation so vocals/midrange remain natural.
/// - Preamp + Bass/Mid/Treble + Bass Boost + Loudness contour applied LIVE off the native callback thread.
/// - Per-application Left/Right Balance (-100..+100) via Windows WASAPI IChannelAudioVolume scoped ONLY to this process.
/// - Virtual Surround (LibVLC stereo_widen filter) and Mono/Stereo output control via LibVLC media options &amp; audio channels.
/// </summary>
public sealed class AudioEqualizerEngine : IDisposable
{
    /// <summary>
    /// Exact center frequencies (Hz) of LibVLC 3.0's built-in 10-band ISO equalizer (libequalizer_plugin.dll).
    /// </summary>
    public static readonly float[] LibVlcIsoBandFrequenciesHz =
    [
        60f, 170f, 310f, 600f, 1000f, 3000f, 6000f, 12000f, 14000f, 16000f
    ];

    private readonly LogService _log;
    private readonly object _eqLock = new();
    private Equalizer? _vlcEqualizer;
    private EqualizerSettings _current = new();
    private bool _hasAppliedEqualizer;
    private string _lastAppliedEqSignature = string.Empty;
    private AudioOutputChannel _lastAppliedChannel = AudioOutputChannel.Stereo;
    private int _lastAppliedBalance;
    private bool _disposed;

    public AudioEqualizerEngine(LogService log)
    {
        _log = log;
    }

    public EqualizerSettings CurrentSettings => _current.Clone();

    /// <summary>
    /// Returns true only when active DSP/balance settings actually need a post-start sync once WASAPI opens.
    /// When EQ is disabled and balance is centered (0), returns false so live playback is never disturbed.
    /// </summary>
    public static bool RequiresPostPlayApply(EqualizerSettings? settings)
    {
        if (settings is null) return false;
        return settings.Enabled || settings.Balance != 0;
    }

    /// <summary>
    /// Resets cached native player state (e.g. if a new MediaPlayer instance is initialized).
    /// </summary>
    public void ResetAppliedState()
    {
        lock (_eqLock)
        {
            _hasAppliedEqualizer = false;
            _lastAppliedEqSignature = string.Empty;
            _lastAppliedChannel = AudioOutputChannel.Stereo;
            _lastAppliedBalance = 0;
        }
    }

    /// <summary>
    /// Maps 10 UI octave-band dB values (31, 62, 125, 250, 500, 1k, 2k, 4k, 8k, 16k Hz) onto
    /// LibVLC's 10 ISO center frequencies (60, 170, 310, 600, 1k, 3k, 6k, 12k, 14k, 16k Hz)
    /// using log-frequency linear interpolation so bass/mid/vocal bands land on their true frequencies.
    /// </summary>
    public static float[] MapUiBandsToLibVlcIsoBands(float[] uiBands)
    {
        var result = new float[LibVlcIsoBandFrequenciesHz.Length];
        if (uiBands is null || uiBands.Length == 0) return result;

        var srcFreqs = EqualizerPresets.BandFrequenciesHz;
        var count = Math.Min(uiBands.Length, srcFreqs.Length);

        for (var i = 0; i < LibVlcIsoBandFrequenciesHz.Length; i++)
        {
            var targetFreq = LibVlcIsoBandFrequenciesHz[i];
            if (targetFreq <= srcFreqs[0])
            {
                result[i] = Math.Clamp(uiBands[0], -20f, 20f);
                continue;
            }
            if (targetFreq >= srcFreqs[count - 1])
            {
                result[i] = Math.Clamp(uiBands[count - 1], -20f, 20f);
                continue;
            }

            var logTarget = MathF.Log2(targetFreq);
            for (var j = 0; j < count - 1; j++)
            {
                if (targetFreq >= srcFreqs[j] && targetFreq <= srcFreqs[j + 1])
                {
                    var logLow = MathF.Log2(srcFreqs[j]);
                    var logHigh = MathF.Log2(srcFreqs[j + 1]);
                    var t = (logTarget - logLow) / (logHigh - logLow);
                    var interpolated = uiBands[j] + (uiBands[j + 1] - uiBands[j]) * t;
                    result[i] = Math.Clamp(interpolated, -20f, 20f);
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Returns true if toggling Virtual Surround, Mono/Stereo, Volume Normalization, or enabling EQ alongside
    /// other media audio filters requires re-applying LibVLC media-level audio filter options.
    /// </summary>
    public bool NeedsMediaFilterRestart(EqualizerSettings next, bool prevVolumeNormalization = false, bool nextVolumeNormalization = false)
    {
        var prevSurround = _current.Enabled && _current.VirtualSurroundEnabled && _current.OutputMode == AudioOutputMode.Stereo;
        var nextSurround = next.Enabled && next.VirtualSurroundEnabled && next.OutputMode == AudioOutputMode.Stereo;
        var prevMono = _current.OutputMode == AudioOutputMode.Mono;
        var nextMono = next.OutputMode == AudioOutputMode.Mono;
        var hasOtherMediaFilter = prevSurround || nextSurround || prevMono || nextMono || prevVolumeNormalization || nextVolumeNormalization;
        var eqToggleWithOtherFilter = hasOtherMediaFilter && (_current.Enabled != next.Enabled);
        return prevSurround != nextSurround || prevMono != nextMono || prevVolumeNormalization != nextVolumeNormalization || eqToggleWithOtherFilter;
    }

    /// <summary>
    /// Attaches LibVLC media-level DSP filter options (Equalizer, Virtual Surround &amp; Mono downmix)
    /// before starting a stream. When EQ is disabled and output is Stereo, attaches ZERO filters so
    /// the original decoded audio signal passes through untouched.
    /// </summary>
    /// <summary>
    /// Synchronizes only per-app WASAPI left/right balance once WASAPI opens, without touching
    /// LibVLC's SetEqualizer/SetChannel (which would otherwise trigger AOUT_RESTART_OUTPUT
    /// when equalizer was already configured via media options before playback started).
    /// </summary>
    public void SyncPostPlayWasapiBalanceOnly(EqualizerSettings settings)
    {
        if (_disposed) return;
        settings.EnsureValidDefaults();
        int targetBalance;
        lock (_eqLock)
        {
            targetBalance = Math.Clamp(settings.Balance, -100, 100);
            if (targetBalance == 0 && _lastAppliedBalance == 0) return;
        }
        ApplyPerAppWasapiBalance(targetBalance);
    }

    public void ConfigureMediaOptions(Media media, EqualizerSettings settings, bool volumeNormalizationEnabled = false)
    {
        settings.EnsureValidDefaults();
        var filters = new List<string>();

        if (settings.Enabled)
        {
            filters.Add("equalizer");
            var vlcBands = MapUiBandsToLibVlcIsoBands(settings.ComputeEffective10Bands());
            var effectivePreamp = settings.ComputeEffectivePreampDb();
            media.AddOption($":equalizer-preamp={effectivePreamp.ToString("0.00", CultureInfo.InvariantCulture)}");
            var bandsStr = string.Join(' ', vlcBands.Select(b => b.ToString("0.00", CultureInfo.InvariantCulture)));
            media.AddOption($":equalizer-bands={bandsStr}");
            lock (_eqLock)
            {
                _current = settings.Clone();
                _hasAppliedEqualizer = true;
                _lastAppliedEqSignature = BuildEqSignature(effectivePreamp, vlcBands);
            }
        }

        if (volumeNormalizationEnabled)
        {
            // Gentle, clip-safe LibVLC volume normalization reducing loudness jumps between radio stations
            // without introducing distortion or clipping (max level 0.85 leaves headroom).
            filters.Add("normvol");
            media.AddOption(":norm-buff-size=20");
            media.AddOption(":norm-max-level=0.85");
        }

        if (settings.Enabled && settings.VirtualSurroundEnabled && settings.OutputMode == AudioOutputMode.Stereo)
        {
            filters.Add("stereo_widen");
            var strength = Math.Clamp(settings.VirtualSurroundStrength / 100.0, 0.05, 1.0);
            var crossfeed = (0.15 + strength * 0.45).ToString("0.00", CultureInfo.InvariantCulture);
            var feedback = (0.15 + strength * 0.45).ToString("0.00", CultureInfo.InvariantCulture);
            media.AddOption($":stereo-widen-crossfeed={crossfeed}");
            media.AddOption($":stereo-widen-feedback={feedback}");
        }

        if (settings.OutputMode == AudioOutputMode.Mono)
        {
            // LibVLC remap audio filter mixes Left+Right equally to both speakers (true Mono downmix)
            filters.Add("remap");
            media.AddOption(":remap-normalize");
            media.AddOption(":aout-remap-channel-left=0");
            media.AddOption(":aout-remap-channel-right=0");
        }

        if (filters.Count > 0)
        {
            media.AddOption($":audio-filter={string.Join(':', filters)}");
        }
    }

    /// <summary>
    /// Applies the 10-band Equalizer, Preamp, Bass/Mid/Treble, Bass Boost, Loudness, and per-app Balance LIVE.
    /// Avoids redundant native LibVLC UnsetEqualizer/SetChannel calls and unnecessary WASAPI session walks
    /// because calling SetChannel/UnsetEqualizer on an active WASAPI stream triggers AOUT_RESTART_OUTPUT
    /// ("restart requested (7)"), causing audible 140-950 ms dropouts on live internet radio streams.
    /// </summary>
    public void ApplyLive(MediaPlayer? mediaPlayer, EqualizerSettings settings, bool forceWasapiBalanceSync = false, bool forceEqualizerReapply = false)
    {
        if (_disposed) return;
        settings.EnsureValidDefaults();
        int targetBalance;
        bool shouldSyncBalance;
        lock (_eqLock)
        {
            _current = settings.Clone();
            ApplyLibVlcEqualizerLocked(mediaPlayer, _current, forceEqualizerReapply);
            ApplyLibVlcChannelModeLocked(mediaPlayer, _current);
            targetBalance = Math.Clamp(_current.Balance, -100, 100);
            shouldSyncBalance = targetBalance != _lastAppliedBalance || (forceWasapiBalanceSync && targetBalance != 0);
        }

        if (shouldSyncBalance)
        {
            ApplyPerAppWasapiBalance(targetBalance);
        }
    }

    private void ApplyLibVlcEqualizerLocked(MediaPlayer? mediaPlayer, EqualizerSettings settings, bool forceReapply)
    {
        if (mediaPlayer is null) return;
        try
        {
            if (!settings.Enabled)
            {
                if (_hasAppliedEqualizer)
                {
                    mediaPlayer.UnsetEqualizer();
                    _hasAppliedEqualizer = false;
                    _lastAppliedEqSignature = string.Empty;
                    _log.Info("LibVLC equalizer disabled (UnsetEqualizer applied).");
                }
                return;
            }

            var uiEffectiveBands = settings.ComputeEffective10Bands();
            var vlcBands = MapUiBandsToLibVlcIsoBands(uiEffectiveBands);
            var effectivePreamp = settings.ComputeEffectivePreampDb();
            var signature = BuildEqSignature(effectivePreamp, vlcBands);

            if (!forceReapply && _hasAppliedEqualizer && string.Equals(signature, _lastAppliedEqSignature, StringComparison.Ordinal))
            {
                return;
            }

            _vlcEqualizer ??= new Equalizer();
            _vlcEqualizer.SetPreamp(effectivePreamp);
            var bandCount = (int)Math.Min(_vlcEqualizer.BandCount, (uint)vlcBands.Length);
            for (var i = 0; i < bandCount; i++)
            {
                _vlcEqualizer.SetAmp(vlcBands[i], (uint)i);
            }

            var applied = mediaPlayer.SetEqualizer(_vlcEqualizer);
            if (!applied)
            {
                _log.Warn("LibVLC SetEqualizer returned false; retrying with fresh Equalizer instance.");
                try { _vlcEqualizer.Dispose(); } catch { }
                _vlcEqualizer = new Equalizer();
                _vlcEqualizer.SetPreamp(effectivePreamp);
                for (var i = 0; i < bandCount; i++)
                {
                    _vlcEqualizer.SetAmp(vlcBands[i], (uint)i);
                }
                applied = mediaPlayer.SetEqualizer(_vlcEqualizer);
                if (!applied)
                {
                    _log.Warn("LibVLC SetEqualizer retry also returned false.");
                }
            }

            if (applied)
            {
                _hasAppliedEqualizer = true;
                _lastAppliedEqSignature = signature;
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not apply LibVLC equalizer settings.", ex);
        }
    }

    private static string BuildEqSignature(float preampDb, float[] vlcBands)
    {
        var sb = new System.Text.StringBuilder(96);
        sb.Append(preampDb.ToString("0.00", CultureInfo.InvariantCulture));
        for (var i = 0; i < vlcBands.Length; i++)
        {
            sb.Append('|').Append(vlcBands[i].ToString("0.00", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    private void ApplyLibVlcChannelModeLocked(MediaPlayer? mediaPlayer, EqualizerSettings settings)
    {
        if (mediaPlayer is null) return;
        try
        {
            // LibVLC is initialized with --stereo-mode=1 and Mono downmix is handled cleanly via media-level remap filter.
            // Calling mediaPlayer.SetChannel() redundantly while already in Stereo forces AOUT_RESTART_OUTPUT ("restart requested (7)")
            // in LibVLC 3.0.x, causing audible silence gaps and buffer flushes on live radio streams.
            if (settings.OutputMode == AudioOutputMode.Stereo && _lastAppliedChannel != AudioOutputChannel.Stereo)
            {
                mediaPlayer.SetChannel(AudioOutputChannel.Stereo);
                _lastAppliedChannel = AudioOutputChannel.Stereo;
            }
        }
        catch
        {
            // Channel mode can only be changed once audio output is active; safe no-op otherwise
        }
    }

    /// <summary>
    /// Adjusts Left/Right audio balance ONLY for Dare World Radio's own Windows WASAPI session.
    /// Never modifies system-wide balance or other applications.
    /// </summary>
    public void ApplyPerAppWasapiBalance(int balance)
    {
        try
        {
            var clamped = Math.Clamp(balance, -100, 100);
            var norm = clamped / 100f; // -1.0 (Full Left) .. 0.0 (Center) .. +1.0 (Full Right)
            var leftGain = norm > 0f ? Math.Clamp(1f - norm, 0f, 1f) : 1f;
            var rightGain = norm < 0f ? Math.Clamp(1f + norm, 0f, 1f) : 1f;

            var pid = (uint)Environment.ProcessId;
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var sessions = device.AudioSessionManager.Sessions;
            var updatedSession = false;
            for (var i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                if (session.GetProcessID != pid) continue;

                // Access underlying COM IChannelAudioVolume from NAudio's SimpleAudioVolume/Session via reflection-free QI
                var simpleVolProp = session.GetType().GetProperty("SimpleAudioVolume");
                var simpleVol = simpleVolProp?.GetValue(session);
                if (simpleVol is null) continue;

                var comField = simpleVol.GetType().GetField("simpleAudioVolume", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var comObj = comField?.GetValue(simpleVol);
                if (comObj is null) continue;

                var unk = Marshal.GetIUnknownForObject(comObj);
                try
                {
                    var iid = new Guid("1C158861-B533-4B30-B1CF-E853E51C59B8");
                    if (Marshal.QueryInterface(unk, in iid, out var chPtr) == 0 && chPtr != IntPtr.Zero)
                    {
                        try
                        {
                            var channelVol = (IChannelAudioVolume)Marshal.GetObjectForIUnknown(chPtr);
                            if (channelVol.GetChannelCount(out var chCount) == 0 && chCount >= 2)
                            {
                                var ctx = Guid.Empty;
                                channelVol.SetChannelVolume(0, leftGain, in ctx);
                                channelVol.SetChannelVolume(1, rightGain, in ctx);
                                updatedSession = true;
                            }
                        }
                        finally
                        {
                            Marshal.Release(chPtr);
                        }
                    }
                }
                finally
                {
                    Marshal.Release(unk);
                }
            }

            if (updatedSession || clamped == 0)
            {
                lock (_eqLock)
                {
                    _lastAppliedBalance = clamped;
                }
            }
        }
        catch
        {
            // Headless CI / systems without active audio render endpoint: safe no-op
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _vlcEqualizer?.Dispose(); } catch { }
        _vlcEqualizer = null;
    }

    [ComImport]
    [Guid("1C158861-B533-4B30-B1CF-E853E51C59B8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IChannelAudioVolume
    {
        [PreserveSig]
        int GetChannelCount(out uint dwCount);

        [PreserveSig]
        int SetChannelVolume(uint dwIndex, float fLevel, in Guid eventContext);

        [PreserveSig]
        int GetChannelVolume(uint dwIndex, out float pfLevel);

        [PreserveSig]
        int SetAllVolumes(uint dwCount, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] pfVolumes, in Guid eventContext);

        [PreserveSig]
        int GetAllVolumes(uint dwCount, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] pfVolumes);
    }
}
