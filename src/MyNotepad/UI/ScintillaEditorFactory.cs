using MyNotepad.Models;
using MyNotepad.Services;
using ScintillaNET;

namespace MyNotepad.UI;

public static class ScintillaEditorFactory
{
    public const int LineNumberMargin = 0;
    public const int BookmarkMargin = 1;
    public const int FoldMargin = 2;
    public const int BookmarkMarkerIndex = 1;
    public const int MarkIndicatorIndex = 8;
    public const int SmartHighlightIndicatorIndex = 9;
    private const int SciCountCodeUnits = 2715;
    private const int MaxSmartHighlightMatches = 1000;

    /// <summary>
    /// Counts UTF-16 code units (matching .NET string indices/lengths) between two UTF-8 byte positions
    /// directly inside Scintilla without allocating managed strings.
    /// </summary>
    public static int CountUtf16CodeUnits(Scintilla editor, int startBytePos, int endBytePos)
    {
        var start = Math.Clamp(startBytePos, 0, editor.TextLength);
        var end = Math.Clamp(endBytePos, start, editor.TextLength);
        if (end <= start)
        {
            return 0;
        }

        return editor.DirectMessage(SciCountCodeUnits, new IntPtr(start), new IntPtr(end)).ToInt32();
    }

    public static Scintilla Create(AppSettings settings, ThemePalette palette, TabDocument doc)
    {
        var editor = new Scintilla
        {
            Dock = DockStyle.Fill,
            BorderStyle = ScintillaNET.BorderStyle.None,
            MultipleSelection = true,
            AdditionalSelectionTyping = true,
            MultiPaste = MultiPaste.Each,
            MouseSelectionRectangularSwitch = true,
            VirtualSpaceOptions = VirtualSpace.RectangularSelection,
            IndentationGuides = IndentView.LookBoth,
            BufferedDraw = true,
            Technology = Technology.DirectWrite,
            EndAtLastLine = false
        };

        // Disable Scintilla's built-in Ctrl+S / Ctrl+F / Ctrl+H / Ctrl+W / Ctrl+N / Ctrl+O / Ctrl+G
        // so MainForm menu shortcuts handle them cleanly without inserting control chars.
        ClearControlCharShortcuts(editor);
        editor.UsePopup(PopupMode.Never);

        ConfigureMargins(editor, settings, palette, doc.IsLargeFileMode);
        ApplySettings(editor, settings, palette, doc);
        ConfigureIndicators(editor, palette);

        return editor;
    }

    public static void ApplySettings(Scintilla editor, AppSettings settings, ThemePalette palette, TabDocument doc)
    {
        editor.StyleResetDefault();
        editor.Styles[Style.Default].Font = settings.FontFamily;
        editor.Styles[Style.Default].SizeF = settings.FontSize;
        editor.Styles[Style.Default].BackColor = palette.EditorBack;
        editor.Styles[Style.Default].ForeColor = palette.EditorFore;

        LanguageService.ApplyLanguage(editor, doc.LanguageId, palette, doc.IsLargeFileMode);

        editor.CaretForeColor = palette.CaretColor;
        editor.CaretLineBackColor = Color.FromArgb(255, palette.CaretLineBack);
        editor.SelectionBackColor = palette.SelectionBack;
        editor.WhitespaceTextColor = palette.TextMuted;

        editor.WrapMode = (!doc.IsLargeFileMode && settings.WordWrap) ? WrapMode.Word : WrapMode.None;
        editor.ViewWhitespace = settings.ShowWhitespace ? WhitespaceMode.VisibleAlways : WhitespaceMode.Invisible;
        editor.ViewEol = settings.ShowEndOfLine;
        editor.EndAtLastLine = false;
        editor.TabWidth = settings.TabWidth;
        editor.UseTabs = !settings.UseSpacesForTabs;
        editor.Zoom = Math.Clamp(settings.EditorZoom, -10, 20);
        editor.EolMode = doc.EolMode switch
        {
            "LF" => Eol.Lf,
            "CR" => Eol.Cr,
            _ => Eol.CrLf
        };

        ConfigureMargins(editor, settings, palette, doc.IsLargeFileMode);
        ConfigureIndicators(editor, palette);
    }

    public static void UpdateLineNumberMarginWidth(Scintilla editor, bool showLineNumbers)
    {
        var ignored = -1;
        UpdateLineNumberMarginWidthIfNeeded(editor, showLineNumbers, ref ignored, force: true);
    }

