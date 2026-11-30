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
        DataContext = loc;

        HeaderTitleText.Text = _loc.Format("Update_NewVersionTitle", release.Version);
        VersionSummaryText.Text = _loc.Format("Update_VersionCompare", updateService.CurrentVersion, release.Version);

        var modeLabel = release.IsPortablePackage ? _loc["Update_Mode_Portable"] : _loc["Update_Mode_Installer"];
        var sizeMb = release.PackageSizeBytes > 0 ? $" ({release.PackageSizeBytes / (1024.0 * 1024.0):0.0} MB)" : string.Empty;
        PackageInfoText.Text = _loc.Format("Update_PackageSummary", modeLabel, release.PackageFileName + sizeMb);

        ReleaseNotesTextBox.Text = string.IsNullOrWhiteSpace(release.ReleaseNotes)
            ? _loc["Update_NoReleaseNotes"]
            : release.ReleaseNotes;

        StatusMessageText.Text = _loc["Update_Status_Ready"];
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateNowButton.Focus();
        _a11y.Announce(_loc.Format("Update_A11y_Available", _release.Version));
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
        DownloadProgressBar.Visibility = Visibility.Visible;
        DownloadProgressBar.Value = 0;
        StatusMessageText.Text = _loc["Update_Status_Downloading"];
        _a11y.Announce(_loc["Update_Status_Downloading"]);

        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();

        try
        {
            var lastAnnouncedMilestone = 0;
            var progress = new Progress<double>(pct =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    DownloadProgressBar.Value = pct;
                    StatusMessageText.Text = pct >= 99.5
                        ? _loc["Update_Status_VerifyingSha256"]
                        : _loc.Format("Update_Status_DownloadingPct", $"{pct:0}");

                    var milestone = (int)(pct / 25.0) * 25;
                    if (milestone >= 25 && milestone <= 75 && milestone > lastAnnouncedMilestone)
                    {
                        lastAnnouncedMilestone = milestone;
                        _a11y.Announce(_loc.Format("Update_Status_DownloadingPct", milestone));
                    }
                });
            });

            var downloadResult = await _updateService.DownloadAndVerifyPackageAsync(_release, progress, _downloadCts.Token);
            if (!downloadResult.Success)
            {
                var errMsg = !string.IsNullOrWhiteSpace(downloadResult.ErrorKey)
                    ? _loc[downloadResult.ErrorKey]
                    : _loc["Update_Err_DownloadFailed"];
                StatusMessageText.Text = errMsg;
                _a11y.AnnounceError(errMsg);
                UpdateNowButton.IsEnabled = true;
                return;
            }

            StatusMessageText.Text = _loc["Update_Status_VerifiedInstalling"];
            _a11y.Announce(_loc["Update_Status_VerifiedInstalling"]);

            var installResult = _updateService.LaunchVerifiedUpdate(downloadResult.DownloadedFilePath, _release.Version);
            if (!installResult.Success)
            {
                var errMsg = !string.IsNullOrWhiteSpace(installResult.ErrorKey)
                    ? _loc[installResult.ErrorKey]
                    : _loc["Update_Err_InstallFailed"];
                StatusMessageText.Text = errMsg;
                _a11y.AnnounceError(errMsg);
                UpdateNowButton.IsEnabled = true;
                return;
            }

            ExitApplicationForUpdate = installResult.ShouldExitApplication;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            _log.Error("Error during update execution.", ex);
            StatusMessageText.Text = _loc["Update_Err_DownloadFailed"];
            _a11y.AnnounceError(StatusMessageText.Text);
            UpdateNowButton.IsEnabled = true;
        }
        finally
        {
            _isBusy = false;
        }
    }
}
