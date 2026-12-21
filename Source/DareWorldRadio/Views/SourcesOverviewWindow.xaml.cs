// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Windows;
using System.Windows.Controls;
using DareWorldRadio.Services;
using DareWorldRadio.Services.Sources;

namespace DareWorldRadio.Views;

public partial class SourcesOverviewWindow : Window
{
    private readonly MultiSourceCatalogService _service;
    private readonly AccessibilityService _a11y;
    private CancellationTokenSource? _cts;

    public SourcesOverviewWindow(AppPaths paths, DatabaseService db, LogService log, AccessibilityService a11y)
    {
        InitializeComponent();
        _service = new MultiSourceCatalogService(paths, db, log);
        _a11y = a11y;
        Loaded += async (_, _) => await RefreshAsync();
        Closed += (_, _) =>
        {
            try { _cts?.Cancel(); } catch { }
            _cts?.Dispose();
            _service.Dispose();
        };
    }

    private async Task RefreshAsync()
    {
        var records = await _service.GetImportOverviewAsync();
        SourcesGrid.ItemsSource = records;
        if (SourcesGrid.SelectedItem is null && records.Count > 0)
            SourcesGrid.SelectedIndex = 0;
    }

    private void SourcesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SourcesGrid.SelectedItem is SourceImportRecord rec)
        {
            var errPart = string.IsNullOrWhiteSpace(rec.LastError) ? "" : $"\nPoslednja greška: {rec.LastError}";
            SelectedSourceDetailText.Text =
                $"{rec.OrderIndex}. {rec.SourceName} ({rec.RequestedUrl})\n" +
                $"Status: {rec.State} | Pristup: {rec.AccessMode} | API ključ obavezan: {(rec.RequiresApiKey ? "Da" : "Ne")}\n" +
                $"Napomena: {rec.Notes}\n" +
                $"API dokumentacija: {rec.ApiDocumentationNote}{errPart}";
        }
    }

    private async void RunSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (SourcesGrid.SelectedItem is not SourceImportRecord rec) return;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        RunSelectedButton.IsEnabled = false;
        CancelImportButton.IsEnabled = true;
        StatusText.Text = $"Pokrećem {rec.SourceName}...";
        _a11y.Announce(StatusText.Text);

        var progress = new Progress<SourceImportProgress>(p =>
        {
            StatusText.Text = p.StatusMessage;
        });

        try
        {
            var apiKey = string.IsNullOrWhiteSpace(ApiKeyBox.Text) ? null : ApiKeyBox.Text.Trim();
            var updated = await _service.RunSourceImportAsync(rec.SourceId, apiKey, maxItems: 100, resume: true, progress, _cts.Token);
            StatusText.Text = $"{updated.SourceName}: {updated.State} (dodato {updated.AddedCount}, rezervni {updated.BackupEnrichedCount})";
            _a11y.Announce(StatusText.Text);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = $"Uvoz pauziran za {rec.SourceName} (pozicija sačuvana).";
            _a11y.Announce(StatusText.Text);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Greška: {ex.Message}";
            _a11y.AnnounceError(StatusText.Text);
        }
        finally
        {
            RunSelectedButton.IsEnabled = true;
            CancelImportButton.IsEnabled = false;
            await RefreshAsync();
        }
    }

    private void CancelImportButton_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
