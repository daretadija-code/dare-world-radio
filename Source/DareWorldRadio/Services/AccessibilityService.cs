// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DareWorldRadio.Services;

/// <summary>
/// Raises UI Automation LiveRegionChanged events so NVDA, JAWS, and Narrator announce
/// playback changes, errors, search counts, and notifications immediately without stealing focus.
/// Coalesces rapid polite bursts and dispatches UIA notifications at Background priority with
/// re-entrancy protection so screen readers (especially NVDA) never freeze during station startup.
/// </summary>
public sealed class AccessibilityService : IDisposable
{
    public const int DefaultPoliteCoalesceDelayMs = 120;
    public const int DefaultMinUiaRaiseIntervalMs = 150;

    private readonly SettingsService _settings;
    private readonly object _syncLock = new();
    private readonly Stack<(TextBlock Polite, TextBlock Assertive)> _modalRegions = new();
    private TextBlock? _politeRegion;
    private TextBlock? _assertiveRegion;
    private string _lastAnnouncement = string.Empty;
    private DateTime _lastAnnouncementUtc = DateTime.MinValue;
    private DateTime _lastUiaRaiseUtc = DateTime.MinValue;
    private string? _pendingPoliteMessage;
    private System.Threading.Timer? _politeCoalesceTimer;
    private bool _isRaisingUiaEvent;
    private int _uiaRaiseCount;
    private int _coalescedCount;

    public int PoliteCoalesceDelayMs { get; set; } = DefaultPoliteCoalesceDelayMs;
    public int MinUiaRaiseIntervalMs { get; set; } = DefaultMinUiaRaiseIntervalMs;
    public int UiaRaiseCount => Volatile.Read(ref _uiaRaiseCount);
    public int CoalescedCount => Volatile.Read(ref _coalescedCount);
    public string LastAnnouncement
    {
        get { lock (_syncLock) return _lastAnnouncement; }
    }

    public event Action<string, bool>? Announced;

    public AccessibilityService(SettingsService settings)
    {
        _settings = settings;
    }

