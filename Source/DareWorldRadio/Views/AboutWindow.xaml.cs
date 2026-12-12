// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class AboutWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly LogService? _log;
    private readonly AccessibilityService? _a11y;
    private readonly Func<Task>? _checkUpdatesAction;

    public AboutWindow(
        LocalizationService loc,
        LogService? log = null,
        AccessibilityService? a11y = null,
        Func<Task>? checkUpdatesAction = null)
    {
        InitializeComponent();
        _loc = loc;
        _log = log;
        _a11y = a11y;
        _checkUpdatesAction = checkUpdatesAction;
        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;
    }

    private void ViewLicenseButton_Click(object sender, RoutedEventArgs e)
    {
        var licenseWindow = new LicenseWindow(_loc, _log) { Owner = this };
        licenseWindow.ShowDialog();
    }

    private void SupportDevelopmentButton_Click(object sender, RoutedEventArgs e)
    {
        var donationWindow = new DonationWindow(_loc, _a11y, _log) { Owner = this };
        donationWindow.ShowDialog();
    }

    private void CommunityButton_Click(object sender, RoutedEventArgs e)
    {
        var communityWindow = new CommunityWindow(_loc, _a11y, _log) { Owner = this };
        communityWindow.ShowDialog();
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_checkUpdatesAction is null)
        {
            LicenseContentProvider.TryOpenExternalUri(UpdateService.OfficialRepoUrl + "/releases", _log);
            return;
        }

        CheckUpdatesButton.IsEnabled = false;
        try
        {
            await _checkUpdatesAction();
        }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    private void ManualDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri(UpdateService.OfficialLatestReleasePageUrl, _log);
        _a11y?.Announce(_loc["Update_Msg_ManualPageOpened"]);
    }

    private void EmailButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri($"mailto:{LicenseContentProvider.AuthorEmail}", _log);
    }

    private void TelegramButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri(LicenseContentProvider.AuthorTelegramUrl, _log);
    }

    private void GitHubButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri(UpdateService.OfficialRepoUrl, _log);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
