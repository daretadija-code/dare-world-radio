// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Input;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class SubmitStationWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;
    private readonly LogService _log;
    private StationSubmissionDraft? _validatedDraft;

    public LocalizationService Loc => _loc;
    public bool SubmittedSuccessfully { get; private set; }

    public SubmitStationWindow(LocalizationService loc, AccessibilityService a11y, LogService log)
    {
        InitializeComponent();
        _loc = loc;
        _a11y = a11y;
        _log = log;
        DataContext = this;
        FlowDirection = loc.IsRightToLeft ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;

        Loaded += (_, _) =>
        {
            _a11y.PushModalLiveRegions(PoliteLiveRegion, AssertiveLiveRegion);
            NameBox.Focus();
        };
        Closed += (_, _) =>
        {
            _a11y.PopModalLiveRegions(PoliteLiveRegion, AssertiveLiveRegion);
        };
    }

    private StationSubmissionDraft BuildDraftFromInputs() => new()
    {
        Name = NameBox.Text.Trim(),
        Country = CountryBox.Text.Trim(),
        City = CityBox.Text.Trim(),
        StreamUrl = StreamUrlBox.Text.Trim(),
        Genre = GenreBox.Text.Trim(),
        Website = WebsiteBox.Text.Trim(),
        Notes = NotesBox.Text.Trim(),
        Platform = "Windows"
    };

    private void ShowStatus(string message, bool isError)
    {
        StatusBanner.Text = message;
        StatusBanner.Visibility = Visibility.Visible;
        if (isError) _a11y.AnnounceError(message);
        else _a11y.Announce(message);
    }

    private void PreviewButton_Click(object sender, RoutedEventArgs e)
    {
        var draft = BuildDraftFromInputs();
        var validation = GitHubSubmissionService.ValidateDraft(draft);
        if (!validation.IsValid)
        {
            var errMsg = _loc[validation.ErrorKey ?? "Sub_Err_RequiredFields"];
            ShowStatus(errMsg, isError: true);
            return;
        }

        _validatedDraft = draft;
        StatusBanner.Visibility = Visibility.Collapsed;
        ReviewSummaryBox.Text =
            $"{_loc["Field_StationName"]}: {draft.Name}\r\n" +
            $"{_loc["Field_Country"]}: {draft.Country}\r\n" +
            $"{_loc["Field_City"]}: {draft.City}\r\n" +
            $"{_loc["Sub_Field_StreamUrl"]}: {draft.StreamUrl}\r\n" +
            $"{_loc["Sub_Field_Genre"]}: {draft.Genre}\r\n" +
            (!string.IsNullOrWhiteSpace(draft.Website) ? $"{_loc["Sub_Field_Website"]}: {draft.Website}\r\n" : string.Empty) +
            (!string.IsNullOrWhiteSpace(draft.Notes) ? $"{_loc["Sub_Field_Notes"]}: {draft.Notes}\r\n" : string.Empty) +
            $"Platforma: Windows";

        FormPanel.Visibility = Visibility.Collapsed;
        ReviewPanel.Visibility = Visibility.Visible;
        PreviewButton.Visibility = Visibility.Collapsed;
        BackToEditButton.Visibility = Visibility.Visible;
        ConfirmSendButton.Visibility = Visibility.Visible;
        ConfirmSendButton.Focus();
        _a11y.Announce(_loc["Sub_ReviewHeading"]);
    }

    private void BackToEditButton_Click(object sender, RoutedEventArgs e)
    {
        ReviewPanel.Visibility = Visibility.Collapsed;
        FormPanel.Visibility = Visibility.Visible;
        BackToEditButton.Visibility = Visibility.Collapsed;
        ConfirmSendButton.Visibility = Visibility.Collapsed;
        PreviewButton.Visibility = Visibility.Visible;
        NameBox.Focus();
    }

    private void ConfirmSendButton_Click(object sender, RoutedEventArgs e)
    {
        var draft = _validatedDraft ?? BuildDraftFromInputs();
        var url = GitHubSubmissionService.BuildPreFilledIssueFormUrl(draft);
        var opened = LicenseContentProvider.TryOpenExternalUri(url, _log);
        if (!opened)
        {
            ShowStatus(_loc["Sub_Err_OpenBrowserFailed"], isError: true);
            return;
        }

        SubmittedSuccessfully = true;
        var successMsg = _loc["Sub_Msg_SentSuccess"];
        ShowStatus(successMsg, isError: false);
        System.Windows.MessageBox.Show(this, successMsg, _loc["Sub_WindowTitle"], MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
        Close();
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
