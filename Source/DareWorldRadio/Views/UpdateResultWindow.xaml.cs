// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Markup;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

/// <summary>
/// Accessible modal confirmation dialog displayed strictly after a newly updated version
/// has launched and been verified (or if an update failed / rolled back).
/// Automatically focuses the confirmation button and supports Enter, Space, Escape, mouse click, NVDA, and JAWS.
/// </summary>
public partial class UpdateResultWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly string _primaryMessage;
    private readonly string? _detailMessage;
    private readonly bool _isError;

    public bool IsErrorResult => _isError;
    public string DisplayedMessage => _primaryMessage;
    public string ConfirmButtonLabel => ConfirmButton.Content?.ToString() ?? string.Empty;

    public UpdateResultWindow(
        LocalizationService loc,
        AccessibilityService a11y,
        string primaryMessage,
        string? detailMessage = null,
        bool isError = false)
    {
        InitializeComponent();
        _loc = loc;
        _a11y = a11y;
        _primaryMessage = primaryMessage;
        _detailMessage = detailMessage;
        _isError = isError;

        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;

        Title = isError ? loc["Update_ErrorDialogTitle"] : loc["Update_SuccessDialogTitle"];
        ResultMessageText.Text = primaryMessage;
        AutomationProperties.SetName(ResultMessageText, primaryMessage);

        if (!string.IsNullOrWhiteSpace(detailMessage))
        {
            ResultDetailText.Text = detailMessage;
            ResultDetailText.Visibility = Visibility.Visible;
        }

        if (isError)
        {
            StatusGlyphText.Text = "!";
            if (TryFindResource("DangerBrush") is System.Windows.Media.Brush dangerBrush)
            {
                StatusBadgeBorder.Background = dangerBrush;
            }
        }
        else
        {
            StatusGlyphText.Text = "✓";
            if (TryFindResource("SuccessBrush") is System.Windows.Media.Brush successBrush)
            {
                StatusBadgeBorder.Background = successBrush;
            }
        }

        var okText = loc["Btn_Ok"];
        ConfirmButton.Content = okText;
        AutomationProperties.SetName(ConfirmButton, okText);
        AutomationProperties.SetHelpText(ConfirmButton, primaryMessage);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _a11y.PushModalLiveRegions(ResultLivePoliteText, ResultLiveAssertiveText);

        // Immediately place keyboard focus on the confirmation button for NVDA / JAWS / keyboard users
        FocusConfirmButton();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, FocusConfirmButton);

        var announcement = string.IsNullOrWhiteSpace(_detailMessage)
            ? _primaryMessage
            : $"{_primaryMessage} {_detailMessage}";

        if (_isError)
            _a11y.AnnounceError(announcement);
        else
            _a11y.Announce(announcement, assertive: true);
    }

    private void FocusConfirmButton()
    {
        ConfirmButton.Focus();
        Keyboard.Focus(ConfirmButton);
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _a11y.PopModalLiveRegions(ResultLivePoliteText, ResultLiveAssertiveText);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space or Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            ConfirmAndClose();
        }
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        ConfirmAndClose();
    }

    private void ConfirmAndClose()
    {
        try
        {
            DialogResult = true;
        }
        catch (InvalidOperationException)
        {
            Close();
        }
    }
}
