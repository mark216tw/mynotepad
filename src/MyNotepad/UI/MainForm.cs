using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using MyNotepad.Models;
using MyNotepad.Services;
using ScintillaNET;

namespace MyNotepad.UI;

public sealed class MainForm : Form
{
    private readonly AppPaths _paths;
    private readonly SessionService _sessionService;
    private readonly FileWatcherService _fileWatcher = new();
    private readonly SingleInstanceService _singleInstance;
    private readonly AppSettings _settings;
    private readonly List<TabDocument> _tabs = [];
    private readonly List<ClosedTabRecord> _closedTabs = [];

    private readonly MenuStrip _menuStrip;
    private readonly ToolStrip _toolStrip;
    private readonly CustomTabStrip _tabStrip;
    private readonly Panel _editorContainer;
    private readonly SearchResultsPanel _resultsPanel;
    private readonly StatusStrip _statusStrip;

    private readonly ToolStripStatusLabel _statusPos;
    private readonly ToolStripStatusLabel _statusInfo;
    private readonly ToolStripStatusLabel _statusEol;
    private readonly ToolStripStatusLabel _statusEncoding;
    private readonly ToolStripStatusLabel _statusLanguage;
    private readonly ToolStripStatusLabel _statusZoom;
    private readonly ToolStripStatusLabel _statusMode;

    private readonly System.Windows.Forms.Timer _backupTimer;
    private readonly System.Windows.Forms.Timer _zoomSaveTimer;
    private DateTime _firstUnflushedEditUtc = DateTime.MaxValue;
    private int _activeTabIndex = -1;
    private int _nextUntitledNumber = 1;
    private bool _suppressEditorEvents;
    private bool _suppressZoomSync;
    private ThemePalette _palette;
    private FindReplaceDialog? _findDialog;

    private ToolStripMenuItem _wordWrapMenuItem = null!;
    private ToolStripMenuItem _lineNumbersMenuItem = null!;
    private ToolStripMenuItem _whitespaceMenuItem = null!;
    private ToolStripMenuItem _eolVisibleMenuItem = null!;
    private ToolStripMenuItem _toolbarMenuItem = null!;
    private ToolStripMenuItem _systemModeItem = null!;
    private ToolStripMenuItem _lightModeItem = null!;
    private ToolStripMenuItem _darkModeItem = null!;
    private readonly Dictionary<string, ToolStripMenuItem> _themeColorItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ToolStripMenuItem> _languageMenuItems = new(StringComparer.OrdinalIgnoreCase);

    private ToolStripButton _tbNew = null!;
    private ToolStripButton _tbOpen = null!;
    private ToolStripButton _tbSave = null!;
    private ToolStripButton _tbSaveAll = null!;
    private ToolStripButton _tbUndo = null!;
    private ToolStripButton _tbRedo = null!;
    private ToolStripButton _tbFind = null!;
    private ToolStripButton _tbReplace = null!;
    private ToolStripButton _tbWordWrap = null!;
    private ToolStripButton _tbDisplayMode = null!;

    public MainForm(
        AppPaths paths,
        SessionService sessionService,
        SingleInstanceService singleInstance,
        LaunchRequest? initialLaunch)
    {
        _paths = paths;
        _sessionService = sessionService;
        _singleInstance = singleInstance;
        _settings = _sessionService.LoadSettings();
        _palette = ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor);

        Text = "mynotepad";
        MinimumSize = new Size(560, 380);
        KeyPreview = true;
        AllowDrop = true;
        Font = new Font("Segoe UI", 9f);

        LoadAppIcon();
        RestoreWindowBounds();

        _menuStrip = BuildMenuStrip();
        _toolStrip = BuildToolStrip();
        _toolStrip.Visible = _settings.ShowToolbar;

        _tabStrip = new CustomTabStrip();
        _tabStrip.TabSelected += idx => SwitchToTab(idx);
        _tabStrip.TabCloseRequested += idx => CloseTabWithPromptIfDirty(idx);
        _tabStrip.NewTabRequested += () => CreateNewTab();
        _tabStrip.TabReordered += ReorderTab;
        _tabStrip.TabContextMenuRequested += ShowTabContextMenu;

        _editorContainer = new Panel
        {
            Dock = DockStyle.Fill,
            AllowDrop = true
        };

        _resultsPanel = new SearchResultsPanel();
        _resultsPanel.MatchActivated += JumpToSearchMatch;
        _resultsPanel.CloseRequested += () => _resultsPanel.Visible = false;

        _statusStrip = new StatusStrip { SizingGrip = true };
        _statusPos = new ToolStripStatusLabel("Ln 1, Col 1") { AutoSize = false, Width = 160, TextAlign = ContentAlignment.MiddleLeft };
        _statusInfo = new ToolStripStatusLabel("0 chars | 1 lines") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusMode = new ToolStripStatusLabel(_paths.IsPortable ? "Portable" : string.Empty) { AutoSize = true };
        _statusEol = new ToolStripStatusLabel("CRLF") { AutoSize = false, Width = 64, IsLink = false };
        _statusEncoding = new ToolStripStatusLabel("UTF-8") { AutoSize = false, Width = 96 };
        _statusLanguage = new ToolStripStatusLabel("Plain Text") { AutoSize = false, Width = 110 };
        _statusZoom = new ToolStripStatusLabel("100%") { AutoSize = false, Width = 54 };

        _statusEol.Click += (_, _) => ShowEolQuickMenu();
        _statusEncoding.Click += (_, _) => ShowEncodingQuickMenu();
        _statusLanguage.Click += (_, _) => ShowLanguageQuickMenu();

        _statusStrip.Items.AddRange([
            _statusPos,
            new ToolStripSeparator(),
            _statusInfo,
            _statusMode,
            new ToolStripSeparator(),
            _statusEol,
            new ToolStripSeparator(),
            _statusEncoding,
            new ToolStripSeparator(),
            _statusLanguage,
            new ToolStripSeparator(),
            _statusZoom
        ]);

        // Dock order matters in WinForms: Fill first, then Bottom/Top in reverse visual order
        Controls.Add(_editorContainer);
        Controls.Add(_resultsPanel);
        Controls.Add(_tabStrip);
        Controls.Add(_toolStrip);
        Controls.Add(_menuStrip);
        Controls.Add(_statusStrip);
        MainMenuStrip = _menuStrip;

        _backupTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _backupTimer.Tick += (_, _) => FlushPendingBackups();

        _zoomSaveTimer = new System.Windows.Forms.Timer { Interval = 400 };
        _zoomSaveTimer.Tick += (_, _) =>
        {
            _zoomSaveTimer.Stop();
            _sessionService.SaveSettings(_settings);
        };

