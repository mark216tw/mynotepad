using MyNotepad.Models;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class SessionServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"mynotepad_sess_{Guid.NewGuid():N}");

    [Fact]
    public void SaveAndLoadSessionWithBackupsRoundTripsCleanly()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var tabId = Guid.NewGuid().ToString("N");
        service.SaveBackup(tabId, "暫存未存檔的文字內容\r\nLine 2");

        var state = new SessionState
        {
            ActiveTabIndex = 0,
            NextUntitledNumber = 3,
            Tabs =
            [
                new SessionTabRecord
                {
                    Id = tabId,
                    Title = "new 1",
                    IsDirty = true,
                    HasBackup = true,
                    CaretPosition = 12,
                    FirstVisibleLine = 1,
                    EncodingName = "UTF-8",
                    EolMode = "CRLF",
                    LanguageId = "json"
                }
            ]
        };

        service.SaveSession(state);

        var loaded = service.LoadSession();
        Assert.Single(loaded.Tabs);
        Assert.Equal(3, loaded.NextUntitledNumber);
        Assert.Equal(12, loaded.Tabs[0].CaretPosition);
        Assert.Equal("暫存未存檔的文字內容\r\nLine 2", service.ReadBackup(tabId));
    }

    [Fact]
    public void ClosedTabRingBufferSupportsRestoreAndEvictsOldest()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);
        var closedTabs = new List<ClosedTabRecord>();

        for (var i = 1; i <= 25; i++)
        {
            var doc = new TabDocument
            {
                Title = $"new {i}",
                IsDirty = true
            };
            service.RecordClosedTab(doc, $"content-{i}", closedTabs);
        }

        Assert.Equal(20, closedTabs.Count);

        var (record, content) = service.PopClosedTab(closedTabs);
        Assert.NotNull(record);
        Assert.Equal("new 25", record!.Title);
        Assert.Equal("content-25", content);
        Assert.Equal(19, closedTabs.Count);
    }

    [Fact]
    public void SaveAndLoadSettingsPreservesEditorZoom()
    {
        var paths = new AppPaths(_tempRoot, _tempRoot);
        var service = new SessionService(paths);

        var settings = new AppSettings
        {
            FontFamily = "Courier New",
            FontSize = 11f,
            EditorZoom = 4
        };

        service.SaveSettings(settings);

        var loaded = service.LoadSettings();
        Assert.Equal(4, loaded.EditorZoom);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