    public static void UpdateLineNumberMarginWidthIfNeeded(
        Scintilla editor,
        bool showLineNumbers,
        ref int lastDigits,
        bool force = false)
    {
        if (!showLineNumbers)
        {
            if (force || lastDigits != 0)
            {
                editor.Margins[LineNumberMargin].Width = 0;
                lastDigits = 0;
            }

            return;
        }

        var lineCount = Math.Max(1, editor.Lines.Count);
        var digits = Math.Max(3, lineCount.ToString().Length);
        if (!force && digits == lastDigits)
        {
            return;
        }

        var sample = new string('9', digits);
        editor.Margins[LineNumberMargin].Width = editor.TextWidth(Style.LineNumber, sample) + 14;
        lastDigits = digits;
    }

    public static void ToggleBookmark(Scintilla editor, int lineIndex)
    {
        var line = editor.Lines[lineIndex];
        const uint mask = 1u << BookmarkMarkerIndex;
        if ((line.MarkerGet() & mask) != 0)
        {
            line.MarkerDelete(BookmarkMarkerIndex);
        }
        else
        {
            line.MarkerAdd(BookmarkMarkerIndex);
        }
    }

    public static void JumpToNextBookmark(Scintilla editor, bool reverse)
    {
        const uint mask = 1u << BookmarkMarkerIndex;
        var currentLine = editor.CurrentLine;
        int nextLine;

        if (reverse)
        {
            nextLine = currentLine > 0 ? editor.Lines[currentLine - 1].MarkerPrevious(mask) : -1;
            if (nextLine < 0)
            {
                nextLine = editor.Lines[editor.Lines.Count - 1].MarkerPrevious(mask);
            }
        }
        else
        {
            nextLine = currentLine + 1 < editor.Lines.Count ? editor.Lines[currentLine + 1].MarkerNext(mask) : -1;
            if (nextLine < 0)
            {
                nextLine = editor.Lines[0].MarkerNext(mask);
            }
        }

        if (nextLine >= 0)
        {
            editor.Lines[nextLine].Goto();
            editor.ScrollCaret();
        }
    }

    public static void ClearAllBookmarks(Scintilla editor)
    {
        editor.MarkerDeleteAll(BookmarkMarkerIndex);
    }

    public static void ClearSmartHighlight(Scintilla editor)
    {
        editor.IndicatorCurrent = SmartHighlightIndicatorIndex;
        editor.IndicatorClearRange(0, editor.TextLength);
    }

    public static void UpdateSmartHighlight(Scintilla editor, bool isLargeFileMode)
    {
        ClearSmartHighlight(editor);

        if (isLargeFileMode || editor.Selections.Count != 1)
        {
            return;
        }

        var selStart = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var selEnd = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        var selByteLen = selEnd - selStart;
        if (selByteLen < 2 || selByteLen > 128)
        {
            return;
        }

        var selected = editor.SelectedText;
        if (string.IsNullOrWhiteSpace(selected) || selected.IndexOfAny(['\r', '\n']) >= 0)
        {
            return;
        }

        var isWord = selected.All(ch => char.IsLetterOrDigit(ch) || ch == '_');
        editor.IndicatorCurrent = SmartHighlightIndicatorIndex;
        editor.SearchFlags = isWord
            ? SearchFlags.MatchCase | SearchFlags.WholeWord
            : SearchFlags.MatchCase;

        var docLen = editor.TextLength;
        var searchPos = 0;
        var count = 0;

        while (searchPos < docLen && count < MaxSmartHighlightMatches)
        {
            editor.TargetStart = searchPos;
            editor.TargetEnd = docLen;
            var found = editor.SearchInTarget(selected);
            if (found < 0)
            {
                break;
            }

            var matchStart = editor.TargetStart;
            var matchEnd = editor.TargetEnd;
            if (matchEnd <= matchStart)
            {
                break;
            }

            if (matchStart != selStart || matchEnd != selEnd)
            {
                editor.IndicatorFillRange(matchStart, matchEnd - matchStart);
            }

            count++;
            searchPos = matchEnd;
        }
    }

