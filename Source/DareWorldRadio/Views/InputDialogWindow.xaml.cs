// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class InputDialogWindow : Window
{
    public string InputText => ValueTextBox.Text.Trim();

    public InputDialogWindow(string title, string prompt, LocalizationService loc, string initialValue = "")
    {
        InitializeComponent();
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;
        Title = title;
        PromptLabel.Content = prompt;
        ValueTextBox.Text = initialValue;
        System.Windows.Automation.AutomationProperties.SetName(ValueTextBox, prompt);
        OkBtn.Content = loc["Btn_Save"];
        CancelBtn.Content = loc["Btn_Cancel"];
        System.Windows.Automation.AutomationProperties.SetName(OkBtn, loc["Btn_Save"]);
        System.Windows.Automation.AutomationProperties.SetName(CancelBtn, loc["Btn_Cancel"]);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ValueTextBox.Focus();
        ValueTextBox.SelectAll();
    }

    private void OkBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ValueTextBox.Text))
            return;
        DialogResult = true;
        Close();
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
