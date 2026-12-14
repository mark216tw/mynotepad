using MyNotepad.Models;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class LanguageAndThemeTests
{
    [Theory]
    [InlineData("notes.txt", "text")]
    [InlineData("config.json", "json")]
    [InlineData("app.csproj", "xml")]
    [InlineData("index.html", "xml")]
    [InlineData("docker-compose.yml", "yaml")]
    [InlineData("query.sql", "sql")]
    [InlineData("index.tsx", "javascript")]
    [InlineData("script.py", "python")]
    [InlineData("Program.cs", "csharp")]
    [InlineData("main.cpp", "cpp")]
    [InlineData("Main.java", "java")]
    [InlineData("App.kt", "java")]
    [InlineData("server.go", "go")]
    [InlineData("lib.rs", "rust")]
    [InlineData("index.php", "php")]
    [InlineData("style.scss", "css")]
    [InlineData("README.md", "markdown")]
    [InlineData(".gitignore", "ini")]
    [InlineData(".env", "ini")]
    [InlineData("deploy.sh", "shell")]
    [InlineData("Dockerfile", "shell")]
    [InlineData("build.bat", "batch")]
    [InlineData("setup.ps1", "powershell")]
    [InlineData("unknown.xyz", "text")]
    [InlineData(null, "text")]
    public void DetectFromFilePathReturnsExpectedLanguage(string? path, string expectedId)
    {
        Assert.Equal(expectedId, LanguageService.DetectFromFilePath(path));
    }

    [Fact]
    public void ThemeServiceProvidesTenThemeColorsSupportingLightAndDark()
    {
        Assert.Equal(10, ThemeService.ThemeColors.Length);

        foreach (var color in ThemeService.ThemeColors)
        {
            var light = ThemeService.Resolve("Light", color.Id);
            var dark = ThemeService.Resolve("Dark", color.Id);

            Assert.False(light.IsDark);
            Assert.True(dark.IsDark);
            Assert.Equal(color.Id, light.ThemeColorId);
            Assert.Equal(color.Id, dark.ThemeColorId);
            Assert.Equal(color.LightAccent, light.TabAccent);
            Assert.Equal(color.DarkAccent, dark.TabAccent);
        }
    }

    [Theory]
    [InlineData("csharp", "//")]
    [InlineData("javascript", "//")]
    [InlineData("python", "#")]
    [InlineData("yaml", "#")]
    [InlineData("powershell", "#")]
    [InlineData("sql", "--")]
    [InlineData("batch", "REM")]
    [InlineData("text", "//")]
    [InlineData(null, "//")]
    public void GetLineCommentPrefixReturnsExpectedToken(string? languageId, string expectedPrefix)
    {
        Assert.Equal(expectedPrefix, LanguageService.GetLineCommentPrefix(languageId));
    }

    [Fact]
    public void AppSettingsDefaultsMatchSpecification()
    {
        var settings = new AppSettings();
        Assert.Equal("System", settings.DisplayMode);
        Assert.Equal("classic-blue", settings.ThemeColor);
        Assert.Contains(settings.FontFamily, new[] { "Cascadia Mono", "Consolas", "Courier New" });
        Assert.Equal(AppSettings.DetectDefaultFontFamily(), settings.FontFamily);
    }
}