        DragEnter += OnFormDragEnter;
        DragDrop += OnFormDragDrop;
        Activated += (_, _) => CheckActiveFileExternalChanges();
        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, _palette.IsDark);
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;

        _singleInstance.LaunchRequestReceived += req =>
        {
            if (IsDisposed)
            {
                return;
            }

            try
            {
                BeginInvoke(() => HandleExternalLaunchRequest(req));
            }
            catch
            {
                // Ignore if window handle is closing
            }
        };

        ApplyTheme(_palette);
        RestorePreviousSession();

        if (initialLaunch is not null && initialLaunch.FilePaths.Count > 0)
        {
            HandleExternalLaunchRequest(initialLaunch, activateWindow: false);
        }

        if (_tabs.Count == 0)
        {
            CreateNewTab();
        }
    }

    private TabDocument? ActiveTab =>
        _activeTabIndex >= 0 && _activeTabIndex < _tabs.Count ? _tabs[_activeTabIndex] : null;

    #region Session & Auto-Backup Lifecycle

    private void RestorePreviousSession()
    {
        var session = _sessionService.LoadSession();
        _nextUntitledNumber = Math.Max(1, session.NextUntitledNumber);
        _closedTabs.Clear();
        _closedTabs.AddRange(session.ClosedTabs);

        foreach (var rec in session.Tabs)
        {
            var doc = new TabDocument
            {
                Id = string.IsNullOrWhiteSpace(rec.Id) ? Guid.NewGuid().ToString("N") : rec.Id,
                Title = string.IsNullOrWhiteSpace(rec.Title) ? $"new {_nextUntitledNumber++}" : rec.Title,
                FilePath = rec.FilePath,
                IsDirty = rec.IsDirty,
                HasBackup = rec.HasBackup && _sessionService.BackupExists(rec.Id),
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

        if (_tabs.Count > 0)
        {
            var targetIdx = Math.Clamp(session.ActiveTabIndex, 0, _tabs.Count - 1);
            _tabStrip.SetTabs(_tabs, targetIdx);
            SwitchToTab(targetIdx);
        }
    }

    private void ScheduleDebouncedBackup(TabDocument doc)
    {
        doc.NeedsBackupFlush = true;
        var now = DateTime.UtcNow;

        if (_firstUnflushedEditUtc == DateTime.MaxValue)
        {
            _firstUnflushedEditUtc = now;
        }
        else if ((now - _firstUnflushedEditUtc).TotalSeconds >= 10)
        {
            // Force periodic backup during continuous typing
            FlushPendingBackups();
            return;
        }

        _backupTimer.Stop();
        _backupTimer.Start();
    }

    private void FlushPendingBackups()
    {
        _backupTimer.Stop();
        _firstUnflushedEditUtc = DateTime.MaxValue;

        var anyFlushed = false;
        foreach (var tab in _tabs)
        {
            if (!tab.NeedsBackupFlush || tab.Editor is null)
            {
                continue;
            }

            if (tab.IsUntitled || tab.IsDirty)
            {
                _sessionService.SaveBackup(tab.Id, tab.Editor.Text);
                tab.HasBackup = true;
            }
            else
            {
                _sessionService.DeleteBackup(tab.Id);
                tab.HasBackup = false;
            }

            tab.NeedsBackupFlush = false;
            anyFlushed = true;
        }

        if (anyFlushed)
        {
            PersistSessionMetadata();
        }
    }

    private void PersistSessionMetadata()
    {
        var state = new SessionState
        {
            ActiveTabIndex = Math.Max(0, _activeTabIndex),
            NextUntitledNumber = _nextUntitledNumber,
            Tabs = _tabs.Select(t =>
            {
                SyncTabCursorState(t);
                return new SessionTabRecord
                {
                    Id = t.Id,
                    Title = t.Title,
                    FilePath = t.FilePath,
                    IsDirty = t.IsDirty,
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

        _sessionService.SaveSession(state);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Core requirement: closing the app NEVER prompts to save.
        // Flush all unsaved buffers to backup storage and persist session immediately.
        _backupTimer.Stop();
        _zoomSaveTimer.Stop();

        foreach (var tab in _tabs)
        {
            SyncTabCursorState(tab);
            if (tab.Editor is not null && (tab.IsUntitled || tab.IsDirty))
            {
                _sessionService.SaveBackup(tab.Id, tab.Editor.Text);
                tab.HasBackup = true;
                tab.NeedsBackupFlush = false;
            }
        }

        PersistSessionMetadata();
        SaveWindowBounds();
        _sessionService.SaveSettings(_settings);
        _sessionService.CleanupOrphanedFiles(_tabs.Select(t => t.Id), _closedTabs.Select(c => c.Id));

        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        base.OnFormClosed(e);
    }

    private void OnSystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General || !_settings.DisplayMode.Equals("System", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(() => ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor)));
        }
        catch
        {
            // Ignore if window is closing
        }
    }

    #endregion

    #region Tab Management & Lazy Editor Materialization

    private TabDocument CreateNewTab(string? initialContent = null, string? title = null)
    {
        var doc = new TabDocument
        {
            Title = title ?? $"new {_nextUntitledNumber++}",
            IsDirty = !string.IsNullOrEmpty(initialContent),
            EncodingName = "UTF-8",
            EolMode = "CRLF",
            LanguageId = "text"
        };

        _tabs.Add(doc);
        var idx = _tabs.Count - 1;
        _tabStrip.SetTabs(_tabs, idx);
        SwitchToTab(idx, initialContent ?? string.Empty);

        if (!string.IsNullOrEmpty(initialContent))
        {
            ScheduleDebouncedBackup(doc);
        }

        PersistSessionMetadata();
        return doc;
    }

    private void SwitchToTab(int index, string? overrideInitialContent = null)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            return;
        }

        if (ActiveTab is not null)
        {
            SyncTabCursorState(ActiveTab);
            if (ActiveTab.Editor is not null)
            {
                ActiveTab.Editor.Visible = false;
            }
        }

        _activeTabIndex = index;
        var doc = _tabs[index];
        var editor = EnsureEditorMaterialized(doc, overrideInitialContent);

        editor.Visible = true;
        editor.BringToFront();
        editor.Focus();

        _tabStrip.SelectedIndex = index;
        UpdateWindowTitle();
        UpdateStatusBar();
    }

    private Scintilla EnsureEditorMaterialized(TabDocument doc, string? overrideInitialContent = null)
    {
        if (doc.Editor is not null)
        {
            return doc.Editor;
        }

        var content = LoadDocumentContent(doc, overrideInitialContent);
        var editor = ScintillaEditorFactory.Create(_settings, _palette, doc);

        _suppressEditorEvents = true;
        try
        {
            editor.Text = content;
            editor.EmptyUndoBuffer();

            var clampedPos = Math.Clamp(doc.CaretPosition, 0, editor.TextLength);
            editor.GotoPosition(clampedPos);
            if (doc.FirstVisibleLine > 0 && doc.FirstVisibleLine < editor.Lines.Count)
            {
                editor.FirstVisibleLine = doc.FirstVisibleLine;
            }

            ScintillaEditorFactory.UpdateLineNumberMarginWidth(editor, _settings.ShowLineNumbers);
        }
        finally
        {
            _suppressEditorEvents = false;
        }

        WireEditorEvents(editor, doc);
        doc.Editor = editor;
        editor.Visible = false;
        _editorContainer.Controls.Add(editor);

        return editor;
    }

    private string LoadDocumentContent(TabDocument doc, string? overrideInitialContent)
    {
        if (overrideInitialContent is not null)
        {
            return overrideInitialContent;
        }

        // Priority 1: Unsaved backup exists (for untitled tabs or dirty named files)
        if (doc.HasBackup && (doc.IsUntitled || doc.IsDirty))
        {
            var backup = _sessionService.ReadBackup(doc.Id);
            if (backup is not null)
            {
                CheckLargeFileThreshold(doc, backup.Length);
                return backup;
            }
        }

        // Priority 2: Read from disk if named file exists
        if (!string.IsNullOrEmpty(doc.FilePath))
        {
            if (File.Exists(doc.FilePath))
            {
                var info = new FileInfo(doc.FilePath);
                CheckLargeFileThreshold(doc, info.Length);

                var decoded = EncodingService.ReadFile(doc.FilePath);
                doc.EncodingName = decoded.EncodingName;
                doc.EolMode = decoded.EolMode;
                doc.OriginalFileLastWriteUtc = info.LastWriteTimeUtc;
                doc.IsMissingOnDisk = false;
                return decoded.Content;
            }

            // File was deleted externally while app was closed
            doc.IsMissingOnDisk = true;
            doc.IsDirty = true;
            var fallbackBackup = _sessionService.ReadBackup(doc.Id);
            return fallbackBackup ?? string.Empty;
        }

        return string.Empty;
    }

    private void CheckLargeFileThreshold(TabDocument doc, long byteSize)
    {
        var thresholdBytes = (long)_settings.LargeFileThresholdMb * 1024 * 1024;
        doc.IsLargeFileMode = byteSize >= thresholdBytes;
    }

    private void WireEditorEvents(Scintilla editor, TabDocument doc)
    {
        editor.AllowDrop = true;
        editor.DragEnter += OnFormDragEnter;
        editor.DragDrop += OnFormDragDrop;

        editor.TextChanged += (_, _) =>
        {
            if (_suppressEditorEvents)
            {
                return;
            }

            var wasDirty = doc.IsDirty;
            doc.IsDirty = true;
            if (!wasDirty)
            {
                _tabStrip.RefreshTabs();
                UpdateWindowTitle();
            }

            ScintillaEditorFactory.UpdateLineNumberMarginWidth(editor, _settings.ShowLineNumbers);
            ScheduleDebouncedBackup(doc);
            UpdateStatusBar();
        };

        editor.UpdateUI += (_, e) =>
        {
            if (_suppressEditorEvents || doc != ActiveTab)
            {
                return;
            }

            if ((e.Change & (UpdateChange.Selection | UpdateChange.Content)) != 0)
            {
                if (!doc.IsLargeFileMode)
                {
                    ScintillaEditorFactory.HighlightBraceMatch(editor);
                }

                UpdateStatusBar();
            }
        };

        editor.ZoomChanged += (_, _) =>
        {
            if (_suppressEditorEvents || _suppressZoomSync)
            {
                return;
            }

            var zoom = Math.Clamp(editor.Zoom, -10, 20);
            _settings.EditorZoom = zoom;

            _suppressZoomSync = true;
            try
            {
                foreach (var tab in _tabs)
                {
                    if (tab.Editor is null)
                    {
                        continue;
                    }

                    if (tab.Editor != editor && tab.Editor.Zoom != zoom)
                    {
                        tab.Editor.Zoom = zoom;
                    }

                    ScintillaEditorFactory.UpdateLineNumberMarginWidth(tab.Editor, _settings.ShowLineNumbers);
                }
            }
            finally
            {
                _suppressZoomSync = false;
            }

            _zoomSaveTimer.Stop();
            _zoomSaveTimer.Start();

            if (doc == ActiveTab)
            {
                UpdateStatusBar();
            }
        };

        editor.MarginClick += (_, e) =>
        {
            if (e.Margin == ScintillaEditorFactory.BookmarkMargin)
            {
                var line = editor.LineFromPosition(e.Position);
                ScintillaEditorFactory.ToggleBookmark(editor, line);
            }
        };

        editor.CharAdded += (_, e) =>
        {
            if (_suppressEditorEvents || e.Char != '\n')
            {
                return;
            }

            // Auto-indent matching previous line's leading whitespace
            var curLine = editor.CurrentLine;
            if (curLine <= 0)
            {
                return;
            }

            var prevText = editor.Lines[curLine - 1].Text;
            var indentLen = 0;
            while (indentLen < prevText.Length && (prevText[indentLen] == ' ' || prevText[indentLen] == '\t'))
            {
                indentLen++;
            }

            if (indentLen > 0)
            {
                editor.InsertText(editor.CurrentPosition, prevText[..indentLen]);
                editor.GotoPosition(editor.CurrentPosition + indentLen);
            }
        };
    }

    private void CloseTabWithPromptIfDirty(int index)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            return;
        }

        var doc = _tabs[index];
        var contentSnapshot = GetTabText(doc);

        // Prompt ONLY when manually closing a single dirty tab (not when exiting the app)
        if (doc.IsDirty && !(doc.IsUntitled && string.IsNullOrEmpty(contentSnapshot)))
        {
            SwitchToTab(index);
            var result = MessageBox.Show(
                this,
                $"頁簽「{doc.Title}」尚未儲存，是否要儲存變更？",
                "mynotepad",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1);

            if (result == DialogResult.Cancel)
            {
                return;
            }

            if (result == DialogResult.Yes)
            {
                if (!SaveTab(doc))
                {
                    return;
                }
            }
        }

        SyncTabCursorState(doc);
        _sessionService.RecordClosedTab(doc, contentSnapshot, _closedTabs);

        if (doc.Editor is not null)
        {
            _editorContainer.Controls.Remove(doc.Editor);
            doc.Editor.Dispose();
            doc.Editor = null;
        }

        _tabs.RemoveAt(index);

        if (_tabs.Count == 0)
        {
            _activeTabIndex = -1;
            CreateNewTab();
        }
        else
        {
            var nextIdx = Math.Clamp(index <= _activeTabIndex ? _activeTabIndex - 1 : _activeTabIndex, 0, _tabs.Count - 1);
            _activeTabIndex = -1;
            _tabStrip.SetTabs(_tabs, nextIdx);
            SwitchToTab(nextIdx);
        }

        PersistSessionMetadata();
    }

    private void ReopenLastClosedTab()
    {
        var (record, content) = _sessionService.PopClosedTab(_closedTabs);
        if (record is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(record.FilePath) && !record.HasTrashBackup && File.Exists(record.FilePath))
        {
            OpenFileInTab(record.FilePath);
            if (ActiveTab?.Editor is not null)
            {
                ActiveTab.Editor.GotoPosition(Math.Clamp(record.CaretPosition, 0, ActiveTab.Editor.TextLength));
            }

            return;
        }

        var doc = new TabDocument
        {
            Title = record.Title,
            FilePath = record.FilePath,
            IsDirty = record.WasDirty || string.IsNullOrEmpty(record.FilePath),
            EncodingName = record.EncodingName,
            EolMode = record.EolMode,
            LanguageId = record.LanguageId,
            CaretPosition = record.CaretPosition,
            FirstVisibleLine = record.FirstVisibleLine
        };

        _tabs.Add(doc);
        var idx = _tabs.Count - 1;
        _tabStrip.SetTabs(_tabs, idx);
        SwitchToTab(idx, content ?? string.Empty);

        if (doc.IsUntitled || doc.IsDirty)
        {
            ScheduleDebouncedBackup(doc);
        }

        PersistSessionMetadata();
    }

    private void ReorderTab(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= _tabs.Count || toIndex < 0 || toIndex >= _tabs.Count)
        {
            return;
        }

        var active = ActiveTab;
        var item = _tabs[fromIndex];
        _tabs.RemoveAt(fromIndex);
        _tabs.Insert(toIndex, item);

        _activeTabIndex = active is not null ? _tabs.IndexOf(active) : toIndex;
        _tabStrip.SetTabs(_tabs, _activeTabIndex);
        PersistSessionMetadata();
    }

    private void ShowTabContextMenu(int index, Point location)
    {
        if (index < 0 || index >= _tabs.Count)
        {
            return;
        }

        var doc = _tabs[index];
        var menu = new ContextMenuStrip { Renderer = ThemeService.CreateToolStripRenderer(_palette) };

        menu.Items.Add("關閉頁簽 (Ctrl+W)", null, (_, _) => CloseTabWithPromptIfDirty(index));
        menu.Items.Add("關閉其他頁簽", null, (_, _) => CloseOtherTabs(index));
        menu.Items.Add("關閉右側全部頁簽", null, (_, _) => CloseTabsToRight(index));
        menu.Items.Add(new ToolStripSeparator());

        var copyPathItem = new ToolStripMenuItem("複製完整路徑", null, (_, _) =>
        {
            if (!string.IsNullOrEmpty(doc.FilePath))
            {
                Clipboard.SetText(doc.FilePath);
            }
        })
        {
            Enabled = !string.IsNullOrEmpty(doc.FilePath)
        };

        var openFolderItem = new ToolStripMenuItem("在檔案總管中開啟資料夾", null, (_, _) =>
        {
            if (!string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath))
            {
                Process.Start("explorer.exe", $"/select,\"{doc.FilePath}\"");
            }
        })
        {
            Enabled = !string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath)
        };

        menu.Items.Add(copyPathItem);
        menu.Items.Add(openFolderItem);
        menu.Show(_tabStrip, location);
    }

    private void CloseOtherTabs(int keepIndex)
    {
        if (keepIndex < 0 || keepIndex >= _tabs.Count)
        {
            return;
        }

        var keepDoc = _tabs[keepIndex];
        for (var i = _tabs.Count - 1; i >= 0; i--)
        {
            if (_tabs[i] != keepDoc)
            {
                CloseTabWithPromptIfDirty(i);
            }
        }
    }

    private void CloseTabsToRight(int pivotIndex)
    {
        for (var i = _tabs.Count - 1; i > pivotIndex; i--)
        {
            CloseTabWithPromptIfDirty(i);
        }
    }

    #endregion

    #region File Open / Save / Reload / Single-Instance

    private void OpenFilesDialog()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "開啟檔案",
            Multiselect = true,
            Filter = "所有檔案 (*.*)|*.*|文字檔 (*.txt;*.log;*.md)|*.txt;*.log;*.md|程式碼 (*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml)|*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml"
        };

        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            foreach (var file in ofd.FileNames)
            {
                OpenFileInTab(file);
            }
        }
    }

    private void OpenFileInTab(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        var fullPath = Path.GetFullPath(filePath);

        // Focus existing tab if already open
        var existingIdx = _tabs.FindIndex(t =>
            !string.IsNullOrEmpty(t.FilePath)
            && t.FilePath.Equals(fullPath, StringComparison.OrdinalIgnoreCase));

        if (existingIdx >= 0)
        {
            SwitchToTab(existingIdx);
            return;
        }

        if (!File.Exists(fullPath))
        {
            var createResult = MessageBox.Show(
                this,
                $"檔案不存在：\n{fullPath}\n\n要建立新檔案嗎？",
                "mynotepad",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (createResult != DialogResult.Yes)
            {
                return;
            }

            var newDoc = new TabDocument
            {
                Title = Path.GetFileName(fullPath),
                FilePath = fullPath,
                IsDirty = true,
                LanguageId = LanguageService.DetectFromFilePath(fullPath)
            };
            AddOrReuseInitialEmptyTab(newDoc, string.Empty);
            ScheduleDebouncedBackup(newDoc);
            return;
        }

        var info = new FileInfo(fullPath);
        var doc = new TabDocument
        {
            Title = info.Name,
            FilePath = fullPath,
            IsDirty = false,
            LanguageId = LanguageService.DetectFromFilePath(fullPath),
            OriginalFileLastWriteUtc = info.LastWriteTimeUtc
        };

        AddOrReuseInitialEmptyTab(doc, overrideContent: null);
        PersistSessionMetadata();
    }

    private void AddOrReuseInitialEmptyTab(TabDocument newDoc, string? overrideContent)
    {
        // If there is only 1 pristine empty untitled tab, replace it cleanly
        if (_tabs.Count == 1 && _tabs[0].IsUntitled && !_tabs[0].IsDirty && string.IsNullOrEmpty(GetTabText(_tabs[0])))
        {
            var old = _tabs[0];
            _sessionService.DeleteBackup(old.Id);
            if (old.Editor is not null)
            {
                _editorContainer.Controls.Remove(old.Editor);
                old.Editor.Dispose();
            }

            _tabs[0] = newDoc;
            _activeTabIndex = -1;
            _tabStrip.SetTabs(_tabs, 0);
            SwitchToTab(0, overrideContent);
            return;
        }

        _tabs.Add(newDoc);
        var idx = _tabs.Count - 1;
        _tabStrip.SetTabs(_tabs, idx);
        SwitchToTab(idx, overrideContent);
    }

    private bool SaveTab(TabDocument? doc, bool forceSaveAs = false)
    {
        if (doc is null)
        {
            return false;
        }

        var targetPath = doc.FilePath;
        if (forceSaveAs || string.IsNullOrEmpty(targetPath))
        {
            using var sfd = new SaveFileDialog
            {
                Title = "儲存檔案",
                FileName = doc.Title,
                Filter = "所有檔案 (*.*)|*.*|文字檔 (*.txt)|*.txt|JSON (*.json)|*.json|Markdown (*.md)|*.md"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return false;
            }

            targetPath = sfd.FileName;
        }

        try
        {
            var previousPath = doc.FilePath;
            var content = GetTabText(doc);
            EncodingService.WriteFile(targetPath, content, doc.EncodingName);

            doc.FilePath = targetPath;
            doc.Title = Path.GetFileName(targetPath);
            doc.IsDirty = false;
            doc.IsMissingOnDisk = false;
            doc.HasBackup = false;
            doc.NeedsBackupFlush = false;
            _fileWatcher.MarkSynced(doc);
            _sessionService.DeleteBackup(doc.Id);

            // Auto-detect syntax from extension when path/extension changes or was Plain Text
            var pathChanged = !string.Equals(previousPath, targetPath, StringComparison.OrdinalIgnoreCase);
            if (pathChanged || doc.LanguageId == "text")
            {
                var detected = LanguageService.DetectFromFilePath(targetPath);
                if (!string.Equals(detected, doc.LanguageId, StringComparison.OrdinalIgnoreCase))
                {
                    doc.LanguageId = detected;
                    if (doc.Editor is not null)
                    {
                        ScintillaEditorFactory.ApplySettings(doc.Editor, _settings, _palette, doc);
                    }
                }
            }

            _tabStrip.RefreshTabs();
            UpdateWindowTitle();
            UpdateStatusBar();
            PersistSessionMetadata();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"儲存失敗：{ex.Message}", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void SaveAllTabs()
    {
        foreach (var tab in _tabs.ToList())
        {
            if (tab.IsDirty)
            {
                SaveTab(tab);
            }
        }
    }

    private void ReloadActiveTabFromDisk()
    {
        var doc = ActiveTab;
        if (doc is null || string.IsNullOrEmpty(doc.FilePath) || !File.Exists(doc.FilePath))
        {
            return;
        }

        if (doc.IsDirty)
        {
            var res = MessageBox.Show(
                this,
                $"「{doc.Title}」有未儲存的修改，重新載入將會遺失目前變更，確定要繼續？",
                "重新載入",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res != DialogResult.Yes)
            {
                return;
            }
        }

        var decoded = EncodingService.ReadFile(doc.FilePath);
        doc.EncodingName = decoded.EncodingName;
        doc.EolMode = decoded.EolMode;
        doc.IsDirty = false;
        doc.HasBackup = false;
        doc.NeedsBackupFlush = false;
        _fileWatcher.MarkSynced(doc);
        _sessionService.DeleteBackup(doc.Id);

        if (doc.Editor is not null)
        {
            _suppressEditorEvents = true;
            try
            {
                var pos = doc.Editor.CurrentPosition;
                doc.Editor.Text = decoded.Content;
                doc.Editor.EmptyUndoBuffer();
                doc.Editor.GotoPosition(Math.Clamp(pos, 0, doc.Editor.TextLength));
            }
            finally
            {
                _suppressEditorEvents = false;
            }
        }

        _tabStrip.RefreshTabs();
        UpdateWindowTitle();
        UpdateStatusBar();
    }

    private void CheckActiveFileExternalChanges()
    {
        var doc = ActiveTab;
        if (doc is null || !_fileWatcher.HasExternalModification(doc))
        {
            return;
        }

        if (doc.IsMissingOnDisk)
        {
            doc.IsDirty = true;
            _tabStrip.RefreshTabs();
            MessageBox.Show(
                this,
                $"檔案已被外部刪除或移動：\n{doc.FilePath}\n\n內容已保留在編輯器中。",
                "檔案狀態通知",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var res = MessageBox.Show(
            this,
            $"檔案已在外部被修改：\n{doc.FilePath}\n\n要重新載入最新內容嗎？",
            "外部變更偵測",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (res == DialogResult.Yes)
        {
            var wasDirty = doc.IsDirty;
            doc.IsDirty = false;
            ReloadActiveTabFromDisk();
            if (wasDirty)
            {
                PersistSessionMetadata();
            }
        }
        else
        {
            _fileWatcher.MarkSynced(doc);
        }
    }

    private void HandleExternalLaunchRequest(LaunchRequest req, bool activateWindow = true)
    {
        foreach (var path in req.FilePaths)
        {
            OpenFileInTab(path);
        }

        if (req.GoToLine is int line && ActiveTab?.Editor is not null)
        {
            var zeroBased = Math.Clamp(line - 1, 0, Math.Max(0, ActiveTab.Editor.Lines.Count - 1));
            ActiveTab.Editor.Lines[zeroBased].Goto();
            ActiveTab.Editor.ScrollCaret();
        }

        if (activateWindow)
        {
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }

            Activate();
            BringToFront();
        }
    }

    private void OnFormDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    private void OnFormDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var f in files)
            {
                if (File.Exists(f))
                {
                    OpenFileInTab(f);
                }
            }
        }
    }

    #endregion

    #region Find / Replace / GoTo / Edit Helpers

    private void ShowFindDialog(bool focusReplace)
    {
        if (_findDialog is null || _findDialog.IsDisposed)
        {
            _findDialog = new FindReplaceDialog(_palette);
            _findDialog.FindNextRequested += FindNext;
            _findDialog.FindPreviousRequested += FindPrevious;
            _findDialog.ReplaceRequested += ReplaceCurrent;
            _findDialog.ReplaceAllRequested += ReplaceAll;
            _findDialog.FindAllRequested += FindAll;
            _findDialog.MarkAllRequested += MarkAll;
            _findDialog.ClearMarksRequested += ClearMarks;
            _findDialog.Location = new Point(Left + Math.Max(20, Width - _findDialog.Width - 40), Top + 90);
        }

        var selected = ActiveTab?.Editor?.SelectedText;
        if (!_findDialog.Visible)
        {
            _findDialog.Show(this);
        }
        else
        {
            _findDialog.BringToFront();
        }

        _findDialog.FocusFind(selected, focusReplace);
    }

    private void FindNext(SearchOptions options)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        try
        {
            var text = editor.Text;
            var charStart = BytePosToCharIndex(text, Math.Max(editor.SelectionStart, editor.SelectionEnd));
            var found = SearchEngine.FindNext(text, charStart, options);

            if (found is null)
            {
                _findDialog?.SetStatus("找不到符合項目。");
                return;
            }

            SelectCharRange(editor, text, found.Value.Index, found.Value.Length);
            _findDialog?.SetStatus("已找到符合項目。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void FindPrevious(SearchOptions options)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        try
        {
            var text = editor.Text;
            var charStart = BytePosToCharIndex(text, Math.Min(editor.SelectionStart, editor.SelectionEnd));
            var found = SearchEngine.FindPrevious(text, charStart, options);

            if (found is null)
            {
                _findDialog?.SetStatus("找不到符合項目。");
                return;
            }

            SelectCharRange(editor, text, found.Value.Index, found.Value.Length);
            _findDialog?.SetStatus("已找到上一個符合項目。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void ReplaceCurrent(SearchOptions options, string replacement)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        try
        {
            var selected = editor.SelectedText;
            if (!string.IsNullOrEmpty(selected))
            {
                var (replaced, count) = SearchEngine.ReplaceAll(selected, replacement, options);
                if (count == 1 && replaced != selected)
                {
                    editor.ReplaceSelection(replaced);
                    FindNext(options);
                    return;
                }
            }

            FindNext(options);
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void ReplaceAll(SearchOptions options, string replacement, bool allOpenTabs)
    {
        if (string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        try
        {
            var targets = allOpenTabs ? _tabs : (ActiveTab is not null ? [ActiveTab] : new List<TabDocument>());
            var totalCount = 0;
            var touchedTabs = 0;

            foreach (var tab in targets)
            {
                var text = GetTabText(tab);
                var (updated, count) = SearchEngine.ReplaceAll(text, replacement, options);
                if (count > 0)
                {
                    totalCount += count;
                    touchedTabs++;
                    var editor = EnsureEditorMaterialized(tab, text);
                    editor.BeginUndoAction();
                    editor.Text = updated;
                    editor.EndUndoAction();
                }
            }

            _findDialog?.SetStatus($"已取代 {totalCount} 筆（涵蓋 {touchedTabs} 個頁簽）。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void FindAll(SearchOptions options, bool allOpenTabs)
    {
        if (string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        try
        {
            var targets = allOpenTabs ? _tabs : (ActiveTab is not null ? [ActiveTab] : new List<TabDocument>());
            var allMatches = new List<SearchMatch>();

            foreach (var tab in targets)
            {
                var text = GetTabText(tab);
                var matches = SearchEngine.FindAll(tab.Id, tab.Title, text, options);
                allMatches.AddRange(matches);
            }

            _resultsPanel.ShowResults(options.Pattern, allMatches);
            _findDialog?.SetStatus($"共找到 {allMatches.Count} 筆結果。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void MarkAll(SearchOptions options)
    {
        var doc = ActiveTab;
        var editor = doc?.Editor;
        if (doc is null || editor is null || string.IsNullOrEmpty(options.Pattern))
        {
            return;
        }

        try
        {
            ClearMarks();
            var text = editor.Text;
            var matches = SearchEngine.FindAll(doc.Id, doc.Title, text, options);

            editor.IndicatorCurrent = ScintillaEditorFactory.MarkIndicatorIndex;
            foreach (var m in matches)
            {
                var byteStart = CharIndexToBytePos(text, m.CharIndex);
                var byteEnd = CharIndexToBytePos(text, m.CharIndex + m.Length);
                editor.IndicatorFillRange(byteStart, byteEnd - byteStart);
            }

            _findDialog?.SetStatus($"已標記 {matches.Count} 筆符合項目。");
        }
        catch (RegexParseException ex)
        {
            _findDialog?.SetStatus($"Regex 語法錯誤：{ex.Message}");
        }
    }

    private void ClearMarks()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        editor.IndicatorCurrent = ScintillaEditorFactory.MarkIndicatorIndex;
        editor.IndicatorClearRange(0, editor.TextLength);
        _findDialog?.SetStatus("已清除標記。");
    }

    private void JumpToSearchMatch(SearchMatch match)
    {
        var idx = _tabs.FindIndex(t => t.Id == match.TabId);
        if (idx < 0)
        {
            return;
        }

        SwitchToTab(idx);
        var editor = _tabs[idx].Editor;
        if (editor is null)
        {
            return;
        }

        SelectCharRange(editor, editor.Text, match.CharIndex, match.Length);
        editor.Focus();
    }

    private void ShowGoToLineDialog()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        using var dlg = new GoToLineDialog(editor.CurrentLine + 1, editor.Lines.Count, _palette);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            var zeroLine = Math.Clamp(dlg.TargetLine - 1, 0, Math.Max(0, editor.Lines.Count - 1));
            editor.Lines[zeroLine].Goto();
            editor.ScrollCaret();
            editor.Focus();
        }
    }

    private void DuplicateCurrentLine()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        editor.ExecuteCmd(Command.LineDuplicate);
    }

    private void DeleteCurrentLine()
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        editor.ExecuteCmd(Command.LineDelete);
    }

    private void MoveCurrentLine(bool up)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null)
        {
            return;
        }

        var lineIdx = editor.CurrentLine;
        if (up && lineIdx <= 0)
        {
            return;
        }

        if (!up && lineIdx >= editor.Lines.Count - 1)
        {
            return;
        }

        var swapIdx = up ? lineIdx - 1 : lineIdx + 1;
        var eol = ActiveTab?.EolMode switch { "LF" => "\n", "CR" => "\r", _ => "\r\n" };
        var lineA = editor.Lines[lineIdx].Text.TrimEnd('\r', '\n');
        var lineB = editor.Lines[swapIdx].Text.TrimEnd('\r', '\n');

        var topIdx = Math.Min(lineIdx, swapIdx);
        var bottomIdx = Math.Max(lineIdx, swapIdx);
        var start = editor.Lines[topIdx].Position;
        var end = editor.Lines[bottomIdx].EndPosition;
        var hasTrailingEol = editor.Lines[bottomIdx].Text.EndsWith('\n') || editor.Lines[bottomIdx].Text.EndsWith('\r');

        var replacement = up
            ? $"{lineA}{eol}{lineB}{(hasTrailingEol ? eol : string.Empty)}"
            : $"{lineB}{eol}{lineA}{(hasTrailingEol ? eol : string.Empty)}";

        editor.BeginUndoAction();
        editor.TargetStart = start;
        editor.TargetEnd = end;
        editor.ReplaceTarget(replacement);
        editor.Lines[swapIdx].Goto();
        editor.EndUndoAction();
    }

    private void TransformSelectionCase(bool upper)
    {
        var editor = ActiveTab?.Editor;
        if (editor is null || string.IsNullOrEmpty(editor.SelectedText))
        {
            return;
        }

        var sel = editor.SelectedText;
        editor.ReplaceSelection(upper ? sel.ToUpperInvariant() : sel.ToLowerInvariant());
    }

    #endregion

    #region Theme, Settings, Encoding, EOL & Language

    private void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBack;
        ForeColor = palette.TextPrimary;

        var renderer = ThemeService.CreateToolStripRenderer(palette);
        _menuStrip.Renderer = renderer;
        _menuStrip.BackColor = palette.SurfaceBack;
        _menuStrip.ForeColor = palette.TextPrimary;

        _toolStrip.Renderer = renderer;
        _toolStrip.BackColor = palette.SurfaceBack;
        _toolStrip.ForeColor = palette.TextPrimary;

        _statusStrip.Renderer = renderer;
        _statusStrip.BackColor = palette.SurfaceBack;
        _statusStrip.ForeColor = palette.TextPrimary;

        _tabStrip.ApplyTheme(palette);
        _resultsPanel.ApplyTheme(palette);
        _editorContainer.BackColor = palette.EditorBack;
        _findDialog?.ApplyTheme(palette);

        foreach (var tab in _tabs)
        {
            if (tab.Editor is not null)
            {
                ScintillaEditorFactory.ApplySettings(tab.Editor, _settings, palette, tab);
            }
        }

        if (IsHandleCreated)
        {
            ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
        }

        RefreshToolbarIcons(palette);
        UpdateThemeMenuChecks();
    }

    private void SetDisplayMode(string displayMode)
    {
        _settings.DisplayMode = displayMode;
        ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor));
        _sessionService.SaveSettings(_settings);
    }

    private void SetThemeColor(string themeColorId)
    {
        _settings.ThemeColor = themeColorId;
        ApplyTheme(ThemeService.Resolve(_settings.DisplayMode, _settings.ThemeColor));
        _sessionService.SaveSettings(_settings);
    }

    private void ApplySettingsToAllEditors()
    {
        foreach (var tab in _tabs)
        {
            if (tab.Editor is not null)
            {
                ScintillaEditorFactory.ApplySettings(tab.Editor, _settings, _palette, tab);
            }
        }

        _sessionService.SaveSettings(_settings);
        UpdateStatusBar();
    }

    private void SetActiveTabEncoding(string encodingName, bool reloadFromDisk)
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            return;
        }

        if (reloadFromDisk && !string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath))
        {
            var bytes = File.ReadAllBytes(doc.FilePath);
            var encoding = EncodingService.GetEncodingByName(encodingName);
            var content = encoding.GetString(bytes);
            if (content.Length > 0 && content[0] == '\uFEFF')
            {
                content = content[1..];
            }

            doc.EncodingName = encodingName;
            doc.IsDirty = false;
            if (doc.Editor is not null)
            {
                _suppressEditorEvents = true;
                try
                {
                    doc.Editor.Text = content;
                    doc.Editor.EmptyUndoBuffer();
                }
                finally
                {
                    _suppressEditorEvents = false;
                }
            }
        }
        else
        {
            doc.EncodingName = encodingName;
            doc.IsDirty = true;
            ScheduleDebouncedBackup(doc);
        }

        _tabStrip.RefreshTabs();
        UpdateStatusBar();
    }

    private void SetActiveTabEol(string eolMode)
    {
        var doc = ActiveTab;
        if (doc is null || doc.Editor is null)
        {
            return;
        }

        doc.EolMode = eolMode;
        var scEol = eolMode switch { "LF" => Eol.Lf, "CR" => Eol.Cr, _ => Eol.CrLf };
        doc.Editor.EolMode = scEol;
        doc.Editor.ConvertEols(scEol);
        doc.IsDirty = true;
        ScheduleDebouncedBackup(doc);
        _tabStrip.RefreshTabs();
        UpdateStatusBar();
    }

    private void SetActiveTabLanguage(string languageId)
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            return;
        }

        doc.LanguageId = languageId;
        if (doc.Editor is not null)
        {
            ScintillaEditorFactory.ApplySettings(doc.Editor, _settings, _palette, doc);
        }

        UpdateStatusBar();
        PersistSessionMetadata();
    }

    private void ChooseFontDialog()
    {
        using var fd = new FontDialog
        {
            Font = new Font(_settings.FontFamily, _settings.FontSize),
            FixedPitchOnly = false,
            ShowEffects = false
        };

        if (fd.ShowDialog(this) == DialogResult.OK)
        {
            _settings.FontFamily = fd.Font.FontFamily.Name;
            _settings.FontSize = fd.Font.Size;
            _settings.EditorZoom = 0;
            ApplySettingsToAllEditors();
        }
    }

    #endregion

    #region Menu / Toolbar / StatusBar Construction

    private MenuStrip BuildMenuStrip()
    {
        var strip = new MenuStrip();

        // File
        var fileMenu = new ToolStripMenuItem("檔案(&F)");
        fileMenu.DropDownItems.Add(CreateMenuItem("新增(&N)", Keys.Control | Keys.N, () => CreateNewTab()));
        fileMenu.DropDownItems.Add(CreateMenuItem("開啟(&O)...", Keys.Control | Keys.O, OpenFilesDialog));
        fileMenu.DropDownItems.Add(CreateMenuItem("重新開啟剛關閉的頁簽", Keys.Control | Keys.Shift | Keys.T, ReopenLastClosedTab));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("儲存(&S)", Keys.Control | Keys.S, () => SaveTab(ActiveTab)));
        fileMenu.DropDownItems.Add(CreateMenuItem("另存新檔(&A)...", Keys.Control | Keys.Shift | Keys.S, () => SaveTab(ActiveTab, forceSaveAs: true)));
        fileMenu.DropDownItems.Add(CreateMenuItem("全部儲存", Keys.Control | Keys.Alt | Keys.S, SaveAllTabs));
        fileMenu.DropDownItems.Add(CreateMenuItem("從磁碟重新載入", Keys.None, ReloadActiveTabFromDisk));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("關閉頁簽(&W)", Keys.Control | Keys.W, () => CloseTabWithPromptIfDirty(_activeTabIndex)));
        fileMenu.DropDownItems.Add(CreateMenuItem("關閉其他頁簽", Keys.None, () => CloseOtherTabs(_activeTabIndex)));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("結束（自動暫存不詢問）(&X)", Keys.Alt | Keys.F4, Close));

        // Edit
        var editMenu = new ToolStripMenuItem("編輯(&E)");
        editMenu.DropDownItems.Add(CreateMenuItem("復原(&U)", Keys.Control | Keys.Z, () => ActiveTab?.Editor?.Undo()));
        editMenu.DropDownItems.Add(CreateMenuItem("重做(&R)", Keys.Control | Keys.Y, () => ActiveTab?.Editor?.Redo()));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(CreateMenuItem("剪下(&T)", Keys.Control | Keys.X, () => ActiveTab?.Editor?.Cut()));
        editMenu.DropDownItems.Add(CreateMenuItem("複製(&C)", Keys.Control | Keys.C, () => ActiveTab?.Editor?.Copy()));
        editMenu.DropDownItems.Add(CreateMenuItem("貼上(&P)", Keys.Control | Keys.V, () => ActiveTab?.Editor?.Paste()));
        editMenu.DropDownItems.Add(CreateMenuItem("全選(&A)", Keys.Control | Keys.A, () => ActiveTab?.Editor?.SelectAll()));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(CreateMenuItem("複製目前行", Keys.Control | Keys.D, DuplicateCurrentLine));
        editMenu.DropDownItems.Add(CreateMenuItem("刪除目前行", Keys.Control | Keys.L, DeleteCurrentLine));
        editMenu.DropDownItems.Add(CreateMenuItem("上移目前行", Keys.Control | Keys.Shift | Keys.Up, () => MoveCurrentLine(up: true)));
        editMenu.DropDownItems.Add(CreateMenuItem("下移目前行", Keys.Control | Keys.Shift | Keys.Down, () => MoveCurrentLine(up: false)));
        editMenu.DropDownItems.Add(new ToolStripSeparator());
        editMenu.DropDownItems.Add(CreateMenuItem("轉為大寫", Keys.Control | Keys.Shift | Keys.U, () => TransformSelectionCase(upper: true)));
        editMenu.DropDownItems.Add(CreateMenuItem("轉為小寫", Keys.Control | Keys.U, () => TransformSelectionCase(upper: false)));

        // Search
        var searchMenu = new ToolStripMenuItem("搜尋(&S)");
        searchMenu.DropDownItems.Add(CreateMenuItem("尋找(&F)...", Keys.Control | Keys.F, () => ShowFindDialog(focusReplace: false)));
        searchMenu.DropDownItems.Add(CreateMenuItem("找下一個", Keys.F3, () => { if (_findDialog is not null) FindNext(_findDialog.GetOptions()); else ShowFindDialog(false); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("找上一個", Keys.Shift | Keys.F3, () => { if (_findDialog is not null) FindPrevious(_findDialog.GetOptions()); else ShowFindDialog(false); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("取代(&H)...", Keys.Control | Keys.H, () => ShowFindDialog(focusReplace: true)));
        searchMenu.DropDownItems.Add(CreateMenuItem("跨頁簽尋找...", Keys.Control | Keys.Shift | Keys.F, () => ShowFindDialog(focusReplace: false)));
        searchMenu.DropDownItems.Add(CreateMenuItem("跳至行號(&G)...", Keys.Control | Keys.G, ShowGoToLineDialog));
        searchMenu.DropDownItems.Add(new ToolStripSeparator());
        searchMenu.DropDownItems.Add(CreateMenuItem("切換書籤", Keys.Control | Keys.F2, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.ToggleBookmark(ed, ed.CurrentLine); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("下一個書籤", Keys.F2, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.JumpToNextBookmark(ed, reverse: false); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("上一個書籤", Keys.Shift | Keys.F2, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.JumpToNextBookmark(ed, reverse: true); }));
        searchMenu.DropDownItems.Add(CreateMenuItem("清除全部書籤", Keys.None, () => { if (ActiveTab?.Editor is { } ed) ScintillaEditorFactory.ClearAllBookmarks(ed); }));

        // View
        var viewMenu = new ToolStripMenuItem("檢視(&V)");
        _wordWrapMenuItem = new ToolStripMenuItem("自動換行", null, (_, _) => { _settings.WordWrap = _wordWrapMenuItem.Checked; _tbWordWrap.Checked = _settings.WordWrap; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.WordWrap };
        _lineNumbersMenuItem = new ToolStripMenuItem("顯示行號", null, (_, _) => { _settings.ShowLineNumbers = _lineNumbersMenuItem.Checked; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.ShowLineNumbers };
        _whitespaceMenuItem = new ToolStripMenuItem("顯示空白字元", null, (_, _) => { _settings.ShowWhitespace = _whitespaceMenuItem.Checked; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.ShowWhitespace };
        _eolVisibleMenuItem = new ToolStripMenuItem("顯示換行符號", null, (_, _) => { _settings.ShowEndOfLine = _eolVisibleMenuItem.Checked; ApplySettingsToAllEditors(); }) { CheckOnClick = true, Checked = _settings.ShowEndOfLine };
        _toolbarMenuItem = new ToolStripMenuItem("顯示工具列", null, (_, _) => { _settings.ShowToolbar = _toolbarMenuItem.Checked; _toolStrip.Visible = _settings.ShowToolbar; _sessionService.SaveSettings(_settings); }) { CheckOnClick = true, Checked = _settings.ShowToolbar };

        var displayModeMenu = new ToolStripMenuItem("顯示模式");
        _systemModeItem = new ToolStripMenuItem("跟隨系統", null, (_, _) => SetDisplayMode("System"));
        _lightModeItem = new ToolStripMenuItem("淺色模式", null, (_, _) => SetDisplayMode("Light"));
        _darkModeItem = new ToolStripMenuItem("深色模式", null, (_, _) => SetDisplayMode("Dark"));
        displayModeMenu.DropDownItems.AddRange([_systemModeItem, _lightModeItem, _darkModeItem]);

        var themeColorMenu = new ToolStripMenuItem("主題顏色");
        _themeColorItems.Clear();
        foreach (var opt in ThemeService.ThemeColors)
        {
            var colorId = opt.Id;
            var item = new ToolStripMenuItem(opt.DisplayName, null, (_, _) => SetThemeColor(colorId))
            {
                Image = ToolbarIconFactory.CreateColorSwatch(opt.SwatchColor, _palette.BorderColor)
            };
            _themeColorItems[colorId] = item;
            themeColorMenu.DropDownItems.Add(item);
        }

        viewMenu.DropDownItems.AddRange([
            _wordWrapMenuItem, _lineNumbersMenuItem, _whitespaceMenuItem, _eolVisibleMenuItem, _toolbarMenuItem,
            new ToolStripSeparator(),
            displayModeMenu,
            themeColorMenu,
            CreateMenuItem("字型設定...", Keys.None, ChooseFontDialog),
            new ToolStripSeparator(),
            CreateMenuItem("放大", Keys.Control | Keys.Oemplus, () => { if (ActiveTab?.Editor is { } ed) ed.ZoomIn(); }),
            CreateMenuItem("縮小", Keys.Control | Keys.OemMinus, () => { if (ActiveTab?.Editor is { } ed) ed.ZoomOut(); }),
            CreateMenuItem("重設縮放", Keys.Control | Keys.D0, () => { if (ActiveTab?.Editor is { } ed) ed.Zoom = 0; })
        ]);

        // Encoding
        var encMenu = new ToolStripMenuItem("編碼(&C)");
        foreach (var enc in EncodingService.SupportedEncodings)
        {
            var encName = enc;
            encMenu.DropDownItems.Add(new ToolStripMenuItem($"轉換為 {encName}", null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: false)));
        }

        encMenu.DropDownItems.Add(new ToolStripSeparator());
        var reloadEncMenu = new ToolStripMenuItem("以指定編碼重新載入");
        foreach (var enc in EncodingService.SupportedEncodings)
        {
            var encName = enc;
            reloadEncMenu.DropDownItems.Add(new ToolStripMenuItem(encName, null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: true)));
        }

        encMenu.DropDownItems.Add(reloadEncMenu);

        // EOL
        var eolMenu = new ToolStripMenuItem("換行(&L)");
        eolMenu.DropDownItems.Add(new ToolStripMenuItem("Windows (CRLF)", null, (_, _) => SetActiveTabEol("CRLF")));
        eolMenu.DropDownItems.Add(new ToolStripMenuItem("Unix / Linux (LF)", null, (_, _) => SetActiveTabEol("LF")));
        eolMenu.DropDownItems.Add(new ToolStripMenuItem("Classic Mac (CR)", null, (_, _) => SetActiveTabEol("CR")));

        // Language
        var langMenu = new ToolStripMenuItem("語法(&G)");
        langMenu.DropDownItems.Add(new ToolStripMenuItem("自動偵測（依副檔名）", null, (_, _) =>
        {
            if (ActiveTab is { } doc)
            {
                SetActiveTabLanguage(LanguageService.DetectFromFilePath(doc.FilePath));
            }
        }));
        langMenu.DropDownItems.Add(new ToolStripSeparator());
        _languageMenuItems.Clear();
        foreach (var lang in LanguageService.Languages)
        {
            var langId = lang.Id;
            var item = new ToolStripMenuItem(lang.DisplayName, null, (_, _) => SetActiveTabLanguage(langId));
            _languageMenuItems[langId] = item;
            langMenu.DropDownItems.Add(item);
        }

        // Help
        var helpMenu = new ToolStripMenuItem("說明(&H)");
        helpMenu.DropDownItems.Add(CreateMenuItem("開啟暫存資料夾", Keys.None, () =>
        {
            _paths.EnsureDirectories();
            Process.Start("explorer.exe", _paths.DataDirectory);
        }));
        helpMenu.DropDownItems.Add(CreateMenuItem("關於 mynotepad", Keys.None, ShowAboutDialog));

        strip.Items.AddRange([fileMenu, editMenu, searchMenu, viewMenu, encMenu, eolMenu, langMenu, helpMenu]);
        return strip;
    }

    private ToolStrip BuildToolStrip()
    {
        var ts = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(18, 18),
            Padding = new Padding(4, 2, 4, 2)
        };

        _tbNew = CreateIconButton("新增頁簽 (Ctrl+N)", () => CreateNewTab());
        _tbOpen = CreateIconButton("開啟檔案 (Ctrl+O)", OpenFilesDialog);
        _tbSave = CreateIconButton("儲存 (Ctrl+S)", () => SaveTab(ActiveTab));
        _tbSaveAll = CreateIconButton("全部儲存 (Ctrl+Alt+S)", SaveAllTabs);
        _tbUndo = CreateIconButton("復原 (Ctrl+Z)", () => ActiveTab?.Editor?.Undo());
        _tbRedo = CreateIconButton("重做 (Ctrl+Y)", () => ActiveTab?.Editor?.Redo());
        _tbFind = CreateIconButton("尋找 (Ctrl+F)", () => ShowFindDialog(false));
        _tbReplace = CreateIconButton("取代 (Ctrl+H)", () => ShowFindDialog(true));
        _tbWordWrap = CreateIconButton("切換自動換行", () =>
        {
            _wordWrapMenuItem.Checked = !_wordWrapMenuItem.Checked;
            _settings.WordWrap = _wordWrapMenuItem.Checked;
            _tbWordWrap.Checked = _settings.WordWrap;
            ApplySettingsToAllEditors();
        });
        _tbWordWrap.Checked = _settings.WordWrap;

        _tbDisplayMode = CreateIconButton("切換顯示模式（淺色/深色）", () => SetDisplayMode(_palette.IsDark ? "Light" : "Dark"));

        ts.Items.AddRange([
            _tbNew, _tbOpen, _tbSave, _tbSaveAll,
            new ToolStripSeparator(),
            _tbUndo, _tbRedo,
            new ToolStripSeparator(),
            _tbFind, _tbReplace,
            new ToolStripSeparator(),
            _tbWordWrap, _tbDisplayMode
        ]);

        return ts;
    }

    private static ToolStripButton CreateIconButton(string tooltip, Action action)
    {
        var btn = new ToolStripButton
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image,
            ImageScaling = ToolStripItemImageScaling.None,
            ToolTipText = tooltip,
            AccessibleName = tooltip,
            AutoSize = false,
            Size = new Size(28, 26),
            Margin = new Padding(1, 1, 1, 1)
        };
        btn.Click += (_, _) => action();
        return btn;
    }

    private void RefreshToolbarIcons(ThemePalette palette)
    {
        SetButtonImage(_tbNew, ToolbarIconFactory.Create(ToolbarIconKind.NewFile, palette));
        SetButtonImage(_tbOpen, ToolbarIconFactory.Create(ToolbarIconKind.OpenFile, palette));
        SetButtonImage(_tbSave, ToolbarIconFactory.Create(ToolbarIconKind.Save, palette));
        SetButtonImage(_tbSaveAll, ToolbarIconFactory.Create(ToolbarIconKind.SaveAll, palette));
        SetButtonImage(_tbUndo, ToolbarIconFactory.Create(ToolbarIconKind.Undo, palette));
        SetButtonImage(_tbRedo, ToolbarIconFactory.Create(ToolbarIconKind.Redo, palette));
        SetButtonImage(_tbFind, ToolbarIconFactory.Create(ToolbarIconKind.Find, palette));
        SetButtonImage(_tbReplace, ToolbarIconFactory.Create(ToolbarIconKind.Replace, palette));
        SetButtonImage(_tbWordWrap, ToolbarIconFactory.Create(ToolbarIconKind.WordWrap, palette));
        SetButtonImage(
            _tbDisplayMode,
            ToolbarIconFactory.Create(palette.IsDark ? ToolbarIconKind.DisplayModeDark : ToolbarIconKind.DisplayModeLight, palette));
        _tbDisplayMode.ToolTipText = palette.IsDark ? "切換為淺色模式" : "切換為深色模式";
        _tbWordWrap.Checked = _settings.WordWrap;
    }

    private static void SetButtonImage(ToolStripItem item, Image newImage)
    {
        var old = item.Image;
        item.Image = newImage;
        old?.Dispose();
    }

    private static ToolStripMenuItem CreateMenuItem(string text, Keys shortcut, Action action)
    {
        var item = new ToolStripMenuItem(text);
        if (shortcut != Keys.None)
        {
            item.ShortcutKeys = shortcut;
        }

        item.Click += (_, _) => action();
        return item;
    }

    private void ShowEolQuickMenu()
    {
        var menu = new ContextMenuStrip { Renderer = ThemeService.CreateToolStripRenderer(_palette) };
        menu.Items.Add("Windows (CRLF)", null, (_, _) => SetActiveTabEol("CRLF"));
        menu.Items.Add("Unix (LF)", null, (_, _) => SetActiveTabEol("LF"));
        menu.Items.Add("Mac (CR)", null, (_, _) => SetActiveTabEol("CR"));
        menu.Show(Cursor.Position);
    }

    private void ShowEncodingQuickMenu()
    {
        var menu = new ContextMenuStrip { Renderer = ThemeService.CreateToolStripRenderer(_palette) };
        foreach (var enc in EncodingService.SupportedEncodings)
        {
            var encName = enc;
            menu.Items.Add(encName, null, (_, _) => SetActiveTabEncoding(encName, reloadFromDisk: false));
        }

        menu.Show(Cursor.Position);
    }

    private void ShowLanguageQuickMenu()
    {
        var menu = new ContextMenuStrip { Renderer = ThemeService.CreateToolStripRenderer(_palette) };
        foreach (var lang in LanguageService.Languages)
        {
            var langId = lang.Id;
            menu.Items.Add(lang.DisplayName, null, (_, _) => SetActiveTabLanguage(langId));
        }

        menu.Show(Cursor.Position);
    }

    private void UpdateThemeMenuChecks()
    {
        _systemModeItem.Checked = _settings.DisplayMode.Equals("System", StringComparison.OrdinalIgnoreCase);
        _lightModeItem.Checked = _settings.DisplayMode.Equals("Light", StringComparison.OrdinalIgnoreCase);
        _darkModeItem.Checked = _settings.DisplayMode.Equals("Dark", StringComparison.OrdinalIgnoreCase);

        var activeColor = ThemeService.GetColorOption(_settings.ThemeColor).Id;
        foreach (var (id, item) in _themeColorItems)
        {
            item.Checked = id.Equals(activeColor, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void UpdateLanguageMenuChecks()
    {
        var currentLang = ActiveTab?.LanguageId ?? "text";
        foreach (var (id, item) in _languageMenuItems)
        {
            item.Checked = id.Equals(currentLang, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void UpdateWindowTitle()
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            Text = "mynotepad";
            return;
        }

        var dirtyMark = doc.IsDirty ? "* " : string.Empty;
        var pathDisplay = string.IsNullOrEmpty(doc.FilePath) ? doc.Title : doc.FilePath;
        Text = $"{dirtyMark}{pathDisplay} - mynotepad";
    }

    private void UpdateStatusBar()
    {
        var doc = ActiveTab;
        if (doc is null)
        {
            return;
        }

        var editor = doc.Editor;
        if (editor is not null)
        {
            var pos = editor.CurrentPosition;
            var line = editor.LineFromPosition(pos) + 1;
            var col = editor.GetColumn(pos) + 1;
            var selLen = Math.Abs(editor.SelectionEnd - editor.SelectionStart);
            _statusPos.Text = selLen > 0 ? $"Ln {line}, Col {col} (Sel {selLen})" : $"Ln {line}, Col {col}";
            _statusInfo.Text = $"{editor.TextLength:N0} bytes | {editor.Lines.Count:N0} lines{(doc.IsLargeFileMode ? " [Large File]" : string.Empty)}";
            _statusZoom.Text = $"{Math.Max(10, 100 + (editor.Zoom * 10))}%";
        }

        _statusEol.Text = doc.EolMode;
        _statusEncoding.Text = doc.EncodingName;
        _statusLanguage.Text = LanguageService.GetById(doc.LanguageId).DisplayName;
        UpdateLanguageMenuChecks();
    }

    private void ShowAboutDialog()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        var mode = _paths.IsPortable ? "Portable 免安裝模式" : "標準模式";
        MessageBox.Show(
            this,
            $"mynotepad v{version}\n\n輕量、快速啟動的 Windows 純文字編輯器（Scintilla 5 + .NET 10）。\n\n執行模式：{mode}\n資料目錄：{_paths.DataDirectory}",
            "關於 mynotepad",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    #endregion

    #region Helpers (Window Bounds, Icon, UTF-8 Position Mapping)

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Tab))
        {
            if (_tabs.Count > 1)
            {
                SwitchToTab((_activeTabIndex + 1) % _tabs.Count);
            }

            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.Tab))
        {
            if (_tabs.Count > 1)
            {
                SwitchToTab((_activeTabIndex - 1 + _tabs.Count) % _tabs.Count);
            }

            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private string GetTabText(TabDocument doc)
    {
        if (doc.Editor is not null)
        {
            return doc.Editor.Text;
        }

        return LoadDocumentContent(doc, overrideInitialContent: null);
    }

    private static void SyncTabCursorState(TabDocument doc)
    {
        if (doc.Editor is null)
        {
            return;
        }

        doc.CaretPosition = doc.Editor.CurrentPosition;
        doc.FirstVisibleLine = doc.Editor.FirstVisibleLine;
    }

    private static int BytePosToCharIndex(string text, int bytePos)
    {
        if (bytePos <= 0 || text.Length == 0)
        {
            return 0;
        }

        var utf8 = System.Text.Encoding.UTF8;
        var bytes = utf8.GetBytes(text);
        var clamped = Math.Clamp(bytePos, 0, bytes.Length);
        return utf8.GetCharCount(bytes, 0, clamped);
    }

    private static int CharIndexToBytePos(string text, int charIndex)
    {
        var clamped = Math.Clamp(charIndex, 0, text.Length);
        return System.Text.Encoding.UTF8.GetByteCount(text.AsSpan(0, clamped));
    }

    private static void SelectCharRange(Scintilla editor, string text, int charIndex, int charLength)
    {
        var byteStart = CharIndexToBytePos(text, charIndex);
        var byteEnd = CharIndexToBytePos(text, charIndex + charLength);
        editor.SetSelection(byteEnd, byteStart);
        editor.ScrollCaret();
    }

    private void RestoreWindowBounds()
    {
        if (!_settings.HasSavedWindowBounds)
        {
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1100, 720);
            return;
        }

        var savedRect = new Rectangle(
            _settings.WindowX,
            _settings.WindowY,
            Math.Max(MinimumSize.Width, _settings.WindowWidth),
            Math.Max(MinimumSize.Height, _settings.WindowHeight));

        var isVisibleOnAnyScreen = Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(savedRect));
        if (isVisibleOnAnyScreen)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = savedRect;
        }
        else
        {
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(savedRect.Width, savedRect.Height);
        }

        if (_settings.WindowMaximized)
        {
            WindowState = FormWindowState.Maximized;
        }
    }

    private void SaveWindowBounds()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.HasSavedWindowBounds = true;
        _settings.WindowX = bounds.X;
        _settings.WindowY = bounds.Y;
        _settings.WindowWidth = bounds.Width;
        _settings.WindowHeight = bounds.Height;
        _settings.WindowMaximized = WindowState == FormWindowState.Maximized;
    }

    private void LoadAppIcon()
    {
        try
        {
            var exePath = Application.ExecutablePath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var extracted = Icon.ExtractAssociatedIcon(exePath);
                if (extracted is not null)
                {
                    Icon = extracted;
                }
            }
        }
        catch
        {
            // Keep default icon if extraction fails
        }
    }

    #endregion
}
