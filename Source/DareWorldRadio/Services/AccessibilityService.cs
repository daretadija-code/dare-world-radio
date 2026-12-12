// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace DareWorldRadio.Services;

/// <summary>
/// Raises UI Automation LiveRegionChanged events so NVDA and JAWS announce
/// playback changes, errors, search counts, and notifications immediately without stealing focus.
/// </summary>
public sealed class AccessibilityService
{
    private readonly SettingsService _settings;
    private readonly Stack<(TextBlock Polite, TextBlock Assertive)> _modalRegions = new();
    private TextBlock? _politeRegion;
    private TextBlock? _assertiveRegion;
    private string _lastAnnouncement = string.Empty;
    private DateTime _lastAnnouncementUtc = DateTime.MinValue;

    public string LastAnnouncement => _lastAnnouncement;
    public event Action<string, bool>? Announced;

    public AccessibilityService(SettingsService settings)
    {
        _settings = settings;
    }

    public void RegisterLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        _politeRegion = politeRegion;
        _assertiveRegion = assertiveRegion;
    }

    /// <summary>
    /// Temporarily routes UIA LiveRegionChanged events to a modal dialog's own live regions
    /// so NVDA and JAWS announce messages immediately while the owner window is disabled.
    /// </summary>
    public void PushModalLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        _modalRegions.Push((politeRegion, assertiveRegion));
    }

    public void PopModalLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        if (_modalRegions.Count > 0 && _modalRegions.Peek().Polite == politeRegion && _modalRegions.Peek().Assertive == assertiveRegion)
        {
            _modalRegions.Pop();
        }
    }

    public void Announce(string message, bool assertive = false)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (!_settings.Current.AccessibleNotificationsEnabled && !assertive) return;

        var now = DateTime.UtcNow;
        if (message == _lastAnnouncement && (now - _lastAnnouncementUtc).TotalMilliseconds < 400)
            return;

        _lastAnnouncement = message;
        _lastAnnouncementUtc = now;
        Announced?.Invoke(message, assertive);

        var app = System.Windows.Application.Current;
        if (app is null) return;

        app.Dispatcher.BeginInvoke(() =>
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
            if (target is null) return;

            // Append invisible space if identical to force screen reader re-announcement
            target.Text = target.Text == message ? message + "\u200B" : message;
            var peer = UIElementAutomationPeer.FromElement(target) ?? UIElementAutomationPeer.CreatePeerForElement(target);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
}
