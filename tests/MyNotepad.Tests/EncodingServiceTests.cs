using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class EncodingServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"mynotepad_enc_{Guid.NewGuid():N}");

    public EncodingServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Theory]
    [InlineData("UTF-8", "Hello 世界\r\n第二行", "CRLF")]
    [InlineData("UTF-8-BOM", "繁體中文測試\nLine 2", "LF")]
    [InlineData("UTF-16 LE", "Unicode LE 測試\r\nLine 2", "CRLF")]
    [InlineData("UTF-16 BE", "Unicode BE 測試\nLine 2", "LF")]
    [InlineData("Big5", "繁體中文 Big5 編碼測試\r\n第二行", "CRLF")]
    public void WriteAndReadRoundTripPreservesContentAndEncoding(string encodingName, string content, string expectedEol)
    {
        var path = Path.Combine(_tempDir, $"{encodingName.Replace(' ', '_')}.txt");

        EncodingService.WriteFile(path, content, encodingName);
        var result = EncodingService.ReadFile(path);

        Assert.Equal(content, result.Content);
        Assert.Equal(expectedEol, result.EolMode);
        if (encodingName != "Big5")
        {
            Assert.Equal(encodingName, result.EncodingName);
        }
    }

    [Fact]
    public void ConvertEolConvertsBetweenModes()
    {
        const string input = "a\r\nb\nc\rd";

        Assert.Equal("a\nb\nc\nd", EncodingService.ConvertEol(input, "LF"));
        Assert.Equal("a\r\nb\r\nc\r\nd", EncodingService.ConvertEol(input, "CRLF"));
        Assert.Equal("a\rb\rc\rd", EncodingService.ConvertEol(input, "CR"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
