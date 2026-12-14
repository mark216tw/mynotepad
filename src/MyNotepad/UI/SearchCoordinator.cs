using System.Text;
using MyNotepad.Models;
using MyNotepad.Services;
using ScintillaNET;

namespace MyNotepad.UI;

public readonly record struct FindNavigationResult(bool Found, int CurrentIndex = 0, int TotalCount = 0);

/// <summary>
/// Coordinates search, replace, mark, and UTF-8/UTF-16 range mapping against Scintilla editors.
/// Uses native Scintilla SearchInTarget for Normal/Extended modes to avoid LOH string allocations.
/// </summary>
public sealed class SearchCoordinator
{
    private const int MaxBytesForOrdinalCount = 2 * 1024 * 1024;

    public FindNavigationResult FindNext(Scintilla editor, SearchOptions options)
    {
        if (string.IsNullOrEmpty(options.Pattern))
        {
            return new FindNavigationResult(false);
        }

        if (options.Mode != SearchMode.Regex)
        {
            return FindNextNative(editor, options);
        }

        var text = editor.Text;
        var byteStart = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        var charStart = BytePosToCharIndex(editor, byteStart);
        var found = SearchEngine.FindNext(text, charStart, options);

        if (found is null)
        {
            return new FindNavigationResult(false);
        }

        SelectCharRange(editor, text, found.Value.Index, found.Value.Length);
        return BuildRegexNavigationResult(text, found.Value.Index, options);
    }

    public FindNavigationResult FindPrevious(Scintilla editor, SearchOptions options)
    {
        if (string.IsNullOrEmpty(options.Pattern))
        {
            return new FindNavigationResult(false);
        }

        if (options.Mode != SearchMode.Regex)
        {
            return FindPreviousNative(editor, options);
        }

        var text = editor.Text;
        var byteStart = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var charStart = BytePosToCharIndex(editor, byteStart);
        var found = SearchEngine.FindPrevious(text, charStart, options);

        if (found is null)
        {
            return new FindNavigationResult(false);
        }

        SelectCharRange(editor, text, found.Value.Index, found.Value.Length);
        return BuildRegexNavigationResult(text, found.Value.Index, options);
    }

    public FindNavigationResult ReplaceCurrentAndFindNext(Scintilla editor, SearchOptions options, string replacement)
    {
        var selStart = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var selEnd = Math.Max(editor.SelectionStart, editor.SelectionEnd);

        if (selEnd > selStart)
        {
            if (options.Mode != SearchMode.Regex)
            {
                var pattern = GetLiteralPattern(options);
                editor.SearchFlags = BuildNativeSearchFlags(options);
                editor.TargetStart = selStart;
                editor.TargetEnd = selEnd;
                var found = editor.SearchInTarget(pattern);
                if (found == selStart && editor.TargetEnd == selEnd)
                {
                    var actualReplacement = options.Mode == SearchMode.Extended
                        ? SearchEngine.UnescapeExtended(replacement)
                        : replacement;
                    editor.ReplaceSelection(actualReplacement);
                    return FindNext(editor, options);
                }
            }
            else
            {
                var text = editor.Text;
                var charStart = BytePosToCharIndex(editor, selStart);
                var charEnd = BytePosToCharIndex(editor, selEnd);
                var regex = SearchEngine.BuildRegex(options);
                var match = regex.Match(text, charStart);
                if (match.Success && match.Index == charStart && match.Length == (charEnd - charStart))
                {
                    var replaced = match.Result(replacement);
                    editor.ReplaceSelection(replaced);
                    return FindNext(editor, options);
                }
            }
        }

        return FindNext(editor, options);
    }

