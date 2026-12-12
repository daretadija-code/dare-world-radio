// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class ReportStationProblemWindow : Window
{
    private sealed record ProblemTypeOption(StationProblemType Type, string Display)
    {
        public override string ToString() => Display;
    }

    private readonly RadioStation _station;
    private readonly StationProblemReportService _reportService;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly string? _relayUrl;

    public bool ReportSubmitted { get; private set; }

    public ReportStationProblemWindow(
        RadioStation station,
        StationProblemReportService reportService,
        LocalizationService loc,
        AccessibilityService a11y,
        string? relayUrl = null)
    {
        InitializeComponent();
        _station = station;
        _reportService = reportService;
        _loc = loc;
        _a11y = a11y;
        _relayUrl = relayUrl;

        Title = _loc["Rep_DialogTitle"];
        HeadingText.Text = _loc["Rep_DialogTitle"];
        var locParts = new[] { station.City, station.LocalizedCountry }.Where(s => !string.IsNullOrWhiteSpace(s));
        StationSummaryText.Text = $"{station.Name} — {string.Join(", ", locParts)}\n{station.EffectiveStreamUrl}";

        ProblemTypeLabel.Content = _loc["Rep_Label_ProblemType"];
        ProposedHeadingText.Text = _loc["Rep_Heading_ProposedChanges"];
        ProposedNameLabel.Content = _loc["Rep_Label_ProposedName"];
        ProposedCityLabel.Content = _loc["Rep_Label_ProposedCity"];
        ProposedCountryLabel.Content = _loc["Rep_Label_ProposedCountry"];
        ProposedUrlLabel.Content = _loc["Rep_Label_ProposedUrl"];
        DescriptionLabel.Content = _loc["Rep_Label_Description"];
        ModerationNoticeText.Text = _loc["Rep_ModerationNotice"];
        SubmitButton.Content = _loc["Rep_Btn_Submit"];
        CancelButton.Content = _loc["Btn_Cancel"];

        AutomationProperties.SetName(ProblemTypeCombo, _loc["Rep_Label_ProblemType"]);
        AutomationProperties.SetName(ProposedNameBox, _loc["Rep_Label_ProposedName"]);
        AutomationProperties.SetName(ProposedCityBox, _loc["Rep_Label_ProposedCity"]);
        AutomationProperties.SetName(ProposedCountryBox, _loc["Rep_Label_ProposedCountry"]);
        AutomationProperties.SetName(ProposedUrlBox, _loc["Rep_Label_ProposedUrl"]);
        AutomationProperties.SetName(DescriptionBox, _loc["Rep_Label_Description"]);
        AutomationProperties.SetName(SubmitButton, _loc["Rep_Btn_Submit"]);
        AutomationProperties.SetName(CancelButton, _loc["Btn_Cancel"]);

        var options = Enum.GetValues<StationProblemType>()
            .Select(t => new ProblemTypeOption(t, StationProblemReportService.GetProblemTypeDisplay(t, _loc)))
            .ToList();
        ProblemTypeCombo.ItemsSource = options;
        ProblemTypeCombo.SelectedIndex = 0;

        Loaded += (_, _) => ProblemTypeCombo.Focus();
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private async void SubmitButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedType = (ProblemTypeCombo.SelectedItem as ProblemTypeOption)?.Type ?? StationProblemType.Broken;
        var draft = new StationProblemReportDraft
        {
            StationUuid = _station.StationUuid,
            StationName = _station.Name,
            CurrentCountry = _station.Country,
            CurrentCity = _station.City,
            CurrentStreamUrl = _station.EffectiveStreamUrl,
            ProblemType = selectedType,
            ProposedName = ProposedNameBox.Text?.Trim() ?? string.Empty,
            ProposedCity = ProposedCityBox.Text?.Trim() ?? string.Empty,
            ProposedCountry = ProposedCountryBox.Text?.Trim() ?? string.Empty,
            ProposedStreamUrl = ProposedUrlBox.Text?.Trim() ?? string.Empty,
            Description = DescriptionBox.Text?.Trim() ?? string.Empty,
            Platform = $"Windows ({LicenseContentProvider.AppVersion})"
        };

        SubmitButton.IsEnabled = false;
        SetStatus(_loc["Rep_Msg_Submitting"]);

        try
        {
            var result = await _reportService.SubmitReportAsync(draft, _relayUrl);
            if (!result.Success)
            {
                var errMsg = _loc[result.MessageKey];
                if (!string.IsNullOrWhiteSpace(result.ErrorDetail))
                    errMsg = $"{errMsg} ({result.ErrorDetail})";
                SetStatus(errMsg);
                _a11y.AnnounceError(errMsg);
                return;
            }

            if (result.OpenedBrowserForm && !string.IsNullOrWhiteSpace(result.Url))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(result.Url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    var openErr = $"{_loc["Rep_Err_SubmitFailed"]} ({ex.Message})";
                    SetStatus(openErr);
                    _a11y.AnnounceError(openErr);
                    return;
                }
            }

            ReportSubmitted = true;
            var okMsg = result.SavedDirectlyToCentralDb && !string.IsNullOrWhiteSpace(result.ReportId)
                ? _loc.Format("Rep_Msg_SubmittedDirectWithId", result.ReportId)
                : _loc[result.MessageKey];
            SetStatus(okMsg);
            _a11y.Announce(okMsg);
        }
        finally
        {
            SubmitButton.IsEnabled = true;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

    private void SetStatus(string text)
    {
        StatusText.Text = text;
        var peer = UIElementAutomationPeer.FromElement(StatusText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
