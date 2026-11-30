using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;

namespace DareWorldRadio.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly TrayIconService _tray;
    private readonly bool _startMinimized;
    private bool _forceClose;

    public MainWindow(MainViewModel vm, TrayIconService tray, bool startMinimized)
    {
        InitializeComponent();
        _vm = vm;
        _tray = tray;
        _startMinimized = startMinimized;
        DataContext = _vm;

        RestoreWindowBounds();

        _vm.FocusSearchRequested += (_, _) => FocusSearchBox();
        _vm.FocusStationListRequested += (_, _) => FocusStationList();
        _vm.OpenSettingsDialogRequested += (_, _) => OpenSettingsWindow();
        _vm.OpenAboutDialogRequested += (_, _) => OpenAboutWindow();
        _vm.OpenLicenseDialogRequested += (_, _) => OpenLicenseWindow();
        _vm.OpenDonationDialogRequested += (_, _) => OpenDonationWindow();
        _vm.OpenUpdateDialogRequested += OpenUpdateWindow;
        _vm.ExitApplicationRequested += (_, _) => Dispatcher.BeginInvoke(ForceExit);
        _vm.TextPromptRequested += ShowTextPrompt;
        _vm.TextPromptWithDefaultRequested += ShowTextPromptWithDefault;
        _vm.BrowseFolderRequested += ShowBrowseFolderDialog;
        _vm.ConfirmRequested += ShowConfirmation;

        _tray.RestoreRequested += (_, _) => Dispatcher.BeginInvoke(RestoreFromTray);
        _tray.PlayPauseRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.PlayPauseAsync());
        _tray.StopRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.StopPlaybackAsync());
        _tray.ExitRequested += (_, _) => Dispatcher.BeginInvoke(ForceExit);
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _vm.AccessibilityService.RegisterLiveRegions(LivePoliteText, LiveAssertiveText);

        if (_startMinimized && _vm.SettingsService.Current.CloseBehavior == CloseBehavior.MinimizeToTray)
        {
            Hide();
        }

        await _vm.InitializeAsync();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        SaveWindowBounds();

        if (!_forceClose && _vm.SettingsService.Current.CloseBehavior == CloseBehavior.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            _tray.UpdateTooltip(_vm.CurrentStation is not null
                ? $"Dare World Radio — {_vm.CurrentStation.Name}"
                : "Dare World Radio");
            return;
        }

        // Safely stop and finalize any active recording before closing the application
        _vm.StopRecordingSafelyForShutdown();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ForceExit()
    {
        _forceClose = true;
        Close();
    }

    private void RestoreWindowBounds()
    {
        var s = _vm.SettingsService.Current;
        if (!s.RememberWindowBounds) return;

        if (s.WindowWidth >= MinWidth && s.WindowWidth <= SystemParameters.VirtualScreenWidth)
            Width = s.WindowWidth;
        if (s.WindowHeight >= MinHeight && s.WindowHeight <= SystemParameters.VirtualScreenHeight)
            Height = s.WindowHeight;

        if (s.WindowLeft.HasValue && s.WindowTop.HasValue &&
            s.WindowLeft.Value >= SystemParameters.VirtualScreenLeft - 50 &&
            s.WindowLeft.Value < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
            s.WindowTop.Value >= SystemParameters.VirtualScreenTop - 50 &&
            s.WindowTop.Value < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = s.WindowLeft.Value;
            Top = s.WindowTop.Value;
        }

        if (s.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void SaveWindowBounds()
    {
        try
        {
            var s = _vm.SettingsService.Current;
            if (!s.RememberWindowBounds) return;

            s.WindowMaximized = WindowState == WindowState.Maximized;
            var rect = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (rect.Width >= MinWidth && rect.Height >= MinHeight)
            {
                s.WindowWidth = rect.Width;
                s.WindowHeight = rect.Height;
                s.WindowLeft = rect.Left;
                s.WindowTop = rect.Top;
            }
            _vm.SettingsService.Save(s);
        }
        catch (Exception ex)
        {
            _vm.LogService.Warn("Could not persist window bounds.", ex);
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // Escape: navigate back cleanly or return focus to station list
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (_vm.HasNotification)
            {
                _vm.DismissNotificationCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (_vm.NavigateBack())
            {
                e.Handled = true;
                return;
            }
        }

        // F6 cycles major panes for fast keyboard-only / screen-reader navigation
        if (e.Key == Key.F6 && Keyboard.Modifiers == ModifierKeys.None)
        {
            CycleMajorFocusPane();
            e.Handled = true;
            return;
        }

        var shortcuts = _vm.SettingsService.Current.Shortcuts;
        var inTextInput = Keyboard.FocusedElement is System.Windows.Controls.TextBox;

        // Avoid intercepting unmodified typing or standard copy/paste/select-all inside TextBoxes
        if (inTextInput && Keyboard.Modifiers == ModifierKeys.None)
            return;

        if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.FocusSearch)))
        {
            FocusSearchBox();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.PlayPause)))
        {
            _ = _vm.PlayPauseAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.Stop)))
        {
            _ = _vm.StopPlaybackAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.VolumeUp)))
        {
            _vm.VolumeUp();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.VolumeDown)))
        {
            _vm.VolumeDown();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleMute)))
        {
            _vm.ToggleMute();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleFavorite)))
        {
            _ = _vm.ToggleFavoriteAsync(null);
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.RefreshDatabase)))
        {
            _ = _vm.RefreshDatabaseAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.OpenHistory)))
        {
            _vm.NavigateToSection(NavigationSection.History);
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.OpenFavorites)))
        {
            _vm.NavigateToSection(NavigationSection.Favorites);
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleRecording)))
        {
            _ = _vm.ToggleRecordingAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.OpenRecordings)))
        {
            _vm.NavigateToSection(NavigationSection.Recordings);
            e.Handled = true;
        }
    }

    private void CycleMajorFocusPane()
    {
        if (NavListBox.IsKeyboardFocusWithin)
        {
            FocusSearchBox();
        }
        else if (SearchTextBox.IsKeyboardFocusWithin)
        {
            if (_vm.IsRecordingsView)
            {
                RecordingsListBox.Focus();
            }
            else if (_vm.IsHistoryView)
            {
                HistoryListBox.Focus();
            }
            else if (_vm.IsMyStationsView)
            {
                CustomStationsListBox.Focus();
            }
            else
            {
                FocusStationList();
            }
        }
        else if (StationsListBox.IsKeyboardFocusWithin || HistoryListBox.IsKeyboardFocusWithin || CustomStationsListBox.IsKeyboardFocusWithin || RecordingsListBox.IsKeyboardFocusWithin)
        {
            VolumeSlider.Focus();
        }
        else
        {
            NavListBox.Focus();
        }
    }

    private void FocusSearchBox()
    {
        SearchTextBox.Focus();
        SearchTextBox.SelectAll();
    }

    private void FocusStationList()
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            if (_vm.IsStationBrowseView)
            {
                if (StationsListBox.Items.Count > 0 && StationsListBox.SelectedIndex < 0)
                    StationsListBox.SelectedIndex = 0;

                StationsListBox.UpdateLayout();
                if (StationsListBox.SelectedIndex >= 0 &&
                    StationsListBox.ItemContainerGenerator.ContainerFromIndex(StationsListBox.SelectedIndex) is ListBoxItem item)
                {
                    item.Focus();
                }
                else
                {
                    StationsListBox.Focus();
                }
            }
        });
    }

    private async void SearchTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await _vm.ExecuteSearchAsync();
        }
    }

    private async void StationsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedStation is not null)
        {
            await _vm.PlayStationAsync(_vm.SelectedStation);
        }
    }

    private async void StationsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.SelectedStation is not null)
        {
            e.Handled = true;
            await _vm.PlayStationAsync(_vm.SelectedStation);
        }
    }

    private async void QuickStationList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.ListBox lb && lb.SelectedItem is RadioStation st)
        {
            await _vm.PlayStationAsync(st);
        }
    }

    private async void QuickStationList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is System.Windows.Controls.ListBox lb && lb.SelectedItem is RadioStation st)
        {
            e.Handled = true;
            await _vm.PlayStationAsync(st);
        }
    }

    private async void CustomStationsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedCustomStation is not null)
        {
            await _vm.PlayStationAsync(_vm.SelectedCustomStation);
        }
    }

    private async void CustomStationsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.SelectedCustomStation is not null)
        {
            e.Handled = true;
            await _vm.PlayStationAsync(_vm.SelectedCustomStation);
        }
    }

    private async void HistoryListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedHistoryEntry is not null)
        {
            await _vm.PlayHistoryEntryCommand.ExecuteAsync(_vm.SelectedHistoryEntry);
        }
    }

    private async void HistoryListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.SelectedHistoryEntry is not null)
        {
            e.Handled = true;
            await _vm.PlayHistoryEntryCommand.ExecuteAsync(_vm.SelectedHistoryEntry);
        }
    }

    private async void RecordingsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedRecording is not null)
        {
            await _vm.PlaySelectedRecordingAsync(_vm.SelectedRecording);
        }
    }

    private async void RecordingsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.SelectedRecording is not null)
        {
            e.Handled = true;
            await _vm.PlaySelectedRecordingAsync(_vm.SelectedRecording);
        }
    }

    private void VolumeSlider_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Left || e.Key == Key.Down)
        {
            _vm.VolumeDown();
            e.Handled = true;
        }
        else if (e.Key == Key.Right || e.Key == Key.Up)
        {
            _vm.VolumeUp();
            e.Handled = true;
        }
    }

    private void PrimaryFacetListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (_vm.IsSecondaryFacetPaneVisible && SecondaryFacetListBox.Items.Count > 0)
            {
                SecondaryFacetListBox.Focus();
            }
            else
            {
                FocusStationList();
            }
        }
    }

    private void SecondaryFacetListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            FocusStationList();
        }
    }

    private void OpenSettingsWindow()
    {
        var dialog = new SettingsWindow(_vm) { Owner = this };
        dialog.ShowDialog();
    }

    private void OpenAboutWindow()
    {
        var dialog = new AboutWindow(_vm.Loc, _vm.LogService, _vm.AccessibilityService, () => _vm.CheckForUpdatesManualAsync()) { Owner = this };
        dialog.ShowDialog();
    }

    private void OpenLicenseWindow()
    {
        var dialog = new LicenseWindow(_vm.Loc, _vm.LogService) { Owner = this };
        dialog.ShowDialog();
    }

    private void OpenDonationWindow()
    {
        var dialog = new DonationWindow(_vm.Loc, _vm.AccessibilityService, _vm.LogService) { Owner = this };
        dialog.ShowDialog();
    }

    private bool OpenUpdateWindow(UpdateReleaseInfo release)
    {
        var dialog = new UpdateWindow(_vm.UpdateService, release, _vm.Loc, _vm.AccessibilityService, _vm.LogService) { Owner = this };
        dialog.ShowDialog();
        return dialog.ExitApplicationForUpdate;
    }

    private string? ShowTextPrompt(string title, string prompt)
    {
        var dialog = new InputDialogWindow(title, prompt, _vm.Loc) { Owner = this };
        return dialog.ShowDialog() == true ? dialog.InputText : null;
    }

    private string? ShowTextPromptWithDefault(string title, string prompt, string initialValue)
    {
        var dialog = new InputDialogWindow(title, prompt, _vm.Loc, initialValue) { Owner = this };
        return dialog.ShowDialog() == true ? dialog.InputText : null;
    }

    private string? ShowBrowseFolderDialog(string currentPath)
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
    }

    private bool ShowConfirmation(string message)
    {
        var result = System.Windows.MessageBox.Show(
            this,
            message,
            _vm.Loc["Confirm_Title"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        return result == MessageBoxResult.Yes;
    }
}
