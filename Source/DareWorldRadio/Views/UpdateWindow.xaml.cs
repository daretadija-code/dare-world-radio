using System.ComponentModel;
using System.Windows;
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
    private CancellationTokenSource? _downloadCts;
    private bool _isBusy;

    public bool ExitApplicationForUpdate { get; private set; }

    public UpdateWindow(
        UpdateService updateService,
        UpdateReleaseInfo release,
        LocalizationService loc,
        AccessibilityService a11y,
        LogService log)
    {
        InitializeComponent();
        _updateService = updateService;
        _release = release;
        _loc = loc;
        _a11y = a11y;
        _log = log;
        _languageCode = loc.CurrentLanguageCode;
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
        var url = !string.IsNullOrWhiteSpace(_release.HtmlUrl) ? _release.HtmlUrl : UpdateService.OfficialRepoUrl;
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

        _isBusy = true;
        UpdateNowButton.IsEnabled = false;
        OpenGitHubButton.IsEnabled = false;
        DownloadProgressBar.Visibility = Visibility.Visible;
        ProgressPercentText.Visibility = Visibility.Visible;
        DownloadProgressBar.Value = 0;
        ProgressPercentText.Text = "0%";
        StatusMessageText.Text = _loc["Update_Status_Downloading"];
        _a11y.Announce(_loc["Update_Status_Downloading"]);

        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();

        try
        {
            var lastAnnouncedMilestone = 0;

            // Stage 1: Download (0% -> 75%) + SHA-256 & integrity check (75% -> 82%)
            var downloadProgress = new Progress<double>(rawPct =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    var mappedPct = rawPct >= 99.5
                        ? 80.0
                        : Math.Clamp(rawPct * 0.75, 0, 75.0);

                    DownloadProgressBar.Value = mappedPct;
                    ProgressPercentText.Text = $"{mappedPct:0}%";
                    StatusMessageText.Text = rawPct >= 99.5
                        ? _loc["Update_Status_VerifyingSha256"]
                        : _loc.Format("Update_Status_DownloadingPct", $"{mappedPct:0}");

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

            // Stage 2: Backup, staging & wizard-free automatic installation (82% -> 100%)
            var installProgress = new Progress<UpdateProgressReport>(report =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    DownloadProgressBar.Value = Math.Clamp(report.Percent, 0, 100);
                    ProgressPercentText.Text = $"{report.Percent:0}%";
                    StatusMessageText.Text = _loc[report.StageKey];
                });
            });

            StatusMessageText.Text = _loc["Update_Status_VerifiedInstalling"];
            DownloadProgressBar.Value = 82;
            ProgressPercentText.Text = "82%";
            _a11y.Announce(_loc["Update_Status_VerifiedInstalling"]);

            var installResult = await Task.Run(() => _updateService.LaunchVerifiedUpdate(
                downloadResult.DownloadedFilePath,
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
                EnableRetryState();
                return;
            }

            DownloadProgressBar.Value = 100;
            ProgressPercentText.Text = "100%";
            StatusMessageText.Text = _loc["Update_Status_RestartingForUpdate"];
            _a11y.Announce(_loc["Update_Status_RestartingForUpdate"]);

            // Brief pause so user & screen reader observe 100% before automatic shutdown & restart
            await Task.Delay(350);

            ExitApplicationForUpdate = installResult.ShouldExitApplication;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            _log.Error("Error during update execution.", ex);
            StatusMessageText.Text = _loc["Update_Err_DownloadFailed"];
            _a11y.AnnounceError(StatusMessageText.Text);
            EnableRetryState();
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void EnableRetryState()
    {
        UpdateNowButton.Content = _loc["Update_Btn_Retry"];
        System.Windows.Automation.AutomationProperties.SetName(UpdateNowButton, _loc["Update_Btn_Retry"]);
        UpdateNowButton.IsEnabled = true;
        OpenGitHubButton.IsEnabled = true;
    }
}
