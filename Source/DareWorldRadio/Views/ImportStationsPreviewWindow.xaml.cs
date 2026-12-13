// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public sealed class ImportPreviewRow : INotifyPropertyChanged
{
    private bool _isSelected = true;

    public RadioStation Station { get; }

    public ImportPreviewRow(RadioStation station)
    {
        Station = station;
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AccessibleLabel)));
        }
    }

    public string DetailLine
    {
        get
        {
            var locParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Station.City)) locParts.Add(Station.City);
            if (!string.IsNullOrWhiteSpace(Station.Country)) locParts.Add(Station.Country);
            if (!string.IsNullOrWhiteSpace(Station.Tags)) locParts.Add(Station.Tags);
            var locPrefix = locParts.Count > 0 ? string.Join(", ", locParts) + " — " : string.Empty;
            return locPrefix + Station.EffectiveStreamUrl;
        }
    }

    public string AccessibleLabel =>
        $"{(IsSelected ? "Izabrano" : "Nije izabrano")}: {Station.Name}, {DetailLine}";

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class ImportStationsPreviewWindow : Window, INotifyPropertyChanged
{
    private readonly AccessibilityService _a11y;
    private readonly FavoritesImportPreview _preview;

    public LocalizationService Loc { get; }
    public ObservableCollection<ImportPreviewRow> Rows { get; } = [];
    public List<RadioStation> SelectedStations { get; private set; } = [];

    public string WindowTitle => Loc["ImportPreview_Title"];
    public string ListAccessibleName => Loc["ImportPreview_ListLabel"];
    public string SelectAllLabel => Loc["Bulk_SelectAll"];
    public string DeselectAllLabel => Loc["Bulk_DeselectAll"];

    public string SummaryText => Loc.Format(
        "ImportPreview_Summary",
        string.IsNullOrWhiteSpace(_preview.SourceFormat) ? "PLS/TXT" : _preview.SourceFormat,
        _preview.StationsToImport.Count,
        _preview.DuplicateCount,
        _preview.InvalidUrlCount);

    public bool HasErrorNotes => _preview.ErrorMessages.Count > 0;
    public string ErrorNotesText => _preview.ErrorMessages.Count == 0
        ? string.Empty
        : string.Join("\n", _preview.ErrorMessages.Take(6));

    public bool HasDuplicatesInfo => _preview.DuplicateStations.Count > 0;
    public string DuplicatesInfoText => _preview.DuplicateStations.Count == 0
        ? string.Empty
        : Loc.Format("ImportPreview_DuplicatesNote",
            _preview.DuplicateStations.Count,
            string.Join(", ", _preview.DuplicateStations.Take(5).Select(s => s.Name)));

    public int SelectedCount => Rows.Count(r => r.IsSelected);
    public bool CanImport => SelectedCount > 0;
    public string SelectedCountText => Loc.Format("ImportPreview_SelectedCount", SelectedCount, Rows.Count);
    public string ImportButtonLabel => Loc.Format("ImportPreview_Btn_Import", SelectedCount);

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImportStationsPreviewWindow(
        FavoritesImportPreview preview,
        LocalizationService loc,
        AccessibilityService a11y)
    {
        _preview = preview;
        Loc = loc;
        _a11y = a11y;

        foreach (var st in preview.StationsToImport)
        {
            var row = new ImportPreviewRow(st);
            row.PropertyChanged += (_, _) => NotifySelectionChanged();
            Rows.Add(row);
        }

        InitializeComponent();
        DataContext = this;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _a11y.PushModalLiveRegions(PreviewLivePolite, PreviewLiveAssertive);
        if (Rows.Count > 0)
        {
            PreviewStationsListBox.SelectedIndex = 0;
            PreviewStationsListBox.Focus();
        }
        _a11y.Announce(SummaryText);
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _a11y.PopModalLiveRegions(PreviewLivePolite, PreviewLiveAssertive);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
            Close();
        }
    }

    private void PreviewStationsListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Space && PreviewStationsListBox.SelectedItem is ImportPreviewRow row)
        {
            e.Handled = true;
            row.IsSelected = !row.IsSelected;
            _a11y.Announce(row.AccessibleLabel);
        }
    }

    private void RowCheckBox_Click(object sender, RoutedEventArgs e)
    {
        NotifySelectionChanged();
    }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in Rows) r.IsSelected = true;
        NotifySelectionChanged();
        _a11y.Announce(SelectedCountText);
    }

    private void DeselectAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in Rows) r.IsSelected = false;
        NotifySelectionChanged();
        _a11y.Announce(SelectedCountText);
    }

    private void ImportConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        SelectedStations = Rows.Where(r => r.IsSelected).Select(r => r.Station).ToList();
        if (SelectedStations.Count == 0) return;
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void NotifySelectionChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedCount)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanImport)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedCountText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ImportButtonLabel)));
    }
}
