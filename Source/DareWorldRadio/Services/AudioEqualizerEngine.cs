using System.Runtime.InteropServices;
using DareWorldRadio.Models;
using LibVLCSharp.Shared;
using NAudio.CoreAudioApi;

namespace DareWorldRadio.Services;

/// <summary>
/// Real-time Windows audio DSP controller for Dare World Radio:
/// - True 10-band LibVLC Equalizer + Preamp + Bass/Mid/Treble + Bass Boost + Loudness contour applied LIVE.
/// - Per-application Left/Right Balance (-100..+100) via Windows WASAPI IChannelAudioVolume scoped ONLY to this process.
/// - Virtual Surround (LibVLC stereo_widen filter) and Mono/Stereo output control via LibVLC media options & audio channels.
/// </summary>
public sealed class AudioEqualizerEngine : IDisposable
{
    private readonly LogService _log;
    private Equalizer? _vlcEqualizer;
    private EqualizerSettings _current = new();
    private bool _disposed;

    public AudioEqualizerEngine(LogService log)
    {
        _log = log;
    }

    public EqualizerSettings CurrentSettings => _current.Clone();

    /// <summary>
    /// Returns true if toggling Virtual Surround or Mono/Stereo requires re-applying LibVLC media audio filters.
    /// </summary>
    public bool NeedsMediaFilterRestart(EqualizerSettings next)
    {
        var prevSurround = _current.Enabled && _current.VirtualSurroundEnabled;
        var nextSurround = next.Enabled && next.VirtualSurroundEnabled;
        var prevMono = _current.OutputMode == AudioOutputMode.Mono;
        var nextMono = next.OutputMode == AudioOutputMode.Mono;
        return prevSurround != nextSurround || prevMono != nextMono;
    }

    /// <summary>
    /// Attaches LibVLC media-level DSP filter options (Virtual Surround & Mono downmix) before starting a stream.
    /// </summary>
    public void ConfigureMediaOptions(Media media, EqualizerSettings settings)
    {
        settings.EnsureValidDefaults();
        var filters = new List<string>();
        if (settings.Enabled && settings.VirtualSurroundEnabled && settings.OutputMode == AudioOutputMode.Stereo)
        {
            filters.Add("stereo_widen");
            var strength = Math.Clamp(settings.VirtualSurroundStrength / 100.0, 0.05, 1.0);
            var crossfeed = (0.15 + strength * 0.45).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            var feedback = (0.15 + strength * 0.45).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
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
    /// </summary>
    public void ApplyLive(MediaPlayer? mediaPlayer, EqualizerSettings settings)
    {
        if (_disposed) return;
        settings.EnsureValidDefaults();
        _current = settings.Clone();

        ApplyLibVlcEqualizer(mediaPlayer, _current);
        ApplyLibVlcChannelMode(mediaPlayer, _current);
        ApplyPerAppWasapiBalance(_current.Balance);
    }

    private void ApplyLibVlcEqualizer(MediaPlayer? mediaPlayer, EqualizerSettings settings)
    {
        if (mediaPlayer is null) return;
        try
        {
            if (!settings.Enabled)
            {
                mediaPlayer.UnsetEqualizer();
                return;
            }

            _vlcEqualizer ??= new Equalizer();
            var effectiveBands = settings.ComputeEffective10Bands();
            var effectivePreamp = settings.ComputeEffectivePreampDb();

            _vlcEqualizer.SetPreamp(effectivePreamp);
            var bandCount = (int)Math.Min(_vlcEqualizer.BandCount, (uint)effectiveBands.Length);
            for (var i = 0; i < bandCount; i++)
            {
                _vlcEqualizer.SetAmp(effectiveBands[i], (uint)i);
            }

            mediaPlayer.SetEqualizer(_vlcEqualizer);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not apply LibVLC equalizer settings.", ex);
        }
    }

    private void ApplyLibVlcChannelMode(MediaPlayer? mediaPlayer, EqualizerSettings settings)
    {
        if (mediaPlayer is null) return;
        try
        {
            // Keep stereo output channel mode clean (Mono downmix is handled via remap filter when active)
            if (settings.OutputMode == AudioOutputMode.Stereo)
            {
                mediaPlayer.SetChannel(AudioOutputChannel.Stereo);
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
