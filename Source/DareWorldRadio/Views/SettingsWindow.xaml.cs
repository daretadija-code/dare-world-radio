using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;

namespace DareWorldRadio.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;

    public SettingsViewModel ViewModel => _vm;

    public SettingsWindow(MainViewModel mainViewModel)
    {
        InitializeComponent();
        _vm = new SettingsViewModel(mainViewModel);
        DataContext = _vm;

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
    }

    private void ShortcutBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // Allow Tab / Shift+Tab / Escape to work normally for keyboard accessibility
        if (e.Key is Key.Tab or Key.Escape)
            return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        // Require at least Ctrl or Alt so shortcuts never interfere with normal typing or screen readers
        var modifiers = Keyboard.Modifiers;
        if (!modifiers.HasFlag(ModifierKeys.Control) && !modifiers.HasFlag(ModifierKeys.Alt))
        {
            e.Handled = true;
            return;
        }

        if (sender is System.Windows.Controls.TextBox tb && tb.DataContext is ShortcutBindingRow row)
        {
            row.Gesture = ShortcutParser.Format(modifiers, key);
            e.Handled = true;
        }
    }
}