    public int ReplaceInSelection(Scintilla editor, SearchOptions options, string replacement)
    {
        var selStart = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var selEnd = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        if (selEnd <= selStart)
        {
            return 0;
        }

        var selected = editor.SelectedText;
        var (updated, count) = SearchEngine.ReplaceAll(selected, replacement, options);
        if (count > 0)
        {
            editor.BeginUndoAction();
            try
            {
                editor.ReplaceSelection(updated);
                var newLen = Encoding.UTF8.GetByteCount(updated);
                editor.SetSelection(selStart + newLen, selStart);
            }
            finally
            {
                editor.EndUndoAction();
            }
        }

        return count;
    }

    public (int TotalCount, int TouchedTabs) ReplaceAll(
        IReadOnlyList<TabDocument> targets,
        SearchOptions options,
        string replacement,
        Func<TabDocument, string> getTabText,
        Func<TabDocument, string, Scintilla> ensureMaterialized)
    {
        var totalCount = 0;
        var touchedTabs = 0;

        foreach (var tab in targets)
        {
            var text = getTabText(tab);
            var (updated, count) = SearchEngine.ReplaceAll(text, replacement, options);
            if (count > 0)
            {
                totalCount += count;
                touchedTabs++;
                var editor = ensureMaterialized(tab, text);
                editor.BeginUndoAction();
                try
                {
                    editor.TargetStart = 0;
                    editor.TargetEnd = editor.TextLength;
                    editor.ReplaceTarget(updated);
                }
                finally
                {
                    editor.EndUndoAction();
                }
            }
        }

        return (totalCount, touchedTabs);
    }

    public List<SearchMatch> FindAll(
        IReadOnlyList<TabDocument> targets,
        SearchOptions options,
        Func<TabDocument, string> getTabText)
    {
        var allMatches = new List<SearchMatch>();
        foreach (var tab in targets)
        {
            var text = getTabText(tab);
            var matches = SearchEngine.FindAll(tab.Id, tab.Title, text, options);
            allMatches.AddRange(matches);
        }

        return allMatches;
    }

    public int MarkAll(TabDocument doc, Scintilla editor, SearchOptions options)
    {
        ClearMarks(editor);
        var text = editor.Text;
        var matches = SearchEngine.FindAll(doc.Id, doc.Title, text, options);
        var byteRanges = SearchEngine.MapMatchesToUtf8ByteRanges(text, matches);

        editor.IndicatorCurrent = ScintillaEditorFactory.MarkIndicatorIndex;
        foreach (var (byteStart, byteLength) in byteRanges)
        {
            if (byteLength > 0)
            {
                editor.IndicatorFillRange(byteStart, byteLength);
            }
        }

        return matches.Count;
    }

    public void ClearMarks(Scintilla editor)
    {
        editor.IndicatorCurrent = ScintillaEditorFactory.MarkIndicatorIndex;
        editor.IndicatorClearRange(0, editor.TextLength);
    }

    public void SelectCharRange(Scintilla editor, string text, int charIndex, int charLength)
    {
        var clampedStart = Math.Clamp(charIndex, 0, text.Length);
        var clampedEnd = Math.Clamp(charIndex + charLength, clampedStart, text.Length);

        var span = text.AsSpan();
        var byteStart = Encoding.UTF8.GetByteCount(span.Slice(0, clampedStart));
        var byteLength = Encoding.UTF8.GetByteCount(span.Slice(clampedStart, clampedEnd - clampedStart));

        editor.SetSelection(byteStart + byteLength, byteStart);
        editor.ScrollCaret();
    }

    private static FindNavigationResult FindNextNative(Scintilla editor, SearchOptions options)
    {
        var pattern = GetLiteralPattern(options);
        if (string.IsNullOrEmpty(pattern))
        {
            return new FindNavigationResult(false);
        }

        var docLen = editor.TextLength;
        var startByte = Math.Max(editor.SelectionStart, editor.SelectionEnd);
        editor.SearchFlags = BuildNativeSearchFlags(options);

        editor.TargetStart = Math.Clamp(startByte, 0, docLen);
        editor.TargetEnd = docLen;
        var found = editor.SearchInTarget(pattern);

        if (found < 0 && options.WrapAround && startByte > 0)
        {
            editor.TargetStart = 0;
            editor.TargetEnd = docLen;
            found = editor.SearchInTarget(pattern);
        }

        if (found < 0)
        {
            return new FindNavigationResult(false);
        }

        var matchStart = editor.TargetStart;
        var matchEnd = editor.TargetEnd;
        editor.SetSelection(matchEnd, matchStart);
        editor.ScrollCaret();

        return BuildNativeNavigationResult(editor, pattern, options, matchStart);
    }

