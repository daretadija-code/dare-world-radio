using System.IO;

namespace DareWorldRadio.Services;

public sealed class AppPaths
{
    public string BaseDirectory { get; }
    public string DataDirectory { get; }
    public string DatabaseDirectory { get; }
    public string DatabaseFilePath { get; }
    public string LogsDirectory { get; }
    public string DefaultRecordingsDirectory { get; }
    public string UpdatesDirectory { get; }
    public string SettingsFilePath { get; }
    public string LocalizationDirectory { get; }
    public string VoiceModelsDirectory { get; }
    public string BundledVoiceModelsDirectory { get; }
    public string? LibVlcDirectory { get; }
    public bool IsPortableMode { get; }

    public AppPaths(string? overrideDataDirectory = null)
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
                DataDirectory = Path.Combine(BaseDirectory, "Data");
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

        EnsureDirectoriesExist();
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
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(DatabaseDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(DefaultRecordingsDirectory);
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
