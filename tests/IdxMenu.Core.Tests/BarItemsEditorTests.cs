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
    public void StartStandsBetweenTheAppsAndMovesBothWays()
    {
        var (items, a, b, c) = Setup();
        BarItemsEditor.PlaceStart(items, BarStartPlacement.WithApps);
        var start = items[0];
        Assert.Equal(BarItemKind.Start, start.Kind);

        Assert.True(BarItemsEditor.MoveToPlaceOf(items, start.Id, b.Id));
        Assert.Equal([a, b, start, c], items);
        Assert.True(BarItemsEditor.MoveToPlaceOf(items, start.Id, a.Id));
        Assert.Equal([start, a, b, c], items);
        Assert.True(BarItemsEditor.MoveToPlaceOf(items, start.Id, c.Id));
        BarItemsEditor.PlaceStart(items, BarStartPlacement.WithApps); // keeps the place
        Assert.Equal([a, b, c, start], items);

        BarItemsEditor.PlaceStart(items, BarStartPlacement.Beginning);
        Assert.Equal([a, b, c], items);
    }

    [Fact]
    public void MovesBesideANeighbor()
    {
        var (items, a, b, c) = Setup();
        Assert.True(BarItemsEditor.MoveBeside(items, a.Id, b.Id, after: true));
        Assert.Equal([b, a, c], items);
        Assert.True(BarItemsEditor.MoveBeside(items, c.Id, b.Id, after: false));
        Assert.Equal([c, b, a], items);
        Assert.False(BarItemsEditor.MoveBeside(items, a.Id, a.Id, after: true));

        var group = BarItemsEditor.CreateGroup(items, b.Id, "G", null)!; // c, [b], a
        Assert.True(BarItemsEditor.MoveBeside(items, a.Id, b.Id, after: false));
        Assert.Equal([c, group], items);
        Assert.Equal([a, b], group.Children);
        Assert.False(BarItemsEditor.MoveBeside(items, group.Id, a.Id, after: true)); // not beside itself
        Assert.True(BarItemsEditor.MoveBeside(items, b.Id, a.Id, after: false));
        Assert.Equal([b, a], group.Children);

        BarItemsEditor.PlaceStart(items, BarStartPlacement.WithApps);
        var start = items[0];
        Assert.True(BarItemsEditor.MoveBeside(items, start.Id, a.Id, after: true)); // beside the group, never in it
        Assert.Equal([c, group, start], items);
    }

    [Fact]
    public void StartNeverGetsIntoAGroup()
    {
        var (items, a, b, c) = Setup();
        var group = BarItemsEditor.CreateGroup(items, b.Id, "G", null)!;
        BarItemsEditor.PlaceStart(items, BarStartPlacement.WithApps);
        var start = items[0];
        Assert.False(BarItemsEditor.MoveToGroup(items, start.Id, group.Id));
        Assert.Null(BarItemsEditor.CreateGroup(items, start.Id, "S", null));
        Assert.True(BarItemsEditor.MoveToPlaceOf(items, start.Id, b.Id)); // an app in the group: next to the group
        Assert.Equal([a, group, start, c], items);
        Assert.True(BarItemsEditor.Move(items, start.Id, b.Id));
        Assert.Equal([a, start, group, c], items);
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
    public void AppPinnedFromItsWindowIsTheSameInTheStartMenu()
    {
        var byPath = BarItem.ForApp(null, @"C:\Tools\tool.exe");
        List<BarItem> items = [byPath];
        var fromStart = BarItem.ForApp("Tool.Id", @"C:\Tools\tool.exe");
        Assert.Same(byPath, BarItemsEditor.FindSame(items, fromStart));
        Assert.Same(byPath, BarItemsEditor.Pin(items, fromStart));
        Assert.Single(items);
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
