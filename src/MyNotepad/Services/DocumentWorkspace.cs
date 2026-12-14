using MyNotepad.Models;

namespace MyNotepad.Services;

/// <summary>
/// Manages open tabs, closed-tab history, active selection, pin/reorder rules,
/// session snapshot creation, and LRU editor eviction policy without WinForms UI coupling.
/// </summary>
public sealed class DocumentWorkspace
{
    public const int DefaultMaxMaterializedCleanEditors = 20;

    private readonly List<TabDocument> _tabs = [];
    private readonly List<ClosedTabRecord> _closedTabs = [];
    private readonly LinkedList<string> _mruTabIds = [];
    private readonly Dictionary<string, LinkedListNode<string>> _mruNodes = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<TabDocument> Tabs => _tabs;
    public List<ClosedTabRecord> ClosedTabs => _closedTabs;
    public int ActiveTabIndex { get; set; } = -1;
    public int NextUntitledNumber { get; set; } = 1;

    public TabDocument? ActiveTab =>
        ActiveTabIndex >= 0 && ActiveTabIndex < _tabs.Count ? _tabs[ActiveTabIndex] : null;

    public int LoadFromSession(SessionState session, Func<string, bool> backupExists)
    {
        _tabs.Clear();
        _mruTabIds.Clear();
        _mruNodes.Clear();
        _closedTabs.Clear();

        NextUntitledNumber = Math.Max(1, session.NextUntitledNumber);
        _closedTabs.AddRange(session.ClosedTabs);

        foreach (var rec in session.Tabs)
        {
            var doc = new TabDocument
            {
                Id = string.IsNullOrWhiteSpace(rec.Id) ? Guid.NewGuid().ToString("N") : rec.Id,
                Title = string.IsNullOrWhiteSpace(rec.Title) ? $"new {NextUntitledNumber++}" : rec.Title,
                FilePath = rec.FilePath,
                IsDirty = rec.IsDirty,
                IsPinned = rec.IsPinned,
                HasBackup = rec.HasBackup && backupExists(rec.Id),
                EncodingName = string.IsNullOrWhiteSpace(rec.EncodingName) ? "UTF-8" : rec.EncodingName,
                EolMode = string.IsNullOrWhiteSpace(rec.EolMode) ? "CRLF" : rec.EolMode,
                LanguageId = string.IsNullOrWhiteSpace(rec.LanguageId) || (rec.LanguageId == "text" && !string.IsNullOrEmpty(rec.FilePath))
                    ? LanguageService.DetectFromFilePath(rec.FilePath)
                    : rec.LanguageId,
                CaretPosition = Math.Max(0, rec.CaretPosition),
                FirstVisibleLine = Math.Max(0, rec.FirstVisibleLine),
                OriginalFileLastWriteUtc = rec.OriginalFileLastWriteUtc
            };

            _tabs.Add(doc);
        }

        if (_tabs.Count == 0)
        {
            ActiveTabIndex = -1;
            return -1;
        }

        var targetIdx = Math.Clamp(session.ActiveTabIndex, 0, _tabs.Count - 1);
        return targetIdx;
    }

    public TabDocument CreateUntitled(string? title = null, bool isDirty = false)
    {
        var doc = new TabDocument
        {
            Title = title ?? $"new {NextUntitledNumber++}",
            IsDirty = isDirty,
            EncodingName = "UTF-8",
            EolMode = "CRLF",
            LanguageId = "text"
        };

        _tabs.Add(doc);
        return doc;
    }

    public int AddTab(TabDocument doc)
    {
        _tabs.Add(doc);
        return _tabs.Count - 1;
    }

    public bool TryReplaceSingleEmptyTab(
        TabDocument newDoc,
        Func<TabDocument, bool> isContentEmpty,
        out TabDocument? replacedTab)
    {
        if (_tabs.Count == 1
            && _tabs[0].IsUntitled
            && !_tabs[0].IsDirty
            && isContentEmpty(_tabs[0]))
        {
            replacedTab = _tabs[0];
            RemoveMru(replacedTab.Id);
            _tabs[0] = newDoc;
            ActiveTabIndex = -1;
            return true;
        }

        replacedTab = null;
        return false;
    }

    public int FindByFilePath(string fullPath) =>
        _tabs.FindIndex(t =>
            !string.IsNullOrEmpty(t.FilePath)
            && t.FilePath.Equals(fullPath, StringComparison.OrdinalIgnoreCase));

    public int FindById(string tabId) =>
        _tabs.FindIndex(t => t.Id.Equals(tabId, StringComparison.OrdinalIgnoreCase));

