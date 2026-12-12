// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

public partial class EqualizerWindow : Window
{
    private readonly SettingsService _settings;
    private readonly RadioPlayerService _player;
    private readonly LocalizationService _loc;
    private readonly AccessibilityService _a11y;

    private readonly EqualizerSettings _working;
    private readonly Slider[] _bandSliders = new Slider[EqualizerPresets.BandCount];
    private readonly TextBlock[] _bandValueTexts = new TextBlock[EqualizerPresets.BandCount];
    private readonly DispatcherTimer _saveDebounceTimer;
    private bool _suppressUiEvents;

    public LocalizationService Loc => _loc;

    public EqualizerWindow(
        SettingsService settings,
        RadioPlayerService player,
        LocalizationService loc,
        AccessibilityService a11y)
    {
        _settings = settings;
        _player = player;
        _loc = loc;
        _a11y = a11y;
        _working = (_settings.Current.Equalizer ?? new EqualizerSettings()).Clone();
        _working.EnsureValidDefaults();

        InitializeComponent();
        DataContext = this;
        Language = _loc.CurrentXmlLanguage;
        FlowDirection = _loc.CurrentFlowDirection;

        _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _saveDebounceTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            PersistAndApply();
        };

        BuildBandRows();
        PopulateStaticDropdowns();
        PopulateCustomProfilesDropdown();
        SyncControlsFromModel();

