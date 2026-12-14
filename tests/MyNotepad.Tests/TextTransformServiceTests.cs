using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class TextTransformServiceTests
{
    [Fact]
    public void SortLines_AscendingAndDescending_PreservesEol()
    {
        var input = "banana\r\nApple\r\ncherry\r\n";

        var asc = TextTransformService.SortLines(input, descending: false);
        var desc = TextTransformService.SortLines(input, descending: true);

        Assert.Equal("Apple\r\nbanana\r\ncherry\r\n", asc);
        Assert.Equal("cherry\r\nbanana\r\nApple\r\n", desc);
    }

    [Fact]
    public void RemoveDuplicateLines_PreservesFirstOccurrenceOrder()
    {
        var input = "b\na\nb\nc\na";
        var result = TextTransformService.RemoveDuplicateLines(input);
        Assert.Equal("b\na\nc", result);
    }

    [Fact]
    public void RemoveBlankLines_RemovesEmptyAndWhitespaceOnlyLines()
    {
        var input = "first\n\n   \t \nsecond\n";
        var result = TextTransformService.RemoveBlankLines(input);
        Assert.Equal("first\nsecond\n", result);
    }

    [Fact]
    public void TrimTrailingWhitespace_RemovesTrailingSpacesAndTabsOnly()
    {
        var input = "  keep leading   \t\r\nline2  ";
        var result = TextTransformService.TrimTrailingWhitespace(input);
        Assert.Equal("  keep leading\r\nline2", result);
    }

    [Fact]
    public void FormatAndMinifyJson_PreservesTraditionalChineseCharacters()
    {
        var input = "{\"name\":\"測試筆記\",\"count\":2}";

        Assert.True(TextTransformService.TryFormatJson(input, out var formatted, out var err));
        Assert.Null(err);
        Assert.Contains("\"name\": \"測試筆記\"", formatted);
        Assert.Contains('\n', formatted);

        Assert.True(TextTransformService.TryMinifyJson(formatted, out var minified, out var minErr));
        Assert.Null(minErr);
        Assert.Equal(input, minified);
    }

    [Fact]
    public void FormatJson_InvalidJson_ReturnsFalseWithError()
    {
        Assert.False(TextTransformService.TryFormatJson("{invalid", out _, out var err));
        Assert.False(string.IsNullOrWhiteSpace(err));
    }

    [Fact]
    public void FormatAndMinifyXml_RoundTripsCleanly()
    {
        var input = "<root><item id=\"1\">哈囉</item></root>";

        Assert.True(TextTransformService.TryFormatXml(input, out var formatted, out var err));
        Assert.Null(err);
        Assert.Contains("  <item id=\"1\">哈囉</item>", formatted);

        Assert.True(TextTransformService.TryMinifyXml(formatted, out var minified, out var minErr));
        Assert.Null(minErr);
        Assert.Equal(input, minified);
    }

    [Fact]
    public void TryExtractUrlAtOffset_TrimsTrailingPunctuationAndParentheses()
    {
        var line = "請參考 (https://example.com/docs?q=1)，謝謝。";
        var urlIndex = line.IndexOf("https://", StringComparison.Ordinal) + 10;

        Assert.True(TextTransformService.TryExtractUrlAtOffset(line, urlIndex, out var url));
        Assert.Equal("https://example.com/docs?q=1", url);

        Assert.False(TextTransformService.TryExtractUrlAtOffset(line, 1, out _));
    }

    [Fact]
    public void ToggleLineComments_CommentsAndUncommentsPreservingIndentation()
    {
        var input = "    var a = 1;\r\n    var b = 2;\r\n";
        var commented = TextTransformService.ToggleLineComments(input, "//");
        Assert.Equal("    // var a = 1;\r\n    // var b = 2;\r\n", commented);

        var uncommented = TextTransformService.ToggleLineComments(commented, "//");
        Assert.Equal(input, uncommented);
    }

    [Fact]
    public void ToggleLineComments_SkipsBlankLinesAndSupportsHashPrefix()
    {
        var input = "  x = 1\n\n    y = 2";
        var commented = TextTransformService.ToggleLineComments(input, "#");
        Assert.Equal("  # x = 1\n\n  #   y = 2", commented);

        var uncommented = TextTransformService.ToggleLineComments(commented, "#");
        Assert.Equal(input, uncommented);
    }
}
