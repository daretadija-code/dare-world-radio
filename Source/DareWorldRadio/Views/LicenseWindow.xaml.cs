// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class LicenseWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly LogService? _log;

    public LicenseWindow(LocalizationService loc, LogService? log = null)
    {
        InitializeComponent();
        _loc = loc;
        _log = log;
        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;
        LicenseTextBox.Text = LicenseContentProvider.GetLicenseText(loc.CurrentLanguageCode);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LicenseTextBox.Focus();
        LicenseTextBox.CaretIndex = 0;
    }

    private void EmailButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri($"mailto:{LicenseContentProvider.AuthorEmail}", _log);
    }

    private void TelegramButton_Click(object sender, RoutedEventArgs e)
    {
        LicenseContentProvider.TryOpenExternalUri(LicenseContentProvider.AuthorTelegramUrl, _log);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
