using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarItemsEditorTests
{
    private static (List<BarItem> Items, BarItem A, BarItem B, BarItem C) Setup()
    {
        var a = BarItem.ForApp("a", null, "A");
        var b = BarItem.ForApp("b", null, "B");
        var c = BarItem.ForApp("c", null, "C");
        return ([a, b, c], a, b, c);
    }

    [Fact]
    public void PinDoesNotDuplicate()
    {
        var (items, a, _, _) = Setup();
        var again = BarItemsEditor.Pin(items, BarItem.ForApp("A", null));
        Assert.Same(a, again);
        Assert.Equal(3, items.Count);
        BarItemsEditor.Pin(items, BarItem.ForApp(null, @"C:\x.exe"));
        BarItemsEditor.Pin(items, BarItem.ForApp(null, @"c:\X.exe"));
        Assert.Equal(4, items.Count);
    }

    [Fact]
    public void CreateGroupKeepsPosition()
    {
        var (items, a, b, c) = Setup();
        var group = BarItemsEditor.CreateGroup(items, b.Id, "Comms", "#3478F6")!;
        Assert.Equal([a.Id, group.Id, c.Id], items.Select(i => i.Id));
        Assert.Same(b, Assert.Single(group.Children!));
    }

    [Fact]
    public void MoveIntoAndOutOfGroups()
    {
        var (items, a, b, c) = Setup();
        var group = BarItemsEditor.CreateGroup(items, a.Id, "G", null)!;
        Assert.True(BarItemsEditor.MoveToGroup(items, c.Id, group.Id, beforeId: a.Id));
        Assert.Equal([c.Id, a.Id], group.Children!.Select(i => i.Id));
        Assert.Equal([group.Id, b.Id], items.Select(i => i.Id));

        Assert.True(BarItemsEditor.MoveOutOfGroup(items, a.Id));
        Assert.Equal([group.Id, a.Id, b.Id], items.Select(i => i.Id));
        Assert.True(BarItemsEditor.MoveOutOfGroup(items, c.Id));
        Assert.DoesNotContain(group, items); // empty groups disappear
    }

    [Fact]
    public void UngroupPutsAppsInPlace()
    {
        var (items, a, b, c) = Setup();
        var group = BarItemsEditor.CreateGroup(items, b.Id, "G", null)!;
        BarItemsEditor.MoveToGroup(items, c.Id, group.Id);
        Assert.True(BarItemsEditor.Ungroup(items, group.Id));
        Assert.Equal([a.Id, b.Id, c.Id], items.Select(i => i.Id));
    }

    [Fact]
    public void MoveReordersAndFollowsTargetContainer()
    {
        var (items, a, b, c) = Setup();
        Assert.True(BarItemsEditor.Move(items, c.Id, a.Id));
        Assert.Equal([c.Id, a.Id, b.Id], items.Select(i => i.Id));
        Assert.True(BarItemsEditor.Move(items, c.Id, null));
        Assert.Equal([a.Id, b.Id, c.Id], items.Select(i => i.Id));

        var group = BarItemsEditor.CreateGroup(items, b.Id, "G", null)!;
        Assert.True(BarItemsEditor.Move(items, a.Id, b.Id)); // before an app inside the group = into the group
        Assert.Equal([a.Id, b.Id], group.Children!.Select(i => i.Id));
        Assert.True(BarItemsEditor.Move(items, group.Id, c.Id));
        Assert.Equal([group.Id, c.Id], items.Select(i => i.Id));
    }

    [Fact]
    public void RemoveDropsEmptyGroups()
    {
        var (items, _, b, _) = Setup();
        var group = BarItemsEditor.CreateGroup(items, b.Id, "G", null)!;
        Assert.True(BarItemsEditor.Remove(items, b.Id));
        Assert.DoesNotContain(group, items);
        Assert.False(BarItemsEditor.Remove(items, "missing"));
    }

    [Fact]
    public void FindsPinForWindow()
    {
        var (items, _, b, _) = Setup();
        BarItemsEditor.CreateGroup(items, b.Id, "G", null);
        var w = new RunningWindow(1, "x", "B", null, 0);
        Assert.Same(b, BarItemsEditor.FindPinFor(items, w));
    }
}
