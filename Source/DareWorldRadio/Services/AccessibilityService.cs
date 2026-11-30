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
    private TextBlock? _politeRegion;
    private TextBlock? _assertiveRegion;
    private string _lastAnnouncement = string.Empty;
    private DateTime _lastAnnouncementUtc = DateTime.MinValue;

    public AccessibilityService(SettingsService settings)
    {
        _settings = settings;
    }

    public void RegisterLiveRegions(TextBlock politeRegion, TextBlock assertiveRegion)
    {
        _politeRegion = politeRegion;
        _assertiveRegion = assertiveRegion;
    }

    public void Announce(string message, bool assertive = false)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (!_settings.Current.AccessibleNotificationsEnabled && !assertive) return;

        var now = DateTime.UtcNow;
        if (message == _lastAnnouncement && (now - _lastAnnouncementUtc).TotalMilliseconds < 800)
            return;

        _lastAnnouncement = message;
        _lastAnnouncementUtc = now;

        var app = System.Windows.Application.Current;
        if (app is null) return;

        app.Dispatcher.BeginInvoke(() =>
        {
            var target = assertive ? _assertiveRegion : _politeRegion;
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
