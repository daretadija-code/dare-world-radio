// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class UpdateWindow : Window
{
    private readonly UpdateService _updateService;
    private readonly UpdateReleaseInfo _release;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly LogService _log;
    private readonly string _languageCode;
    private readonly bool _autoStartDownload;
    private CancellationTokenSource? _downloadCts;
    private string? _verifiedDownloadedFilePath;
    private bool _isReadyToApply;
    private bool _isBusy;

    public bool ExitApplicationForUpdate { get; private set; }
    public bool IsReadyToApply => _isReadyToApply;

    public UpdateWindow(
        UpdateService updateService,
        UpdateReleaseInfo release,
        LocalizationService loc,
        AccessibilityService a11y,
        LogService log,
        bool autoStartDownload = false)
    {
        InitializeComponent();
        _updateService = updateService;
        _release = release;
        _loc = loc;
        _a11y = a11y;
        _log = log;
        _languageCode = loc.CurrentLanguageCode;
        _autoStartDownload = autoStartDownload;
        DataContext = loc;
        FlowDirection = loc.CurrentFlowDirection;
        Language = loc.CurrentXmlLanguage;

        HeaderTitleText.Text = _loc.Format("Update_NewVersionTitle", release.Version);
        UpdateKindText.Text = release.UpdateKind == UpdateKind.MajorUpdate
            ? _loc["Update_Kind_Major"]
            : _loc["Update_Kind_Small"];
        VersionSummaryText.Text = _loc.Format("Update_VersionCompare", updateService.CurrentVersion, release.Version);

        var modeLabel = release.DeliveryMode switch
        {
            UpdateDeliveryMode.PortableZip => _loc["Update_Mode_Portable"],
            UpdateDeliveryMode.SmallPatchZip => _loc["Update_Mode_SmallPatch"],
            _ => _loc["Update_Mode_Installer"]
        };
        var sizeMb = release.PackageSizeBytes > 0 ? $" ({release.PackageSizeBytes / (1024.0 * 1024.0):0.0} MB)" : string.Empty;
        PackageInfoText.Text = _loc.Format("Update_PackageSummary", modeLabel, release.PackageFileName + sizeMb);
        AutoInstallNoteText.Text = _loc["Update_AutoSeamlessNote"];

        ReleaseNotesTextBox.Text = string.IsNullOrWhiteSpace(release.ReleaseNotes)
            ? _loc["Update_NoReleaseNotes"]
            : release.ReleaseNotes;

        StatusMessageText.Text = _loc["Update_Status_Ready"];
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _a11y.PushModalLiveRegions(UpdateLivePoliteText, UpdateLiveAssertiveText);
        UpdateNowButton.Focus();
        _a11y.Announce(_loc.Format("Update_A11y_Available", _release.Version));

        if (_autoStartDownload)
        {
            Dispatcher.BeginInvoke(() => _ = StartDownloadAndVerifyAsync());
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _a11y.PopModalLiveRegions(UpdateLivePoliteText, UpdateLiveAssertiveText);
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_isBusy)
        {
            _downloadCts?.Cancel();
        }
    }

    private void OpenGitHubButton_Click(object sender, RoutedEventArgs e)
    {
        var url = !string.IsNullOrWhiteSpace(_release.PackageDownloadUrl)
            ? _release.PackageDownloadUrl
            : (!string.IsNullOrWhiteSpace(_release.HtmlUrl) ? _release.HtmlUrl : UpdateService.OfficialLatestReleasePageUrl);
        LicenseContentProvider.TryOpenExternalUri(url, _log);
    }

    private void LaterButton_Click(object sender, RoutedEventArgs e)
    {
        _downloadCts?.Cancel();
        DialogResult = false;
        Close();
    }

    private async void UpdateNowButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;

        if (_isReadyToApply && !string.IsNullOrWhiteSpace(_verifiedDownloadedFilePath))
        {
            await ApplyVerifiedUpdateAndCloseAsync();
            return;
        }

        await StartDownloadAndVerifyAsync();
    }

    private async Task StartDownloadAndVerifyAsync()
    {
        if (_isBusy) return;

        _isBusy = true;
        _isReadyToApply = false;
        _verifiedDownloadedFilePath = null;
        UpdateNowButton.IsEnabled = false;
        OpenGitHubButton.IsEnabled = false;
        DownloadProgressBar.Visibility = Visibility.Visible;
        ProgressPercentText.Visibility = Visibility.Visible;
        UpdateProgressDisplay(0, _loc["Update_Status_Downloading"]);
        _a11y.Announce(_loc.Format("Update_Status_DownloadingPct", 0));

        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();

        try
        {
            var lastAnnouncedMilestone = 0;

            // Stage 1: Download (0% -> 95%) + SHA-256 & package integrity verification (95% -> 100%)
            var downloadProgress = new Progress<double>(rawPct =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    var mappedPct = rawPct >= 99.5
                        ? 96.0
                        : Math.Clamp(rawPct * 0.95, 0, 95.0);

                    var status = rawPct >= 99.5
                        ? _loc["Update_Status_VerifyingSha256"]
                        : _loc.Format("Update_Status_DownloadingPct", $"{mappedPct:0}");

                    UpdateProgressDisplay(mappedPct, status);

                    var milestone = (int)(mappedPct / 25.0) * 25;
                    if (milestone >= 25 && milestone <= 75 && milestone > lastAnnouncedMilestone)
                    {
                        lastAnnouncedMilestone = milestone;
                        _a11y.Announce(_loc.Format("Update_Status_DownloadingPct", milestone));
                    }
                });
            });

            var downloadResult = await _updateService.DownloadAndVerifyPackageAsync(_release, downloadProgress, _downloadCts.Token);
            if (!downloadResult.Success)
            {
                var errMsg = !string.IsNullOrWhiteSpace(downloadResult.ErrorKey)
                    ? _loc[downloadResult.ErrorKey]
                    : _loc["Update_Err_DownloadFailed"];
                StatusMessageText.Text = errMsg;
                _a11y.AnnounceError(errMsg);
                EnableRetryState();
                return;
            }

            // Download & SHA-256 integrity verification reached 100%: present Ready state and wait for user to press OK ("U redu")
            _verifiedDownloadedFilePath = downloadResult.DownloadedFilePath;
            _isReadyToApply = true;

            var readyMessage = _loc["Update_Status_ReadyToApply"];
            UpdateProgressDisplay(100, readyMessage);

            UpdateNowButton.Content = _loc["Btn_Ok"];
            AutomationProperties.SetName(UpdateNowButton, _loc["Btn_Ok"]);
            UpdateNowButton.IsEnabled = true;
            UpdateNowButton.IsDefault = true;
            Activate();
            UpdateNowButton.Focus();
            System.Windows.Input.Keyboard.Focus(UpdateNowButton);

            _a11y.Announce(readyMessage, assertive: true);
        }
        catch (Exception ex)
        {
            _log.Error("Error during update download.", ex);
            StatusMessageText.Text = _loc["Update_Err_DownloadFailed"];
            _a11y.AnnounceError(StatusMessageText.Text);
            EnableRetryState();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task ApplyVerifiedUpdateAndCloseAsync()
    {
        if (_isBusy || string.IsNullOrWhiteSpace(_verifiedDownloadedFilePath)) return;

        _isBusy = true;
        UpdateNowButton.IsEnabled = false;
        LaterButton.IsEnabled = false;
        OpenGitHubButton.IsEnabled = false;

        try
        {
            var installProgress = new Progress<UpdateProgressReport>(report =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    UpdateProgressDisplay(Math.Clamp(report.Percent, 0, 100), _loc[report.StageKey]);
                });
            });

            StatusMessageText.Text = _loc["Update_Status_VerifiedInstalling"];
            _a11y.Announce(_loc["Update_Status_VerifiedInstalling"]);

            var installResult = await Task.Run(() => _updateService.LaunchVerifiedUpdate(
                _verifiedDownloadedFilePath,
                _release.Version,
                _release.DeliveryMode,
                _languageCode,
                installProgress));

            if (!installResult.Success)
            {
                var errMsg = !string.IsNullOrWhiteSpace(installResult.ErrorKey)
                    ? _loc[installResult.ErrorKey]
                    : _loc["Update_Err_InstallFailed"];
                StatusMessageText.Text = errMsg;
                _a11y.AnnounceError(errMsg);
                LaterButton.IsEnabled = true;
                EnableRetryState();
                return;
            }

            UpdateProgressDisplay(100, _loc["Update_Status_RestartingForUpdate"]);
            _a11y.Announce(_loc["Update_Status_RestartingForUpdate"]);

            ExitApplicationForUpdate = installResult.ShouldExitApplication;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            _log.Error("Error launching external updater.", ex);
            StatusMessageText.Text = _loc["Update_Err_InstallFailed"];
            _a11y.AnnounceError(StatusMessageText.Text);
            LaterButton.IsEnabled = true;
            EnableRetryState();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void UpdateProgressDisplay(double percent, string statusText)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        DownloadProgressBar.Value = clamped;
        ProgressPercentText.Text = $"{clamped:0}%";
        StatusMessageText.Text = statusText;
        AutomationProperties.SetName(DownloadProgressBar, $"{_loc["Update_ProgressLabel"]}: {clamped:0}%");
    }

    private void EnableRetryState()
    {
        _isReadyToApply = false;
        _verifiedDownloadedFilePath = null;
        UpdateNowButton.Content = _loc["Update_Btn_Retry"];
        AutomationProperties.SetName(UpdateNowButton, _loc["Update_Btn_Retry"]);
        UpdateNowButton.IsEnabled = true;
        OpenGitHubButton.IsEnabled = true;
    }
}
