using MyNotepad.Models;

namespace MyNotepad.Services;

public sealed class FileWatcherService
{
    private readonly HashSet<string> _promptedTimestamps = new(StringComparer.OrdinalIgnoreCase);

    public bool HasExternalModification(TabDocument doc)
    {
        if (string.IsNullOrEmpty(doc.FilePath))
        {
            return false;
        }

        if (!File.Exists(doc.FilePath))
        {
            if (!doc.IsMissingOnDisk)
            {
                doc.IsMissingOnDisk = true;
                return true;
            }

            return false;
        }

        doc.IsMissingOnDisk = false;
        var currentWriteUtc = File.GetLastWriteTimeUtc(doc.FilePath);
        if (doc.OriginalFileLastWriteUtc is null)
        {
            doc.OriginalFileLastWriteUtc = currentWriteUtc;
            return false;
        }

        if (currentWriteUtc > doc.OriginalFileLastWriteUtc.Value.AddSeconds(1))
        {
            var key = $"{doc.FilePath}|{currentWriteUtc.Ticks}";
            if (_promptedTimestamps.Add(key))
            {
                return true;
            }
        }

        return false;
    }

    public void MarkSynced(TabDocument doc)
    {
        if (!string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath))
        {
            doc.OriginalFileLastWriteUtc = File.GetLastWriteTimeUtc(doc.FilePath);
            doc.IsMissingOnDisk = false;
        }
    }
}
