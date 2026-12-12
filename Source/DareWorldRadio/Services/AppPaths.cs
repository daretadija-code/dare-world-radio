// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;

namespace DareWorldRadio.Services;

public sealed class AppPaths
{
    public string BaseDirectory { get; }
    public string DataDirectory { get; }
    public string DatabaseDirectory { get; }
    public string DatabaseFilePath { get; }
    public string? BundledDatabaseFilePath { get; }
    public string LogsDirectory { get; }
    public string DefaultRecordingsDirectory { get; }
    public string UpdatesDirectory { get; }
    public string SettingsFilePath { get; }
    public string LocalStateDirectory { get; }
    public string NavigationStateFilePath { get; }
    public string LocalizationDirectory { get; }
    public string VoiceModelsDirectory { get; }
    public string BundledVoiceModelsDirectory { get; }
    public string? LibVlcDirectory { get; }
    public bool IsPortableMode { get; }

    public AppPaths(string? overrideDataDirectory = null, string? bundledDatabasePathOverride = null)
    {
        var processDir = Path.GetDirectoryName(Environment.ProcessPath);
        BaseDirectory = !string.IsNullOrWhiteSpace(processDir) && Directory.Exists(processDir)
            ? processDir
            : AppContext.BaseDirectory;

        if (!string.IsNullOrWhiteSpace(overrideDataDirectory))
        {
            IsPortableMode = true;
            DataDirectory = overrideDataDirectory;
        }
        else
        {
            var exeName = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? string.Empty);
            var portableFlag = File.Exists(Path.Combine(BaseDirectory, "portable.flag"));
            IsPortableMode = portableFlag || exeName.Contains("Portable", StringComparison.OrdinalIgnoreCase);

            if (IsPortableMode)
            {
                var portableData = Path.Combine(BaseDirectory, "Data");
                if (CanCreateOrWriteDirectory(portableData))
                {
                    DataDirectory = portableData;
                }
                else
                {
                    // Portable edition extracted in a read-only folder (e.g. Program Files):
                    // fall back safely to LocalAppData instead of crashing on startup.
                    DataDirectory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Dare World Radio");
                }
            }
            else
            {
                // When running directly from Dare World Radio/Source/... during development, check for sibling Database/Logs folders
                var devRoot = TryFindProjectRoot(BaseDirectory);
                if (devRoot is not null)
                {
                    DataDirectory = devRoot;
                }
                else
                {
                    DataDirectory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Dare World Radio");
                }
            }
        }

        DatabaseDirectory = Path.Combine(DataDirectory, "Database");
        LogsDirectory = Path.Combine(DataDirectory, "Logs");
        DefaultRecordingsDirectory = Path.Combine(DataDirectory, "Recordings");
        UpdatesDirectory = Path.Combine(DataDirectory, "Updates");
        VoiceModelsDirectory = Path.Combine(DataDirectory, "VoiceModels");
        DatabaseFilePath = Path.Combine(DatabaseDirectory, "dare_world_radio.db");
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");

        // Navigation / cursor state MUST be stored strictly locally on disk, never inside OneDrive or cloud folders
        if (!string.IsNullOrWhiteSpace(overrideDataDirectory))
        {
            LocalStateDirectory = overrideDataDirectory;
        }
        else if (IsPortableMode && !IsCloudSyncedPath(DataDirectory))
        {
            LocalStateDirectory = DataDirectory;
        }
        else
        {
            LocalStateDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Dare World Radio");
        }
        NavigationStateFilePath = Path.Combine(LocalStateDirectory, "navigation_state.json");

        var localVoiceModels = Path.Combine(BaseDirectory, "Resources", "VoiceModels");
        var appCtxVoiceModels = Path.Combine(AppContext.BaseDirectory, "Resources", "VoiceModels");
        if (Directory.Exists(localVoiceModels))
        {
            BundledVoiceModelsDirectory = localVoiceModels;
        }
        else if (Directory.Exists(appCtxVoiceModels))
        {
            BundledVoiceModelsDirectory = appCtxVoiceModels;
        }
        else
        {
            var devRootVoice = TryFindProjectRoot(BaseDirectory) ?? TryFindProjectRoot(AppContext.BaseDirectory);
            BundledVoiceModelsDirectory = devRootVoice is not null
                ? Path.Combine(devRootVoice, "Resources", "VoiceModels")
                : localVoiceModels;
        }

