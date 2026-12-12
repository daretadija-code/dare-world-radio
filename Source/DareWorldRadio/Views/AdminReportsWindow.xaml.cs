// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class AdminReportsWindow : Window
{
    private readonly StationProblemReportService _service;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly GitHubSubmissionService _submissionService;
    private readonly RadioPlayerService? _player;
    private readonly Func<CuratedStationEntry?, string?, Task>? _onLocalCatalogChanged;

    private List<StationSubmissionItem> _allSubmissions = [];
    private List<StationProblemReportItem> _allReports = [];
    private List<ArchivedStationEntry> _archivedStations = [];
    private bool _isPreviewPlaying;

    public AdminReportsWindow(
        StationProblemReportService service,
        LocalizationService loc,
        AccessibilityService a11y,
        LogService? log = null,
        RadioPlayerService? player = null,
        Func<CuratedStationEntry?, string?, Task>? onLocalCatalogChanged = null)
    {
        InitializeComponent();
        _service = service;
        _loc = loc;
        _a11y = a11y;
        _player = player;
        _onLocalCatalogChanged = onLocalCatalogChanged;
        _submissionService = new GitHubSubmissionService(log ?? new LogService(new AppPaths()));

        ApplyLocalization();
        UpdateAdminUiState();

        Loaded += async (_, _) =>
        {
            await _service.TryRestoreSavedAdminSessionAsync();
            UpdateAdminUiState();
            await LoadDataAsync();
        };
        Closed += (_, _) =>
        {
            StopPreviewSafe();
            _submissionService.Dispose();
        };
    }

    private void ApplyLocalization()
    {
        Title = _loc["Admin_Reports_Title"];
        HeadingText.Text = _loc["Admin_Reports_Title"];
        SubtitleText.Text = _loc["Admin_Reports_Subtitle"];

        SubmissionsTab.Header = _loc["Admin_Tab_Submissions"];
        ReportsTab.Header = _loc["Admin_Tab_Reports"];
        ArchivedTab.Header = _loc["Admin_Tab_Archived"];
        AuditTab.Header = _loc["Admin_Tab_AuditHistory"];

        SubFilterLabel.Content = _loc["Admin_Filter_Status"];
        FilterStatusLabel.Content = _loc["Admin_Filter_Status"];
        AdminSignInButton.Content = _loc["Admin_Btn_SignIn"];
        AdminSignOutButton.Content = _loc["Admin_Btn_SignOut"];
        RefreshButton.Content = _loc["Btn_Refresh"];

        // Submissions tab labels
        SubEditHeadingText.Text = _loc["Admin_Heading_ReviewSubmission"];
        SubEditNameLabel.Content = _loc["Field_StationName"];
        SubEditCountryLabel.Content = _loc["Field_Country"];
        SubEditCityLabel.Content = _loc["Field_City"];
        SubEditGenreLabel.Content = _loc["Sub_Field_Genre"];
        SubEditQualityLabel.Content = _loc["Sub_Field_Quality"];
        SubEditUrlLabel.Content = _loc["Sub_Field_StreamUrl"];
        SubAdminNoteLabel.Content = _loc["Admin_Label_Note"];
        SubPreviewAudioButton.Content = _loc["Sub_Btn_PreviewAudio"];
        SubOpenGitHubButton.Content = _loc["Sub_Btn_OpenGitHub"];
        SubSaveEditButton.Content = _loc["Admin_Btn_SaveEdit"];
        SubApproveButton.Content = _loc["Admin_Btn_ApproveStation"];
        SubRejectButton.Content = _loc["Admin_Btn_Reject"];
        SubDeleteDuplicateButton.Content = _loc["Admin_Btn_DeleteDuplicate"];

        // Problem reports tab labels
        AdminEditHeadingText.Text = _loc["Admin_Heading_EditApprove"];
        EditNameLabel.Content = _loc["Rep_Label_ProposedName"];
        EditCityLabel.Content = _loc["Rep_Label_ProposedCity"];
        EditCountryLabel.Content = _loc["Rep_Label_ProposedCountry"];
        EditUrlLabel.Content = _loc["Rep_Label_ProposedUrl"];
        AdminNoteLabel.Content = _loc["Admin_Label_Note"];
        SaveEditButton.Content = _loc["Admin_Btn_SaveEdit"];
        ApproveButton.Content = _loc["Admin_Btn_Approve"];
        RejectButton.Content = _loc["Admin_Btn_Reject"];
        ResolveButton.Content = _loc["Admin_Btn_Resolve"];
        OpenGitHubButton.Content = _loc["Sub_Btn_OpenGitHub"];

        // Archived stations tab labels
        ArchivedPreviewButton.Content = _loc["Sub_Btn_PreviewAudio"];
        RestoreArchivedButton.Content = _loc["Admin_Btn_RestoreStation"];
        CloseButton.Content = _loc["Btn_Close"];

        // AutomationProperties for NVDA / JAWS / Narrator
        AutomationProperties.SetName(AdminTokenBox, _loc["Admin_Token_Hint"]);
        AutomationProperties.SetName(AdminSignInButton, _loc["Admin_Btn_SignIn"]);
        AutomationProperties.SetName(AdminSignOutButton, _loc["Admin_Btn_SignOut"]);
        AutomationProperties.SetName(RefreshButton, _loc["Btn_Refresh"]);

        AutomationProperties.SetName(SubStatusFilterCombo, _loc["Admin_Filter_Status"]);
        AutomationProperties.SetName(SubmissionsListBox, _loc["Admin_Tab_Submissions"]);
        AutomationProperties.SetName(SubEditNameBox, _loc["Field_StationName"]);
        AutomationProperties.SetName(SubEditCountryBox, _loc["Field_Country"]);
        AutomationProperties.SetName(SubEditCityBox, _loc["Field_City"]);
        AutomationProperties.SetName(SubEditGenreBox, _loc["Sub_Field_Genre"]);
        AutomationProperties.SetName(SubEditQualityBox, _loc["Sub_Field_Quality"]);
        AutomationProperties.SetName(SubEditUrlBox, _loc["Sub_Field_StreamUrl"]);
        AutomationProperties.SetName(SubAdminNoteBox, _loc["Admin_Label_Note"]);
        AutomationProperties.SetName(SubPreviewAudioButton, _loc["Sub_Btn_PreviewAudio"]);
        AutomationProperties.SetName(SubOpenGitHubButton, _loc["Sub_Btn_OpenGitHub"]);
        AutomationProperties.SetName(SubSaveEditButton, _loc["Admin_Btn_SaveEdit"]);
        AutomationProperties.SetName(SubApproveButton, _loc["Admin_Btn_ApproveStation"]);
        AutomationProperties.SetName(SubRejectButton, _loc["Admin_Btn_Reject"]);
        AutomationProperties.SetName(SubDeleteDuplicateButton, _loc["Admin_Btn_DeleteDuplicate"]);

        AutomationProperties.SetName(StatusFilterCombo, _loc["Admin_Filter_Status"]);
        AutomationProperties.SetName(ReportsListBox, _loc["Admin_Tab_Reports"]);
        AutomationProperties.SetName(ArchivedListBox, _loc["Admin_Tab_Archived"]);
        AutomationProperties.SetName(AuditListBox, _loc["Admin_Tab_AuditHistory"]);
        AutomationProperties.SetName(EditNameBox, _loc["Rep_Label_ProposedName"]);
        AutomationProperties.SetName(EditCityBox, _loc["Rep_Label_ProposedCity"]);
        AutomationProperties.SetName(EditCountryBox, _loc["Rep_Label_ProposedCountry"]);
        AutomationProperties.SetName(EditUrlBox, _loc["Rep_Label_ProposedUrl"]);
        AutomationProperties.SetName(AdminNoteBox, _loc["Admin_Label_Note"]);
        AutomationProperties.SetName(SaveEditButton, _loc["Admin_Btn_SaveEdit"]);
        AutomationProperties.SetName(ApproveButton, _loc["Admin_Btn_Approve"]);
        AutomationProperties.SetName(RejectButton, _loc["Admin_Btn_Reject"]);
        AutomationProperties.SetName(ResolveButton, _loc["Admin_Btn_Resolve"]);
        AutomationProperties.SetName(OpenGitHubButton, _loc["Sub_Btn_OpenGitHub"]);
        AutomationProperties.SetName(ArchivedPreviewButton, _loc["Sub_Btn_PreviewAudio"]);
        AutomationProperties.SetName(RestoreArchivedButton, _loc["Admin_Btn_RestoreStation"]);
        AutomationProperties.SetName(CloseButton, _loc["Btn_Close"]);

        SubStatusFilterCombo.ItemsSource = new[]
        {
            _loc["Filter_All"],
            _loc["Sub_Status_Pending"],
            _loc["Sub_Status_Approved"],
            _loc["Sub_Status_Rejected"]
        };
        SubStatusFilterCombo.SelectedIndex = 0;

        StatusFilterCombo.ItemsSource = new[]
        {
            _loc["Filter_All"],
            _loc["Sub_Status_Pending"],
            _loc["Sub_Status_Reviewing"],
            _loc["Sub_Status_Approved"],
            _loc["Sub_Status_Rejected"],
            _loc["Rep_Status_Resolved"]
        };
        StatusFilterCombo.SelectedIndex = 0;
    }

    private void UpdateAdminUiState()
    {
        var authed = _service.IsAdminAuthenticated;
        AdminAuthStatusText.Text = authed
            ? _loc.Format("Admin_Status_Authenticated", _service.VerifiedAdminLogin)
            : _loc["Admin_Status_ReadOnly"];

        AdminTokenBox.Visibility = authed ? Visibility.Collapsed : Visibility.Visible;
        AdminSignInButton.Visibility = authed ? Visibility.Collapsed : Visibility.Visible;
        AdminSignOutButton.Visibility = authed ? Visibility.Visible : Visibility.Collapsed;

        // Submissions tab controls
        var hasSub = SubmissionsListBox.SelectedItem is StationSubmissionItem;
        SubEditNameBox.IsEnabled = authed;
        SubEditCountryBox.IsEnabled = authed;
        SubEditCityBox.IsEnabled = authed;
        SubEditGenreBox.IsEnabled = authed;
        SubEditQualityBox.IsEnabled = authed;
        SubEditUrlBox.IsEnabled = authed;
        SubAdminNoteBox.IsEnabled = authed;
        SubSaveEditButton.IsEnabled = authed && hasSub;
        SubApproveButton.IsEnabled = authed && hasSub;
        SubRejectButton.IsEnabled = authed && hasSub;
        SubDeleteDuplicateButton.IsEnabled = authed && hasSub;
        SubPreviewAudioButton.IsEnabled = _player is not null && hasSub;
        SubOpenGitHubButton.IsEnabled = hasSub;

        // Problem reports tab controls
        var hasRep = ReportsListBox.SelectedItem is StationProblemReportItem;
        EditNameBox.IsEnabled = authed;
        EditCityBox.IsEnabled = authed;
        EditCountryBox.IsEnabled = authed;
        EditUrlBox.IsEnabled = authed;
        AdminNoteBox.IsEnabled = authed;
        SaveEditButton.IsEnabled = authed && hasRep;
        ApproveButton.IsEnabled = authed && hasRep;
        RejectButton.IsEnabled = authed && hasRep;
        ResolveButton.IsEnabled = authed && hasRep;
        OpenGitHubButton.IsEnabled = hasRep;

        // Archived stations tab controls
        var hasArch = ArchivedListBox.SelectedItem is ArchivedStationEntry;
        ArchivedPreviewButton.IsEnabled = _player is not null && hasArch;
        RestoreArchivedButton.IsEnabled = authed && hasArch;
    }

    private async Task LoadDataAsync()
    {
        SetStatus(_loc["Admin_Msg_Loading"]);

        var subsTask = _submissionService.FetchSubmissionsAsync();
        var reportsTask = _service.FetchReportsAsync();
        var archivedTask = _service.FetchArchivedStationsAsync();
        var auditTask = _service.FetchAuditHistoryAsync();

        await Task.WhenAll(subsTask, reportsTask, archivedTask, auditTask);

        var subsRes = await subsTask;
        if (subsRes.Success)
        {
            _allSubmissions = subsRes.Items;
            ApplySubmissionsFilter();
        }

        var reportsRes = await reportsTask;
        if (reportsRes.Success)
        {
            _allReports = reportsRes.Items;
            ApplyFilter();
        }

        _archivedStations = await archivedTask;
        ArchivedListBox.ItemsSource = _archivedStations;
        if (_archivedStations.Count > 0) ArchivedListBox.SelectedIndex = 0;
        else ShowArchivedDetails(null);

        AuditListBox.ItemsSource = await auditTask;

        SetStatus(_loc.Format("Admin_Msg_SummaryLoaded", _allSubmissions.Count, _allReports.Count, _archivedStations.Count));
        UpdateAdminUiState();
    }

    // ==================== SUBMISSIONS TAB ====================

    private void ApplySubmissionsFilter()
    {
        var idx = SubStatusFilterCombo.SelectedIndex;
        IEnumerable<StationSubmissionItem> q = _allSubmissions;
        q = idx switch
        {
            1 => q.Where(s => s.Status is SubmissionStatus.Pending or SubmissionStatus.Reviewing),
            2 => q.Where(s => s.Status == SubmissionStatus.Approved),
            3 => q.Where(s => s.Status == SubmissionStatus.Rejected),
            _ => q
        };
        var list = q.ToList();
        SubmissionsListBox.ItemsSource = list;
        if (list.Count > 0) SubmissionsListBox.SelectedIndex = 0;
        else ShowSubmissionDetails(null);
    }

    private void ShowSubmissionDetails(StationSubmissionItem? item)
    {
        if (item is null)
        {
            SubDetailHeaderText.Text = _loc["Admin_NoSelection"];
            SubDetailSummaryBox.Text = string.Empty;
            SubEditNameBox.Text = string.Empty;
            SubEditCountryBox.Text = string.Empty;
            SubEditCityBox.Text = string.Empty;
            SubEditGenreBox.Text = string.Empty;
            SubEditQualityBox.Text = string.Empty;
            SubEditUrlBox.Text = string.Empty;
            SubAdminNoteBox.Text = string.Empty;
            UpdateAdminUiState();
            return;
        }

        SubDetailHeaderText.Text = $"#{item.IssueNumber} — {item.StationName} ({item.StatusDisplay})";
        SubDetailSummaryBox.Text = string.Join(Environment.NewLine, new[]
        {
            $"Predlog: #{item.IssueNumber} ({item.StatusDisplay})",
            $"Datum: {item.CreatedAtDisplay}",
            $"Lokacija: {item.LocationDisplay}",
            $"Žanrovi: {item.Genre}",
            $"Kvalitet: {(string.IsNullOrWhiteSpace(item.StreamQuality) ? "-" : item.StreamQuality)}",
            $"Stream URL: {item.StreamUrl}",
            $"Platforma: {item.Platform}"
        });

        SubEditNameBox.Text = item.StationName;
        SubEditCountryBox.Text = item.Country;
        SubEditCityBox.Text = item.City;
        SubEditGenreBox.Text = item.Genre;
        SubEditQualityBox.Text = item.StreamQuality;
        SubEditUrlBox.Text = item.StreamUrl;
        SubAdminNoteBox.Text = string.Empty;
        UpdateAdminUiState();
    }

    private StationSubmissionDraft BuildEditedSubmissionDraft(StationSubmissionItem item) => new()
    {
        Name = SubEditNameBox.Text.Trim(),
        Country = SubEditCountryBox.Text.Trim(),
        City = SubEditCityBox.Text.Trim(),
        Genre = SubEditGenreBox.Text.Trim(),
        StreamQuality = SubEditQualityBox.Text.Trim(),
        StreamUrl = SubEditUrlBox.Text.Trim(),
        Website = item.Website,
        Notes = item.Notes,
        Platform = item.Platform
    };

    private async Task ExecuteSubmissionDecisionAsync(string action)
    {
        if (SubmissionsListBox.SelectedItem is not StationSubmissionItem item) return;
        var edited = action is "edit" or "approve" ? BuildEditedSubmissionDraft(item) : null;
        var res = await _service.ProcessStationSubmissionDecisionAsync(item, action, edited, SubAdminNoteBox.Text);
        if (res.Success)
        {
            if (action == "approve" && _onLocalCatalogChanged is not null && edited is not null)
            {
                var (codec, bitrate) = GitHubSubmissionService.ParseQualityString(edited.StreamQuality);
                var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(edited.StreamUrl);
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normUrl))).ToLowerInvariant()[..12];
                var cc = CountryLocalizationService.NormalizeCountryCode("", edited.Country);
                await _onLocalCatalogChanged(new CuratedStationEntry
                {
                    StationUuid = $"dwr-gh-{item.IssueNumber}-{hash}",
                    Name = edited.Name,
                    Url = edited.StreamUrl,
                    UrlResolved = edited.StreamUrl,
                    Country = edited.Country,
                    CountryCode = cc,
                    Continent = ContinentMapper.ResolveContinent(cc, edited.Country),
                    City = edited.City,
                    Tags = edited.Genre,
                    Codec = codec,
                    Bitrate = bitrate,
                    Votes = 150,
                    IsHls = edited.StreamUrl.Contains(".m3u8", StringComparison.OrdinalIgnoreCase),
                    Categories = StationCategoryClassifier.Classify(edited.Name, edited.Genre, edited.City, cc),
                    Source = $"github-issue-{item.IssueNumber}"
                }, null);
            }
            SetStatus(res.Message);
            _a11y.Announce(res.Message);
            await LoadDataAsync();
        }
        else
        {
            var err = string.IsNullOrWhiteSpace(res.ErrorDetail) ? res.Message : $"{res.Message} ({res.ErrorDetail})";
            SetStatus(err);
            _a11y.AnnounceError(err);
        }
    }

    private async void SubSaveEditButton_Click(object sender, RoutedEventArgs e) => await ExecuteSubmissionDecisionAsync("edit");
    private async void SubApproveButton_Click(object sender, RoutedEventArgs e) => await ExecuteSubmissionDecisionAsync("approve");
    private async void SubRejectButton_Click(object sender, RoutedEventArgs e) => await ExecuteSubmissionDecisionAsync("reject");
    private async void SubDeleteDuplicateButton_Click(object sender, RoutedEventArgs e) => await ExecuteSubmissionDecisionAsync("delete");
    private void SubStatusFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplySubmissionsFilter();
    private void SubmissionsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowSubmissionDetails(SubmissionsListBox.SelectedItem as StationSubmissionItem);

    private async void SubPreviewAudioButton_Click(object sender, RoutedEventArgs e)
    {
        var url = SubEditUrlBox.Text.Trim();
        var name = SubEditNameBox.Text.Trim();
        await TogglePreviewAsync(url, name);
    }

    private void SubOpenGitHubButton_Click(object sender, RoutedEventArgs e)
    {
        if (SubmissionsListBox.SelectedItem is not StationSubmissionItem item || string.IsNullOrWhiteSpace(item.HtmlUrl))
            return;
        try { Process.Start(new ProcessStartInfo(item.HtmlUrl) { UseShellExecute = true }); }
        catch { }
    }

    // ==================== ARCHIVED STATIONS TAB ====================

    private void ArchivedListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => ShowArchivedDetails(ArchivedListBox.SelectedItem as ArchivedStationEntry);

    private void ShowArchivedDetails(ArchivedStationEntry? archived)
    {
        if (archived is null)
        {
            ArchivedHeaderText.Text = _loc["Admin_NoSelection"];
            ArchivedSummaryBox.Text = string.Empty;
            UpdateAdminUiState();
            return;
        }

        ArchivedHeaderText.Text = $"{archived.Name} ({archived.City}, {archived.Country})";
        ArchivedSummaryBox.Text = string.Join(Environment.NewLine, new[]
        {
            $"ID: {archived.StationUuid}",
            $"Naziv: {archived.Name}",
            $"Lokacija: {archived.City}, {archived.Country}",
            $"Žanrovi: {archived.Tags}",
            $"Kvalitet: {archived.Codec} {archived.Bitrate} kbps",
            $"Stream URL: {archived.UrlResolved}",
            $"Obrisao: {archived.DeletedBy}",
            $"Vreme brisanja (UTC): {archived.DeletedAtUtc}",
            $"Razlog: {archived.Reason}"
        });
        UpdateAdminUiState();
    }

    private async void ArchivedPreviewButton_Click(object sender, RoutedEventArgs e)
    {
        if (ArchivedListBox.SelectedItem is not ArchivedStationEntry arch) return;
        await TogglePreviewAsync(string.IsNullOrWhiteSpace(arch.UrlResolved) ? arch.Url : arch.UrlResolved, arch.Name);
    }

    private async void RestoreArchivedButton_Click(object sender, RoutedEventArgs e)
    {
        if (ArchivedListBox.SelectedItem is not ArchivedStationEntry arch) return;
        var res = await _service.RestoreArchivedStationToSharedCatalogAsync(arch);
        if (res.Success)
        {
            if (_onLocalCatalogChanged is not null)
            {
                await _onLocalCatalogChanged(arch.ToCuratedStationEntry(), null);
            }
            SetStatus(res.Message);
            _a11y.Announce(res.Message);
            await LoadDataAsync();
        }
        else
        {
            var err = string.IsNullOrWhiteSpace(res.ErrorDetail) ? res.Message : $"{res.Message} ({res.ErrorDetail})";
            SetStatus(err);
            _a11y.AnnounceError(err);
        }
    }

    // ==================== LIVE AUDIO PREVIEW ====================

    private async Task TogglePreviewAsync(string url, string name)
    {
        if (_player is null) return;
        if (_isPreviewPlaying)
        {
            StopPreviewSafe();
            SetStatus(_loc["Sub_Msg_PreviewStopped"]);
            return;
        }
        if (!RadioBrowserApiService.IsValidStreamUrl(url))
        {
            SetStatus(_loc["Sub_Err_InvalidStreamUrl"]);
            _a11y.AnnounceError(_loc["Sub_Err_InvalidStreamUrl"]);
            return;
        }

        _isPreviewPlaying = true;
        UpdatePreviewButtonsLabel();
        SetStatus(_loc["Sub_Msg_PreviewPlaying"]);
        try
        {
            await _player.PlayStationAsync(new RadioStation
            {
                StationUuid = "dwr-admin-preview",
                Name = string.IsNullOrWhiteSpace(name) ? "Preview" : name,
                Url = url,
                UrlResolved = url
            });
        }
        catch
        {
            _isPreviewPlaying = false;
            UpdatePreviewButtonsLabel();
            SetStatus(_loc["Err_StreamUnavailable"]);
        }
    }

    private void StopPreviewSafe()
    {
        if (!_isPreviewPlaying) return;
        _isPreviewPlaying = false;
        UpdatePreviewButtonsLabel();
        try { _ = _player?.StopAsync(); } catch { }
    }

    private void UpdatePreviewButtonsLabel()
    {
        var label = _isPreviewPlaying ? _loc["Sub_Btn_StopPreview"] : _loc["Sub_Btn_PreviewAudio"];
        SubPreviewAudioButton.Content = label;
        ArchivedPreviewButton.Content = label;
        AutomationProperties.SetName(SubPreviewAudioButton, label);
        AutomationProperties.SetName(ArchivedPreviewButton, label);
    }

    // ==================== PROBLEM REPORTS TAB ====================

    private void ApplyFilter()
    {
        var idx = StatusFilterCombo.SelectedIndex;
        IEnumerable<StationProblemReportItem> q = _allReports;
        q = idx switch
        {
            1 => q.Where(r => r.Status == ProblemReportStatus.Pending),
            2 => q.Where(r => r.Status == ProblemReportStatus.Reviewing),
            3 => q.Where(r => r.Status == ProblemReportStatus.Approved),
            4 => q.Where(r => r.Status == ProblemReportStatus.Rejected),
            5 => q.Where(r => r.Status == ProblemReportStatus.Resolved),
            _ => q
        };
        var list = q.ToList();
        ReportsListBox.ItemsSource = list;
        if (list.Count > 0) ReportsListBox.SelectedIndex = 0;
        else ShowDetails(null);
    }

    private void ShowDetails(StationProblemReportItem? item)
    {
        if (item is null)
        {
            DetailHeaderText.Text = _loc["Admin_NoSelection"];
            DetailSummaryBox.Text = string.Empty;
            EditNameBox.Text = string.Empty;
            EditCityBox.Text = string.Empty;
            EditCountryBox.Text = string.Empty;
            EditUrlBox.Text = string.Empty;
            AdminNoteBox.Text = string.Empty;
            UpdateAdminUiState();
            return;
        }

        DetailHeaderText.Text = $"{item.ReportId} — {item.StationName} ({item.StatusDisplay})";
        DetailSummaryBox.Text = string.Join("\n", new[]
        {
            $"ID: {item.ReportId} (#{item.IssueNumber})",
            $"Datum: {item.CreatedAtDisplay}",
            $"Vrsta problema: {item.ProblemTypeDisplay}",
            $"Stanica: {item.StationName} (UUID: {item.StationUuid})",
            $"Trenutna lokacija: {item.CurrentCity}, {item.CurrentCountry}",
            $"Trenutni URL: {item.CurrentStreamUrl}",
            $"Platforma: {item.Platform}",
            $"Opis: {item.Description}"
        });

        EditNameBox.Text = string.IsNullOrWhiteSpace(item.ProposedName) ? item.StationName : item.ProposedName;
        EditCityBox.Text = string.IsNullOrWhiteSpace(item.ProposedCity) ? item.CurrentCity : item.ProposedCity;
        EditCountryBox.Text = string.IsNullOrWhiteSpace(item.ProposedCountry) ? item.CurrentCountry : item.ProposedCountry;
        EditUrlBox.Text = string.IsNullOrWhiteSpace(item.ProposedStreamUrl) ? item.CurrentStreamUrl : item.ProposedStreamUrl;
        AdminNoteBox.Text = string.Empty;
        UpdateAdminUiState();
    }

    private StationProblemReportDraft BuildEditedDraft(StationProblemReportItem item) => new()
    {
        StationUuid = item.StationUuid,
        StationName = item.StationName,
        CurrentCountry = item.CurrentCountry,
        CurrentCity = item.CurrentCity,
        CurrentStreamUrl = item.CurrentStreamUrl,
        ProblemType = item.ProblemType,
        ProposedName = EditNameBox.Text?.Trim() ?? string.Empty,
        ProposedCity = EditCityBox.Text?.Trim() ?? string.Empty,
        ProposedCountry = EditCountryBox.Text?.Trim() ?? string.Empty,
        ProposedStreamUrl = EditUrlBox.Text?.Trim() ?? string.Empty,
        Description = item.Description,
        Platform = item.Platform
    };

    private async void AdminSignInButton_Click(object sender, RoutedEventArgs e)
    {
        AdminSignInButton.IsEnabled = false;
        try
        {
            var auth = await _service.AuthenticateAdminAsync(AdminTokenBox.Password);
            AdminTokenBox.Clear();
            UpdateAdminUiState();
            if (auth.IsAuthenticated)
            {
                var ok = _loc.Format("Admin_Status_Authenticated", auth.AdminLogin);
                SetStatus(ok);
                _a11y.Announce(ok);
                await LoadDataAsync();
            }
            else
            {
                var err = auth.ErrorDetail ?? _loc["Admin_Err_AuthFailed"];
                SetStatus(err);
                _a11y.AnnounceError(err);
            }
        }
        finally
        {
            AdminSignInButton.IsEnabled = true;
        }
    }

    private void AdminSignOutButton_Click(object sender, RoutedEventArgs e)
    {
        _service.SignOutAdmin();
        UpdateAdminUiState();
        SetStatus(_loc["Admin_Status_ReadOnly"]);
        _a11y.Announce(_loc["Admin_Status_ReadOnly"]);
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await LoadDataAsync();
    private void StatusFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();
    private void ReportsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowDetails(ReportsListBox.SelectedItem as StationProblemReportItem);

    private async Task ExecuteDecisionAsync(string action)
    {
        if (ReportsListBox.SelectedItem is not StationProblemReportItem item) return;
        var edited = action is "edit" or "approved" ? BuildEditedDraft(item) : null;
        var res = await _service.ProcessAdminDecisionAsync(item, action, edited, AdminNoteBox.Text);
        if (res.Success)
        {
            SetStatus(res.Message);
            _a11y.Announce(res.Message);
            await LoadDataAsync();
        }
        else
        {
            var err = string.IsNullOrWhiteSpace(res.ErrorDetail) ? res.Message : $"{res.Message} ({res.ErrorDetail})";
            SetStatus(err);
            _a11y.AnnounceError(err);
        }
    }

    private async void SaveEditButton_Click(object sender, RoutedEventArgs e) => await ExecuteDecisionAsync("edit");
    private async void ApproveButton_Click(object sender, RoutedEventArgs e) => await ExecuteDecisionAsync("approved");
    private async void RejectButton_Click(object sender, RoutedEventArgs e) => await ExecuteDecisionAsync("rejected");
    private async void ResolveButton_Click(object sender, RoutedEventArgs e) => await ExecuteDecisionAsync("resolved");

    private void OpenGitHubButton_Click(object sender, RoutedEventArgs e)
    {
        if (ReportsListBox.SelectedItem is not StationProblemReportItem item || string.IsNullOrWhiteSpace(item.HtmlUrl))
            return;
        try { Process.Start(new ProcessStartInfo(item.HtmlUrl) { UseShellExecute = true }); }
        catch { }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
    }

    private void SetStatus(string text)
    {
        StatusBannerText.Text = text;
        var peer = UIElementAutomationPeer.FromElement(StatusBannerText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
