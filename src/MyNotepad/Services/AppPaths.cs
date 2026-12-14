namespace MyNotepad.Services;

public sealed class AppPaths
{
    public bool IsPortable { get; }
    public string DataDirectory { get; }
    public string BackupDirectory { get; }
    public string TrashDirectory { get; }
    public string LogsDirectory { get; }
    public string SessionFilePath { get; }
    public string SettingsFilePath { get; }

    public AppPaths(string? appBaseDirectory = null, string? localAppDataDirectory = null)
    {
        var baseDir = appBaseDirectory ?? AppContext.BaseDirectory;
        var portableFlag = Path.Combine(baseDir, "portable.flag");
        var portableDataDir = Path.Combine(baseDir, "data");

        IsPortable = File.Exists(portableFlag) || Directory.Exists(portableDataDir);

        if (IsPortable)
        {
            DataDirectory = portableDataDir;
        }
        else
        {
            var localAppData = localAppDataDirectory
                ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            DataDirectory = Path.Combine(localAppData, "mynotepad");
        }

        BackupDirectory = Path.Combine(DataDirectory, "backup");
        TrashDirectory = Path.Combine(DataDirectory, "trash");
        LogsDirectory = Path.Combine(DataDirectory, "logs");
        SessionFilePath = Path.Combine(DataDirectory, "session.json");
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(BackupDirectory);
        Directory.CreateDirectory(TrashDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }

    public string GetBackupFilePath(string tabId) => Path.Combine(BackupDirectory, $"{tabId}.bak");
    public string GetTrashFilePath(string tabId) => Path.Combine(TrashDirectory, $"{tabId}.bak");
}