        var localLoc = Path.Combine(BaseDirectory, "Resources", "Localization");
        var appCtxLoc = Path.Combine(AppContext.BaseDirectory, "Resources", "Localization");
        if (Directory.Exists(localLoc))
        {
            LocalizationDirectory = localLoc;
        }
        else if (Directory.Exists(appCtxLoc))
        {
            LocalizationDirectory = appCtxLoc;
        }
        else
        {
            var devRoot = TryFindProjectRoot(BaseDirectory) ?? TryFindProjectRoot(AppContext.BaseDirectory);
            LocalizationDirectory = devRoot is not null
                ? Path.Combine(devRoot, "Resources", "Localization")
                : localLoc;
        }

        LibVlcDirectory = ResolveLibVlcDirectory(BaseDirectory);
        BundledDatabaseFilePath = ResolveBundledDatabaseFilePath(overrideDataDirectory, bundledDatabasePathOverride);

        EnsureDirectoriesExist();
    }

    private string? ResolveBundledDatabaseFilePath(string? overrideDataDirectory, string? bundledDatabasePathOverride)
    {
        if (!string.IsNullOrWhiteSpace(bundledDatabasePathOverride))
        {
            return File.Exists(bundledDatabasePathOverride) ? bundledDatabasePathOverride : null;
        }

        // Isolated test directories start empty unless a bundled database override is explicitly provided
        if (!string.IsNullOrWhiteSpace(overrideDataDirectory))
            return null;

        string[] candidates =
        [
            Path.Combine(BaseDirectory, "Resources", "Database", "dare_world_radio.db"),
            Path.Combine(AppContext.BaseDirectory, "Resources", "Database", "dare_world_radio.db")
        ];

        var targetFull = Path.GetFullPath(DatabaseFilePath);
        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate) &&
                !string.Equals(Path.GetFullPath(candidate), targetFull, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        var devRoot = TryFindProjectRoot(BaseDirectory) ?? TryFindProjectRoot(AppContext.BaseDirectory);
        if (devRoot is not null)
        {
            var devDb = Path.Combine(devRoot, "Database", "dare_world_radio.db");
            if (File.Exists(devDb) &&
                !string.Equals(Path.GetFullPath(devDb), targetFull, StringComparison.OrdinalIgnoreCase))
            {
                return devDb;
            }
        }

        return null;
    }

    private static string? ResolveLibVlcDirectory(string baseDir)
    {
        string[] candidates =
        [
            Path.Combine(baseDir, "libvlc", "win-x64"),
            Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64")
        ];

        foreach (var dir in candidates)
        {
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "libvlc.dll")))
                return dir;
        }
        return null;
    }

    public void EnsureDirectoriesExist()
    {
        TryCreateDirectory(DataDirectory);
        TryCreateDirectory(LocalStateDirectory);
        TryCreateDirectory(DatabaseDirectory);
        TryCreateDirectory(LogsDirectory);
        TryCreateDirectory(DefaultRecordingsDirectory);
    }

    private static void TryCreateDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        Directory.CreateDirectory(path);
    }

    private static bool CanCreateOrWriteDirectory(string dirPath)
    {
        try
        {
            Directory.CreateDirectory(dirPath);
            var probe = Path.Combine(dirPath, $".dwr_probe_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsCloudSyncedPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var norm = path.Replace('/', '\\');
        return norm.Contains(@"\OneDrive", StringComparison.OrdinalIgnoreCase)
            || norm.Contains(@"\Dropbox", StringComparison.OrdinalIgnoreCase)
            || norm.Contains(@"\Google Drive", StringComparison.OrdinalIgnoreCase)
            || norm.Contains(@"\iCloudDrive", StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryFindProjectRoot(string startDir)
    {
        try
        {
            var current = new DirectoryInfo(startDir);
            for (var i = 0; i < 6 && current is not null; i++)
            {
                var sourceDir = Path.Combine(current.FullName, "Source");
                var dbDir = Path.Combine(current.FullName, "Database");
                var resDir = Path.Combine(current.FullName, "Resources");
                if (Directory.Exists(sourceDir) && Directory.Exists(dbDir) && Directory.Exists(resDir))
                {
                    return current.FullName;
                }
                current = current.Parent;
            }
        }
        catch
        {
            // Ignore filesystem traversal issues
        }
        return null;
    }
}
