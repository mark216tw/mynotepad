using ScintillaNET;

namespace MyNotepad.Models;

public sealed class TabDocument
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "new 1";
    public string? FilePath { get; set; }
    public bool IsDirty { get; set; }
    public bool IsPinned { get; set; }
    public bool IsMissingOnDisk { get; set; }
    public bool IsLargeFileMode { get; set; }
    public string EncodingName { get; set; } = "UTF-8";
    public string EolMode { get; set; } = "CRLF";
    public string LanguageId { get; set; } = "text";
    public int CaretPosition { get; set; }
    public int FirstVisibleLine { get; set; }
    public DateTime? OriginalFileLastWriteUtc { get; set; }
    public bool HasBackup { get; set; }

    /// <summary>
    /// Lazily instantiated Scintilla editor control. Null until the tab is first activated.
    /// </summary>
    public Scintilla? Editor { get; set; }

    /// <summary>
    /// Tracks whether changes since last backup need to be flushed to disk.
    /// </summary>
    public bool NeedsBackupFlush { get; set; }

    /// <summary>
    /// Cached line-number digit count to avoid recalculating margin width on every keystroke.
    /// </summary>
    internal int LastLineNumberDigits { get; set; }

    /// <summary>
    /// Whether live log monitoring (Tail -f style auto-reload &amp; scroll to end) is enabled for this tab.
    /// </summary>
    public bool IsMonitoring { get; set; }

    public string DisplayTitle => IsDirty ? $"{Title}" : Title;
    public bool IsUntitled => string.IsNullOrEmpty(FilePath);
}
