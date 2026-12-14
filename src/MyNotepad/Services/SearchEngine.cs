using System.Text;
using System.Text.RegularExpressions;

namespace MyNotepad.Services;

public enum SearchMode
{
    Normal,
    Extended,
    Regex
}

public sealed record SearchOptions(
    string Pattern,
    SearchMode Mode = SearchMode.Normal,
    bool MatchCase = false,
    bool WholeWord = false,
    bool WrapAround = true);

public sealed record SearchMatch(
    string TabId,
    string TabTitle,
    int LineNumber,
    int Column,
    int CharIndex,
    int Length,
    string LinePreview);

public static class SearchEngine
{
    public static string UnescapeExtended(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        var sb = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            if (input[i] == '\\' && i + 1 < input.Length)
            {
                i++;
                switch (input[i])
                {
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case 't':
                        sb.Append('\t');
                        break;
                    case '0':
                        sb.Append('\0');
                        break;
                    case '\\':
                        sb.Append('\\');
                        break;
                    default:
                        sb.Append('\\').Append(input[i]);
                        break;
                }
            }
            else
            {
                sb.Append(input[i]);
            }
        }

        return sb.ToString();
    }

    public static Regex BuildRegex(SearchOptions options, bool rightToLeft = false)
    {
        var rawPattern = options.Mode switch
        {
            SearchMode.Normal => Regex.Escape(options.Pattern),
            SearchMode.Extended => Regex.Escape(UnescapeExtended(options.Pattern)),
            SearchMode.Regex => options.Pattern,
            _ => Regex.Escape(options.Pattern)
        };

        if (options.WholeWord)
        {
            rawPattern = $@"\b(?:{rawPattern})\b";
        }

        var regexOptions = RegexOptions.Multiline;
        if (!options.MatchCase)
        {
            regexOptions |= RegexOptions.IgnoreCase;
        }

        if (rightToLeft)
        {
            regexOptions |= RegexOptions.RightToLeft;
        }

        return new Regex(rawPattern, regexOptions, TimeSpan.FromSeconds(5));
    }

    public static List<SearchMatch> FindAll(string tabId, string tabTitle, string text, SearchOptions options)
    {
        var results = new List<SearchMatch>();
        if (string.IsNullOrEmpty(options.Pattern) || string.IsNullOrEmpty(text))
        {
            return results;
        }

        var regex = BuildRegex(options);
        var lineStarts = BuildLineStartIndex(text);

        foreach (Match match in regex.Matches(text))
        {
            if (!match.Success)
            {
                continue;
            }

            var lineIdx = FindLineIndex(lineStarts, match.Index);
            var lineStart = lineStarts[lineIdx];
            var lineEnd = lineIdx + 1 < lineStarts.Count ? lineStarts[lineIdx + 1] : text.Length;
            while (lineEnd > lineStart && (text[lineEnd - 1] == '\r' || text[lineEnd - 1] == '\n'))
            {
                lineEnd--;
            }

            var previewLength = Math.Min(200, lineEnd - lineStart);
            var preview = text.Substring(lineStart, previewLength);

            results.Add(new SearchMatch(
                TabId: tabId,
                TabTitle: tabTitle,
                LineNumber: lineIdx + 1,
                Column: (match.Index - lineStart) + 1,
                CharIndex: match.Index,
                Length: match.Length,
                LinePreview: preview));
        }

        return results;
    }

    public static (int Index, int Length)? FindNext(string text, int startIndex, SearchOptions options)
    {
        if (string.IsNullOrEmpty(options.Pattern) || string.IsNullOrEmpty(text))
        {
            return null;
        }

        var regex = BuildRegex(options);
        var clampedStart = Math.Clamp(startIndex, 0, text.Length);

        var match = regex.Match(text, clampedStart);
        if (match.Success)
        {
            return (match.Index, match.Length);
        }

        if (options.WrapAround && clampedStart > 0)
        {
            match = regex.Match(text, 0);
            if (match.Success)
            {
                return (match.Index, match.Length);
            }
        }

        return null;
    }

    public static (int Index, int Length)? FindPrevious(string text, int startIndex, SearchOptions options)
    {
        if (string.IsNullOrEmpty(options.Pattern) || string.IsNullOrEmpty(text))
        {
            return null;
        }

        var regex = BuildRegex(options, rightToLeft: true);
        var clampedStart = Math.Clamp(startIndex, 0, text.Length);

        var match = regex.Match(text, clampedStart);
        if (match.Success)
        {
            return (match.Index, match.Length);
        }

        if (options.WrapAround && clampedStart < text.Length)
        {
            match = regex.Match(text, text.Length);
            if (match.Success)
            {
                return (match.Index, match.Length);
            }
        }

        return null;
    }

    public static List<(int ByteStart, int ByteLength)> MapMatchesToUtf8ByteRanges(
        string text,
        IReadOnlyList<SearchMatch> matches)
    {
        var result = new List<(int ByteStart, int ByteLength)>(matches.Count);
        if (matches.Count == 0 || text.Length == 0)
        {
            return result;
        }

        var textSpan = text.AsSpan();
        var currentCharPos = 0;
        var currentBytePos = 0;

        foreach (var match in matches)
        {
            var start = Math.Clamp(match.CharIndex, 0, text.Length);
            var end = Math.Clamp(match.CharIndex + match.Length, start, text.Length);

            if (start >= currentCharPos)
            {
                currentBytePos += Encoding.UTF8.GetByteCount(textSpan.Slice(currentCharPos, start - currentCharPos));
                currentCharPos = start;
            }
            else
            {
                currentBytePos = Encoding.UTF8.GetByteCount(textSpan.Slice(0, start));
                currentCharPos = start;
            }

            var byteStart = currentBytePos;
            var byteLength = Encoding.UTF8.GetByteCount(textSpan.Slice(start, end - start));
            currentBytePos += byteLength;
            currentCharPos = end;

            result.Add((byteStart, byteLength));
        }

        return result;
    }

    public static (string UpdatedText, int Count) ReplaceAll(string text, string replacement, SearchOptions options)
    {
        if (string.IsNullOrEmpty(options.Pattern) || string.IsNullOrEmpty(text))
        {
            return (text, 0);
        }

        var regex = BuildRegex(options);
        var actualReplacement = options.Mode switch
        {
            SearchMode.Extended => UnescapeExtended(replacement),
            SearchMode.Normal => replacement.Replace("$", "$$"),
            SearchMode.Regex => replacement,
            _ => replacement
        };

        var count = 0;
        var updated = regex.Replace(text, m =>
        {
            count++;
            return options.Mode == SearchMode.Regex
                ? m.Result(actualReplacement)
                : options.Mode == SearchMode.Extended
                    ? actualReplacement
                    : replacement;
        });

        return (updated, count);
    }

    private static List<int> BuildLineStartIndex(string text)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                starts.Add(i + 1);
            }
            else if (text[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }

        return starts;
    }

    private static int FindLineIndex(List<int> lineStarts, int charIndex)
    {
        var idx = lineStarts.BinarySearch(charIndex);
        if (idx >= 0)
        {
            return idx;
        }

        return Math.Max(0, (~idx) - 1);
    }
}
