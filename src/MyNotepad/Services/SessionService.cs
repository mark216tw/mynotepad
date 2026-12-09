using System.Text;
using System.Text.Json;
using MyNotepad.Models;

namespace MyNotepad.Services;

public sealed class SessionService
{
    private const int MaxClosedTabs = 20;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly AppPaths _paths;

    public SessionService(AppPaths paths)
    {
        _paths = paths;
        _paths.EnsureDirectories();
    }

    public AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_paths.SettingsFilePath))
            {
                var json = File.ReadAllText(_paths.SettingsFilePath, Utf8NoBom);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to default settings if corrupted
        }

        return new AppSettings();
    }

    public void SaveSettings(AppSettings settings)
    {
        _paths.EnsureDirectories();
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        WriteTextAtomic(_paths.SettingsFilePath, json);
    }

    public SessionState LoadSession()
    {
        try
        {
            if (File.Exists(_paths.SessionFilePath))
            {
                var json = File.ReadAllText(_paths.SessionFilePath, Utf8NoBom);
                var loaded = JsonSerializer.Deserialize<SessionState>(json, JsonOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to empty session if corrupted
        }

        return new SessionState();
    }

    public void SaveSession(SessionState state)
    {
        _paths.EnsureDirectories();
        var json = JsonSerializer.Serialize(state, JsonOptions);
        WriteTextAtomic(_paths.SessionFilePath, json);
    }

    public void SaveBackup(string tabId, string content)
    {
        _paths.EnsureDirectories();
        var path = _paths.GetBackupFilePath(tabId);
        WriteTextAtomic(path, content);
    }

    public bool BackupExists(string tabId) => File.Exists(_paths.GetBackupFilePath(tabId));

    public string? ReadBackup(string tabId)
    {
        var path = _paths.GetBackupFilePath(tabId);
        if (!File.Exists(path))
        {
            return null;
        }

        return File.ReadAllText(path, Utf8NoBom);
    }

    public void DeleteBackup(string tabId)
    {
        var path = _paths.GetBackupFilePath(tabId);
        TryDeleteFile(path);
    }

    public ClosedTabRecord RecordClosedTab(
        TabDocument doc,
        string? contentSnapshot,
        List<ClosedTabRecord> closedTabs)
    {
        _paths.EnsureDirectories();

        var hasTrash = false;
        if (doc.IsUntitled || doc.IsDirty)
        {
            var trashPath = _paths.GetTrashFilePath(doc.Id);
            if (contentSnapshot is not null)
            {
                WriteTextAtomic(trashPath, contentSnapshot);
                hasTrash = true;
            }
            else if (BackupExists(doc.Id))
            {
                File.Copy(_paths.GetBackupFilePath(doc.Id), trashPath, overwrite: true);
                hasTrash = true;
            }
        }

        DeleteBackup(doc.Id);

        var record = new ClosedTabRecord
        {
            Id = doc.Id,
            Title = doc.Title,
            FilePath = doc.FilePath,
            WasDirty = doc.IsDirty,
            HasTrashBackup = hasTrash,
            EncodingName = doc.EncodingName,
            EolMode = doc.EolMode,
            LanguageId = doc.LanguageId,
            CaretPosition = doc.CaretPosition,
            FirstVisibleLine = doc.FirstVisibleLine,
            ClosedAtUtc = DateTime.UtcNow
        };

        closedTabs.Add(record);

        while (closedTabs.Count > MaxClosedTabs)
        {
            var oldest = closedTabs[0];
            closedTabs.RemoveAt(0);
            TryDeleteFile(_paths.GetTrashFilePath(oldest.Id));
        }

        return record;
    }

    public (ClosedTabRecord? Record, string? Content) PopClosedTab(List<ClosedTabRecord> closedTabs)
    {
        if (closedTabs.Count == 0)
        {
            return (null, null);
        }

        var lastIndex = closedTabs.Count - 1;
        var record = closedTabs[lastIndex];
        closedTabs.RemoveAt(lastIndex);

        string? content = null;
        if (record.HasTrashBackup)
        {
            var trashPath = _paths.GetTrashFilePath(record.Id);
            if (File.Exists(trashPath))
            {
                content = File.ReadAllText(trashPath, Utf8NoBom);
                TryDeleteFile(trashPath);
            }
        }

        return (record, content);
    }

    public void CleanupOrphanedFiles(IEnumerable<string> activeTabIds, IEnumerable<string> closedTabIds)
    {
        var activeSet = new HashSet<string>(activeTabIds, StringComparer.OrdinalIgnoreCase);
        var closedSet = new HashSet<string>(closedTabIds, StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(_paths.BackupDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(_paths.BackupDirectory, "*.bak"))
            {
                var id = Path.GetFileNameWithoutExtension(file);
                if (!activeSet.Contains(id))
                {
                    TryDeleteFile(file);
                }
            }
        }

        if (Directory.Exists(_paths.TrashDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(_paths.TrashDirectory, "*.bak"))
            {
                var id = Path.GetFileNameWithoutExtension(file);
                if (!closedSet.Contains(id))
                {
                    TryDeleteFile(file);
                }
            }
        }
    }

    public static void WriteTextAtomic(string targetPath, string content)
    {
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs, Utf8NoBom))
            {
                writer.Write(content);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    private static void TryDeleteFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup
        }
    }
}
