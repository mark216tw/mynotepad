using MyNotepad.Models;
using MyNotepad.Services;
using Xunit;

namespace MyNotepad.Tests;

public sealed class DocumentWorkspaceTests
{
    [Fact]
    public void TogglePinGroupsPinnedTabsAtFrontAndPreservesActiveTab()
    {
        var ws = new DocumentWorkspace();
        var t1 = ws.CreateUntitled("a");
        var t2 = ws.CreateUntitled("b");
        var t3 = ws.CreateUntitled("c");
        ws.ActiveTabIndex = 1; // t2

        Assert.True(ws.TogglePin(2)); // pin t3

        Assert.Equal([t3, t1, t2], ws.Tabs);
        Assert.Same(t2, ws.ActiveTab);
        Assert.True(t3.IsPinned);
    }

    [Fact]
    public void ReorderUpdatesActiveTabIndex()
    {
        var ws = new DocumentWorkspace();
        var t1 = ws.CreateUntitled("a");
        var t2 = ws.CreateUntitled("b");
        var t3 = ws.CreateUntitled("c");
        ws.ActiveTabIndex = 0; // t1

        Assert.True(ws.Reorder(0, 2));

        Assert.Equal([t2, t3, t1], ws.Tabs);
        Assert.Equal(2, ws.ActiveTabIndex);
        Assert.Same(t1, ws.ActiveTab);
    }

    [Fact]
    public void EvictableEditorsSelectsLeastRecentlyUsedCleanNamedTabsOnly()
    {
        var ws = new DocumentWorkspace();
        var active = new TabDocument { Id = "active", Title = "active.txt", FilePath = @"C:\active.txt" };
        var oldClean = new TabDocument { Id = "old", Title = "old.txt", FilePath = @"C:\old.txt" };
        var recentClean = new TabDocument { Id = "recent", Title = "recent.txt", FilePath = @"C:\recent.txt" };
        var dirtyNamed = new TabDocument { Id = "dirty", Title = "dirty.txt", FilePath = @"C:\dirty.txt", IsDirty = true };
        var untitled = new TabDocument { Id = "untitled", Title = "new 1" };

        ws.AddTab(active);
        ws.AddTab(oldClean);
        ws.AddTab(recentClean);
        ws.AddTab(dirtyNamed);
        ws.AddTab(untitled);
        ws.ActiveTabIndex = 0;

        ws.TouchTab(oldClean);
        ws.TouchTab(recentClean);
        ws.TouchTab(active);

        var evictable = ws.GetEvictableEditorTabs(
            maxMaterializedCleanEditors: 1,
            isMaterialized: _ => true);

        Assert.Single(evictable);
        Assert.Equal("old", evictable[0].Id);
    }

    [Fact]
    public void TryReplaceSingleEmptyTabReplacesOnlyPristineUntitledTab()
    {
        var ws = new DocumentWorkspace();
        var initial = ws.CreateUntitled();
        ws.ActiveTabIndex = 0;

        var incoming = new TabDocument { Title = "readme.md", FilePath = @"C:\readme.md" };
        var replaced = ws.TryReplaceSingleEmptyTab(incoming, _ => true, out var oldTab);

        Assert.True(replaced);
        Assert.Same(initial, oldTab);
        Assert.Single(ws.Tabs);
        Assert.Same(incoming, ws.Tabs[0]);
    }
}
