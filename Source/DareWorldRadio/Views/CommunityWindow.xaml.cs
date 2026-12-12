// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class CommunityWindow : Window
{
    public const string OfficialTelegramGroupUrl = "https://t.me/+ytDHHPW48pRjMThk";
    public const string OfficialWhatsAppGroupUrl = "https://chat.whatsapp.com/FrdnigqhG9f3KFZfP42CTi";

    private readonly LocalizationService _loc;
    private readonly AccessibilityService? _a11y;
    private readonly LogService? _log;
    private readonly Func<string, bool> _openUri;

    public CommunityWindow(
        LocalizationService loc,
        AccessibilityService? a11y = null,
        LogService? log = null,
        Func<string, bool>? openUri = null)
    {
        InitializeComponent();
        _loc = loc;
        _a11y = a11y;
        _log = log;
        _openUri = openUri ?? (uri => LicenseContentProvider.TryOpenExternalUri(uri, _log));
        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;
        Title = _loc["Community_WindowTitle"];

        CommunityWelcomeTextBox.Text = _loc["Community_WelcomeText"];
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        JoinTelegramButton.Focus();
    }

    public bool OpenTelegramGroup()
    {
        var ok = _openUri(OfficialTelegramGroupUrl);
        if (ok)
        {
            var msg = _loc["Community_Msg_TelegramOpened"];
            StatusText.Text = msg;
            StatusText.Visibility = Visibility.Visible;
            _a11y?.Announce(msg);
        }
        else
        {
            var msg = _loc["Community_Err_OpenFailed"];
            StatusText.Text = msg;
            StatusText.Visibility = Visibility.Visible;
            _a11y?.AnnounceError(msg);
        }
        return ok;
    }

    public bool OpenWhatsAppGroup()
    {
        var ok = _openUri(OfficialWhatsAppGroupUrl);
        if (ok)
        {
            var msg = _loc["Community_Msg_WhatsAppOpened"];
            StatusText.Text = msg;
            StatusText.Visibility = Visibility.Visible;
            _a11y?.Announce(msg);
        }
        else
        {
            var msg = _loc["Community_Err_OpenFailed"];
            StatusText.Text = msg;
            StatusText.Visibility = Visibility.Visible;
            _a11y?.AnnounceError(msg);
        }
        return ok;
    }

    private void JoinTelegramButton_Click(object sender, RoutedEventArgs e)
    {
        OpenTelegramGroup();
    }

    private void JoinWhatsAppButton_Click(object sender, RoutedEventArgs e)
    {
        OpenWhatsAppGroup();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
