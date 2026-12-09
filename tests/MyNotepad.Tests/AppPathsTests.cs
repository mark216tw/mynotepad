using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class AppPathsTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"mynotepad_test_{Guid.NewGuid():N}");

    [Fact]
    public void DefaultsToLocalAppDataWhenNoPortableMarkersExist()
    {
        var baseDir = Path.Combine(_tempRoot, "app");
        var localAppData = Path.Combine(_tempRoot, "local");
        Directory.CreateDirectory(baseDir);

        var paths = new AppPaths(baseDir, localAppData);

        Assert.False(paths.IsPortable);
        Assert.Equal(Path.Combine(localAppData, "mynotepad"), paths.DataDirectory);
    }

    [Fact]
    public void UsesPortableModeWhenFlagFileExists()
    {
        var baseDir = Path.Combine(_tempRoot, "app_flag");
        Directory.CreateDirectory(baseDir);
        File.WriteAllText(Path.Combine(baseDir, "portable.flag"), string.Empty);

        var paths = new AppPaths(baseDir, Path.Combine(_tempRoot, "local"));

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(baseDir, "data"), paths.DataDirectory);
    }

    [Fact]
    public void UsesPortableModeWhenDataFolderExists()
    {
        var baseDir = Path.Combine(_tempRoot, "app_data");
        Directory.CreateDirectory(Path.Combine(baseDir, "data"));

        var paths = new AppPaths(baseDir, Path.Combine(_tempRoot, "local"));

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(baseDir, "data"), paths.DataDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