    public static bool SelectNextOccurrence(Scintilla editor)
    {
        var mainSel = editor.Selections[editor.MainSelection];
        var selStart = Math.Min(mainSel.Start, mainSel.End);
        var selEnd = Math.Max(mainSel.Start, mainSel.End);

        // If nothing is selected yet, select the word under the caret first
        if (selStart == selEnd)
        {
            var wordStart = editor.WordStartPosition(selStart, onlyWordCharacters: true);
            var wordEnd = editor.WordEndPosition(selStart, onlyWordCharacters: true);
            if (wordEnd <= wordStart)
            {
                return false;
            }

            editor.SetSelection(wordEnd, wordStart);
            return true;
        }

        var term = editor.GetTextRange(selStart, selEnd - selStart);
        if (string.IsNullOrEmpty(term) || term.IndexOfAny(['\r', '\n']) >= 0)
        {
            return false;
        }

        var existingRanges = new HashSet<(int Start, int End)>();
        var lastEnd = selEnd;
        foreach (var sel in editor.Selections)
        {
            var s = Math.Min(sel.Start, sel.End);
            var e = Math.Max(sel.Start, sel.End);
            existingRanges.Add((s, e));
            if (e > lastEnd)
            {
                lastEnd = e;
            }
        }

        editor.SearchFlags = SearchFlags.MatchCase;
        var docLen = editor.TextLength;

        if (TryFindNextUnselected(editor, term, lastEnd, docLen, existingRanges, out var nextStart, out var nextEnd)
            || TryFindNextUnselected(editor, term, 0, lastEnd, existingRanges, out nextStart, out nextEnd))
        {
            editor.AddSelection(nextEnd, nextStart);
            editor.ScrollCaret();
            return true;
        }

        return false;
    }

    public static int SelectAllOccurrences(Scintilla editor)
    {
        var mainSel = editor.Selections[editor.MainSelection];
        var selStart = Math.Min(mainSel.Start, mainSel.End);
        var selEnd = Math.Max(mainSel.Start, mainSel.End);

        if (selStart == selEnd)
        {
            selStart = editor.WordStartPosition(selStart, onlyWordCharacters: true);
            selEnd = editor.WordEndPosition(selStart, onlyWordCharacters: true);
            if (selEnd <= selStart)
            {
                return 0;
            }
        }

        var term = editor.GetTextRange(selStart, selEnd - selStart);
        if (string.IsNullOrEmpty(term) || term.IndexOfAny(['\r', '\n']) >= 0)
        {
            return 0;
        }

        editor.SearchFlags = SearchFlags.MatchCase;
        var docLen = editor.TextLength;
        var searchPos = 0;
        var ranges = new List<(int Start, int End)>();

        while (searchPos < docLen && ranges.Count < MaxSmartHighlightMatches)
        {
            editor.TargetStart = searchPos;
            editor.TargetEnd = docLen;
            var found = editor.SearchInTarget(term);
            if (found < 0 || editor.TargetEnd <= editor.TargetStart)
            {
                break;
            }

            ranges.Add((editor.TargetStart, editor.TargetEnd));
            searchPos = editor.TargetEnd;
        }

        if (ranges.Count == 0)
        {
            return 0;
        }

        editor.SetSelection(ranges[0].End, ranges[0].Start);
        for (var i = 1; i < ranges.Count; i++)
        {
            editor.AddSelection(ranges[i].End, ranges[i].Start);
        }

        return ranges.Count;
    }

    private static bool TryFindNextUnselected(
        Scintilla editor,
        string term,
        int rangeStart,
        int rangeEnd,
        HashSet<(int Start, int End)> existingRanges,
        out int foundStart,
        out int foundEnd)
    {
        var pos = rangeStart;
        while (pos < rangeEnd)
        {
            editor.TargetStart = pos;
            editor.TargetEnd = rangeEnd;
            var found = editor.SearchInTarget(term);
            if (found < 0 || editor.TargetEnd <= editor.TargetStart)
            {
                break;
            }

            var candidate = (editor.TargetStart, editor.TargetEnd);
            if (!existingRanges.Contains(candidate))
            {
                foundStart = candidate.TargetStart;
                foundEnd = candidate.TargetEnd;
                return true;
            }

            pos = candidate.TargetEnd;
        }

        foundStart = -1;
        foundEnd = -1;
        return false;
    }

    public static void HighlightBraceMatch(Scintilla editor)
    {
        var pos = editor.CurrentPosition;
        var bracePos = -1;

        if (pos > 0 && IsBrace(editor.GetCharAt(pos - 1)))
        {
            bracePos = pos - 1;
        }
        else if (pos < editor.TextLength && IsBrace(editor.GetCharAt(pos)))
        {
            bracePos = pos;
        }

        if (bracePos < 0)
        {
            editor.BraceHighlight(Scintilla.InvalidPosition, Scintilla.InvalidPosition);
            return;
        }

        var matchPos = editor.BraceMatch(bracePos);
        if (matchPos == Scintilla.InvalidPosition)
        {
            editor.BraceBadLight(bracePos);
        }
        else
        {
            editor.BraceHighlight(bracePos, matchPos);
        }
    }

