// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class ScheduledRecordingWindow : Window
{
    private readonly DatabaseService _db;
    private readonly ScheduledRecordingService _scheduler;
    private readonly SettingsService _settings;
    private readonly LocalizationService _loc;
    private readonly RadioStation? _initialStation;

    public ScheduledRecordingWindow(
        DatabaseService db,
        ScheduledRecordingService scheduler,
        SettingsService settings,
        LocalizationService loc,
        RadioStation? initialStation = null)
    {
        InitializeComponent();
        _db = db;
        _scheduler = scheduler;
        _settings = settings;
        _loc = loc;
        _initialStation = initialStation;

        Title = _loc["SchedRec_WindowTitle"];
        HeaderText.Text = _loc["SchedRec_Header"];
        ScheduleDatePicker.SelectedDate = DateTime.Today;
        var nextHour = DateTime.Now.AddHours(1);
        StartTimeBox.Text = $"{nextHour:HH}:00";
        EndTimeBox.Text = $"{nextHour.AddHours(1):HH}:00";

        FormatCombo.ItemsSource = new[] { RecordingFormat.Mp3, RecordingFormat.Aac, RecordingFormat.Ogg, RecordingFormat.Wav };
        FormatCombo.SelectedItem = _settings.Current.RecordingFormat == RecordingFormat.Avi
            ? RecordingFormat.Mp3
            : _settings.Current.RecordingFormat;

        _scheduler.SchedulesChanged += OnSchedulesChanged;
        Closed += (_, _) => _scheduler.SchedulesChanged -= OnSchedulesChanged;

        RefreshSchedulesList();
        if (_initialStation is not null)
        {
            StationResultsList.ItemsSource = new[] { _initialStation };
            StationResultsList.SelectedIndex = 0;
        }
    }

    private void OnSchedulesChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(RefreshSchedulesList);
    }

    private void RefreshSchedulesList()
    {
        SchedulesList.ItemsSource = _scheduler.GetJobs();
    }

    private async void StationSearchBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SearchStationsAsync();
        }
    }

    private async void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        await SearchStationsAsync();
    }

    private async Task SearchStationsAsync()
    {
        var query = StationSearchBox.Text?.Trim() ?? string.Empty;
        StatusText.Text = _loc["Status_LoadingStations"];
        try
        {
            var paged = await _db.QueryStationsAsync(new StationQuery
            {
                SearchText = query,
                SearchField = SearchField.All,
                OnlyWorking = false,
                Page = 1,
                PageSize = 80
            });
            StationResultsList.ItemsSource = paged.Items;
            if (paged.Items.Count > 0) StationResultsList.SelectedIndex = 0;
            StatusText.Text = $"{paged.Items.Count} station(s) found.";
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void AddScheduleButton_Click(object sender, RoutedEventArgs e)
    {
        if (StationResultsList.SelectedItem is not RadioStation station)
        {
            StatusText.Text = _loc["SchedRec_SelectStation"];
            return;
        }

        var date = ScheduleDatePicker.SelectedDate ?? DateTime.Today;
        if (!TimeSpan.TryParseExact(StartTimeBox.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var startTs) ||
            !TimeSpan.TryParseExact(EndTimeBox.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var endTs))
        {
            StatusText.Text = _loc["SchedRec_InvalidTime"];
            return;
        }

        var startLocal = date.Date.Add(startTs);
        var endLocal = date.Date.Add(endTs);
        if (endLocal <= startLocal)
        {
            // Allow overnight shows (e.g., 23:00 to 01:00 next day)
            endLocal = endLocal.AddDays(1);
        }

        var format = FormatCombo.SelectedItem is RecordingFormat rf ? rf : RecordingFormat.Mp3;
        var bitrate = _settings.Current.RecordingBitrateKbps;

        _scheduler.AddSchedule(station, startLocal, endLocal, format, bitrate);
        RefreshSchedulesList();
        StatusText.Text = _loc.Format("SchedRec_Added", station.Name, startLocal.ToString("dd.MM.yyyy HH:mm"), endLocal.ToString("HH:mm"));
    }

    private void RemoveScheduleButton_Click(object sender, RoutedEventArgs e)
    {
        if (SchedulesList.SelectedItem is ScheduledRecordingJob job)
        {
            _scheduler.RemoveSchedule(job.Id);
            RefreshSchedulesList();
            StatusText.Text = _loc.Format("SchedRec_Removed", job.StationName);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
