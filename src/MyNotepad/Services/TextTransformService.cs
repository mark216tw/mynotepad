using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace MyNotepad.Services;

public static partial class TextTransformService
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly JsonSerializerOptions MinifiedJsonOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [GeneratedRegex(@"https?://[^\s<>""'{}|\\^`\[\]\u3000-\u303F\u4E00-\u9FFF\uFF00-\uFFEF]+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex UrlRegex();

    public static string SortLines(string text, bool descending = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var (lines, eol, hasTrailingEol) = SplitLinesPreservingEol(text);
        var comparison = StringComparer.CurrentCultureIgnoreCase;
        var sorted = descending
            ? lines.OrderByDescending(l => l, comparison).ToList()
            : lines.OrderBy(l => l, comparison).ToList();

        return JoinLinesPreservingEol(sorted, eol, hasTrailingEol);
    }

    public static string RemoveDuplicateLines(string text, bool ignoreCase = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var (lines, eol, hasTrailingEol) = SplitLinesPreservingEol(text);
        var seen = new HashSet<string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var unique = new List<string>(lines.Count);

        foreach (var line in lines)
        {
            if (seen.Add(line))
            {
                unique.Add(line);
            }
        }

        return JoinLinesPreservingEol(unique, eol, hasTrailingEol);
    }

    public static string RemoveBlankLines(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var (lines, eol, hasTrailingEol) = SplitLinesPreservingEol(text);
        var nonBlank = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        return JoinLinesPreservingEol(nonBlank, eol, hasTrailingEol);
    }

    public static string TrimTrailingWhitespace(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var (lines, eol, hasTrailingEol) = SplitLinesPreservingEol(text);
        var trimmed = lines.Select(l => l.TrimEnd(' ', '\t')).ToList();
        return JoinLinesPreservingEol(trimmed, eol, hasTrailingEol);
    }

    public static string ToggleLineComments(string text, string commentPrefix)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(commentPrefix))
        {
            return text;
        }

        var prefix = commentPrefix.Trim();
        var (lines, eol, hasTrailingEol) = SplitLinesPreservingEol(text);

        var nonBlankLines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (nonBlankLines.Count == 0)
        {
            return text;
        }

        var allCommented = nonBlankLines.All(l =>
        {
            var trimmedStart = l.TrimStart(' ', '\t');
            return trimmedStart.StartsWith(prefix, StringComparison.Ordinal);
        });

        var result = new List<string>(lines.Count);
        if (allCommented)
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    result.Add(line);
                    continue;
                }

                var indentLen = GetLeadingWhitespaceLength(line);
                var afterIndent = line[indentLen..];
                if (afterIndent.StartsWith(prefix + " ", StringComparison.Ordinal))
                {
                    result.Add(string.Concat(line.AsSpan(0, indentLen), afterIndent.AsSpan(prefix.Length + 1)));
                }
                else if (afterIndent.StartsWith(prefix, StringComparison.Ordinal))
                {
                    result.Add(string.Concat(line.AsSpan(0, indentLen), afterIndent.AsSpan(prefix.Length)));
                }
                else
                {
                    result.Add(line);
                }
            }
        }
        else
        {
            var minIndent = nonBlankLines.Min(GetLeadingWhitespaceLength);
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    result.Add(line);
                    continue;
                }

                var insertAt = Math.Min(minIndent, line.Length);
                result.Add($"{line[..insertAt]}{prefix} {line[insertAt..]}");
            }
        }

        return JoinLinesPreservingEol(result, eol, hasTrailingEol);
    }

    private static int GetLeadingWhitespaceLength(string line)
    {
        var i = 0;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
        {
            i++;
        }

        return i;
    }

    public static bool TryFormatJson(string text, out string formatted, out string? error)
    {
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });

            formatted = JsonSerializer.Serialize(doc.RootElement, PrettyJsonOptions);
            error = null;
            return true;
        }
        catch (JsonException ex)
        {
            formatted = text;
            error = ex.Message;
            return false;
        }
    }

    public static bool TryMinifyJson(string text, out string minified, out string? error)
    {
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });

            minified = JsonSerializer.Serialize(doc.RootElement, MinifiedJsonOptions);
            error = null;
            return true;
        }
        catch (JsonException ex)
        {
            minified = text;
            error = ex.Message;
            return false;
        }
    }

    public static bool TryFormatXml(string text, out string formatted, out string? error)
    {
        try
        {
            var doc = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
            var settings = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                OmitXmlDeclaration = doc.Declaration is null,
                NewLineChars = DetectEol(text)
            };

            var sb = new StringBuilder();
            using (var writer = XmlWriter.Create(sb, settings))
            {
                // Re-parse without PreserveWhitespace so indentation is normalized cleanly
                var cleanDoc = XDocument.Parse(text, LoadOptions.None);
                cleanDoc.Save(writer);
            }

            formatted = sb.ToString();
            error = null;
            return true;
        }
        catch (XmlException ex)
        {
            formatted = text;
            error = ex.Message;
            return false;
        }
    }

    public static bool TryMinifyXml(string text, out string minified, out string? error)
    {
        try
        {
            var doc = XDocument.Parse(text, LoadOptions.None);
            var declaration = doc.Declaration is not null ? doc.Declaration.ToString() : string.Empty;
            minified = declaration + doc.ToString(SaveOptions.DisableFormatting);
            error = null;
            return true;
        }
        catch (XmlException ex)
        {
            minified = text;
            error = ex.Message;
            return false;
        }
    }

    public static bool TryExtractUrlAtOffset(string lineText, int charIndex, out string url)
    {
        url = string.Empty;
        if (string.IsNullOrEmpty(lineText) || charIndex < 0 || charIndex > lineText.Length)
        {
            return false;
        }

        foreach (Match match in UrlRegex().Matches(lineText))
        {
            var cleaned = TrimTrailingUrlPunctuation(match.Value);
            var start = match.Index;
            var end = start + cleaned.Length;
            if (charIndex >= start && charIndex <= end && Uri.TryCreate(cleaned, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                url = cleaned;
                return true;
            }
        }

        return false;
    }

    private static string TrimTrailingUrlPunctuation(string raw)
    {
        var end = raw.Length;
        while (end > 0)
        {
            var c = raw[end - 1];
            if (c is '.' or ',' or ';' or ':' or '!' or '?' or '。' or '，' or '；' or '！' or '？')
            {
                end--;
                continue;
            }

            if (c == ')' && raw[..end].Count(ch => ch == '(') < raw[..end].Count(ch => ch == ')'))
            {
                end--;
                continue;
            }

            break;
        }

        return raw[..end];
    }

    private static string DetectEol(string text)
    {
        if (text.Contains("\r\n", StringComparison.Ordinal))
        {
            return "\r\n";
        }

        if (text.Contains('\n'))
        {
            return "\n";
        }

        if (text.Contains('\r'))
        {
            return "\r";
        }

        return Environment.NewLine;
    }

    private static (List<string> Lines, string Eol, bool HasTrailingEol) SplitLinesPreservingEol(string text)
    {
        var eol = DetectEol(text);
        var hasTrailingEol = text.EndsWith("\r\n", StringComparison.Ordinal)
            || text.EndsWith('\n')
            || text.EndsWith('\r');

        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var rawLines = normalized.Split('\n').ToList();
        if (hasTrailingEol && rawLines.Count > 0 && rawLines[^1].Length == 0)
        {
            rawLines.RemoveAt(rawLines.Count - 1);
        }

        return (rawLines, eol, hasTrailingEol);
    }

    private static string JoinLinesPreservingEol(List<string> lines, string eol, bool hasTrailingEol)
    {
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        var joined = string.Join(eol, lines);
        return hasTrailingEol ? joined + eol : joined;
    }
}
