// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Runtime.InteropServices;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

/// <summary>
/// Captures Windows hardware multimedia keys and Bluetooth AVRCP media commands
/// (Next Track, Previous Track, Play/Pause, Stop) both when focused (WM_APPCOMMAND)
/// and when minimized/background (RegisterHotKey), AND publishes live Artist, Song Title,
/// Station Name, and PlaybackStatus to Windows 10/11 SystemMediaTransportControls (SMTC)
/// (Quick Settings media card, lock screen, taskbar flyout, Bluetooth AVRCP metadata).
/// </summary>
public sealed class WindowsMediaControlsService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const int WM_APPCOMMAND = 0x0319;

    private const int APPCOMMAND_MEDIA_NEXTTRACK = 11;
    private const int APPCOMMAND_MEDIA_PREVIOUSTRACK = 12;
    private const int APPCOMMAND_MEDIA_STOP = 13;
    private const int APPCOMMAND_MEDIA_PLAY_PAUSE = 14;
    private const int APPCOMMAND_MEDIA_PLAY = 46;
    private const int APPCOMMAND_MEDIA_PAUSE = 47;

    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_MEDIA_NEXT_TRACK = 0xB0;
    private const uint VK_MEDIA_PREV_TRACK = 0xB1;
    private const uint VK_MEDIA_STOP = 0xB2;
    private const uint VK_MEDIA_PLAY_PAUSE = 0xB3;

    private const int HOTKEY_NEXT = 0x4401;
    private const int HOTKEY_PREV = 0x4402;
    private const int HOTKEY_STOP = 0x4403;
    private const int HOTKEY_PLAY_PAUSE = 0x4404;

    // Verified WinRT IIDs from Windows.Media.winmd
    private static readonly Guid IidSmtcInterop = new("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a");
    private static readonly Guid IidSmtc = new("99fa3ff4-1742-42a6-902e-087d41f965ec");

    private const int MediaPlaybackStatusClosed = 0;
    private const int MediaPlaybackStatusChanging = 1;
    private const int MediaPlaybackStatusStopped = 2;
    private const int MediaPlaybackStatusPlaying = 3;
    private const int MediaPlaybackStatusPaused = 4;
    private const int MediaPlaybackTypeMusic = 1;

    private readonly LogService? _log;
    private readonly object _smtcLock = new();
    private IntPtr _hwnd;
    private IntPtr _smtcPtr;
    private bool _hotkeysRegistered;
    private bool _disposed;
    private int _lastSmtcStatus = -1;
    private string? _lastStationName;
    private string? _lastArtist;
    private string? _lastSongTitle;
    private int _smtcUpdateCount;

    public event EventHandler? NextTrackRequested;
    public event EventHandler? PreviousTrackRequested;
    public event EventHandler? PlayPauseRequested;
    public event EventHandler? StopRequested;

    public bool IsSmtcAttached => _smtcPtr != IntPtr.Zero;
    public int SmtcUpdateCount => Volatile.Read(ref _smtcUpdateCount);

    public WindowsMediaControlsService(LogService? log = null)
    {
        _log = log;
    }

    public void Attach(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || _disposed) return;
        _hwnd = hwnd;
        try
        {
            var r1 = RegisterHotKey(hwnd, HOTKEY_NEXT, MOD_NOREPEAT, VK_MEDIA_NEXT_TRACK);
            var r2 = RegisterHotKey(hwnd, HOTKEY_PREV, MOD_NOREPEAT, VK_MEDIA_PREV_TRACK);
            var r3 = RegisterHotKey(hwnd, HOTKEY_STOP, MOD_NOREPEAT, VK_MEDIA_STOP);
            var r4 = RegisterHotKey(hwnd, HOTKEY_PLAY_PAUSE, MOD_NOREPEAT, VK_MEDIA_PLAY_PAUSE);
            _hotkeysRegistered = r1 || r2 || r3 || r4;
            _log?.Info($"Windows hardware/Bluetooth media controls attached (Next={r1}, Prev={r2}, Stop={r3}, PlayPause={r4}).");
        }
        catch (Exception ex)
        {
            _log?.Warn("Could not register global media hotkeys; WM_APPCOMMAND remains active.", ex);
        }

        TryAttachSmtc(hwnd);
    }

    /// <summary>
    /// Updates Windows 10/11 System Media Transport Controls (Quick Settings, lock screen, taskbar flyout)
    /// with the active station name, song artist, song title, and playback state.
    /// </summary>
    public void UpdateSystemMediaDisplay(string? stationName, string? artist, string? songTitle, PlaybackStatus status)
    {
        if (_disposed) return;
        var normStation = stationName?.Trim() ?? string.Empty;
        var normArtist = artist?.Trim() ?? string.Empty;
        var normSong = songTitle?.Trim() ?? string.Empty;
        var smtcStatus = status switch
        {
            PlaybackStatus.Playing => MediaPlaybackStatusPlaying,
            PlaybackStatus.Paused => MediaPlaybackStatusPaused,
            PlaybackStatus.Connecting or PlaybackStatus.Buffering or PlaybackStatus.Reconnecting => MediaPlaybackStatusChanging,
            PlaybackStatus.Stopped or PlaybackStatus.Error => MediaPlaybackStatusStopped,
            _ => MediaPlaybackStatusClosed
        };

        lock (_smtcLock)
        {
            var metadataSame =
                string.Equals(_lastStationName, normStation, StringComparison.Ordinal) &&
                string.Equals(_lastArtist, normArtist, StringComparison.Ordinal) &&
                string.Equals(_lastSongTitle, normSong, StringComparison.Ordinal);

            // Deduplicate identical snapshots to eliminate redundant cross-process Explorer/SMTC COM RPC calls
            if (_lastSmtcStatus == smtcStatus && metadataSame)
                return;

            _lastSmtcStatus = smtcStatus;
            _lastStationName = normStation;
            _lastArtist = normArtist;
            _lastSongTitle = normSong;
            Interlocked.Increment(ref _smtcUpdateCount);

            if (_smtcPtr == IntPtr.Zero) return;
            try
            {
                CallPutInt32(_smtcPtr, 7, smtcStatus);

                // If only PlaybackStatus changed (e.g. Changing -> Playing) with identical metadata,
                // skip redundant DisplayUpdater.Update() Shell IPC to avoid Shell/UIA bursts during NVDA speech.
                if (metadataSame && smtcStatus != MediaPlaybackStatusClosed)
                    return;

                var hr = CallGetPtr(_smtcPtr, 8, out var updaterPtr);
                if (hr < 0 || updaterPtr == IntPtr.Zero) return;
                try
                {
                    if (string.IsNullOrWhiteSpace(normStation) && string.IsNullOrWhiteSpace(normSong))
                    {
                        CallNoArgs(updaterPtr, 16); // ClearAll
                        CallNoArgs(updaterPtr, 17); // Update
                        return;
                    }

                    CallPutInt32(updaterPtr, 7, MediaPlaybackTypeMusic); // put_Type(Music)
                    if (CallGetPtr(updaterPtr, 12, out var musicPropsPtr) >= 0 && musicPropsPtr != IntPtr.Zero)
                    {
                        try
                        {
                            var hasSong = !string.IsNullOrWhiteSpace(normSong);
                            var hasArtist = !string.IsNullOrWhiteSpace(normArtist);
                            var displayTitle = hasSong ? normSong : (string.IsNullOrWhiteSpace(normStation) ? "Dare World Radio" : normStation);
                            var displayArtist = hasArtist
                                ? normArtist
                                : (hasSong ? (string.IsNullOrWhiteSpace(normStation) ? "Dare World Radio" : normStation) : "Dare World Radio");
                            var displayAlbumArtist = string.IsNullOrWhiteSpace(normStation) ? "Dare World Radio" : normStation;

                            PutHString(musicPropsPtr, 7, displayTitle);       // put_Title
                            PutHString(musicPropsPtr, 9, displayAlbumArtist); // put_AlbumArtist
                            PutHString(musicPropsPtr, 11, displayArtist);     // put_Artist
                        }
                        finally
                        {
                            Marshal.Release(musicPropsPtr);
                        }
                    }

                    CallNoArgs(updaterPtr, 17); // Update()
                }
                finally
                {
                    Marshal.Release(updaterPtr);
                }
            }
            catch (Exception ex)
            {
                _log?.Warn($"Could not update Windows SMTC display metadata: {ex.Message}");
            }
        }
    }

    private void TryAttachSmtc(IntPtr hwnd)
    {
        lock (_smtcLock)
        {
            if (_smtcPtr != IntPtr.Zero || _disposed) return;
            IntPtr hClassName = IntPtr.Zero;
            IntPtr interopPtr = IntPtr.Zero;
            try
            {
                const string className = "Windows.Media.SystemMediaTransportControls";
                if (WindowsCreateString(className, (uint)className.Length, out hClassName) < 0 || hClassName == IntPtr.Zero)
                    return;

                var interopIid = IidSmtcInterop;
                if (RoGetActivationFactory(hClassName, ref interopIid, out interopPtr) < 0 || interopPtr == IntPtr.Zero)
                    return;

                var smtcIid = IidSmtc;
                var hr = CallGetForWindow(interopPtr, hwnd, ref smtcIid, out var smtcPtr);
                if (hr < 0 || smtcPtr == IntPtr.Zero)
                    return;

                _smtcPtr = smtcPtr;
                CallPutByte(_smtcPtr, 11, 1); // put_IsEnabled(true)
                CallPutByte(_smtcPtr, 13, 1); // put_IsPlayEnabled(true)
                CallPutByte(_smtcPtr, 15, 1); // put_IsStopEnabled(true)
                CallPutByte(_smtcPtr, 17, 1); // put_IsPauseEnabled(true)
                CallPutByte(_smtcPtr, 25, 1); // put_IsPreviousEnabled(true)
                CallPutByte(_smtcPtr, 27, 1); // put_IsNextEnabled(true)
                _log?.Info("Windows SystemMediaTransportControls (SMTC) attached for live track metadata display.");
            }
            catch (Exception ex)
            {
                _log?.Warn($"Windows SMTC not available in this session: {ex.Message}");
            }
            finally
            {
                if (interopPtr != IntPtr.Zero) Marshal.Release(interopPtr);
                if (hClassName != IntPtr.Zero) WindowsDeleteString(hClassName);
            }
        }
    }

    public bool HandleWindowMessage(int msg, IntPtr wParam, IntPtr lParam)
    {
        if (_disposed) return false;

        if (msg == WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case HOTKEY_NEXT:
                    NextTrackRequested?.Invoke(this, EventArgs.Empty);
                    return true;
                case HOTKEY_PREV:
                    PreviousTrackRequested?.Invoke(this, EventArgs.Empty);
                    return true;
                case HOTKEY_STOP:
                    StopRequested?.Invoke(this, EventArgs.Empty);
                    return true;
                case HOTKEY_PLAY_PAUSE:
                    PlayPauseRequested?.Invoke(this, EventArgs.Empty);
                    return true;
            }
        }
        else if (msg == WM_APPCOMMAND)
        {
            var cmd = ((int)((long)lParam >> 16)) & 0x0FFF;
            switch (cmd)
            {
                case APPCOMMAND_MEDIA_NEXTTRACK:
                    NextTrackRequested?.Invoke(this, EventArgs.Empty);
                    return true;
                case APPCOMMAND_MEDIA_PREVIOUSTRACK:
                    PreviousTrackRequested?.Invoke(this, EventArgs.Empty);
                    return true;
                case APPCOMMAND_MEDIA_STOP:
                    StopRequested?.Invoke(this, EventArgs.Empty);
                    return true;
                case APPCOMMAND_MEDIA_PLAY_PAUSE:
                case APPCOMMAND_MEDIA_PLAY:
                case APPCOMMAND_MEDIA_PAUSE:
                    PlayPauseRequested?.Invoke(this, EventArgs.Empty);
                    return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        lock (_smtcLock)
        {
            if (_smtcPtr != IntPtr.Zero)
            {
                try
                {
                    CallPutInt32(_smtcPtr, 7, MediaPlaybackStatusClosed);
                    CallPutByte(_smtcPtr, 11, 0);
                }
                catch { }
                try { Marshal.Release(_smtcPtr); } catch { }
                _smtcPtr = IntPtr.Zero;
            }
        }
        if (_hwnd != IntPtr.Zero && _hotkeysRegistered)
        {
            try { UnregisterHotKey(_hwnd, HOTKEY_NEXT); } catch { }
            try { UnregisterHotKey(_hwnd, HOTKEY_PREV); } catch { }
            try { UnregisterHotKey(_hwnd, HOTKEY_STOP); } catch { }
            try { UnregisterHotKey(_hwnd, HOTKEY_PLAY_PAUSE); } catch { }
        }
        _hwnd = IntPtr.Zero;
        _hotkeysRegistered = false;
    }

    private static unsafe int CallGetForWindow(IntPtr interopPtr, IntPtr hwnd, ref Guid riid, out IntPtr ppv)
    {
        var vtbl = *(IntPtr**)interopPtr;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)vtbl[6];
        IntPtr result = IntPtr.Zero;
        fixed (Guid* pGuid = &riid)
        {
            var hr = fn(interopPtr, hwnd, pGuid, &result);
            ppv = result;
            return hr;
        }
    }

    private static unsafe int CallPutInt32(IntPtr comPtr, int slot, int value)
    {
        var vtbl = *(IntPtr**)comPtr;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, int, int>)vtbl[slot];
        return fn(comPtr, value);
    }

    private static unsafe int CallPutByte(IntPtr comPtr, int slot, byte value)
    {
        var vtbl = *(IntPtr**)comPtr;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, byte, int>)vtbl[slot];
        return fn(comPtr, value);
    }

    private static unsafe int CallGetPtr(IntPtr comPtr, int slot, out IntPtr outPtr)
    {
        var vtbl = *(IntPtr**)comPtr;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)vtbl[slot];
        IntPtr result = IntPtr.Zero;
        var hr = fn(comPtr, &result);
        outPtr = result;
        return hr;
    }

    private static unsafe int CallNoArgs(IntPtr comPtr, int slot)
    {
        var vtbl = *(IntPtr**)comPtr;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, int>)vtbl[slot];
        return fn(comPtr);
    }

    private static unsafe void PutHString(IntPtr comPtr, int slot, string value)
    {
        IntPtr hstr = IntPtr.Zero;
        try
        {
            if (WindowsCreateString(value, (uint)value.Length, out hstr) >= 0)
            {
                var vtbl = *(IntPtr**)comPtr;
                var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)vtbl[slot];
                fn(comPtr, hstr);
            }
        }
        finally
        {
            if (hstr != IntPtr.Zero) WindowsDeleteString(hstr);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);

    [DllImport("combase.dll", PreserveSig = true, CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string sourceString, uint length, out IntPtr hstring);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int WindowsDeleteString(IntPtr hstring);
}
