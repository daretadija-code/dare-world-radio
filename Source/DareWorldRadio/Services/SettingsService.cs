// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using Microsoft.Win32;

namespace DareWorldRadio.Services;

public sealed class SettingsService
{
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "DareWorldRadio";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppPaths _paths;
    private readonly LogService _log;
    private readonly object _saveLock = new();
    private bool? _lastAppliedStartWithWindows;
    private bool? _lastAppliedStartMinimized;

    public AppSettings Current { get; private set; } = new();
    public bool SettingsFileExistedOnLoad { get; private set; }

    public SettingsService(AppPaths paths, LogService log)
    {
        _paths = paths;
        _log = log;
        Load();
    }

    public AppSettings Load()
    {
        try
        {
            SettingsFileExistedOnLoad = File.Exists(_paths.SettingsFilePath);
            if (SettingsFileExistedOnLoad)
            {
                var json = File.ReadAllText(_paths.SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.EnsureValidDefaults();
                    Current = loaded;
                    return Current;
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error("Failed to load settings file, quarantining corrupt file and using defaults.", ex);
            SettingsFileExistedOnLoad = false;
            try
            {
                if (File.Exists(_paths.SettingsFilePath))
                {
                    var backupPath = $"{_paths.SettingsFilePath}.corrupt.{DateTime.Now:yyyyMMdd_HHmmss}";
                    File.Copy(_paths.SettingsFilePath, backupPath, overwrite: true);
                }
            }
            catch
            {
                // Ignore quarantine backup errors
            }
        }

        Current = new AppSettings();
        Current.EnsureValidDefaults();
        return Current;
    }

    public void Save(AppSettings settings, bool updateStartupRegistry = true)
    {
        settings.EnsureValidDefaults();

        lock (_saveLock)
        {
            try
            {
                _paths.EnsureDirectoriesExist();
                var json = JsonSerializer.Serialize(settings, JsonOptions);
                var tempPath = _paths.SettingsFilePath + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _paths.SettingsFilePath, overwrite: true);

                Current = settings;
                if (updateStartupRegistry &&
                    (_lastAppliedStartWithWindows != settings.StartWithWindows ||
                     _lastAppliedStartMinimized != settings.StartMinimized))
                {
                    ApplyStartWithWindows(settings.StartWithWindows);
                    _lastAppliedStartWithWindows = settings.StartWithWindows;
                    _lastAppliedStartMinimized = settings.StartMinimized;
                }
            }
            catch (Exception ex)
            {
                _log.Error("Failed to save settings.", ex);
                throw;
            }
        }
    }

    public AppSettings ResetToDefaults()
    {
        var defaults = new AppSettings();
        defaults.EnsureValidDefaults();
        Save(defaults);
        return defaults;
    }

    public static string BuildStartupRegistryCommand(string exePath, bool startMinimized)
    {
        var cleanPath = (exePath ?? string.Empty).Trim().Trim('"');
        var arg = startMinimized ? " --minimized" : string.Empty;
        return $"\"{cleanPath}\"{arg}";
    }

    private void ApplyStartWithWindows(bool enable)
    {
        if (_paths.IsPortableMode)
        {
            // Portable edition does not mutate Windows Registry startup keys unless installed
            return;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: true);
            if (key is null) return;

            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(StartupValueName, BuildStartupRegistryCommand(exePath, Current.StartMinimized));
                }
            }
            else
            {
                if (key.GetValue(StartupValueName) is not null)
                {
                    key.DeleteValue(StartupValueName, false);
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not update Windows startup registry entry.", ex);
        }
    }
}
