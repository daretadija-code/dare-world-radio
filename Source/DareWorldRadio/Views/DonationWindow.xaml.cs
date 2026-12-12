// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class DonationWindow : Window
{
    public const string PayPalEmail = "dare.tadija@gmail.com";
    public const string PayPalDonateUrl =
        "https://www.paypal.com/donate/?business=dare.tadija%40gmail.com&no_recurring=0&item_name=Dare+World+Radio&currency_code=EUR";

    private readonly LocalizationService _loc;
    private readonly AccessibilityService? _a11y;
    private readonly LogService? _log;

    public DonationWindow(LocalizationService loc, AccessibilityService? a11y = null, LogService? log = null)
    {
        InitializeComponent();
        _loc = loc;
        _a11y = a11y;
        _log = log;
        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;

        SupportMessageTextBox.Text = _loc["Support_BodyText"];
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        DonatePayPalButton.Focus();
    }

    private void DonatePayPalButton_Click(object sender, RoutedEventArgs e)
    {
        var ok = LicenseContentProvider.TryOpenExternalUri(PayPalDonateUrl, _log);
        if (ok)
        {
            var msg = _loc["Support_Msg_PayPalOpened"];
            CopyStatusText.Text = msg;
            CopyStatusText.Visibility = Visibility.Visible;
            _a11y?.Announce(msg);
        }
        else
        {
            var msg = _loc["Support_Err_PayPalOpenFailed"];
            CopyStatusText.Text = msg;
            CopyStatusText.Visibility = Visibility.Visible;
            _a11y?.AnnounceError(msg);
        }
    }

    private void CopyPayPalButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(PayPalEmail);
            var msg = _loc.Format("Support_Msg_EmailCopied", PayPalEmail);
            CopyStatusText.Text = msg;
            CopyStatusText.Visibility = Visibility.Visible;
            _a11y?.Announce(msg);
        }
        catch (Exception ex)
        {
            _log?.Warn("Could not copy PayPal email to clipboard.", ex);
            var msg = _loc["Msg_SaveError"];
            CopyStatusText.Text = msg;
            CopyStatusText.Visibility = Visibility.Visible;
            _a11y?.AnnounceError(msg);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