        Loaded += (_, _) => _a11y.PushModalLiveRegions(EqLivePoliteText, EqLiveAssertiveText);
        Closed += (_, _) => _a11y.PopModalLiveRegions(EqLivePoliteText, EqLiveAssertiveText);
    }

    private void BuildBandRows()
    {
        BandsPanel.Children.Clear();
        for (var i = 0; i < EqualizerPresets.BandCount; i++)
        {
            var bandIndex = i;
            var labelText = EqualizerPresets.BandLabels[i];

            var row = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });

            var slider = new Slider
            {
                Name = $"EqBandSlider{i}",
                Minimum = -12.0,
                Maximum = 12.0,
                SmallChange = 0.5,
                LargeChange = 2.0,
                TickFrequency = 1.0,
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(slider, $"{_loc["Eq_BandPrefix"]} {labelText}");
            slider.ValueChanged += (_, _) => OnBandSliderChanged(bandIndex);

            var lbl = new System.Windows.Controls.Label
            {
                Content = labelText,
                Target = slider,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };

            var valText = new TextBlock
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };

            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(slider, 1);
            Grid.SetColumn(valText, 2);
            row.Children.Add(lbl);
            row.Children.Add(slider);
            row.Children.Add(valText);

            _bandSliders[i] = slider;
            _bandValueTexts[i] = valText;
            BandsPanel.Children.Add(row);
        }
    }

    private void PopulateStaticDropdowns()
    {
        _suppressUiEvents = true;
        try
        {
            BuiltInPresetComboBox.Items.Clear();
            foreach (var p in EqualizerPresets.BuiltIn)
            {
                BuiltInPresetComboBox.Items.Add(new ComboBoxItem
                {
                    Tag = p.Name,
                    Content = LocalizePresetName(p.Name)
                });
            }

            OutputModeComboBox.Items.Clear();
            OutputModeComboBox.Items.Add(new ComboBoxItem { Tag = AudioOutputMode.Stereo, Content = _loc["Eq_OutputStereo"] });
            OutputModeComboBox.Items.Add(new ComboBoxItem { Tag = AudioOutputMode.Mono, Content = _loc["Eq_OutputMono"] });
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private string LocalizePresetName(string presetName)
    {
        var keySuffix = presetName.Replace(" ", string.Empty).Replace("-", string.Empty);
        var locKey = $"Eq_Preset_{keySuffix}";
        var val = _loc[locKey];
        return string.IsNullOrWhiteSpace(val) || val == locKey ? presetName : val;
    }

    private void PopulateCustomProfilesDropdown()
    {
        _suppressUiEvents = true;
        try
        {
            CustomProfilesComboBox.Items.Clear();
            foreach (var profile in _working.CustomProfiles)
            {
                CustomProfilesComboBox.Items.Add(new ComboBoxItem
                {
                    Tag = profile.Name,
                    Content = profile.Name
                });
            }

            if (_working.IsCustomProfile && !string.IsNullOrWhiteSpace(_working.ActivePresetName))
            {
                for (var i = 0; i < CustomProfilesComboBox.Items.Count; i++)
                {
                    if (CustomProfilesComboBox.Items[i] is ComboBoxItem item &&
                        string.Equals(item.Tag as string, _working.ActivePresetName, StringComparison.OrdinalIgnoreCase))
                    {
                        CustomProfilesComboBox.SelectedIndex = i;
                        break;
                    }
                }
            }
            else if (CustomProfilesComboBox.Items.Count > 0 && CustomProfilesComboBox.SelectedIndex < 0)
            {
                CustomProfilesComboBox.SelectedIndex = 0;
            }

            var hasProfiles = _working.CustomProfiles.Count > 0;
            LoadCustomProfileButton.IsEnabled = hasProfiles;
            DeleteCustomProfileButton.IsEnabled = hasProfiles;
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void SyncControlsFromModel()
    {
        _suppressUiEvents = true;
        try
        {
            EqEnabledCheckBox.IsChecked = _working.Enabled;
            UpdateEnabledBadge();

            PreampSlider.Value = _working.PreampDb;
            BassSlider.Value = _working.BassDb;
            MidSlider.Value = _working.MidDb;
            TrebleSlider.Value = _working.TrebleDb;

            for (var i = 0; i < EqualizerPresets.BandCount; i++)
            {
                _bandSliders[i].Value = _working.BandsDb[i];
                UpdateBandReadout(i);
            }

            BassBoostCheckBox.IsChecked = _working.BassBoostEnabled;
            BassBoostSlider.Value = _working.BassBoostStrength;
            VirtualSurroundCheckBox.IsChecked = _working.VirtualSurroundEnabled;
            VirtualSurroundSlider.Value = _working.VirtualSurroundStrength;
            LoudnessCheckBox.IsChecked = _working.LoudnessEnabled;
            LoudnessSlider.Value = _working.LoudnessStrength;
            BalanceSlider.Value = _working.Balance;

            // Built-in preset selection
            var presetSelected = false;
            if (!_working.IsCustomProfile)
            {
                for (var i = 0; i < BuiltInPresetComboBox.Items.Count; i++)
                {
                    if (BuiltInPresetComboBox.Items[i] is ComboBoxItem item &&
                        string.Equals(item.Tag as string, _working.ActivePresetName, StringComparison.OrdinalIgnoreCase))
                    {
                        BuiltInPresetComboBox.SelectedIndex = i;
                        presetSelected = true;
                        break;
                    }
                }
            }
            if (!presetSelected)
                BuiltInPresetComboBox.SelectedIndex = -1;

            // Output mode selection
            OutputModeComboBox.SelectedIndex = _working.OutputMode == AudioOutputMode.Mono ? 1 : 0;

            UpdateToneReadouts();
            UpdateEffectReadouts();
            UpdateActiveProfileSummary();
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void UpdateEnabledBadge()
    {
        EqStatusBadgeText.Text = _working.Enabled ? _loc["Eq_Status_On"] : _loc["Eq_Status_Off"];
    }

    private void UpdateActiveProfileSummary()
    {
        if (_working.IsCustomProfile && !string.IsNullOrWhiteSpace(_working.ActivePresetName) &&
            !string.Equals(_working.ActivePresetName, "Custom", StringComparison.OrdinalIgnoreCase))
        {
            ActiveProfileSummaryText.Text = _loc.Format("Eq_ActiveCustomProfile", _working.ActivePresetName);
        }
        else if (_working.IsCustomProfile || EqualizerPresets.FindBuiltIn(_working.ActivePresetName) is null)
        {
            ActiveProfileSummaryText.Text = _loc["Eq_ActiveCustomManual"];
        }
        else
        {
            ActiveProfileSummaryText.Text = _loc.Format("Eq_ActivePresetSummary", LocalizePresetName(_working.ActivePresetName));
        }
    }

    private static string FormatDb(double db)
    {
        var rounded = Math.Round(db, 1);
        var sign = rounded > 0 ? "+" : string.Empty;
        return $"{sign}{rounded.ToString("0.0", CultureInfo.InvariantCulture)} dB";
    }

    private void UpdateToneReadouts()
    {
        PreampValueText.Text = FormatDb(_working.PreampDb);
        BassValueText.Text = FormatDb(_working.BassDb);
        MidValueText.Text = FormatDb(_working.MidDb);
        TrebleValueText.Text = FormatDb(_working.TrebleDb);

        AutomationProperties.SetHelpText(PreampSlider, PreampValueText.Text);
        AutomationProperties.SetHelpText(BassSlider, BassValueText.Text);
        AutomationProperties.SetHelpText(MidSlider, MidValueText.Text);
        AutomationProperties.SetHelpText(TrebleSlider, TrebleValueText.Text);
    }

    private void UpdateBandReadout(int index)
    {
        var formatted = FormatDb(_working.BandsDb[index]);
        _bandValueTexts[index].Text = formatted;
        AutomationProperties.SetHelpText(_bandSliders[index], $"{EqualizerPresets.BandLabels[index]}: {formatted}");
    }

    private void UpdateEffectReadouts()
    {
        BassBoostValueText.Text = $"{_working.BassBoostStrength}%";
        VirtualSurroundValueText.Text = $"{_working.VirtualSurroundStrength}%";
        LoudnessValueText.Text = $"{_working.LoudnessStrength}%";

        BassBoostSlider.IsEnabled = _working.BassBoostEnabled;
        VirtualSurroundSlider.IsEnabled = _working.VirtualSurroundEnabled;
        LoudnessSlider.IsEnabled = _working.LoudnessEnabled;

        if (_working.Balance == 0)
            BalanceValueText.Text = _loc["Eq_BalanceCenter"];
        else if (_working.Balance < 0)
            BalanceValueText.Text = _loc.Format("Eq_BalanceLeft", Math.Abs(_working.Balance));
        else
            BalanceValueText.Text = _loc.Format("Eq_BalanceRight", _working.Balance);

        AutomationProperties.SetHelpText(BalanceSlider, BalanceValueText.Text);
    }

    private void EnsureEnabledForUserAdjustment()
    {
        if (_working.Enabled) return;
        _working.Enabled = true;
        _suppressUiEvents = true;
        try
        {
            EqEnabledCheckBox.IsChecked = true;
        }
        finally
        {
            _suppressUiEvents = false;
        }
        UpdateEnabledBadge();
        AnnounceEq(_loc["Eq_Status_On"]);
    }

    private void ScheduleApplyAndSave()
    {
        try
        {
            _player.ApplyEqualizerSettings(_working.Clone());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"EQ live apply failed: {ex.Message}");
        }

        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void PersistAndApply()
    {
        _saveDebounceTimer.Stop();
        _working.EnsureValidDefaults();
        var s = _settings.Current;
        s.Equalizer = _working.Clone();
        _settings.Save(s);
        try
        {
            _player.ApplyEqualizerSettings(s.Equalizer);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"EQ persist apply failed: {ex.Message}");
        }
    }

    private void AnnounceEq(string message)
    {
        _a11y.Announce(message);
    }

    private void EqEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents) return;
        _working.Enabled = EqEnabledCheckBox.IsChecked == true;
        UpdateEnabledBadge();
        PersistAndApply();
        AnnounceEq(_working.Enabled ? _loc["Eq_Status_On"] : _loc["Eq_Status_Off"]);
    }

    private void BuiltInPresetComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents) return;
        if (BuiltInPresetComboBox.SelectedItem is ComboBoxItem item && item.Tag is string name)
        {
            var preset = EqualizerPresets.FindBuiltIn(name);
            if (preset is null) return;
            _working.ApplyBuiltInPreset(preset);
            _working.Enabled = true;
            SyncControlsFromModel();
            PersistAndApply();
            AnnounceEq($"{_loc["Eq_BuiltInPresetLabel"]}: {item.Content}");
        }
    }

    private void CustomProfilesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents) return;
        if (CustomProfilesComboBox.SelectedItem is ComboBoxItem item && item.Tag is string name)
        {
            CustomProfileNameTextBox.Text = name;
        }
    }

    private void SaveCustomProfileButton_Click(object sender, RoutedEventArgs e)
    {
        var name = CustomProfileNameTextBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            AnnounceEq(_loc["Eq_Msg_EnterProfileName"]);
            CustomProfileNameTextBox.Focus();
            return;
        }

        var profile = _working.ToCustomProfile(name);
        var existingIdx = _working.CustomProfiles.FindIndex(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
            _working.CustomProfiles[existingIdx] = profile;
        else
            _working.CustomProfiles.Add(profile);

        _working.ActivePresetName = name;
        _working.IsCustomProfile = true;
        PopulateCustomProfilesDropdown();
        UpdateActiveProfileSummary();
        PersistAndApply();
        AnnounceEq(_loc.Format("Eq_Msg_ProfileSaved", name));
    }

    private void LoadCustomProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (CustomProfilesComboBox.SelectedItem is not ComboBoxItem item || item.Tag is not string name)
            return;

        var profile = _working.CustomProfiles.FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (profile is null) return;

        _working.ApplyCustomProfile(profile);
        _working.Enabled = true;
        SyncControlsFromModel();
        PersistAndApply();
        AnnounceEq(_loc.Format("Eq_Msg_ProfileLoaded", profile.Name));
    }

    private void DeleteCustomProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (CustomProfilesComboBox.SelectedItem is not ComboBoxItem item || item.Tag is not string name)
            return;

        var confirm = System.Windows.MessageBox.Show(
            this,
            _loc.Format("Eq_Msg_DeleteProfileConfirm", name),
            _loc["Eq_WindowTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        _working.CustomProfiles.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (_working.IsCustomProfile && string.Equals(_working.ActivePresetName, name, StringComparison.OrdinalIgnoreCase))
        {
            _working.ActivePresetName = "Custom";
        }

        CustomProfileNameTextBox.Text = string.Empty;
        PopulateCustomProfilesDropdown();
        UpdateActiveProfileSummary();
        PersistAndApply();
        AnnounceEq(_loc.Format("Eq_Msg_ProfileDeleted", name));
    }

    private void ToneSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents) return;
        EnsureEnabledForUserAdjustment();
        _working.PreampDb = (float)Math.Round(PreampSlider.Value, 1);
        _working.BassDb = (float)Math.Round(BassSlider.Value, 1);
        _working.MidDb = (float)Math.Round(MidSlider.Value, 1);
        _working.TrebleDb = (float)Math.Round(TrebleSlider.Value, 1);
        UpdateToneReadouts();
        ScheduleApplyAndSave();
    }

    private void OnBandSliderChanged(int bandIndex)
    {
        if (_suppressUiEvents) return;
        EnsureEnabledForUserAdjustment();
        _working.BandsDb[bandIndex] = (float)Math.Round(_bandSliders[bandIndex].Value, 1);
        _working.ActivePresetName = "Custom";
        _working.IsCustomProfile = true;
        UpdateBandReadout(bandIndex);
        UpdateActiveProfileSummary();
        ScheduleApplyAndSave();
    }

    private void EffectControl_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents) return;
        _working.BassBoostEnabled = BassBoostCheckBox.IsChecked == true;
        _working.VirtualSurroundEnabled = VirtualSurroundCheckBox.IsChecked == true;
        _working.LoudnessEnabled = LoudnessCheckBox.IsChecked == true;
        if (_working.BassBoostEnabled || _working.VirtualSurroundEnabled || _working.LoudnessEnabled)
        {
            EnsureEnabledForUserAdjustment();
        }
        UpdateEffectReadouts();
        PersistAndApply();
    }

    private void EffectSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents) return;
        if (!ReferenceEquals(sender, BalanceSlider))
        {
            EnsureEnabledForUserAdjustment();
        }
        _working.BassBoostStrength = (int)Math.Round(BassBoostSlider.Value);
        _working.VirtualSurroundStrength = (int)Math.Round(VirtualSurroundSlider.Value);
        _working.LoudnessStrength = (int)Math.Round(LoudnessSlider.Value);
        _working.Balance = (int)Math.Round(BalanceSlider.Value);
        UpdateEffectReadouts();
        ScheduleApplyAndSave();
    }

    private void CenterBalanceButton_Click(object sender, RoutedEventArgs e)
    {
        _working.Balance = 0;
        _suppressUiEvents = true;
        BalanceSlider.Value = 0;
        _suppressUiEvents = false;
        UpdateEffectReadouts();
        PersistAndApply();
        AnnounceEq(_loc["Eq_BalanceCenter"]);
    }

    private void OutputModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents) return;
        if (OutputModeComboBox.SelectedItem is ComboBoxItem item && item.Tag is AudioOutputMode mode)
        {
            _working.OutputMode = mode;
            PersistAndApply();
            AnnounceEq($"{_loc["Eq_OutputModeLabel"]}: {item.Content}");
        }
    }

    private void ResetDefaultsButton_Click(object sender, RoutedEventArgs e)
    {
        _working.ResetToFactoryDefaults();
        SyncControlsFromModel();
        PersistAndApply();
        AnnounceEq(_loc["Eq_Msg_ResetDone"]);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        PersistAndApply();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
