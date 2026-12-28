// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class FavoritesSyncWindow : Window
{
    private readonly FavoritesCloudSyncService _sync;
    private readonly SettingsService _settings;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService? _a11y;
    private readonly Func<Task>? _onFavoritesUpdated;
    private bool _initializing = true;

    public FavoritesSyncWindow(
        FavoritesCloudSyncService sync,
        SettingsService settings,
        Func<Task>? onFavoritesUpdated = null,
        LocalizationService? loc = null,
        AccessibilityService? a11y = null)
    {
        InitializeComponent();
        _sync = sync;
        _settings = settings;
        _loc = loc ?? LocalizationService.Instance ?? throw new InvalidOperationException("LocalizationService unavailable.");
        _a11y = a11y;
        _onFavoritesUpdated = onFavoritesUpdated;

        Language = _loc.CurrentXmlLanguage;
        FlowDirection = _loc.CurrentFlowDirection;

        ApplyLocalizedStrings();

        SyncProviderCombo.ItemsSource = new[]
        {
            _loc["FavSync_Provider_GitHub"],
            _loc["FavSync_Provider_CustomServer"]
        };

        var currentProvider = _sync.CurrentSession?.ProviderKind
            ?? (string.Equals(_settings.Current.SyncProvider, FavoritesCloudSyncService.ProviderCustomServer, StringComparison.OrdinalIgnoreCase)
                ? SyncProviderKind.CustomServer
                : SyncProviderKind.GitHubGist);

        SyncProviderCombo.SelectedIndex = currentProvider == SyncProviderKind.CustomServer ? 1 : 0;
        ServerUrlBox.Text = _sync.CurrentSession?.ProviderKind == SyncProviderKind.CustomServer
            ? _sync.CurrentSession.ServerUrl
            : (_settings.Current.SyncServerUrl ?? string.Empty);
        EmailBox.Text = _sync.CurrentSession?.ProviderKind == SyncProviderKind.CustomServer
            ? _sync.CurrentSession.Email
            : string.Empty;
        AutoSyncCheckBox.IsChecked = _settings.Current.AutoSyncFavoritesOnChange;

        _initializing = false;
        UpdateProviderVisibility();
        RefreshUiState();
    }

    private SyncProviderKind SelectedProvider =>
        SyncProviderCombo.SelectedIndex == 1 ? SyncProviderKind.CustomServer : SyncProviderKind.GitHubGist;

    private void ApplyLocalizedStrings()
    {
        Title = _loc["FavSync_WindowTitle"];
        HeaderText.Text = _loc["FavSync_Header"];
        SubtitleText.Text = _loc["FavSync_Subtitle"];

        ProviderLabel.Content = _loc["FavSync_ProviderLabel"];
        AutomationProperties.SetName(SyncProviderCombo, _loc["FavSync_ProviderLabel"]);

        GitHubGuideText.Text = _loc["FavSync_GitHubGuide"];
        TokenLabel.Content = _loc["FavSync_TokenLabel"];
        AutomationProperties.SetName(TokenBox, _loc["FavSync_TokenLabel"]);
        PasteTokenButton.Content = _loc["FavSync_Btn_PasteToken"];
        AutomationProperties.SetName(PasteTokenButton, _loc["FavSync_Btn_PasteToken"]);

        ServerUrlLabel.Content = _loc["FavSync_ServerUrlLabel"];
        AutomationProperties.SetName(ServerUrlBox, _loc["FavSync_ServerUrlLabel"]);
        EmailLabel.Content = _loc["FavSync_EmailLabel"];
        AutomationProperties.SetName(EmailBox, _loc["FavSync_EmailLabel"]);
        PasswordLabel.Content = _loc["FavSync_PasswordLabel"];
        AutomationProperties.SetName(PasswordBox, _loc["FavSync_PasswordLabel"]);

        AutoSyncCheckBox.Content = _loc["FavSync_AutoSyncLabel"];
        AutomationProperties.SetName(AutoSyncCheckBox, _loc["FavSync_AutoSyncLabel"]);

        SignInButton.Content = _loc["FavSync_Btn_SignIn"];
        AutomationProperties.SetName(SignInButton, _loc["FavSync_Btn_SignIn"]);
        OpenSignInBrowserButton.Content = _loc["FavSync_Btn_OpenSignInBrowser"];
        AutomationProperties.SetName(OpenSignInBrowserButton, _loc["FavSync_Btn_OpenSignInBrowser"]);
        RegisterButton.Content = _loc["FavSync_Btn_CreateAccount"];
        AutomationProperties.SetName(RegisterButton, _loc["FavSync_Btn_CreateAccount"]);
        SyncNowButton.Content = _loc["FavSync_Btn_SyncNow"];
        AutomationProperties.SetName(SyncNowButton, _loc["FavSync_Btn_SyncNow"]);
        SignOutButton.Content = _loc["FavSync_Btn_SignOut"];
        AutomationProperties.SetName(SignOutButton, _loc["FavSync_Btn_SignOut"]);
        CloseButton.Content = _loc["Btn_Close"];
        AutomationProperties.SetName(CloseButton, _loc["Btn_Close"]);
    }

    private void UpdateProviderVisibility()
    {
        var isCustom = SelectedProvider == SyncProviderKind.CustomServer;
        GitHubPanel.Visibility = isCustom ? Visibility.Collapsed : Visibility.Visible;
        CustomServerPanel.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SyncProviderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        UpdateProviderVisibility();
        _settings.Current.SyncProvider = SelectedProvider == SyncProviderKind.CustomServer
            ? FavoritesCloudSyncService.ProviderCustomServer
            : FavoritesCloudSyncService.ProviderGitHubGist;
        _settings.Save(_settings.Current);
    }

    private void AutoSyncCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var enabled = AutoSyncCheckBox.IsChecked == true;
        _settings.Current.AutoSyncFavoritesOnChange = enabled;
        _settings.Current.AutoSyncFavoritesOnStartup = enabled;
        _settings.Save(_settings.Current);
    }

    private void RefreshUiState(string? overrideMessage = null)
    {
        var signedIn = _sync.IsSignedIn;
        SyncNowButton.IsEnabled = signedIn;
        SignOutButton.IsEnabled = signedIn;

        if (!string.IsNullOrWhiteSpace(overrideMessage))
        {
            SetStatus(overrideMessage);
            return;
        }

        if (signedIn && _sync.CurrentSession is not null)
        {
            var last = _sync.CurrentSession.LastSyncedUtc?.ToLocalTime().ToString("dd.MM.yyyy HH:mm")
                       ?? _loc["FavSync_Never"];
            var accountDisplay = _settings.Current.MaskSyncAccountInUi
                ? MaskAccount(_sync.CurrentSession.DisplayAccount)
                : _sync.CurrentSession.DisplayAccount;
            SetStatus(_loc.Format("FavSync_Status_SignedIn", accountDisplay, last));
        }
        else
        {
            SetStatus(_loc["FavSync_Status_SignedOut"]);
        }
    }

    private void SetStatus(string message)
    {
        StatusText.Text = message;
        _a11y?.Announce(message);
    }

    private void SetBusy(bool busy)
    {
        SignInButton.IsEnabled = !busy;
        OpenSignInBrowserButton.IsEnabled = !busy;
        RegisterButton.IsEnabled = !busy;
        SyncNowButton.IsEnabled = !busy && _sync.IsSignedIn;
        SignOutButton.IsEnabled = !busy && _sync.IsSignedIn;
    }

    private void PasteTokenButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (System.Windows.Clipboard.ContainsText())
            {
                var clip = System.Windows.Clipboard.GetText().Trim();
                if (!string.IsNullOrWhiteSpace(clip))
                {
                    TokenBox.Password = clip;
                    SetStatus(_loc["FavSync_Msg_TokenPasted"]);
                    SignInButton.Focus();
                    return;
                }
            }
            SetStatus(_loc["FavSync_Err_ClipboardEmpty"]);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
    }

    private void OpenSignInBrowserButton_Click(object sender, RoutedEventArgs e)
    {
        SaveProviderSettings();
        var url = FavoritesCloudSyncService.BuildSignInPageUrl(SelectedProvider, ServerUrlBox.Text);
        if (FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser(url, out var err))
        {
            SetStatus(_loc["FavSync_Msg_SignInPageOpened"]);
            if (SelectedProvider == SyncProviderKind.GitHubGist)
                TokenBox.Focus();
        }
        else
        {
            SetStatus(_loc.Format("FavSync_Err_BrowserOpenFailed", err ?? url));
        }
    }

    private async void SignInButton_Click(object sender, RoutedEventArgs e)
    {
        SaveProviderSettings();

        if (SelectedProvider == SyncProviderKind.GitHubGist)
        {
            var token = TokenBox.Password.Trim();
            if (string.IsNullOrWhiteSpace(token))
            {
                // Open real Sign In / Sync authorization page in the default browser!
                var url = FavoritesCloudSyncService.BuildSignInPageUrl(SyncProviderKind.GitHubGist);
                if (FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser(url, out var err))
                {
                    SetStatus(_loc["FavSync_Msg_SignInPageOpened"]);
                    TokenBox.Focus();
                }
                else
                {
                    SetStatus(_loc.Format("FavSync_Err_BrowserOpenFailed", err ?? url));
                }
                return;
            }

            SetBusy(true);
            SetStatus(_loc["FavSync_Status_SigningIn"]);
            var res = await _sync.SignInWithGitHubTokenAsync(token);
            TokenBox.Clear();
            SetBusy(false);

            if (res.Success)
            {
                SetStatus(res.Message);
                await RunInitialSyncAfterSignInAsync();
            }
            else
            {
                RefreshUiState(res.Message);
            }
            return;
        }

        // Custom Cloudflare Sync Relay mode
        if (string.IsNullOrWhiteSpace(EmailBox.Text) || string.IsNullOrWhiteSpace(PasswordBox.Password))
        {
            var url = FavoritesCloudSyncService.BuildSignInPageUrl(SyncProviderKind.CustomServer, ServerUrlBox.Text);
            if (FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser(url, out var err))
            {
                SetStatus(_loc["FavSync_Msg_SignInPageOpened"]);
            }
            else
            {
                SetStatus(_loc.Format("FavSync_Err_BrowserOpenFailed", err ?? url));
            }
            return;
        }

        SetBusy(true);
        SetStatus(_loc["FavSync_Status_SigningIn"]);
        var customRes = await _sync.SignInAsync(ServerUrlBox.Text, EmailBox.Text, PasswordBox.Password);
        PasswordBox.Clear();
        SetBusy(false);

        if (customRes.Success)
        {
            SetStatus(customRes.Message);
            await RunInitialSyncAfterSignInAsync();
        }
        else
        {
            RefreshUiState(customRes.Message);
        }
    }

    private async void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        SaveProviderSettings();

        if (SelectedProvider == SyncProviderKind.GitHubGist)
        {
            var url = FavoritesCloudSyncService.BuildCreateAccountPageUrl(SyncProviderKind.GitHubGist);
            if (FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser(url, out var err))
            {
                SetStatus(_loc["FavSync_Msg_RegisterPageOpened"]);
            }
            else
            {
                SetStatus(_loc.Format("FavSync_Err_BrowserOpenFailed", err ?? url));
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(EmailBox.Text) || string.IsNullOrWhiteSpace(PasswordBox.Password))
        {
            var url = FavoritesCloudSyncService.BuildCreateAccountPageUrl(SyncProviderKind.CustomServer, ServerUrlBox.Text);
            if (FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser(url, out var err))
            {
                SetStatus(_loc["FavSync_Msg_RegisterPageOpened"]);
            }
            else
            {
                SetStatus(_loc.Format("FavSync_Err_BrowserOpenFailed", err ?? url));
            }
            return;
        }

        SetBusy(true);
        SetStatus(_loc["FavSync_Status_CreatingAccount"]);
        var res = await _sync.RegisterAsync(ServerUrlBox.Text, EmailBox.Text, PasswordBox.Password);
        PasswordBox.Clear();
        SetBusy(false);

        if (res.Success)
        {
            SetStatus(res.Message);
            await RunInitialSyncAfterSignInAsync();
        }
        else
        {
            RefreshUiState(res.Message);
        }
    }

    private async Task RunInitialSyncAfterSignInAsync()
    {
        SetBusy(true);
        SetStatus(_loc["FavSync_Status_Syncing"]);
        var syncRes = await _sync.SyncNowAsync(
            includeCategoriesAndCustom: _settings.Current.SyncIncludeCategoriesAndCustom,
            syncDeletions: _settings.Current.SyncDeletionsAcrossDevices);
        SetBusy(false);
        if (syncRes.Success && _onFavoritesUpdated is not null)
        {
            await _onFavoritesUpdated();
        }
        RefreshUiState(syncRes.Success
            ? _loc.Format("FavSync_Status_SyncResult", syncRes.ImportedCount, syncRes.UploadedCount)
            : syncRes.Message);
    }

    private async void SyncNowButton_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        SetStatus(_loc["FavSync_Status_Syncing"]);
        var res = await _sync.SyncNowAsync(
            includeCategoriesAndCustom: _settings.Current.SyncIncludeCategoriesAndCustom,
            syncDeletions: _settings.Current.SyncDeletionsAcrossDevices);
        SetBusy(false);
        if (res.Success && _onFavoritesUpdated is not null)
        {
            await _onFavoritesUpdated();
        }
        RefreshUiState(res.Success
            ? _loc.Format("FavSync_Status_SyncResult", res.ImportedCount, res.UploadedCount)
            : res.Message);
    }

    private void SignOutButton_Click(object sender, RoutedEventArgs e)
    {
        _sync.SignOut();
        RefreshUiState(_loc["FavSync_Status_SignedOutOk"]);
    }

    private void SaveProviderSettings()
    {
        _settings.Current.SyncProvider = SelectedProvider == SyncProviderKind.CustomServer
            ? FavoritesCloudSyncService.ProviderCustomServer
            : FavoritesCloudSyncService.ProviderGitHubGist;
        if (SelectedProvider == SyncProviderKind.CustomServer)
        {
            _settings.Current.SyncServerUrl = ServerUrlBox.Text.Trim();
        }
        _settings.Save(_settings.Current);
    }

    private static string MaskAccount(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= 3) return "***";
        var at = value.IndexOf('@');
        if (at > 1) return $"{value[0]}***{value[at..]}";
        return $"{value[..2]}***";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