    private static FindNavigationResult FindPreviousNative(Scintilla editor, SearchOptions options)
    {
        var pattern = GetLiteralPattern(options);
        if (string.IsNullOrEmpty(pattern))
        {
            return new FindNavigationResult(false);
        }

        var docLen = editor.TextLength;
        var startByte = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        editor.SearchFlags = BuildNativeSearchFlags(options);

        var found = -1;
        if (startByte > 0)
        {
            editor.TargetStart = Math.Clamp(startByte, 0, docLen);
            editor.TargetEnd = 0;
            found = editor.SearchInTarget(pattern);
        }

        if (found < 0 && options.WrapAround && startByte < docLen)
        {
            editor.TargetStart = docLen;
            editor.TargetEnd = 0;
            found = editor.SearchInTarget(pattern);
        }

        if (found < 0)
        {
            return new FindNavigationResult(false);
        }

        var matchStart = editor.TargetStart;
        var matchEnd = editor.TargetEnd;
        editor.SetSelection(matchEnd, matchStart);
        editor.ScrollCaret();

        return BuildNativeNavigationResult(editor, pattern, options, matchStart);
    }

    private static FindNavigationResult BuildNativeNavigationResult(
        Scintilla editor,
        string pattern,
        SearchOptions options,
        int matchStartByte)
    {
        var docLen = editor.TextLength;
        if (docLen > MaxBytesForOrdinalCount)
        {
            return new FindNavigationResult(true);
        }

        editor.SearchFlags = BuildNativeSearchFlags(options);
        var pos = 0;
        var total = 0;
        var current = 0;

        while (pos < docLen)
        {
            editor.TargetStart = pos;
            editor.TargetEnd = docLen;
            var found = editor.SearchInTarget(pattern);
            if (found < 0 || editor.TargetEnd <= editor.TargetStart)
            {
                break;
            }

            total++;
            if (editor.TargetStart == matchStartByte)
            {
                current = total;
            }

            pos = editor.TargetEnd;
        }

        return new FindNavigationResult(true, current, total);
    }

    private static FindNavigationResult BuildRegexNavigationResult(string text, int matchCharIndex, SearchOptions options)
    {
        if (text.Length > MaxBytesForOrdinalCount / 2)
        {
            return new FindNavigationResult(true);
        }

        var regex = SearchEngine.BuildRegex(options);
        var total = 0;
        var current = 0;

        foreach (System.Text.RegularExpressions.Match m in regex.Matches(text))
        {
            if (!m.Success)
            {
                continue;
            }

            total++;
            if (m.Index == matchCharIndex)
            {
                current = total;
            }
        }

        return new FindNavigationResult(true, current, total);
    }

    private static string GetLiteralPattern(SearchOptions options)
    {
        return options.Mode == SearchMode.Extended
            ? SearchEngine.UnescapeExtended(options.Pattern)
            : options.Pattern;
    }

    private static SearchFlags BuildNativeSearchFlags(SearchOptions options)
    {
        var flags = SearchFlags.None;
        if (options.MatchCase)
        {
            flags |= SearchFlags.MatchCase;
        }

        if (options.WholeWord)
        {
            flags |= SearchFlags.WholeWord;
        }

        return flags;
    }

    private static int BytePosToCharIndex(Scintilla editor, int bytePos)
    {
        if (bytePos <= 0)
        {
            return 0;
        }

        return ScintillaEditorFactory.CountUtf16CodeUnits(editor, 0, bytePos);
    }
}
