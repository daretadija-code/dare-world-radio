// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class ShareStationWindow : Window
{
    private readonly RadioStation _station;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly LogService _log;
    private readonly string _shareMessage;
    private readonly string _deepLink;

    public ShareStationWindow(
        RadioStation station,
        LocalizationService loc,
        AccessibilityService a11y,
        LogService log)
    {
        InitializeComponent();
        _station = station;
        _loc = loc;
        _a11y = a11y;
        _log = log;

        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;

        _shareMessage = StationShareService.BuildShareMessage(station, loc);
        _deepLink = StationShareService.BuildDeepLink(station);

        Title = loc["Share_WindowTitle"];
        AutomationProperties.SetName(this, Title);

        ShareHeadingText.Text = $"{loc["Share_WindowTitle"]}: {station.Name}";
        ShareHintText.Text = loc["Share_Hint"];
        ShareMessageTextBox.Text = _shareMessage;
        AutomationProperties.SetName(ShareMessageTextBox, loc["Share_MessageBoxLabel"]);

        SetButtonText(CopyShareMessageButton, loc["Share_Btn_CopyMessage"]);
        SetButtonText(ShareTelegramButton, loc["Share_Btn_Telegram"]);
        SetButtonText(ShareWhatsAppButton, loc["Share_Btn_WhatsApp"]);
        SetButtonText(ShareEmailButton, loc["Share_Btn_Email"]);
        SetButtonText(CopyDeepLinkButton, loc["Share_Btn_CopyDeepLink"]);
        SetButtonText(CloseShareButton, loc["Btn_Close"]);

        Loaded += (_, _) => CopyShareMessageButton.Focus();
    }

    private static void SetButtonText(System.Windows.Controls.Button button, string label)
    {
        button.Content = label;
        AutomationProperties.SetName(button, label);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void CopyShareMessageButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(_shareMessage);
            var msg = _loc["Share_Msg_Copied"];
            ShareStatusText.Text = msg;
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Warn("Clipboard copy failed in ShareStationWindow.", ex);
        }
    }

    private void CopyDeepLinkButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(_deepLink);
            var msg = _loc["Share_Msg_LinkCopied"];
            ShareStatusText.Text = msg;
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Warn("Clipboard deep link copy failed in ShareStationWindow.", ex);
        }
    }

    private void ShareTelegramButton_Click(object sender, RoutedEventArgs e)
    {
        var url = StationShareService.BuildTelegramShareUrl(_station, _shareMessage);
        if (LicenseContentProvider.TryOpenExternalUri(url, _log))
        {
            var msg = _loc["Share_Msg_Opened"];
            ShareStatusText.Text = msg;
            _a11y.Announce(msg);
        }
    }

    private void ShareWhatsAppButton_Click(object sender, RoutedEventArgs e)
    {
        var url = StationShareService.BuildWhatsAppShareUrl(_shareMessage);
        if (LicenseContentProvider.TryOpenExternalUri(url, _log))
        {
            var msg = _loc["Share_Msg_Opened"];
            ShareStatusText.Text = msg;
            _a11y.Announce(msg);
        }
    }

    private void ShareEmailButton_Click(object sender, RoutedEventArgs e)
    {
        var url = StationShareService.BuildMailtoShareUrl(_station, _shareMessage);
        if (LicenseContentProvider.TryOpenExternalUri(url, _log))
        {
            var msg = _loc["Share_Msg_Opened"];
            ShareStatusText.Text = msg;
            _a11y.Announce(msg);
        }
    }

    private void CloseShareButton_Click(object sender, RoutedEventArgs e) => Close();
}
