// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;

namespace DareWorldRadio.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;
    private readonly MainViewModel _main;

    public SettingsViewModel ViewModel => _vm;

    public SettingsWindow(MainViewModel mainViewModel)
    {
        InitializeComponent();
        _main = mainViewModel;
        _vm = new SettingsViewModel(mainViewModel);
        DataContext = _vm;
        Language = _vm.Loc.CurrentXmlLanguage;

        _vm.CloseRequested += (_, saved) =>
        {
            try
            {
                if (ComponentDispatcher.IsThreadModal && IsLoaded)
                {
                    DialogResult = saved;
                }
                else
                {
                    Close();
                }
            }
            catch (InvalidOperationException)
            {
                Close();
            }
        };

        _vm.ConfirmRequested += message =>
        {
            var res = System.Windows.MessageBox.Show(
                this,
                message,
                _vm.Loc["Confirm_Title"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            return res == MessageBoxResult.Yes;
        };

        _vm.BrowseFolderRequested += currentPath =>
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = _vm.Loc["Rec_FolderDialogTitle"],
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };
            if (!string.IsNullOrWhiteSpace(currentPath) && System.IO.Directory.Exists(currentPath))
            {
                dialog.SelectedPath = currentPath;
            }
            return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK
                ? dialog.SelectedPath
                : null;
        };

        _vm.OpenSubmitStationRequested += (_, _) =>
        {
            var dlg = new SubmitStationWindow(
                _vm.Loc,
                _vm.AccessibilityService,
                mainViewModel.LogService,
                mainViewModel.DatabaseService,
                mainViewModel.PlayerService,
                mainViewModel.SettingsService.Current.ReportRelayUrl,
                mainViewModel.GetOrCreateAdminService().VerifiedAdminToken,
                settings: mainViewModel.SettingsService)
            {
                Owner = this
            };
            dlg.ShowDialog();
            if (dlg.SubmittedSuccessfully)
            {
                _ = _vm.RefreshSubmissionsAsync();
            }
        };

        _vm.OpenAdminReportsRequested += (_, _) =>
        {
            using var reportSvc = new StationProblemReportService(mainViewModel.LogService, new AppPaths());
            var dlg = new AdminReportsWindow(reportSvc, _vm.Loc, _vm.AccessibilityService)
            {
                Owner = this
            };
            dlg.ShowDialog();
        };

        _vm.SaveAuditReportDialogRequested += (suggestedFileName, formatExt) =>
        {
            var isCsv = string.Equals(formatExt, "csv", StringComparison.OrdinalIgnoreCase);
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = _vm.Loc["Audit_SaveDialogTitle"],
                FileName = suggestedFileName,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                AddExtension = true,
                OverwritePrompt = true,
                Filter = isCsv ? "CSV (*.csv)|*.csv" : "TXT (*.txt)|*.txt",
                DefaultExt = isCsv ? ".csv" : ".txt"
            };
            return dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName)
                ? dlg.FileName
                : null;
        };

        _vm.SaveManualDialogRequested += (suggestedFileName, preferredFormat) =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = _vm.Loc["Help_SaveDialogTitle"],
                FileName = suggestedFileName,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                AddExtension = true,
                OverwritePrompt = true,
                Filter = $"{_vm.Loc["Help_Format_Pdf"]}|*.pdf|{_vm.Loc["Help_Format_Txt"]}|*.txt",
                FilterIndex = preferredFormat == ManualExportFormat.Txt ? 2 : 1,
                DefaultExt = preferredFormat == ManualExportFormat.Txt ? ".txt" : ".pdf"
            };
            if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName))
            {
                var chosenFmt = dlg.FileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || dlg.FilterIndex == 2
                    ? ManualExportFormat.Txt
                    : ManualExportFormat.Pdf;
                return (dlg.FileName, chosenFmt);
            }
            return (null, preferredFormat);
        };

        _vm.NavigateToTabRequested += (_, tabIndex) => SelectAndFocusTab(tabIndex);

        _vm.SaveSettingsBackupDialogRequested += suggestedFileName =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = _vm.Loc["ImportExport_BackupExportTitle"],
                FileName = suggestedFileName,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                AddExtension = true,
                OverwritePrompt = true,
                Filter = "JSON (*.json)|*.json",
                DefaultExt = ".json"
            };
            return dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName) ? dlg.FileName : null;
        };

        _vm.OpenSettingsBackupDialogRequested += () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = _vm.Loc["ImportExport_BackupImportTitle"],
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Filter = "JSON (*.json)|*.json"
            };
            return dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName) ? dlg.FileName : null;
        };

        _vm.SaveHistoryExportDialogRequested += suggestedFileName =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = _vm.Loc["Privacy_ExportHistoryTitle"],
                FileName = suggestedFileName,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                AddExtension = true,
                OverwritePrompt = true,
                Filter = "CSV (*.csv)|*.csv",
                DefaultExt = ".csv"
            };
            return dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName) ? dlg.FileName : null;
        };

        _vm.Loc.LanguageChanged += OnLocLanguageChanged;
    }

    private void OnLocLanguageChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            Language = _vm.Loc.CurrentXmlLanguage;
            FlowDirection = _vm.Loc.CurrentFlowDirection;
        });
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _vm.AccessibilityService.PushModalLiveRegions(SettingsLivePoliteText, SettingsLiveAssertiveText);

        // Open on the remembered tab if enabled, otherwise always the 1st tab with deterministic keyboard focus
        var initialTab = _main.SettingsService.Current.RememberLastSettingsTab
            ? Math.Clamp(_main.SettingsService.Current.LastSettingsTabIndex, 0, Math.Max(0, SettingsTabControl.Items.Count - 1))
            : 0;
        SelectAndFocusTab(initialTab);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            if (IsLoaded && SettingsTabControl.SelectedIndex == initialTab && !IsFocusOnTabItemHeader(Keyboard.FocusedElement))
            {
                SelectAndFocusTab(initialTab);
            }
        });
    }

    private void SettingsTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, SettingsTabControl))
            return;

        SyncTabStops(SettingsTabControl.SelectedIndex);
        if (SettingsTabControl.SelectedItem is TabItem selectedTab)
        {
            selectedTab.BringIntoView();
            if (ReferenceEquals(selectedTab, TabSubmitStations) || ReferenceEquals(selectedTab, TabAdminSubmissions))
            {
                _ = _vm.RefreshSubmissionsAsync();
            }
            else if (ReferenceEquals(selectedTab, TabDownloadStats))
            {
                _ = _vm.EnsureDownloadStatsLoadedAsync();
            }
        }
    }

    private void SyncTabStops(int selectedIndex)
    {
        for (var i = 0; i < SettingsTabControl.Items.Count; i++)
        {
            if (SettingsTabControl.Items[i] is TabItem ti)
            {
                ti.IsTabStop = i == selectedIndex;
            }
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _vm.Loc.LanguageChanged -= OnLocLanguageChanged;
        if (_main.SettingsService.Current.RememberLastSettingsTab && SettingsTabControl.SelectedIndex >= 0)
        {
            _main.SettingsService.Current.LastSettingsTabIndex = SettingsTabControl.SelectedIndex;
            try { _main.SettingsService.Save(_main.SettingsService.Current); } catch { }
        }
        _vm.AccessibilityService.PopModalLiveRegions(SettingsLivePoliteText, SettingsLiveAssertiveText);
        _vm.Cleanup();
    }

    /// <summary>
    /// Selects a tab strictly by index (0..9), scrolls its header into view, and keeps keyboard focus
    /// directly on the selected TabItem so no tab is ever skipped and no child control steals focus.
    /// </summary>
    public bool SelectAndFocusTab(int index)
    {
        var count = SettingsTabControl.Items.Count;
        if (count == 0) return false;

        var clamped = Math.Clamp(index, 0, count - 1);
        SettingsTabControl.SelectedIndex = clamped;
        SyncTabStops(clamped);

        if (SettingsTabControl.Items[clamped] is TabItem tabItem)
        {
            tabItem.BringIntoView();
            tabItem.Focus();
            Keyboard.Focus(tabItem);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Moves tab selection strictly by delta (-1 for Left, +1 for Right) without ever skipping tabs.
    /// </summary>
    public int NavigateTabByDelta(int delta)
    {
        var count = SettingsTabControl.Items.Count;
        if (count == 0) return -1;

        var current = SettingsTabControl.SelectedIndex;
        if (current < 0) current = 0;

        var next = Math.Clamp(current + delta, 0, count - 1);
        SelectAndFocusTab(next);
        return next;
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // Support Ctrl+Tab and Ctrl+Shift+Tab across the entire Settings window (unless capturing a shortcut)
        if (!_vm.IsCapturingShortcut && e.Key == Key.Tab && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            var delta = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
            var count = SettingsTabControl.Items.Count;
            if (count > 0)
            {
                var current = Math.Max(0, SettingsTabControl.SelectedIndex);
                var next = (current + delta + count) % count;
                SelectAndFocusTab(next);
                e.Handled = true;
            }
        }
    }

    private void SettingsTabControl_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!IsFocusOnTabItemHeader(e.OriginalSource))
            return;

        if (Keyboard.Modifiers != ModifierKeys.None)
            return;

        var rtlFactor = FlowDirection == System.Windows.FlowDirection.RightToLeft ? -1 : 1;
        switch (e.Key)
        {
            case Key.Right:
                NavigateTabByDelta(+1 * rtlFactor);
                e.Handled = true;
                break;
            case Key.Left:
                NavigateTabByDelta(-1 * rtlFactor);
                e.Handled = true;
                break;
            case Key.Home:
                SelectAndFocusTab(0);
                e.Handled = true;
                break;
            case Key.End:
                SelectAndFocusTab(SettingsTabControl.Items.Count - 1);
                e.Handled = true;
                break;
            case Key.Up:
            case Key.Down:
                // Prevent WPF spatial navigation from jumping unexpectedly off the tab strip
                e.Handled = true;
                break;
        }
    }

    private bool IsFocusOnTabItemHeader(object? originalSource)
    {
        if (ReferenceEquals(originalSource, SettingsTabControl))
        {
            return true;
        }

        if (originalSource is TabItem directTab && ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(directTab), SettingsTabControl))
        {
            return true;
        }

        if (Keyboard.FocusedElement is TabItem focusedTab && ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(focusedTab), SettingsTabControl))
        {
            return true;
        }

        if (originalSource is DependencyObject dep)
        {
            var current = dep;
            while (current is not null)
            {
                if (current is TabItem parentTab)
                {
                    return ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(parentTab), SettingsTabControl);
                }
                if (current is ContentPresenter cp && cp.Name == "PART_SelectedContentHost")
                {
                    return false;
                }
                current = VisualTreeHelper.GetParent(current);
            }
        }

        return false;
    }

    private void HelpTopicsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            HelpContentTextBox.Focus();
            HelpContentTextBox.CaretIndex = 0;
        }
    }

    private void ShortcutsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.SelectedShortcutRow is not null)
        {
            e.Handled = true;
            StartShortcutCaptureInUi();
        }
    }

    private void ShortcutsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedShortcutRow is not null)
        {
            StartShortcutCaptureInUi();
        }
    }

    private void ChangeShortcutButton_Click(object sender, RoutedEventArgs e)
    {
        StartShortcutCaptureInUi();
    }

    private void StartShortcutCaptureInUi()
    {
        _vm.BeginShortcutCapture();
        ShortcutCaptureBox.Focus();
        Keyboard.Focus(ShortcutCaptureBox);
    }

    private void ShortcutCaptureBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_vm.SelectedShortcutRow is not null && !_vm.IsCapturingShortcut)
        {
            _vm.BeginShortcutCapture();
        }
    }

    private void ShortcutCaptureBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_vm.IsCapturingShortcut)
        {
            _vm.IsCapturingShortcut = false;
            _vm.ShortcutCapturePrompt = _vm.SelectedShortcutRow?.Gesture ?? string.Empty;
        }
    }

    private void ShortcutCaptureBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // Allow Tab / Shift+Tab to leave the capture box cleanly for keyboard accessibility
        if (e.Key == Key.Tab && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            return;

        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            _vm.CancelShortcutCapture();
            e.Handled = true;
            ShortcutsListBox.Focus();
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (ShortcutParser.IsModifierKey(key))
        {
            e.Handled = true;
            return;
        }

        var modifiers = Keyboard.Modifiers;
        _vm.TryAssignShortcut(_vm.SelectedShortcutRow, modifiers, key);
        e.Handled = true;
    }

    private void OpenSourcesOverviewButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SourcesOverviewWindow(new AppPaths(), _main.DatabaseService, _main.LogService, _vm.AccessibilityService)
        {
            Owner = this
        };
        dlg.ShowDialog();
    }
}