    public bool Reorder(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= _tabs.Count || toIndex < 0 || toIndex >= _tabs.Count)
        {
            return false;
        }

        var active = ActiveTab;
        var item = _tabs[fromIndex];
        _tabs.RemoveAt(fromIndex);
        _tabs.Insert(toIndex, item);

        ActiveTabIndex = active is not null ? _tabs.IndexOf(active) : toIndex;
        return true;
    }

    public bool TogglePin(int index)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            return false;
        }

        var active = ActiveTab;
        var doc = _tabs[index];
        doc.IsPinned = !doc.IsPinned;

        _tabs.RemoveAt(index);
        var pinnedCount = _tabs.Count(t => t.IsPinned);
        _tabs.Insert(pinnedCount, doc);

        ActiveTabIndex = active is not null ? _tabs.IndexOf(active) : pinnedCount;
        return true;
    }

    public int RemoveAt(int index)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            return ActiveTabIndex;
        }

        var removed = _tabs[index];
        RemoveMru(removed.Id);
        _tabs.RemoveAt(index);

        if (_tabs.Count == 0)
        {
            ActiveTabIndex = -1;
            return -1;
        }

        var nextIdx = Math.Clamp(index <= ActiveTabIndex ? ActiveTabIndex - 1 : ActiveTabIndex, 0, _tabs.Count - 1);
        ActiveTabIndex = -1;
        return nextIdx;
    }

    public void TouchTab(TabDocument doc)
    {
        if (_mruNodes.TryGetValue(doc.Id, out var existing))
        {
            _mruTabIds.Remove(existing);
            _mruTabIds.AddFirst(existing);
            return;
        }

        var node = _mruTabIds.AddFirst(doc.Id);
        _mruNodes[doc.Id] = node;
    }

    /// <summary>
    /// Returns least-recently-used clean, named, non-active tabs whose materialized editor
    /// can be safely disposed to cap native HWND and buffer memory usage.
    /// </summary>
    public List<TabDocument> GetEvictableEditorTabs(
        int maxMaterializedCleanEditors = DefaultMaxMaterializedCleanEditors,
        Func<TabDocument, bool>? isMaterialized = null)
    {
        var result = new List<TabDocument>();
        if (maxMaterializedCleanEditors <= 0)
        {
            return result;
        }

        var checkMaterialized = isMaterialized ?? (t => t.Editor is not null);
        var activeId = ActiveTab?.Id;
        var cleanMaterialized = _tabs.Where(t =>
            checkMaterialized(t)
            && !t.IsDirty
            && !t.IsUntitled
            && !string.Equals(t.Id, activeId, StringComparison.OrdinalIgnoreCase)).ToList();

        var excess = cleanMaterialized.Count - maxMaterializedCleanEditors;
        if (excess <= 0)
        {
            return result;
        }

        var byId = cleanMaterialized.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

        // Walk from least-recently-used tail toward head
        for (var node = _mruTabIds.Last; node is not null && result.Count < excess; node = node.Previous)
        {
            if (byId.TryGetValue(node.Value, out var candidate))
            {
                result.Add(candidate);
                byId.Remove(node.Value);
            }
        }

        // Fallback for any materialized tab not yet in MRU
        foreach (var remaining in byId.Values)
        {
            if (result.Count >= excess)
            {
                break;
            }

            result.Add(remaining);
        }

        return result;
    }

    public SessionState BuildSessionSnapshot(Action<TabDocument>? syncCursor = null)
    {
        return new SessionState
        {
            ActiveTabIndex = Math.Max(0, ActiveTabIndex),
            NextUntitledNumber = NextUntitledNumber,
            Tabs = _tabs.Select(t =>
            {
                syncCursor?.Invoke(t);
                return new SessionTabRecord
                {
                    Id = t.Id,
                    Title = t.Title,
                    FilePath = t.FilePath,
                    IsDirty = t.IsDirty,
                    IsPinned = t.IsPinned,
                    HasBackup = t.HasBackup,
                    EncodingName = t.EncodingName,
                    EolMode = t.EolMode,
                    LanguageId = t.LanguageId,
                    CaretPosition = t.CaretPosition,
                    FirstVisibleLine = t.FirstVisibleLine,
                    OriginalFileLastWriteUtc = t.OriginalFileLastWriteUtc
                };
            }).ToList(),
            ClosedTabs = _closedTabs.ToList()
        };
    }

    private void RemoveMru(string tabId)
    {
        if (_mruNodes.Remove(tabId, out var node))
        {
            _mruTabIds.Remove(node);
        }
    }
}
