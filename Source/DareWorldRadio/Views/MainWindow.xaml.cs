// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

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
    private readonly WindowsMediaControlsService _mediaControls;
    private readonly bool _startMinimized;
    private bool _forceClose;
    private bool _restoreMaximizedOnUnminimize;
    private bool _pendingInitialFocusOnRestore;
    private bool _pendingMinimizeToTray;
    private bool _isInSystemTray;
    private uint _taskbarCreatedMsg;
    private DateTime _lastTrayRestoreUtc = DateTime.MinValue;
    private UpdateReleaseInfo? _pendingStartupUpdateRelease;
    private readonly System.Windows.Threading.DispatcherTimer _mediaDisplayCoalesceTimer;
    private (string? Station, string? Artist, string? Song, PlaybackStatus Status)? _pendingMediaDisplay;

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    public MainWindow(MainViewModel vm, TrayIconService tray, bool startMinimized)
    {
        InitializeComponent();
        _vm = vm;
        _tray = tray;
        _mediaControls = new WindowsMediaControlsService(_vm.LogService);
        _mediaDisplayCoalesceTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _mediaDisplayCoalesceTimer.Tick += (_, _) => FlushPendingMediaDisplayUpdate();
        _mediaControls.NextTrackRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.PlayNextStationAsync());
        _mediaControls.PreviousTrackRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.PlayPreviousStationAsync());
        _mediaControls.PlayPauseRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.PlayPauseAsync());
        _mediaControls.StopRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.StopPlaybackAsync());
        _startMinimized = startMinimized;
        DataContext = _vm;
        Language = _vm.Loc.CurrentXmlLanguage;
        _vm.Loc.LanguageChanged += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            Language = _vm.Loc.CurrentXmlLanguage;
            FlowDirection = _vm.Loc.CurrentFlowDirection;
        });

        RestoreWindowBounds();
        StateChanged += Window_StateChanged_Version400;
        if (_startMinimized)
        {
            _pendingInitialFocusOnRestore = true;
            ShowActivated = false;
            ShowInTaskbar = true;
            WindowState = WindowState.Minimized;
        }

        _vm.FocusSearchRequested += (_, _) => FocusSearchBox();
        _vm.FocusStationListRequested += (_, _) => FocusStationList();
        _vm.OpenSettingsDialogRequested += (_, _) => OpenSettingsWindow();
        _vm.OpenAboutDialogRequested += (_, _) => OpenAboutWindow();
        _vm.OpenLicenseDialogRequested += (_, _) => OpenLicenseWindow();
        _vm.OpenDonationDialogRequested += (_, _) => OpenDonationWindow();
        _vm.OpenCommunityDialogRequested += (_, _) => OpenCommunityWindow();
        _vm.OpenUpdateDialogRequested += OpenUpdateWindow;
        _vm.OpenUpdateDialogWithAutoStartRequested += OpenUpdateWindowWithAutoStart;
        _vm.PromptUpdateAvailableRequested += ShowUpdatePromptDialog;
        _vm.PostUpdateDialogRequested += ShowPostUpdateResultDialog;
        _vm.ExitApplicationRequested += (_, _) => Dispatcher.BeginInvoke(ForceExit);
        _vm.TextPromptRequested += ShowTextPrompt;
        _vm.TextPromptWithDefaultRequested += ShowTextPromptWithDefault;
        _vm.BrowseFolderRequested += ShowBrowseFolderDialog;
        _vm.ConfirmRequested += ShowConfirmation;
        _vm.SaveFavoritesFileRequested += ShowSaveFavoritesFileDialog;
        _vm.OpenFavoritesFileRequested += ShowOpenFavoritesFileDialog;
        _vm.OpenStationFilesRequested += ShowOpenStationFilesDialog;
        _vm.ShowImportPreviewRequested += ShowImportStationsPreviewDialog;
        _vm.OpenSubmitStationRequested += (_, _) =>
        {
            var dlg = new SubmitStationWindow(
                _vm.Loc,
                _vm.AccessibilityService,
                _vm.LogService,
                _vm.DatabaseService,
                _vm.PlayerService,
                _vm.SettingsService.Current.ReportRelayUrl,
                _vm.GetOrCreateAdminService().VerifiedAdminToken,
                settings: _vm.SettingsService)
            {
                Owner = this
            };
            dlg.ShowDialog();
        };
        _vm.OpenEqualizerDialogRequested += (_, _) => OpenEqualizerWindow();
        _vm.OpenNowPlayingDialogRequested += (_, _) => OpenNowPlayingWindow();
        _vm.ShareStationRequested += station =>
        {
            var dlg = new ShareStationWindow(station, _vm.Loc, _vm.AccessibilityService, _vm.LogService)
            {
                Owner = this
            };
            dlg.ShowDialog();
        };
        _vm.ReportStationProblemRequested += station =>
        {
            var dlg = new ReportStationProblemWindow(
                station,
                _vm.GetOrCreateAdminService(),
                _vm.Loc,
                _vm.AccessibilityService,
                _vm.SettingsService.Current.ReportRelayUrl)
            {
                Owner = this
            };
            dlg.ShowDialog();
        };
        _vm.OpenAdminReportsRequested += (_, _) =>
        {
            var adminSvc = _vm.GetOrCreateAdminService();
            var dlg = new AdminReportsWindow(
                adminSvc,
                _vm.Loc,
                _vm.AccessibilityService,
                _vm.LogService,
                _vm.PlayerService,
                async (upserted, removedUuid) => await _vm.ApplyAdminCatalogChangeLocallyAsync(upserted, removedUuid))
            {
                Owner = this
            };
            dlg.ShowDialog();
            _ = _vm.RefreshAdminAuthStateAsync(adminSvc);
        };
        _vm.MediaDisplayChanged += (station, artist, song, status) =>
        {
            // Coalesce rapid startup bursts (Connecting -> Buffering -> Playing -> NowPlaying)
            // at Background priority so Explorer SMTC COM RPC & Shell_NotifyIconW never block
            // the WPF UI thread during keyboard input or NVDA UIA queries.
            _pendingMediaDisplay = (station, artist, song, status);
            if (status is PlaybackStatus.Stopped or PlaybackStatus.Error)
            {
                _mediaDisplayCoalesceTimer.Stop();
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, FlushPendingMediaDisplayUpdate);
            }
            else if (!_mediaDisplayCoalesceTimer.IsEnabled)
            {
                _mediaDisplayCoalesceTimer.Start();
            }
        };

        // 4.0.2 Window, Tray & Settings integrations
        Topmost = _vm.SettingsService.Current.AlwaysOnTop;
        _vm.AlwaysOnTopChangedRequested += (_, topmost) => Dispatcher.BeginInvoke(() => Topmost = topmost);
        _vm.MinimizeToTrayRequested += (_, _) => MinimizeToSystemTray();
        _vm.OpenLocalFileDialogRequested += (_, _) => Dispatcher.BeginInvoke(OpenLocalAudioFilePicker);
        _vm.OpenSettingsTabRequested += (_, tabName) => Dispatcher.BeginInvoke(() => OpenSettingsWindowWithTab(tabName));
        _vm.OpenSourcesOverviewRequested += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            var dlg = new SourcesOverviewWindow(new AppPaths(), _vm.DatabaseService, _vm.LogService, _vm.AccessibilityService)
            {
                Owner = this
            };
            dlg.ShowDialog();
        });
        _vm.OpenUrlDirectRequested += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            var url = ShowTextPrompt(_vm.Loc["Menu_OpenUrl"], _vm.Loc["Menu_OpenUrlPrompt"]);
            if (!string.IsNullOrWhiteSpace(url))
            {
                _ = _vm.PlayDirectStreamUrlAsync(url);
            }
        });
        _vm.OpenStationPropertiesRequested += (_, station) => Dispatcher.BeginInvoke(() => ShowStationPropertiesDialog(station));
        _vm.ImportStationsRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.ImportFavoritesAsync());
        _vm.ExportStationsRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.ExportFavoritesAsync());
        StateChanged += Window_StateChanged_Minimize400;

        _tray.RestoreRequested += (_, _) => Dispatcher.BeginInvoke(RestoreFromTray);
        _tray.PlayPauseRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.PlayPauseAsync());
        _tray.StopRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.StopPlaybackAsync());
        _tray.ToggleRecordingRequested += (_, _) => Dispatcher.BeginInvoke(() => _ = _vm.ToggleRecordingAsync());
        _tray.ToggleMuteRequested += (_, _) => Dispatcher.BeginInvoke(() => _vm.ToggleMute());
        _tray.LeftClickRequested += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (_vm.SettingsService.Current.MuteOnLeftTrayClick)
            {
                _vm.ToggleMute();
                _tray.UpdatePlaybackState(_vm.IsPlaying, _vm.IsRecording, _vm.IsMuted, _vm.CurrentStation?.Name, _vm.NowPlayingText);
            }
            else if (_isInSystemTray || !IsVisible || WindowState == WindowState.Minimized)
            {
                RestoreFromTray();
            }
        });
        _tray.ExitRequested += (_, _) => Dispatcher.BeginInvoke(ForceExit);

        if (System.Windows.Application.Current is { } app && app.Dispatcher == Dispatcher)
        {
            app.SessionEnding += (_, _) => _forceClose = true;
        }
        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
        if (System.Windows.Interop.HwndSource.FromVisual(this) is System.Windows.Interop.HwndSource source)
        {
            source.AddHook(WndProcHook);
            var hwnd = source.Handle;
            // Defer global media hotkey registration and WinRT SMTC COM activation until ContextIdle
            // after MainWindow finishes initial layout & NVDA UIA stabilization.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () =>
            {
                if (!_forceClose && hwnd != IntPtr.Zero)
                {
                    _mediaControls.Attach(hwnd);
                }
            });
        }
    }

    private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_QUERYENDSESSION = 0x0011;
        const int WM_ENDSESSION = 0x0016;
        if (_taskbarCreatedMsg != 0 && (uint)msg == _taskbarCreatedMsg)
        {
            // Explorer restarted: re-register the notification area icon immediately so the user never loses access
            _tray.EnsureVisible();
            _tray.UpdatePlaybackState(_vm.IsPlaying, _vm.IsRecording, _vm.IsMuted, _vm.CurrentStation?.Name, _vm.NowPlayingText);
        }
        else if (msg == WM_QUERYENDSESSION)
        {
            // Allow Windows shutdown and Inno Setup Restart Manager to close cleanly even when MinimizeToTray is enabled
            _forceClose = true;
        }
        else if (msg == WM_ENDSESSION)
        {
            _forceClose = true;
            if (wParam != IntPtr.Zero)
            {
                Dispatcher.BeginInvoke(ForceExit);
            }
        }
        else if (_mediaControls.HandleWindowMessage(msg, wParam, lParam))
        {
            handled = true;
            return new IntPtr(1);
        }
        return IntPtr.Zero;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _vm.AccessibilityService.RegisterLiveRegions(LivePoliteText, LiveAssertiveText);

        if (_startMinimized)
        {
            // Keep the window genuinely minimized on the taskbar (never steal focus or pop up,
            // and never hide from taskbar on startup so users can easily restore it while radio plays).
            ShowInTaskbar = true;
            if (WindowState != WindowState.Minimized)
            {
                WindowState = WindowState.Minimized;
            }
        }
        else
        {
            // Immediately place keyboard focus on the first navigation tab (Početna / Home) so arrow keys work right away without pressing Tab
            FocusActiveNavigationTab();
        }

        await _vm.InitializeAsync();

        if (!_startMinimized && IsVisible && WindowState != WindowState.Minimized)
        {
            ScrollRestoredSelectionsIntoView();
            // Avoid redundant second focus/UpdateLayout pass if a control inside MainWindow is already focused
            if (!_vm.IsUpdateDialogOpen && Keyboard.FocusedElement is null)
            {
                FocusActiveNavigationTab();
            }
        }
    }

    private void Window_StateChanged_Version400(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) return;

        ShowActivated = true;
        if (_restoreMaximizedOnUnminimize)
        {
            _restoreMaximizedOnUnminimize = false;
            WindowState = WindowState.Maximized;
        }

        if (_pendingInitialFocusOnRestore)
        {
            _pendingInitialFocusOnRestore = false;
            Dispatcher.BeginInvoke(() =>
            {
                ScrollRestoredSelectionsIntoView();
                if (!_vm.IsUpdateDialogOpen)
                {
                    FocusActiveNavigationTab();
                }
            });
        }

        if (_pendingStartupUpdateRelease is not null)
        {
            var pending = _pendingStartupUpdateRelease;
            _pendingStartupUpdateRelease = null;
            Dispatcher.BeginInvoke(() => _vm.PromptPendingStartupUpdate(pending));
        }
    }

    public void FocusActiveNavigationTab()
    {
        if (NavListBox.Items.Count > 0 && NavListBox.SelectedIndex < 0)
        {
            if (_vm.SelectedNavItem is not null)
                NavListBox.SelectedItem = _vm.SelectedNavItem;
            if (NavListBox.SelectedIndex < 0)
                NavListBox.SelectedIndex = 0;
        }
        FocusListBoxSelectedItem(NavListBox);
    }

    private void ScrollRestoredSelectionsIntoView()
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            if (PrimaryFacetListBox.SelectedItem is not null)
                PrimaryFacetListBox.ScrollIntoView(PrimaryFacetListBox.SelectedItem);
            if (SecondaryFacetListBox.SelectedItem is not null)
                SecondaryFacetListBox.ScrollIntoView(SecondaryFacetListBox.SelectedItem);
            if (StationsListBox.SelectedItem is not null)
                StationsListBox.ScrollIntoView(StationsListBox.SelectedItem);
        });
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _vm.SaveNavigationStateNow();
        SaveWindowBounds();

        if (!_forceClose && _vm.SettingsService.Current.CloseBehavior == CloseBehavior.MinimizeToTray)
        {
            e.Cancel = true;
            MinimizeToSystemTray();
            return;
        }
        if (!_forceClose && _vm.SettingsService.Current.CloseBehavior == CloseBehavior.AskEveryTime)
        {
            var answer = System.Windows.MessageBox.Show(
                this,
                _vm.Loc["Set_CloseAskPrompt"],
                _vm.Loc["App_Title"],
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (answer == MessageBoxResult.Cancel)
            {
                e.Cancel = true;
                return;
            }
            if (answer == MessageBoxResult.No)
            {
                e.Cancel = true;
                MinimizeToSystemTray();
                return;
            }
        }

        if (!_forceClose && _vm.SettingsService.Current.CloseBehavior == CloseBehavior.ExitApplication &&
            _vm.SettingsService.Current.ConfirmBeforeExit)
        {
            var confirmExit = System.Windows.MessageBox.Show(
                this,
                _vm.Loc["Set_ConfirmExitPrompt"],
                _vm.Loc["Confirm_Title"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (confirmExit != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        // Safely stop voice recognition and finalize any active recording before closing the application
        _mediaDisplayCoalesceTimer.Stop();
        _pendingMediaDisplay = null;
        _mediaControls.Dispose();
        _vm.StopVoiceListening();
        _vm.StopRecordingSafelyForShutdown();
    }

    private void FlushPendingMediaDisplayUpdate()
    {
        _mediaDisplayCoalesceTimer.Stop();
        var pending = _pendingMediaDisplay;
        if (pending is null || _forceClose) return;
        _pendingMediaDisplay = null;

        var (station, artist, song, status) = pending.Value;
        _mediaControls.UpdateSystemMediaDisplay(station, artist, song, status);
        var trackDisplay = !string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(song)
            ? $"{artist} - {song}"
            : (!string.IsNullOrWhiteSpace(song) ? song : artist);
        _tray.UpdatePlaybackState(_vm.IsPlaying, _vm.IsRecording, _vm.IsMuted, station, trackDisplay);
    }

    public void RestoreAndActivate()
    {
        RestoreFromTray();
    }

    public void MinimizeToSystemTray()
    {
        if (_forceClose) return;

        // Safety fallback: never hide the window from taskbar if the tray icon is unavailable
        if (!_tray.IsAvailable)
        {
            _tray.EnsureVisible();
            if (!_tray.IsAvailable)
            {
                ShowInTaskbar = true;
                WindowState = WindowState.Minimized;
                _vm.LogService.Warn("System tray icon unavailable; minimizing to taskbar instead to keep window reachable.");
                return;
            }
        }

        // Preserve maximized state so restoring from tray returns to exact previous geometry
        if (WindowState == WindowState.Maximized)
        {
            _restoreMaximizedOnUnminimize = true;
        }
        else if (WindowState == WindowState.Normal)
        {
            _restoreMaximizedOnUnminimize = false;
        }

        if (_pendingMinimizeToTray || _isInSystemTray) return;
        _pendingMinimizeToTray = true;

        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Normal, () =>
        {
            try
            {
                if (!_pendingMinimizeToTray || _forceClose) return;
                // Avoid hiding the owner window underneath an active owned modal dialog
                if (OwnedWindows.Cast<Window>().Any(w => w.IsVisible))
                {
                    return;
                }
                _tray.EnsureVisible();
                if (!_tray.IsAvailable)
                {
                    ShowInTaskbar = true;
                    WindowState = WindowState.Minimized;
                    return;
                }
                ShowInTaskbar = false;
                Hide();
                _isInSystemTray = true;
                _tray.UpdatePlaybackState(_vm.IsPlaying, _vm.IsRecording, _vm.IsMuted, _vm.CurrentStation?.Name, _vm.NowPlayingText);
                _vm.AccessibilityService.Announce(_vm.Loc["Menu_MinimizeToTray"]);
            }
            finally
            {
                _pendingMinimizeToTray = false;
            }
        });
    }

    private void Window_StateChanged_Minimize400(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            _restoreMaximizedOnUnminimize = true;
            _isInSystemTray = false;
            ShowInTaskbar = true;
        }
        else if (WindowState == WindowState.Normal)
        {
            _isInSystemTray = false;
            ShowInTaskbar = true;
        }
        else if (WindowState == WindowState.Minimized &&
                 !_forceClose &&
                 _vm.SettingsService.Current.MinimizeBehavior == MinimizeBehavior.MinimizeToTray)
        {
            MinimizeToSystemTray();
        }
    }

    private void OpenLocalAudioFilePicker()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = _vm.Loc["Menu_OpenLocalFiles"],
            Filter = "Audio Files|*.mp3;*.m4a;*.aac;*.ogg;*.opus;*.flac;*.wav;*.wma|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FileName))
        {
            _ = _vm.PlayerService.PlayLocalFileAsync(dlg.FileName, System.IO.Path.GetFileNameWithoutExtension(dlg.FileName));
        }
    }

    private void OpenSettingsWindowWithTab(string? tabName)
    {
        var dlg = new SettingsWindow(_vm)
        {
            Owner = this
        };
        if (!string.IsNullOrWhiteSpace(tabName) && dlg.FindName(tabName) is System.Windows.Controls.TabItem targetTab)
        {
            targetTab.IsSelected = true;
        }
        dlg.ShowDialog();
    }

    private void RestoreFromTray()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastTrayRestoreUtc).TotalMilliseconds < 250 && IsVisible && WindowState != WindowState.Minimized)
            return;
        _lastTrayRestoreUtc = now;

        _pendingMinimizeToTray = false;
        _isInSystemTray = false;
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _restoreMaximizedOnUnminimize ? WindowState.Maximized : WindowState.Normal;
        }
        else if (_restoreMaximizedOnUnminimize && WindowState != WindowState.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
        Activate();
        var prevTopmost = _vm.SettingsService.Current.AlwaysOnTop;
        Topmost = true;
        Topmost = prevTopmost;
        _vm.AccessibilityService.Announce(_vm.Loc["Tray_Open"]);

        if (_pendingStartupUpdateRelease is not null)
        {
            var pending = _pendingStartupUpdateRelease;
            _pendingStartupUpdateRelease = null;
            Dispatcher.BeginInvoke(() => _vm.PromptPendingStartupUpdate(pending));
        }
    }

    public void ForceExit()
    {
        _forceClose = true;
        _pendingMinimizeToTray = false;
        _isInSystemTray = false;
        try { _tray.Dispose(); } catch { }
        foreach (Window owned in OwnedWindows.Cast<Window>().ToList())
        {
            try { owned.Close(); } catch { }
        }
        try { Close(); } catch { }

        // Ensure complete application exit even if the window was hidden in the system tray
        if (System.Windows.Application.Current is { } app &&
            app.Dispatcher == Dispatcher &&
            ReferenceEquals(app.MainWindow, this))
        {
            try { app.Shutdown(0); } catch { }
        }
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
            if (_startMinimized)
            {
                _restoreMaximizedOnUnminimize = true;
            }
            else
            {
                WindowState = WindowState.Maximized;
            }
        }
    }

    private void SaveWindowBounds()
    {
        try
        {
            var s = _vm.SettingsService.Current;
            s.LastVolume = Math.Clamp(_vm.Volume, 0, 100);

            if (s.RememberWindowBounds)
            {
                if (WindowState != WindowState.Minimized && !_isInSystemTray)
                {
                    s.WindowMaximized = WindowState == WindowState.Maximized;
                }
                if (WindowState == WindowState.Normal && !_isInSystemTray)
                {
                    var rect = new Rect(Left, Top, Width, Height);
                    if (rect.Width >= MinWidth && rect.Height >= MinHeight)
                    {
                        s.WindowWidth = rect.Width;
                        s.WindowHeight = rect.Height;
                        s.WindowLeft = rect.Left;
                        s.WindowTop = rect.Top;
                    }
                }
                else if (RestoreBounds.Width >= MinWidth && RestoreBounds.Height >= MinHeight)
                {
                    s.WindowWidth = RestoreBounds.Width;
                    s.WindowHeight = RestoreBounds.Height;
                    s.WindowLeft = RestoreBounds.Left;
                    s.WindowTop = RestoreBounds.Top;
                }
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
        var inTextInput = IsTextInputFocused(e.OriginalSource);
        var pressedKey = e.Key == Key.System ? e.SystemKey : e.Key;

        // Alt+F4 MUST always completely exit the application (never swallowed by controls or hidden to tray)
        if (pressedKey == Key.F4 && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            e.Handled = true;
            ForceExit();
            return;
        }

        // 4.0.2: 9 Home Screen Cards Alt+<key> shortcuts (work cleanly from anywhere in MainWindow)
        if (Keyboard.Modifiers == ModifierKeys.Alt && !inTextInput)
        {
            string? cardTarget = pressedKey switch
            {
                Key.F => "File",
                Key.R => "Playback",
                Key.S => "Stations",
                Key.O => "Favorites",
                Key.N => "Recording",
                Key.P => "View",
                Key.A => "Tools",
                Key.D => "Settings",
                Key.M => "Help",
                Key.X => "XYBalkan",
                _ => null
            };
            if (cardTarget is not null)
            {
                e.Handled = true;
                _vm.ActivateHomeCard(cardTarget);
                return;
            }
        }

        // 4.0.5: Full arrow-key (Up/Down/Left/Right) navigation across the Home cards (including XY/Balkan)
        // so NVDA/JAWS and keyboard users never have to Tab repeatedly between Home cards.
        if (!inTextInput && Keyboard.Modifiers == ModifierKeys.None &&
            pressedKey is Key.Up or Key.Down or Key.Left or Key.Right &&
            Keyboard.FocusedElement is System.Windows.Controls.Button focusedHomeBtn)
        {
            System.Windows.Controls.Button[] homeCards =
            [
                HomeCardFile, HomeCardPlayback, HomeCardStations,
                HomeCardFavorites, HomeCardRecording, HomeCardView,
                HomeCardTools, HomeCardSettings, HomeCardHelp,
                HomeCardXyBalkan
            ];
            var idx = Array.IndexOf(homeCards, focusedHomeBtn);
            if (idx >= 0)
            {
                var nextIdx = pressedKey switch
                {
                    Key.Right => (idx + 1) % homeCards.Length,
                    Key.Left => (idx - 1 + homeCards.Length) % homeCards.Length,
                    Key.Down => idx < 6 ? idx + 3 : (idx < 9 ? 9 : 0),
                    Key.Up => idx == 9 ? 6 : (idx >= 3 ? idx - 3 : 9),
                    _ => idx
                };
                if (nextIdx != idx && homeCards[nextIdx].IsVisible)
                {
                    homeCards[nextIdx].Focus();
                    e.Handled = true;
                    return;
                }
            }
        }

        // Escape inside SearchTextBox: clear search text cleanly and keep keyboard focus in the search input
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (SearchTextBox.IsKeyboardFocusWithin && !string.IsNullOrEmpty(_vm.SearchText))
            {
                _ = _vm.ClearSearchTextAsync();
                FocusSearchBoxForEditing();
                e.Handled = true;
                return;
            }
            if (_vm.HasNotification)
            {
                _vm.DismissNotificationCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (_vm.NavigateBack())
            {
                _vm.AccessibilityService.Announce(_vm.Loc.Format("Msg_ReturnedToSection", _vm.SectionHeaderTitle));
                e.Handled = true;
                return;
            }
        }

        if ((e.Key == Key.Left || e.SystemKey == Key.Left) && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (_vm.NavigateBack())
            {
                _vm.AccessibilityService.Announce(_vm.Loc.Format("Msg_ReturnedToSection", _vm.SectionHeaderTitle));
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

        // Hardware / Bluetooth multimedia keys (work regardless of keyboard focus)
        switch (pressedKey)
        {
            case Key.MediaNextTrack:
                _ = _vm.PlayNextStationAsync();
                e.Handled = true;
                return;
            case Key.MediaPreviousTrack:
                _ = _vm.PlayPreviousStationAsync();
                e.Handled = true;
                return;
            case Key.MediaPlayPause:
                _ = _vm.PlayPauseAsync();
                e.Handled = true;
                return;
            case Key.MediaStop:
                _ = _vm.StopPlaybackAsync();
                e.Handled = true;
                return;
        }

        // Ctrl+Shift+E opens the 10-band Equalizer & Audio Effects window (preserving Ctrl+E for Recordings)
        if (pressedKey == Key.E && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && !inTextInput)
        {
            OpenEqualizerWindow();
            e.Handled = true;
            return;
        }

        // Never intercept native text editing, caret navigation, selection, or clipboard shortcuts inside any TextBox
        if (inTextInput && ShouldPreserveNativeTextEditingKey(pressedKey, Keyboard.Modifiers))
            return;

        var shortcuts = _vm.SettingsService.Current.Shortcuts;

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
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.CopyStreamUrl)))
        {
            _vm.CopyStationUrl(null);
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.PlayRandomStation)))
        {
            _ = _vm.PlayRandomStationAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.CheckUpdates)))
        {
            _ = _vm.CheckForUpdatesManualAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleVoiceCommands)))
        {
            _vm.ToggleVoicePanel();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.NextStation)))
        {
            _ = _vm.PlayNextStationAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.PreviousStation)))
        {
            _ = _vm.PlayPreviousStationAsync();
            e.Handled = true;
        }
        // 4.0.0 TapinRadio-aligned shortcuts
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.QuickPlayStop)))
        {
            _ = _vm.PlayPauseAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.QuickRecord)))
        {
            _ = _vm.ToggleRecordingAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.RecordSingleSong)))
        {
            _ = _vm.RecordSingleSongAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.QuickAddFavorite)))
        {
            _ = _vm.QuickAddFavoriteAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleAutoVolume)))
        {
            _vm.ToggleAutoVolume();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.AnnounceNowPlaying)))
        {
            _vm.AnnounceNowPlayingDetails();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.AnnounceStreamInfo)))
        {
            _vm.AnnounceStreamAndRecordingDetails();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleCompactWindow)))
        {
            _vm.ToggleCompactModeCommand.Execute(null);
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.OpenPreferences)))
        {
            OpenSettingsWindowWithTab("TabGeneral");
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.OpenScheduledRecordings)))
        {
            _vm.OpenScheduledRecordingCommand.Execute(null);
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.MinimizeToTray)))
        {
            _vm.RequestMinimizeToTray();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.PasteAndPlayUrl)))
        {
            _ = _vm.PasteAndPlayUrlFromClipboardAsync();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.OpenLocalFiles)))
        {
            OpenLocalAudioFilePicker();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.ToggleMonoOutput)))
        {
            _vm.ToggleMonoOutput();
            e.Handled = true;
        }
        else if (ShortcutParser.Matches(e, shortcuts.GetValueOrDefault(ShortcutActionNames.CycleVolumeBoost)))
        {
            _vm.CycleVolumeBoost();
            e.Handled = true;
        }
        else if (e.Key == Key.F2 && Keyboard.Modifiers == ModifierKeys.Control)
        {
            _ = _vm.PlayRandomStationAsync();
            e.Handled = true;
        }
        else if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            var target = _vm.SelectedStation ?? _vm.CurrentStation;
            if (target is not null)
                _ = _vm.ToggleFavoriteAsync(target);
            e.Handled = true;
        }
        else if (e.Key == Key.F7 && Keyboard.Modifiers == ModifierKeys.None)
        {
            _vm.ToggleMute();
            e.Handled = true;
        }
        else if (e.Key == Key.F8 && Keyboard.Modifiers == ModifierKeys.None)
        {
            _vm.VolumeDown();
            e.Handled = true;
        }
        else if (e.Key == Key.F9 && Keyboard.Modifiers == ModifierKeys.None)
        {
            _vm.VolumeUp();
            e.Handled = true;
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && !e.IsRepeat &&
                 _vm.IsRecordingSessionActive && !IsTextInputFocused(e.OriginalSource) &&
                 Keyboard.FocusedElement is not System.Windows.Controls.Primitives.ButtonBase &&
                 Keyboard.FocusedElement is not System.Windows.Controls.ComboBox &&
                 Keyboard.FocusedElement is not System.Windows.Controls.Slider)
        {
            _ = _vm.TogglePauseRecordingAsync();
            e.Handled = true;
        }
    }

    private void NavListBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            // Allow smooth keyboard arrow exploration of all sidebar items without popping open modal dialogs
            _vm.SuppressAutoOpenDialogNav = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
            {
                _vm.SuppressAutoOpenDialogNav = false;
            });
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            if (NavListBox.SelectedItem is NavigationItem navItem && MainViewModel.IsDialogSection(navItem.Section))
            {
                e.Handled = true;
                _vm.ActivateNavigationItem(navItem);
            }
            else if (_vm.IsFacetPaneVisible)
            {
                e.Handled = true;
                FocusListBoxSelectedItem(PrimaryFacetListBox);
            }
            else if (_vm.IsStationBrowseView)
            {
                e.Handled = true;
                FocusStationList();
            }
        }
    }

    private void NavListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (NavListBox.SelectedItem is NavigationItem navItem && MainViewModel.IsDialogSection(navItem.Section) && !_vm.SuppressAutoOpenDialogNav)
        {
            // Only activate here if the item was already selected (e.g. after keyboard arrow exploration)
            _vm.ActivateNavigationItem(navItem);
        }
    }

    private void CycleMajorFocusPane()
    {
        if (NavListBox.IsKeyboardFocusWithin)
        {
            FocusSearchBox();
        }
        else if (SearchTextBox.IsKeyboardFocusWithin || SearchFieldComboBox.IsKeyboardFocusWithin)
        {
            if (_vm.IsFacetPaneVisible && PrimaryFacetListBox.Items.Count > 0)
            {
                FocusListBoxSelectedItem(PrimaryFacetListBox);
            }
            else if (_vm.IsRecordingsView)
            {
                FocusListBoxSelectedItem(RecordingsListBox);
            }
            else if (_vm.IsHistoryView)
            {
                FocusListBoxSelectedItem(HistoryListBox);
            }
            else if (_vm.IsMyStationsView)
            {
                FocusListBoxSelectedItem(CustomStationsListBox);
            }
            else if (_vm.IsHomeView)
            {
                FocusListBoxSelectedItem(HomePopularListBox);
            }
            else
            {
                FocusStationList();
            }
        }
        else if (PrimaryFacetListBox.IsKeyboardFocusWithin)
        {
            if (_vm.IsSecondaryFacetPaneVisible && SecondaryFacetListBox.Items.Count > 0)
            {
                FocusListBoxSelectedItem(SecondaryFacetListBox);
            }
            else
            {
                FocusStationList();
            }
        }
        else if (SecondaryFacetListBox.IsKeyboardFocusWithin)
        {
            FocusStationList();
        }
        else if (StationsListBox.IsKeyboardFocusWithin ||
                 HistoryListBox.IsKeyboardFocusWithin ||
                 CustomStationsListBox.IsKeyboardFocusWithin ||
                 RecordingsListBox.IsKeyboardFocusWithin ||
                 HomePopularListBox.IsKeyboardFocusWithin ||
                 HomeRecentListBox.IsKeyboardFocusWithin ||
                 HomeFavoriteListBox.IsKeyboardFocusWithin)
        {
            PlayBarButton.Focus();
        }
        else
        {
            FocusListBoxSelectedItem(NavListBox);
        }
    }

    public static bool IsTextInputFocused(object? originalSource) =>
        Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.PasswordBox ||
        originalSource is System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.PasswordBox;

    /// <summary>
    /// Ensures standard text editing, Backspace/Delete, cursor navigation (character &amp; word),
    /// text selection, and clipboard/undo shortcuts always reach the focused TextBox cleanly.
    /// </summary>
    public static bool ShouldPreserveNativeTextEditingKey(Key key, ModifierKeys modifiers)
    {
        if (ShortcutParser.IsFunctionKey(key))
            return false;

        // All unmodified keys and Shift+key (uppercase letters, symbols, Shift+Arrows, Shift+Home/End, Shift+Back/Delete)
        if (modifiers is ModifierKeys.None or ModifierKeys.Shift)
            return true;

        // Standard Ctrl / Ctrl+Shift text editing & caret movement shortcuts (including Ctrl+Left/Right word move)
        if (modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (key is Key.Back or Key.Delete or Key.Left or Key.Right or Key.Home or Key.End
                or Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y)
            {
                return true;
            }
        }

        return false;
    }

    private void FocusSearchBox()
    {
        FocusSearchBoxForEditing();
    }

    private void FocusSearchBoxForEditing()
    {
        SearchTextBox.Focus();
        Keyboard.Focus(SearchTextBox);
        SearchTextBox.SelectionLength = 0;
        SearchTextBox.CaretIndex = SearchTextBox.Text?.Length ?? 0;
    }

    private void ClearSearchTextButton_Click(object sender, RoutedEventArgs e)
    {
        // Because ClearSearchTextButton hides once SearchText becomes empty, immediately return focus to SearchTextBox
        // so keyboard and NVDA/JAWS users can type a new query without losing focus.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, FocusSearchBoxForEditing);
    }

    private void FocusListBoxSelectedItem(System.Windows.Controls.ListBox listBox)
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            if (_vm.IsUpdateDialogOpen || !IsVisible || !listBox.IsVisible) return;

            if (listBox.Items.Count > 0 && listBox.SelectedIndex < 0)
            {
                listBox.SelectedIndex = 0;
            }

            if (listBox.SelectedIndex >= 0)
            {
                if (listBox.ItemContainerGenerator.ContainerFromIndex(listBox.SelectedIndex) is ListBoxItem existingItem)
                {
                    existingItem.Focus();
                    return;
                }
                listBox.ScrollIntoView(listBox.SelectedItem);
                listBox.UpdateLayout();
                if (listBox.ItemContainerGenerator.ContainerFromIndex(listBox.SelectedIndex) is ListBoxItem item)
                {
                    item.Focus();
                    return;
                }
            }
            listBox.Focus();
        });
    }

    private void FocusStationList()
    {
        if (_vm.IsStationBrowseView)
        {
            FocusListBoxSelectedItem(StationsListBox);
        }
    }

    private async void SearchTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await _vm.ExecuteSearchAsync();
        }
    }

    private async void VoiceManualInputBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await _vm.ExecuteManualVoiceCommandAsync();
        }
    }

    private async void StationsListBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedStation is not null)
        {
            await _vm.PlayStationAsync(_vm.SelectedStation);
        }
    }

    private static bool ShouldHandleStationListEnter(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None)
            return false;

        // Do not intercept Enter from buttons, text inputs, dropdowns, or context menus
        if (e.OriginalSource is System.Windows.Controls.MenuItem
            or System.Windows.Controls.Primitives.ButtonBase
            or System.Windows.Controls.TextBox
            or System.Windows.Controls.ComboBox)
        {
            return false;
        }

        return true;
    }

    private void StationList_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var isApps = e.Key == Key.Apps;
        var isShiftF10 = (e.Key == Key.F10 || (e.Key == Key.System && e.SystemKey == Key.F10)) &&
                         Keyboard.Modifiers == ModifierKeys.Shift;
        if (!isApps && !isShiftF10) return;

        if (sender is System.Windows.Controls.ListBox lb && lb.ContextMenu is { } cm)
        {
            if (lb == CustomStationsListBox)
            {
                if (lb.SelectedItem is RadioStation customSt)
                {
                    _vm.SelectedCustomStation = customSt;
                }
                else if (_vm.SelectedCustomStation is null && lb.Items.Count > 0)
                {
                    lb.SelectedIndex = 0;
                    if (lb.SelectedItem is RadioStation firstCustom)
                        _vm.SelectedCustomStation = firstCustom;
                }
            }
            else if (lb == HistoryListBox)
            {
                if (lb.SelectedItem is ListeningHistoryEntry histEntry)
                {
                    _vm.SelectedHistoryEntry = histEntry;
                }
                else if (_vm.SelectedHistoryEntry is null && lb.Items.Count > 0)
                {
                    lb.SelectedIndex = 0;
                    if (lb.SelectedItem is ListeningHistoryEntry firstHist)
                        _vm.SelectedHistoryEntry = firstHist;
                }
            }
            else
            {
                if (lb.SelectedItem is RadioStation st)
                {
                    _vm.SelectedStation = st;
                }
                if (_vm.SelectedStation is null && lb.Items.Count > 0)
                {
                    lb.SelectedIndex = 0;
                    if (lb.SelectedItem is RadioStation firstSt)
                        _vm.SelectedStation = firstSt;
                }
            }

            cm.DataContext = _vm;
            var container = lb.SelectedItem is not null
                ? lb.ItemContainerGenerator.ContainerFromItem(lb.SelectedItem) as UIElement
                : null;
            cm.PlacementTarget = container ?? lb;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            cm.IsOpen = true;
            e.Handled = true;
        }
    }

    private async void StationsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (ShouldHandleStationListEnter(e))
        {
            e.Handled = true;
            if (e.IsRepeat || _vm.SelectedStation is null) return;
            await _vm.ToggleOrPlaySelectedAsync();
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && _vm.SelectedStation is not null)
        {
            e.Handled = true;
            if (!e.IsRepeat)
            {
                if (_vm.IsRecordingSessionActive)
                    await _vm.TogglePauseRecordingAsync();
                else
                    _vm.ToggleStationChecked(_vm.SelectedStation);
            }
        }
        else if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None &&
                 _vm.IsFavoritesToolbarVisible && _vm.SelectedStation is { IsFavorite: true } favToRemove)
        {
            e.Handled = true;
            if (!e.IsRepeat) await _vm.ToggleFavoriteAsync(favToRemove);
        }
        else if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            _vm.SelectAllVisibleStations();
        }
        else if (e.Key == Key.Back && _vm.IsFacetPaneVisible)
        {
            e.Handled = true;
            if (_vm.IsSecondaryFacetPaneVisible && SecondaryFacetListBox.Items.Count > 0)
            {
                FocusListBoxSelectedItem(SecondaryFacetListBox);
            }
            else if (PrimaryFacetListBox.Items.Count > 0)
            {
                FocusListBoxSelectedItem(PrimaryFacetListBox);
            }
        }
    }

    private void QuickStationList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.ListBox lb && lb.SelectedItem is RadioStation st)
        {
            _vm.SelectedStation = st;
        }
    }

    private async void QuickStationList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.ListBox lb && lb.SelectedItem is RadioStation st)
        {
            _vm.SelectedStation = st;
            if (ReferenceEquals(lb, HomeFavoriteListBox))
                await _vm.PlayFromFavoritesAsync(st);
            else
                await _vm.PlayStationAsync(st);
        }
    }

    private async void QuickStationList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (ShouldHandleStationListEnter(e))
        {
            e.Handled = true;
            if (e.IsRepeat) return;
            if (sender is System.Windows.Controls.ListBox lb && lb.SelectedItem is RadioStation st)
            {
                _vm.SelectedStation = st;
                if (ReferenceEquals(lb, HomeFavoriteListBox))
                    await _vm.PlayFromFavoritesAsync(st);
                else
                    await _vm.ToggleOrPlaySelectedAsync();
            }
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None &&
                 sender is System.Windows.Controls.ListBox listBox && listBox.SelectedItem is RadioStation checkedSt)
        {
            e.Handled = true;
            if (!e.IsRepeat)
            {
                if (_vm.IsRecordingSessionActive)
                    await _vm.TogglePauseRecordingAsync();
                else
                    _vm.ToggleStationChecked(checkedSt);
            }
        }
        else if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None &&
                 ReferenceEquals(sender, HomeFavoriteListBox) &&
                 HomeFavoriteListBox.SelectedItem is RadioStation { IsFavorite: true } homeFav)
        {
            e.Handled = true;
            if (!e.IsRepeat) await _vm.ToggleFavoriteAsync(homeFav);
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
        if (ShouldHandleStationListEnter(e))
        {
            e.Handled = true;
            if (e.IsRepeat || _vm.SelectedCustomStation is null) return;
            await _vm.ToggleOrPlaySelectedAsync();
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && _vm.SelectedCustomStation is not null)
        {
            e.Handled = true;
            if (!e.IsRepeat) _vm.ToggleStationChecked(_vm.SelectedCustomStation);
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
        if (ShouldHandleStationListEnter(e))
        {
            e.Handled = true;
            if (e.IsRepeat || _vm.SelectedHistoryEntry is null) return;
            await _vm.ToggleOrPlaySelectedAsync();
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
        if (e.Key == Key.Enter && !e.IsRepeat && ShouldHandleStationListEnter(e) && _vm.SelectedRecording is not null)
        {
            e.Handled = true;
            await _vm.ToggleOrPlaySelectedAsync();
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
        var forwardKey = FlowDirection == System.Windows.FlowDirection.RightToLeft ? Key.Left : Key.Right;
        if (e.Key == Key.Enter || e.Key == forwardKey)
        {
            e.Handled = true;
            if (_vm.IsSecondaryFacetPaneVisible && SecondaryFacetListBox.Items.Count > 0)
            {
                FocusListBoxSelectedItem(SecondaryFacetListBox);
            }
            else
            {
                FocusStationList();
            }
        }
    }

    private void SecondaryFacetListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var forwardKey = FlowDirection == System.Windows.FlowDirection.RightToLeft ? Key.Left : Key.Right;
        var backKey = FlowDirection == System.Windows.FlowDirection.RightToLeft ? Key.Right : Key.Left;
        if (e.Key == Key.Enter || e.Key == forwardKey)
        {
            e.Handled = true;
            FocusStationList();
        }
        else if (e.Key == Key.Back || e.Key == backKey)
        {
            e.Handled = true;
            FocusListBoxSelectedItem(PrimaryFacetListBox);
        }
    }

    private void OpenSettingsWindow()
    {
        var dialog = new SettingsWindow(_vm) { Owner = this };
        dialog.ShowDialog();
        Activate();
    }

    private void OpenEqualizerWindow()
    {
        var dialog = new EqualizerWindow(_vm.SettingsService, _vm.PlayerService, _vm.Loc, _vm.AccessibilityService)
        {
            Owner = this
        };
        dialog.ShowDialog();
        Activate();
    }

    private void OpenNowPlayingWindow()
    {
        var dialog = new NowPlayingWindow(_vm)
        {
            Owner = this
        };
        dialog.ShowDialog();
        Activate();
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

    private void OpenCommunityWindow()
    {
        var dialog = new CommunityWindow(_vm.Loc, _vm.AccessibilityService, _vm.LogService) { Owner = this };
        dialog.ShowDialog();
    }

    private bool OpenUpdateWindow(UpdateReleaseInfo release)
        => OpenUpdateWindowWithAutoStart(release, autoStartDownload: false);

    private bool OpenUpdateWindowWithAutoStart(UpdateReleaseInfo release, bool autoStartDownload)
    {
        var activeOwner = OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible) ?? this;
        var dialog = new UpdateWindow(_vm.UpdateService, release, _vm.Loc, _vm.AccessibilityService, _vm.LogService, autoStartDownload)
        {
            Owner = activeOwner
        };
        dialog.ShowDialog();
        return dialog.ExitApplicationForUpdate;
    }

    private bool ShowUpdatePromptDialog(UpdateReleaseInfo release)
    {
        if (!IsVisible || WindowState == WindowState.Minimized)
        {
            _pendingStartupUpdateRelease = release;
            return false;
        }

        _pendingStartupUpdateRelease = null;
        var activeOwner = OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible) ?? this;
        var dialog = new UpdatePromptWindow(release, _vm.UpdateService.CurrentVersion, _vm.Loc, _vm.AccessibilityService)
        {
            Owner = activeOwner
        };
        dialog.ShowDialog();

        if (!dialog.UserConfirmedUpdate)
        {
            Activate();
        }

        return dialog.UserConfirmedUpdate;
    }

    private void ShowPostUpdateResultDialog(string primaryMessage, string? detailMessage, bool isError)
    {
        var dialog = new UpdateResultWindow(_vm.Loc, _vm.AccessibilityService, primaryMessage, detailMessage, isError)
        {
            Owner = IsVisible ? this : null
        };
        dialog.ShowDialog();
        Activate();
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

    private void ShowStationPropertiesDialog(RadioStation station)
    {
        var lines = new List<string>
        {
            $"{_vm.Loc["Col_Station"]}: {station.Name}",
            $"URL: {station.EffectiveStreamUrl}"
        };
        if (!string.IsNullOrWhiteSpace(station.Country)) lines.Add($"{_vm.Loc["Col_Country"]}: {station.Country}");
        if (!string.IsNullOrWhiteSpace(station.City)) lines.Add($"{_vm.Loc["Col_City"]}: {station.City}");
        if (!string.IsNullOrWhiteSpace(station.Codec) || station.Bitrate > 0)
            lines.Add($"Codec / Bitrate: {station.Codec} {(station.Bitrate > 0 ? $"{station.Bitrate} kbps" : string.Empty)}".Trim());
        if (!string.IsNullOrWhiteSpace(station.Language)) lines.Add($"{_vm.Loc["Nav_Languages"]}: {station.Language}");
        if (!string.IsNullOrWhiteSpace(station.Tags)) lines.Add($"{_vm.Loc["Col_Genre"]}: {station.Tags}");
        if (!string.IsNullOrWhiteSpace(station.Homepage)) lines.Add($"Web: {station.Homepage}");

        var body = string.Join(Environment.NewLine, lines);
        _vm.AccessibilityService.Announce(body);
        System.Windows.MessageBox.Show(
            this,
            body,
            _vm.Loc["Ctx_StationProperties"],
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private string? ShowSaveFavoritesFileDialog(string defaultFileName)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = _vm.Loc["Favorites_Export"],
            FileName = defaultFileName,
            DefaultExt = ".json",
            Filter = "Dare World Radio JSON (*.json)|*.json|Text File (*.txt)|*.txt|M3U Playlist (*.m3u)|*.m3u|PLS Playlist (*.pls)|*.pls|TapinRadio XML (*.xml)|*.xml|CSV (*.csv)|*.csv"
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private string? ShowOpenFavoritesFileDialog()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _vm.Loc["Favorites_Import"],
            Filter = "Supported lists (*.pls;*.txt;*.m3u;*.m3u8;*.xml;*.json;*.csv)|*.pls;*.txt;*.m3u;*.m3u8;*.xml;*.json;*.csv|PLS Playlist (*.pls)|*.pls|Text File (*.txt)|*.txt|TapinRadio XML (*.xml)|*.xml|All files (*.*)|*.*"
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private string[]? ShowOpenStationFilesDialog()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _vm.Loc["Favorites_Import"],
            Multiselect = true,
            Filter = "Supported lists (*.pls;*.txt;*.m3u;*.m3u8;*.xml;*.json;*.csv)|*.pls;*.txt;*.m3u;*.m3u8;*.xml;*.json;*.csv|PLS Playlist (*.pls)|*.pls|Text File (*.txt)|*.txt|M3U Playlist (*.m3u;*.m3u8)|*.m3u;*.m3u8|TapinRadio XML (*.xml)|*.xml|All files (*.*)|*.*"
        };
        return dialog.ShowDialog(this) == true ? dialog.FileNames : null;
    }

    private List<RadioStation>? ShowImportStationsPreviewDialog(FavoritesImportPreview preview)
    {
        var dlg = new ImportStationsPreviewWindow(preview, _vm.Loc, _vm.AccessibilityService)
        {
            Owner = this
        };
        return dlg.ShowDialog() == true ? dlg.SelectedStations : null;
    }
}
