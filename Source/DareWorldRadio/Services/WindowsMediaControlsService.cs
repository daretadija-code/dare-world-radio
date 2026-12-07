using System.Runtime.InteropServices;

namespace DareWorldRadio.Services;

/// <summary>
/// Captures Windows hardware multimedia keys and Bluetooth AVRCP media commands
/// (Next Track, Previous Track, Play/Pause, Stop) both when the window is focused
/// (WM_APPCOMMAND) and when minimized to tray / in the background (RegisterHotKey).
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

    private readonly LogService? _log;
    private IntPtr _hwnd;
    private bool _hotkeysRegistered;
    private bool _disposed;

    public event EventHandler? NextTrackRequested;
    public event EventHandler? PreviousTrackRequested;
    public event EventHandler? PlayPauseRequested;
    public event EventHandler? StopRequested;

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
