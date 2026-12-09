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
            Technology = Technology.DirectWrite
        };

        // Disable Scintilla's built-in Ctrl+S / Ctrl+F / Ctrl+H / Ctrl+W / Ctrl+N / Ctrl+O / Ctrl+G
        // so MainForm menu shortcuts handle them cleanly without inserting control chars.
        ClearControlCharShortcuts(editor);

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
        if (!showLineNumbers)
        {
            editor.Margins[LineNumberMargin].Width = 0;
            return;
        }

        var lineCount = Math.Max(1, editor.Lines.Count);
        var digits = lineCount.ToString().Length;
        var sample = new string('9', Math.Max(3, digits));
        editor.Margins[LineNumberMargin].Width = editor.TextWidth(Style.LineNumber, sample) + 14;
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
        var indicator = editor.Indicators[MarkIndicatorIndex];
        indicator.Style = IndicatorStyle.StraightBox;
        indicator.Under = true;
        indicator.ForeColor = palette.MarkHighlightColor;
        indicator.Alpha = 95;
        indicator.OutlineAlpha = 180;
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
            Keys.Control | Keys.Shift | Keys.F
        ];

        foreach (var key in keysToClear)
        {
            editor.ClearCmdKey(key);
        }
    }
}
