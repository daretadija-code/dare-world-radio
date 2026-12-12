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
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class AdminReportsWindow : Window
{
    private readonly StationProblemReportService _service;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private List<StationProblemReportItem> _allReports = [];

    public AdminReportsWindow(
        StationProblemReportService service,
        LocalizationService loc,
        AccessibilityService a11y)
    {
        InitializeComponent();
        _service = service;
        _loc = loc;
        _a11y = a11y;

        ApplyLocalization();
        UpdateAdminUiState();

        Loaded += async (_, _) =>
        {
            await _service.TryRestoreSavedAdminSessionAsync();
            UpdateAdminUiState();
            await LoadDataAsync();
        };
    }

    private void ApplyLocalization()
    {
        Title = _loc["Admin_Reports_Title"];
        HeadingText.Text = _loc["Admin_Reports_Title"];
        SubtitleText.Text = _loc["Admin_Reports_Subtitle"];
        ReportsTab.Header = _loc["Admin_Tab_Reports"];
        AuditTab.Header = _loc["Admin_Tab_AuditHistory"];
        FilterStatusLabel.Content = _loc["Admin_Filter_Status"];
        AdminSignInButton.Content = _loc["Admin_Btn_SignIn"];
        AdminSignOutButton.Content = _loc["Admin_Btn_SignOut"];
        RefreshButton.Content = _loc["Btn_Refresh"];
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
        CloseButton.Content = _loc["Btn_Close"];

        AutomationProperties.SetName(AdminTokenBox, _loc["Admin_Token_Hint"]);
        AutomationProperties.SetName(AdminSignInButton, _loc["Admin_Btn_SignIn"]);
        AutomationProperties.SetName(AdminSignOutButton, _loc["Admin_Btn_SignOut"]);
        AutomationProperties.SetName(RefreshButton, _loc["Btn_Refresh"]);
        AutomationProperties.SetName(StatusFilterCombo, _loc["Admin_Filter_Status"]);
        AutomationProperties.SetName(ReportsListBox, _loc["Admin_Tab_Reports"]);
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
        AutomationProperties.SetName(CloseButton, _loc["Btn_Close"]);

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

        // Strictly disable privileged edit/approve/reject/resolve controls unless verified admin!
        EditNameBox.IsEnabled = authed;
        EditCityBox.IsEnabled = authed;
        EditCountryBox.IsEnabled = authed;
        EditUrlBox.IsEnabled = authed;
        AdminNoteBox.IsEnabled = authed;
        SaveEditButton.IsEnabled = authed && ReportsListBox.SelectedItem is StationProblemReportItem;
        ApproveButton.IsEnabled = authed && ReportsListBox.SelectedItem is StationProblemReportItem;
        RejectButton.IsEnabled = authed && ReportsListBox.SelectedItem is StationProblemReportItem;
        ResolveButton.IsEnabled = authed && ReportsListBox.SelectedItem is StationProblemReportItem;
        OpenGitHubButton.IsEnabled = ReportsListBox.SelectedItem is StationProblemReportItem;
    }

    private async Task LoadDataAsync()
    {
        SetStatus(_loc["Admin_Msg_Loading"]);
        var fetch = await _service.FetchReportsAsync();
        if (fetch.Success)
        {
            _allReports = fetch.Items;
            ApplyFilter();
            SetStatus(_loc.Format("Admin_Msg_LoadedCount", _allReports.Count));
        }
        else
        {
            SetStatus($"{_loc["Admin_Err_LoadFailed"]} ({fetch.ErrorDetail})");
        }

        var audit = await _service.FetchAuditHistoryAsync();
        AuditListBox.ItemsSource = audit;
    }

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