    private static bool IsBrace(int ch) => ch is '(' or ')' or '[' or ']' or '{' or '}';

    private static void ConfigureMargins(Scintilla editor, AppSettings settings, ThemePalette palette, bool isLargeFileMode)
    {
        // Margin 0: Line Numbers
        var lineMargin = editor.Margins[LineNumberMargin];
        lineMargin.Type = MarginType.Number;
        UpdateLineNumberMarginWidth(editor, settings.ShowLineNumbers);

        // Margin 1: Bookmarks
        var bookmarkMargin = editor.Margins[BookmarkMargin];
        bookmarkMargin.Type = MarginType.Symbol;
        bookmarkMargin.Sensitive = true;
        bookmarkMargin.Mask = 1u << BookmarkMarkerIndex;
        bookmarkMargin.Width = 16;

        var marker = editor.Markers[BookmarkMarkerIndex];
        marker.Symbol = MarkerSymbol.Circle;
        marker.SetBackColor(palette.BookmarkColor);
        marker.SetForeColor(palette.EditorBack);

        // Margin 2: Code Folding
        var foldMargin = editor.Margins[FoldMargin];
        foldMargin.Type = MarginType.Symbol;
        foldMargin.Mask = Marker.MaskFolders;
        foldMargin.Sensitive = true;
        foldMargin.Width = isLargeFileMode ? 0 : 14;

        editor.SetFoldMarginColor(true, palette.FoldMarginBack);
        editor.SetFoldMarginHighlightColor(true, palette.FoldMarginBack);

        editor.Markers[Marker.Folder].Symbol = MarkerSymbol.BoxPlus;
        editor.Markers[Marker.FolderOpen].Symbol = MarkerSymbol.BoxMinus;
        editor.Markers[Marker.FolderEnd].Symbol = MarkerSymbol.BoxPlusConnected;
        editor.Markers[Marker.FolderMidTail].Symbol = MarkerSymbol.TCorner;
        editor.Markers[Marker.FolderOpenMid].Symbol = MarkerSymbol.BoxMinusConnected;
        editor.Markers[Marker.FolderSub].Symbol = MarkerSymbol.VLine;
        editor.Markers[Marker.FolderTail].Symbol = MarkerSymbol.LCorner;

        for (var i = Marker.FolderEnd; i <= Marker.FolderOpen; i++)
        {
            editor.Markers[i].SetForeColor(palette.FoldMarginBack);
            editor.Markers[i].SetBackColor(palette.TextMuted);
        }

        editor.AutomaticFold = isLargeFileMode
            ? AutomaticFold.None
            : AutomaticFold.Show | AutomaticFold.Click | AutomaticFold.Change;
    }

    private static void ConfigureIndicators(Scintilla editor, ThemePalette palette)
    {
        var markIndicator = editor.Indicators[MarkIndicatorIndex];
        markIndicator.Style = IndicatorStyle.StraightBox;
        markIndicator.Under = true;
        markIndicator.ForeColor = palette.MarkHighlightColor;
        markIndicator.Alpha = 95;
        markIndicator.OutlineAlpha = 180;

        var smartIndicator = editor.Indicators[SmartHighlightIndicatorIndex];
        smartIndicator.Style = IndicatorStyle.StraightBox;
        smartIndicator.Under = true;
        smartIndicator.ForeColor = palette.TabAccent;
        smartIndicator.Alpha = palette.IsDark ? 65 : 50;
        smartIndicator.OutlineAlpha = palette.IsDark ? 140 : 120;
    }

    private static void ClearControlCharShortcuts(Scintilla editor)
    {
        Keys[] keysToClear =
        [
            Keys.Control | Keys.S,
            Keys.Control | Keys.F,
            Keys.Control | Keys.H,
            Keys.Control | Keys.G,
            Keys.Control | Keys.N,
            Keys.Control | Keys.O,
            Keys.Control | Keys.W,
            Keys.Control | Keys.T,
            Keys.Control | Keys.Shift | Keys.T,
            Keys.Control | Keys.Shift | Keys.S,
            Keys.Control | Keys.Shift | Keys.F,
            Keys.Control | Keys.Shift | Keys.L,
            Keys.Control | Keys.OemQuestion,
            Keys.Alt | Keys.J
        ];

        foreach (var key in keysToClear)
        {
            editor.ClearCmdKey(key);
        }
    }
}
