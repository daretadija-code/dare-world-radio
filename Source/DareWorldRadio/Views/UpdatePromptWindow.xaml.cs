// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Threading;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

/// <summary>
/// Accessible modal dialog shown immediately upon startup when a newer version is available.
/// Exposes true UIA Dialog semantics (IsDialog=true) for NVDA, JAWS, and Windows Narrator,
/// automatically places keyboard focus on "Yes" ("Da") so Enter confirms immediately,
/// and supports Tab / Shift+Tab cycling, Enter confirmation, and Escape dismissal.
/// </summary>
public partial class UpdatePromptWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly UpdateReleaseInfo _release;

    public bool UserConfirmedUpdate { get; private set; }

    public UpdatePromptWindow(
        UpdateReleaseInfo release,
        string currentVersion,
        LocalizationService loc,
        AccessibilityService a11y)
    {
        InitializeComponent();
        _release = release;
        _loc = loc;
        _a11y = a11y;

        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;

        var title = _loc["Update_WindowTitle"];
        Title = title;
        AutomationProperties.SetName(this, title);

        var promptMessage = _loc["Update_StartupPromptMessage"];
        PromptMessageText.Text = promptMessage;
        AutomationProperties.SetName(PromptMessageText, promptMessage);

        var versionDetail = _loc.Format("Update_VersionCompare", currentVersion, release.Version);
        VersionDetailText.Text = versionDetail;
        AutomationProperties.SetName(VersionDetailText, versionDetail);

        var yesText = _loc["Btn_Yes"];
        YesButton.Content = yesText;
        AutomationProperties.SetName(YesButton, yesText);

        var noText = _loc["Btn_No"];
        NoButton.Content = noText;
        AutomationProperties.SetName(NoButton, noText);
    }

    protected override AutomationPeer OnCreateAutomationPeer()
        => new UpdatePromptWindowAutomationPeer(this);

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        FocusYesButton();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, FocusYesButton);
    }

    private void Window_ContentRendered(object? sender, EventArgs e)
    {
        // Ensure keyboard focus is guaranteed on "Da" / "Yes" once the window HWND is active and rendered
        if (!YesButton.IsKeyboardFocused && !NoButton.IsKeyboardFocused)
        {
            FocusYesButton();
        }
    }

    public void FocusYesButton()
    {
        Activate();
        FocusManager.SetFocusedElement(this, YesButton);
        YesButton.Focus();
        Keyboard.Focus(YesButton);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            DeclineAndClose();
        }
    }

    private void YesButton_Click(object sender, RoutedEventArgs e)
    {
        ConfirmAndClose();
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        DeclineAndClose();
    }

    private void ConfirmAndClose()
    {
        UserConfirmedUpdate = true;
        try
        {
            DialogResult = true;
        }
        catch (InvalidOperationException)
        {
            Close();
        }
    }

    private void DeclineAndClose()
    {
        UserConfirmedUpdate = false;
        try
        {
            DialogResult = false;
        }
        catch (InvalidOperationException)
        {
            Close();
        }
    }

    private sealed class UpdatePromptWindowAutomationPeer : WindowAutomationPeer
    {
        public UpdatePromptWindowAutomationPeer(Window owner) : base(owner) { }

        protected override bool IsDialogCore() => true;
    }
}
