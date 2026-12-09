using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class SearchEngineTests
{
    [Fact]
    public void FindAllLocatesMatchesWithAccurateLineAndColumn()
    {
        const string text = "alpha beta\r\ngamma alpha\nALPHA delta";
        var matches = SearchEngine.FindAll("t1", "new 1", text, new SearchOptions("alpha", SearchMode.Normal, MatchCase: false));

        Assert.Equal(3, matches.Count);
        Assert.Equal((1, 1), (matches[0].LineNumber, matches[0].Column));
        Assert.Equal((2, 7), (matches[1].LineNumber, matches[1].Column));
        Assert.Equal((3, 1), (matches[2].LineNumber, matches[2].Column));
    }

    [Fact]
    public void RegexReplaceAllSupportsCaptureGroups()
    {
        const string text = "id=10, id=20";
        var (updated, count) = SearchEngine.ReplaceAll(
            text,
            "ID:$1",
            new SearchOptions(@"id=(\d+)", SearchMode.Regex, MatchCase: true));

        Assert.Equal(2, count);
        Assert.Equal("ID:10, ID:20", updated);
    }

    [Fact]
    public void ExtendedModeHandlesNewlineAndTabEscapes()
    {
        const string text = "a\tb\nc";
        var (updated, count) = SearchEngine.ReplaceAll(
            text,
            " | ",
            new SearchOptions(@"\t", SearchMode.Extended));

        Assert.Equal(1, count);
        Assert.Equal("a | b\nc", updated);
    }
}
