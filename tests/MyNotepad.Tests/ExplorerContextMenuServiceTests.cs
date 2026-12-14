using Microsoft.Win32;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class ExplorerContextMenuServiceTests : IDisposable
{
    private readonly string _testKeyPath = $@"Software\MyNotepad_Test_{Guid.NewGuid():N}";

    [Fact]
    public void BuildCommandAndIconValueFormatPathsWithQuotes()
    {
        var exePath = @"C:\Program Files\My Notepad\mynotepad.exe";

        Assert.Equal("\"C:\\Program Files\\My Notepad\\mynotepad.exe\" \"%1\"", ExplorerContextMenuService.BuildCommand(exePath));
        Assert.Equal("\"C:\\Program Files\\My Notepad\\mynotepad.exe\",0", ExplorerContextMenuService.BuildIconValue(exePath));
    }

    [Fact]
    public void ExtractExecutablePathParsesQuotedAndUnquotedCommands()
    {
        Assert.Equal(
            @"C:\Program Files\My Notepad\mynotepad.exe",
            ExplorerContextMenuService.ExtractExecutablePath("\"C:\\Program Files\\My Notepad\\mynotepad.exe\" \"%1\""));

        Assert.Equal(
            @"D:\Tools\mynotepad.exe",
            ExplorerContextMenuService.ExtractExecutablePath(@"D:\Tools\mynotepad.exe %1"));

        Assert.Null(ExplorerContextMenuService.ExtractExecutablePath("   "));
        Assert.Null(ExplorerContextMenuService.ExtractExecutablePath(null));
    }

    [Fact]
    public void RegisterAndUnregisterRoundTripInIsolatedRegistryKey()
    {
        var service = new ExplorerContextMenuService(_testKeyPath);
        var exeA = @"D:\Apps\mynotepad\mynotepad.exe";
        var exeB = @"E:\Portable\mynotepad.exe";

        Assert.False(service.IsRegistered());
        Assert.False(service.IsRegisteredForExecutable(exeA));

        service.Register(exeA, notifyShell: false);

        Assert.True(service.IsRegistered());
        Assert.Equal(exeA, service.GetRegisteredExecutablePath());
        Assert.True(service.IsRegisteredForExecutable(exeA));
        Assert.False(service.IsRegisteredForExecutable(exeB));

        using (var shellKey = Registry.CurrentUser.OpenSubKey(_testKeyPath))
        {
            Assert.NotNull(shellKey);
            Assert.Equal(ExplorerContextMenuService.MenuDisplayText, shellKey!.GetValue(null));
            Assert.Equal($"\"{exeA}\",0", shellKey.GetValue("Icon"));
            Assert.Equal("Player", shellKey.GetValue("MultiSelectModel"));
        }

        // Re-registering updates to new path
        service.Register(exeB, notifyShell: false);
        Assert.True(service.IsRegisteredForExecutable(exeB));
        Assert.False(service.IsRegisteredForExecutable(exeA));

        // Unregister removes cleanly
        service.Unregister(notifyShell: false);
        Assert.False(service.IsRegistered());
        Assert.Null(service.GetRegisteredExecutablePath());
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_testKeyPath, throwOnMissingSubKey: false);
    }
}
