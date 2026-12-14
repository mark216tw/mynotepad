namespace MyNotepad.Models;

public sealed class SessionState
{
    public int ActiveTabIndex { get; set; }
    public int NextUntitledNumber { get; set; } = 1;
    public List<SessionTabRecord> Tabs { get; set; } = [];
    public List<ClosedTabRecord> ClosedTabs { get; set; } = [];
}

public sealed class SessionTabRecord
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = "new 1";
    public string? FilePath { get; set; }
    public bool IsDirty { get; set; }
    public bool IsPinned { get; set; }
    public bool HasBackup { get; set; }
    public string EncodingName { get; set; } = "UTF-8";
    public string EolMode { get; set; } = "CRLF";
    public string LanguageId { get; set; } = "text";
    public int CaretPosition { get; set; }
    public int FirstVisibleLine { get; set; }
    public DateTime? OriginalFileLastWriteUtc { get; set; }
}

public sealed class ClosedTabRecord
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = "new 1";
    public string? FilePath { get; set; }
    public bool WasDirty { get; set; }
    public bool WasPinned { get; set; }
    public bool HasTrashBackup { get; set; }
    public string EncodingName { get; set; } = "UTF-8";
    public string EolMode { get; set; } = "CRLF";
    public string LanguageId { get; set; } = "text";
    public int CaretPosition { get; set; }
    public int FirstVisibleLine { get; set; }
    public DateTime ClosedAtUtc { get; set; } = DateTime.UtcNow;
}
