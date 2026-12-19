// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System.Windows;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class FavoritesSyncWindow : Window
{
    private readonly FavoritesCloudSyncService _sync;
    private readonly SettingsService _settings;
    private readonly Func<Task>? _onFavoritesUpdated;

    public FavoritesSyncWindow(
        FavoritesCloudSyncService sync,
        SettingsService settings,
        Func<Task>? onFavoritesUpdated = null)
    {
        InitializeComponent();
        _sync = sync;
        _settings = settings;
        _onFavoritesUpdated = onFavoritesUpdated;

        ServerUrlBox.Text = _sync.CurrentSession?.ServerUrl ?? _settings.Current.SyncServerUrl ?? string.Empty;
        EmailBox.Text = _sync.CurrentSession?.Email ?? string.Empty;
        RefreshUiState();
    }

    private void RefreshUiState()
    {
        var signedIn = _sync.IsSignedIn;
        SyncNowButton.IsEnabled = signedIn;
        SignOutButton.IsEnabled = signedIn;
        if (signedIn && _sync.CurrentSession is not null)
        {
            var last = _sync.CurrentSession.LastSyncedUtc?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Never";
            StatusText.Text = $"Signed in as {_sync.CurrentSession.Email}. Last sync: {last}.";
        }
        else if (string.IsNullOrWhiteSpace(StatusText.Text))
        {
            StatusText.Text = "Sign in or create an account to synchronize favorites across Windows and Android.";
        }
    }

    private async void SignInButton_Click(object sender, RoutedEventArgs e)
    {
        SaveServerUrl();
        StatusText.Text = "Signing in...";
        var res = await _sync.SignInAsync(ServerUrlBox.Text, EmailBox.Text, PasswordBox.Password);
        PasswordBox.Clear();
        StatusText.Text = res.Message;
        RefreshUiState();
    }

    private async void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        SaveServerUrl();
        StatusText.Text = "Creating account...";
        var res = await _sync.RegisterAsync(ServerUrlBox.Text, EmailBox.Text, PasswordBox.Password);
        PasswordBox.Clear();
        StatusText.Text = res.Message;
        RefreshUiState();
    }

    private async void SyncNowButton_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Synchronizing favorites...";
        var res = await _sync.SyncNowAsync();
        StatusText.Text = res.Success
            ? $"{res.Message} Imported: {res.ImportedCount}, Total synced: {res.UploadedCount}."
            : res.Message;
        if (res.Success && _onFavoritesUpdated is not null)
        {
            await _onFavoritesUpdated();
        }
        RefreshUiState();
    }

    private void SignOutButton_Click(object sender, RoutedEventArgs e)
    {
        _sync.SignOut();
        StatusText.Text = "Signed out.";
        RefreshUiState();
    }

    private void SaveServerUrl()
    {
        _settings.Current.SyncServerUrl = ServerUrlBox.Text.Trim();
        _settings.Save(_settings.Current);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