    public void RegisterLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        lock (_syncLock)
        {
            _politeRegion = politeRegion;
            _assertiveRegion = assertiveRegion;
        }
    }

    /// <summary>
    /// Temporarily routes UIA LiveRegionChanged events to a modal dialog's own live regions
    /// so NVDA and JAWS announce messages immediately while the owner window is disabled.
    /// </summary>
    public void PushModalLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        lock (_syncLock)
        {
            _modalRegions.Push((politeRegion, assertiveRegion));
        }
    }

    public void PopModalLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        lock (_syncLock)
        {
            if (_modalRegions.Count > 0 && _modalRegions.Peek().Polite == politeRegion && _modalRegions.Peek().Assertive == assertiveRegion)
            {
                _modalRegions.Pop();
            }
        }
    }

    private Dispatcher? ResolveLiveDispatcher(bool assertive)
    {
        lock (_syncLock)
        {
            TextBlock? target;
            if (_modalRegions.Count > 0)
            {
                var top = _modalRegions.Peek();
                target = assertive ? top.Assertive : top.Polite;
            }
            else
            {
                target = assertive ? _assertiveRegion : _politeRegion;
            }
            if (target?.Dispatcher is { } targetDisp &&
                targetDisp.Thread.IsAlive &&
                !targetDisp.HasShutdownStarted &&
                !targetDisp.HasShutdownFinished)
            {
                return targetDisp;
            }
        }

        var app = System.Windows.Application.Current;
        if (app?.Dispatcher is { } appDisp &&
            appDisp.Thread.IsAlive &&
            !appDisp.HasShutdownStarted &&
            !appDisp.HasShutdownFinished)
        {
            return appDisp;
        }
        return null;
    }

    public void Announce(string message, bool assertive = false)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (!_settings.Current.AccessibleNotificationsEnabled && !assertive) return;

        var now = DateTime.UtcNow;
        lock (_syncLock)
        {
            if (message == _lastAnnouncement && (now - _lastAnnouncementUtc).TotalMilliseconds < 400)
                return;

            _lastAnnouncement = message;
            _lastAnnouncementUtc = now;
        }

        Announced?.Invoke(message, assertive);

        var dispatcher = ResolveLiveDispatcher(assertive);
        if (dispatcher is null)
            return;

        if (assertive)
        {
            CancelPendingPoliteLocked();
            ScheduleUiaDispatch(dispatcher, message, assertive: true);
            return;
        }

        // Coalesce rapid polite announcements (e.g. Connecting -> Buffering -> Playing -> NowPlaying)
        // so NVDA's UIA core thread & speech/WASAPI pipeline is never flooded during station startup.
        var delayMs = Math.Clamp(PoliteCoalesceDelayMs, 0, 1000);
        if (delayMs <= 0)
        {
            ScheduleUiaDispatch(dispatcher, message, assertive: false);
            return;
        }

        lock (_syncLock)
        {
            if (_pendingPoliteMessage is not null)
            {
                Interlocked.Increment(ref _coalescedCount);
            }
            _pendingPoliteMessage = message;

            var minGapMs = Math.Clamp(MinUiaRaiseIntervalMs, 0, 1000);
            var elapsedSinceLastRaise = _lastUiaRaiseUtc == DateTime.MinValue
                ? minGapMs
                : (int)Math.Max(0, (DateTime.UtcNow - _lastUiaRaiseUtc).TotalMilliseconds);
            var waitMs = Math.Max(delayMs, Math.Max(0, minGapMs - elapsedSinceLastRaise));

            _politeCoalesceTimer ??= new System.Threading.Timer(OnPoliteCoalesceTimerElapsed, null, Timeout.Infinite, Timeout.Infinite);
            try
            {
                _politeCoalesceTimer.Change(waitMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
                _politeCoalesceTimer = new System.Threading.Timer(OnPoliteCoalesceTimerElapsed, null, waitMs, Timeout.Infinite);
            }
        }
    }

    private void CancelPendingPoliteLocked()
    {
        lock (_syncLock)
        {
            if (_pendingPoliteMessage is not null)
            {
                Interlocked.Increment(ref _coalescedCount);
                _pendingPoliteMessage = null;
            }
            try { _politeCoalesceTimer?.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
        }
    }

    private void OnPoliteCoalesceTimerElapsed(object? state)
    {
        string? messageToRaise;
        lock (_syncLock)
        {
            messageToRaise = _pendingPoliteMessage;
            _pendingPoliteMessage = null;
        }

        if (string.IsNullOrWhiteSpace(messageToRaise)) return;

        var dispatcher = ResolveLiveDispatcher(assertive: false);
        if (dispatcher is null)
            return;

        ScheduleUiaDispatch(dispatcher, messageToRaise, assertive: false);
    }

    private void ScheduleUiaDispatch(Dispatcher dispatcher, string message, bool assertive)
    {
        if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished || !dispatcher.Thread.IsAlive)
            return;

        // Dispatch at Background priority so WPF keyboard input, binding updates, and layout finish
        // cleanly before calling out-of-process UiaRaiseAutomationEvent (prevents UIA/STA deadlocks with NVDA).
        dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_isRaisingUiaEvent || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                return;

            TextBlock? target;
            lock (_syncLock)
            {
                if (_modalRegions.Count > 0)
                {
                    var top = _modalRegions.Peek();
                    target = assertive ? top.Assertive : top.Polite;
                }
                else
                {
                    target = assertive ? _assertiveRegion : _politeRegion;
                }
            }

            if (target is null || !target.IsLoaded || target.Visibility != Visibility.Visible)
                return;

            _isRaisingUiaEvent = true;
            try
            {
                // Append invisible space if identical to force screen reader re-announcement
                target.Text = target.Text == message ? message + "\u200B" : message;
                var peer = UIElementAutomationPeer.FromElement(target) ?? UIElementAutomationPeer.CreatePeerForElement(target);
                if (peer is not null)
                {
                    peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
                    lock (_syncLock)
                    {
                        _lastUiaRaiseUtc = DateTime.UtcNow;
                    }
                    Interlocked.Increment(ref _uiaRaiseCount);
                }
            }
            catch
            {
                // Never allow a transient UIA COM error (e.g. while NVDA restarts) to stall or crash the UI thread.
            }
            finally
            {
                _isRaisingUiaEvent = false;
            }
        });
    }

    public void AnnouncePlayback(string message)
    {
        if (!_settings.Current.AnnouncePlaybackChanges) return;
        Announce(message, assertive: false);
    }

    public void AnnounceSong(string songInfo)
    {
        if (!_settings.Current.AnnounceSongChanges) return;
        if (string.IsNullOrWhiteSpace(songInfo)) return;
        Announce(songInfo, assertive: false);
    }

    public void AnnounceError(string errorMessage)
    {
        Announce(errorMessage, assertive: true);
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            _pendingPoliteMessage = null;
            try { _politeCoalesceTimer?.Dispose(); } catch { }
            _politeCoalesceTimer = null;
        }
    }
}
