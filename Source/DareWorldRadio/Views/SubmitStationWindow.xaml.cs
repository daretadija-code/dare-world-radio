// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class SubmitStationWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly LogService _log;
    private readonly DatabaseService? _db;
    private readonly RadioPlayerService? _player;
    private readonly string? _relayUrl;
    private readonly string? _adminToken;
    private readonly GitHubSubmissionService _submissionService;
    private readonly SettingsService? _settings;
    private readonly EmailClientLauncherService _emailLauncher;
    private bool _isInitializingEmailClient;
    private bool _isPreviewPlaying;
    private SubmissionDuplicateCheckResult? _lastDuplicateResult;
    private StreamProbeAnalysis? _lastProbeResult;

    public LocalizationService Loc => _loc;
    public bool SubmittedSuccessfully { get; private set; }

    public ProposalEmailClient SelectedEmailClient
    {
        get
        {
            if (EmailClientComboBox.SelectedItem is ComboBoxItem item &&
                item.Tag is string tag &&
                Enum.TryParse<ProposalEmailClient>(tag, out var parsed))
            {
                return parsed;
            }
            return ProposalEmailClient.DefaultWindows;
        }
        set
        {
            _isInitializingEmailClient = true;
            try
            {
                var targetTag = value.ToString();
                for (var i = 0; i < EmailClientComboBox.Items.Count; i++)
                {
                    if (EmailClientComboBox.Items[i] is ComboBoxItem item &&
                        string.Equals(item.Tag as string, targetTag, StringComparison.OrdinalIgnoreCase))
                    {
                        EmailClientComboBox.SelectedIndex = i;
                        return;
                    }
                }
                EmailClientComboBox.SelectedIndex = 0;
            }
            finally
            {
                _isInitializingEmailClient = false;
            }
        }
    }

    public SubmitStationWindow(
        LocalizationService loc,
        AccessibilityService a11y,
        LogService log,
        DatabaseService? db = null,
        RadioPlayerService? player = null,
        string? relayUrl = null,
        string? adminToken = null,
        GitHubSubmissionService? submissionService = null,
        SettingsService? settings = null,
        EmailClientLauncherService? emailLauncher = null)
    {
        InitializeComponent();
        _loc = loc;
        _a11y = a11y;
        _log = log;
        _db = db;
        _player = player;
        _relayUrl = relayUrl;
        _adminToken = adminToken;
        _submissionService = submissionService ?? new GitHubSubmissionService(log);
        _settings = settings;
        _emailLauncher = emailLauncher ?? new EmailClientLauncherService(log);
        DataContext = this;
        FlowDirection = loc.IsRightToLeft ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;

        SelectedEmailClient = _settings?.Current.PreferredProposalEmailClient ?? ProposalEmailClient.DefaultWindows;

        if (_player is null)
        {
            PreviewAudioButton.Visibility = Visibility.Collapsed;
        }

        Loaded += (_, _) =>
        {
            _a11y.PushModalLiveRegions(PoliteLiveRegion, AssertiveLiveRegion);
            NameBox.Focus();
        };
        Closed += (_, _) =>
        {
            StopPreviewSafe();
            _a11y.PopModalLiveRegions(PoliteLiveRegion, AssertiveLiveRegion);
            if (submissionService is null)
            {
                _submissionService.Dispose();
            }
        };
    }

    public StationSubmissionDraft BuildDraftFromInputs() => new()
    {
        Name = NameBox.Text.Trim(),
        Country = CountryBox.Text.Trim(),
        City = CityBox.Text.Trim(),
        Genre = GenreBox.Text.Trim(),
        StreamUrl = StreamUrlBox.Text.Trim(),
        StreamQuality = QualityBox.Text.Trim(),
        Platform = "Windows"
    };

    private void ShowStatus(string message, bool isError)
    {
        StatusBanner.Text = message;
        StatusBanner.Visibility = Visibility.Visible;
        if (isError) _a11y.AnnounceError(message);
        else _a11y.Announce(message);
    }

    private void SetBusy(bool busy)
    {
        CheckStreamButton.IsEnabled = !busy;
        SendProposalButton.IsEnabled = !busy;
        PreviewAudioButton.IsEnabled = !busy;
        EmailClientComboBox.IsEnabled = !busy;
    }

    private void EmailClientComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingEmailClient || _settings is null) return;
        var chosen = SelectedEmailClient;
        if (_settings.Current.PreferredProposalEmailClient != chosen)
        {
            var next = _settings.Current.Clone();
            next.PreferredProposalEmailClient = chosen;
            _settings.Save(next);
        }
    }

    private string GetEmailClientDisplayName(ProposalEmailClient client) => client switch
    {
        ProposalEmailClient.MicrosoftOutlook => _loc["Sub_EmailClient_Outlook"],
        ProposalEmailClient.MozillaThunderbird => _loc["Sub_EmailClient_Thunderbird"],
        _ => _loc["Sub_EmailClient_DefaultWindows"]
    };

    private async Task RunAutomaticChecksAsync(StationSubmissionDraft draft)
    {
        var lines = new List<string>();
        _lastDuplicateResult = null;
        _lastProbeResult = null;

        // 1. Live stream reachability, playability & quality detection
        var probe = await _submissionService.ProbeStreamAsync(draft.StreamUrl);
        _lastProbeResult = probe;
        lines.Add(probe.Detail);

        if (probe.IsReachable && !string.IsNullOrWhiteSpace(probe.DetectedQualityDisplay) &&
            string.IsNullOrWhiteSpace(QualityBox.Text))
        {
            QualityBox.Text = probe.DetectedQualityDisplay;
            draft.StreamQuality = probe.DetectedQualityDisplay;
            lines.Add(_loc.Format("Sub_Msg_QualityAutoDetected", probe.DetectedQualityDisplay));
        }

        // 2. Local catalog duplicate check
        if (_db is not null)
        {
            var probeItem = new StationSubmissionItem
            {
                StationName = draft.Name,
                Country = draft.Country,
                City = draft.City,
                StreamUrl = draft.StreamUrl
            };
            var dup = await GitHubSubmissionService.CheckDuplicateAsync(_db, probeItem);
            _lastDuplicateResult = dup;
            if (dup.HasDuplicate && dup.ExistingStation is not null)
            {
                lines.Add(_loc.Format("Sub_Warn_DuplicateFound", dup.ExistingStation.Name, dup.ExistingStation.DisplayLocation));
            }
            else
            {
                lines.Add(_loc["Sub_Msg_NoDuplicateFound"]);
            }
        }

        var summary = string.Join(Environment.NewLine, lines);
        CheckSummaryBox.Text = summary;
        CheckSummaryBorder.Visibility = Visibility.Visible;

        if (!probe.IsReachable)
            ShowStatus(probe.Detail, isError: true);
        else if (_lastDuplicateResult?.HasDuplicate == true && _lastDuplicateResult.ExistingStation is not null)
            ShowStatus(_loc.Format("Sub_Warn_DuplicateFound", _lastDuplicateResult.ExistingStation.Name, _lastDuplicateResult.ExistingStation.DisplayLocation), isError: true);
        else
            ShowStatus(probe.Detail, isError: false);
    }

    private async void CheckStreamButton_Click(object sender, RoutedEventArgs e)
    {
        var draft = BuildDraftFromInputs();
        if (!RadioBrowserApiService.IsValidStreamUrl(draft.StreamUrl))
        {
            ShowStatus(_loc["Sub_Err_InvalidStreamUrl"], isError: true);
            StreamUrlBox.Focus();
            return;
        }

        SetBusy(true);
        ShowStatus(_loc["Sub_Msg_CheckingStream"], isError: false);
        try
        {
            await RunAutomaticChecksAsync(draft);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void PreviewAudioButton_Click(object sender, RoutedEventArgs e)
    {
        if (_player is null) return;

        if (_isPreviewPlaying)
        {
            StopPreviewSafe();
            ShowStatus(_loc["Sub_Msg_PreviewStopped"], isError: false);
            return;
        }

        var url = StreamUrlBox.Text.Trim();
        if (!RadioBrowserApiService.IsValidStreamUrl(url))
        {
            ShowStatus(_loc["Sub_Err_InvalidStreamUrl"], isError: true);
            StreamUrlBox.Focus();
            return;
        }

        var previewStation = new RadioStation
        {
            StationUuid = "dwr-preview-temp",
            Name = string.IsNullOrWhiteSpace(NameBox.Text) ? "Preview" : NameBox.Text.Trim(),
            Url = url,
            UrlResolved = url,
            Country = CountryBox.Text.Trim(),
            City = CityBox.Text.Trim()
        };

        _isPreviewPlaying = true;
        UpdatePreviewButtonUi();
        ShowStatus(_loc["Sub_Msg_PreviewPlaying"], isError: false);
        try
        {
            await _player.PlayStationAsync(previewStation);
        }
        catch (Exception ex)
        {
            _log.Warn("Preview audio playback failed.", ex);
            _isPreviewPlaying = false;
            UpdatePreviewButtonUi();
            ShowStatus(_loc["Err_StreamUnavailable"], isError: true);
        }
    }

    private void UpdatePreviewButtonUi()
    {
        var label = _isPreviewPlaying ? _loc["Sub_Btn_StopPreview"] : _loc["Sub_Btn_PreviewAudio"];
        PreviewAudioButton.Content = label;
        AutomationProperties.SetName(PreviewAudioButton, label);
    }

    private void StopPreviewSafe()
    {
        if (!_isPreviewPlaying) return;
        _isPreviewPlaying = false;
        UpdatePreviewButtonUi();
        try { _ = _player?.StopAsync(); } catch { }
    }

    private async void SendProposalButton_Click(object sender, RoutedEventArgs e)
    {
        var draft = BuildDraftFromInputs();
        var validation = GitHubSubmissionService.ValidateDraft(draft);
        if (!validation.IsValid)
        {
            var errMsg = _loc[validation.ErrorKey ?? "Sub_Err_RequiredFields"];
            ShowStatus(errMsg, isError: true);
            return;
        }

        SetBusy(true);
        try
        {
            if (_lastProbeResult is null)
            {
                ShowStatus(_loc["Sub_Msg_CheckingStream"], isError: false);
                await RunAutomaticChecksAsync(draft);
                draft = BuildDraftFromInputs();
            }

            if (_lastDuplicateResult?.HasDuplicate == true && _lastDuplicateResult.ExistingStation is not null)
            {
                var dupQuestion = _loc.Format(
                    "Sub_Confirm_DuplicateSendAnyway",
                    _lastDuplicateResult.ExistingStation.Name,
                    _lastDuplicateResult.ExistingStation.DisplayLocation);
                var ans = System.Windows.MessageBox.Show(
                    this, dupQuestion, _loc["Sub_WindowTitle"],
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (ans != MessageBoxResult.Yes) return;
            }
            else if (_lastProbeResult is not null && !_lastProbeResult.IsReachable)
            {
                var offlineQuestion = _loc["Sub_Confirm_OfflineSendAnyway"];
                var ans = System.Windows.MessageBox.Show(
                    this, offlineQuestion, _loc["Sub_WindowTitle"],
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (ans != MessageBoxResult.Yes) return;
            }

            ShowStatus(_loc["Sub_Msg_SendingProposal"], isError: false);
            var res = await _submissionService.SubmitProposalDirectAsync(draft, _relayUrl, _adminToken);
            if (!res.Success)
            {
                var err = _loc[res.MessageKey];
                if (!string.IsNullOrWhiteSpace(res.ErrorDetail)) err = $"{err} ({res.ErrorDetail})";
                ShowStatus(err, isError: true);
                return;
            }

            var usedEmailClient = SelectedEmailClient;
            var copiedFallback = false;
            if (res.OpenedEmailClient && !string.IsNullOrWhiteSpace(res.MailtoOrTrackingUrl))
            {
                var payload = EmailClientLauncherService.BuildProposalPayload(draft);
                var launch = _emailLauncher.Launch(usedEmailClient, payload);

                if (!launch.Success && launch.ClientNotFound && usedEmailClient != ProposalEmailClient.DefaultWindows)
                {
                    var clientName = GetEmailClientDisplayName(usedEmailClient);
                    var notFoundMsg = _loc.Format("Sub_Confirm_EmailClientNotFoundFallback", clientName);
                    ShowStatus(notFoundMsg, isError: true);
                    var fallbackAnswer = System.Windows.MessageBox.Show(
                        this, notFoundMsg, _loc["Sub_WindowTitle"],
                        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
                    if (fallbackAnswer != MessageBoxResult.Yes)
                    {
                        EmailClientComboBox.Focus();
                        return;
                    }

                    usedEmailClient = ProposalEmailClient.DefaultWindows;
                    launch = _emailLauncher.Launch(usedEmailClient, payload);
                }

                if (!launch.Success)
                {
                    try { System.Windows.Clipboard.SetText(GitHubSubmissionService.BuildProposalEmailBody(draft)); } catch { }
                    copiedFallback = true;
                    ShowStatus(_loc["Sub_Msg_EmailCopiedFallback"], isError: false);
                }
            }

            SubmittedSuccessfully = true;
            StopPreviewSafe();
            var successMsg = res.SentDirectly
                ? _loc.Format("Sub_Msg_SentDirectSuccess", res.TrackingId)
                : (copiedFallback
                    ? _loc["Sub_Msg_EmailCopiedFallback"]
                    : _loc.Format("Sub_Msg_SentEmailSuccessClient", GetEmailClientDisplayName(usedEmailClient)));
            ShowStatus(successMsg, isError: false);
            System.Windows.MessageBox.Show(this, successMsg, _loc["Sub_WindowTitle"], MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
            Close();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }
}
