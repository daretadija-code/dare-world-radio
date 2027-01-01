// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using ComboBox = System.Windows.Controls.ComboBox;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;

namespace DareWorldRadio.Controls;

/// <summary>
/// Accessible WPF ComboBox that exposes UIA <see cref="IValueProvider"/> (ValuePattern)
/// even when <see cref="ComboBox.IsEditable"/> is <c>false</c>, and raises UIA
/// <see cref="ValuePatternIdentifiers.ValueProperty"/> change notifications whenever the
/// selected item changes (including arrow-key navigation while the dropdown is closed).
///
/// This fixes a well-known WPF + JAWS accessibility gap where closed non-editable ComboBoxes
/// announce only their label name and remain silent about their currently selected entry
/// until opened. Works cleanly with JAWS, NVDA, and Windows Narrator.
/// </summary>
public class AccessibleComboBox : ComboBox
{
    private string _lastAutomationValue = string.Empty;

    protected override AutomationPeer OnCreateAutomationPeer() =>
        new AccessibleComboBoxAutomationPeer(this);

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        _lastAutomationValue = GetSelectedDisplayText(this);
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);

        var oldValue = _lastAutomationValue;
        if (string.IsNullOrEmpty(oldValue) && e.RemovedItems is { Count: > 0 })
        {
            oldValue = GetItemDisplayText(e.RemovedItems[0], DisplayMemberPath);
        }

        var newValue = GetSelectedDisplayText(this);
        _lastAutomationValue = newValue;

        if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
        {
            if (UIElementAutomationPeer.FromElement(this) is AccessibleComboBoxAutomationPeer peer)
            {
                peer.NotifyValueChanged(oldValue, newValue);
            }
        }
    }

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        var text = GetItemDisplayText(item, DisplayMemberPath);
        if (!string.IsNullOrWhiteSpace(text))
        {
            AutomationProperties.SetName(element, text);
        }
    }

    /// <summary>
    /// Resolves the human-readable text of the currently selected ComboBox entry across
    /// plain strings, <c>OptionItem&lt;T&gt;</c>, <c>DisplayMemberPath</c> models, and
    /// explicit <see cref="ComboBoxItem"/> elements.
    /// </summary>
    public static string GetSelectedDisplayText(ComboBox comboBox)
    {
        if (comboBox is null) return string.Empty;

        if (comboBox.SelectedItem is not null)
        {
            var resolved = GetItemDisplayText(comboBox.SelectedItem, comboBox.DisplayMemberPath);
            if (!string.IsNullOrWhiteSpace(resolved))
                return resolved;
        }

        if (comboBox.SelectionBoxItem is not null)
        {
            var resolved = GetItemDisplayText(comboBox.SelectionBoxItem, comboBox.DisplayMemberPath);
            if (!string.IsNullOrWhiteSpace(resolved))
                return resolved;
        }

        return comboBox.Text ?? string.Empty;
    }

    public static string GetItemDisplayText(object? item, string? displayMemberPath)
    {
        if (item is null) return string.Empty;

        if (item is string str)
            return str;

        if (item is ContentControl cc)
        {
            var ccName = AutomationProperties.GetName(cc);
            if (!string.IsNullOrWhiteSpace(ccName))
                return ccName;
            return GetItemDisplayText(cc.Content, displayMemberPath);
        }

        if (item is TextBlock tb)
            return tb.Text ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(displayMemberPath))
        {
            var propVal = ResolvePropertyPath(item, displayMemberPath);
            if (propVal is not null)
            {
                var propText = propVal.ToString();
                if (!string.IsNullOrWhiteSpace(propText))
                    return propText;
            }
        }

        return item.ToString() ?? string.Empty;
    }

    private static object? ResolvePropertyPath(object root, string propertyPath)
    {
        object? current = root;
        foreach (var segment in propertyPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current is null) return null;
            var prop = TypeDescriptor.GetProperties(current)[segment];
            if (prop is not null)
            {
                current = prop.GetValue(current);
                continue;
            }
            var clrProp = current.GetType().GetProperty(segment);
            if (clrProp is null) return null;
            current = clrProp.GetValue(current);
        }
        return current;
    }
}

/// <summary>
/// UIA AutomationPeer for <see cref="AccessibleComboBox"/> exposing <see cref="IValueProvider"/>
/// on both closed/non-editable and editable ComboBoxes so JAWS, NVDA, and Windows Narrator
/// always announce the currently selected value upon focus and upon arrow-key navigation while closed.
/// </summary>
public sealed class AccessibleComboBoxAutomationPeer : ComboBoxAutomationPeer, IValueProvider
{
    public AccessibleComboBoxAutomationPeer(AccessibleComboBox owner) : base(owner)
    {
    }

    public override object GetPattern(PatternInterface patternInterface)
    {
        if (patternInterface == PatternInterface.Value)
        {
            return this;
        }
        return base.GetPattern(patternInterface);
    }

    bool IValueProvider.IsReadOnly => !((ComboBox)Owner).IsEditable;

    string IValueProvider.Value => AccessibleComboBox.GetSelectedDisplayText((ComboBox)Owner);

    void IValueProvider.SetValue(string value)
    {
        var owner = (ComboBox)Owner;
        if (!owner.IsEnabled)
            throw new ElementNotEnabledException();
        if (!owner.IsEditable)
            throw new InvalidOperationException("Cannot set Value on a read-only ComboBox.");
        owner.Text = value;
    }

    internal void NotifyValueChanged(string oldValue, string newValue)
    {
        try
        {
            RaisePropertyChangedEvent(
                ValuePatternIdentifiers.ValueProperty,
                oldValue ?? string.Empty,
                newValue ?? string.Empty);
        }
        catch
        {
            // Ignore transient UIA shutdown errors
        }
    }
}
