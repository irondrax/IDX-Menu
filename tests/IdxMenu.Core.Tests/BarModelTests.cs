using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarModelTests
{
    private static RunningWindow Win(long h, string? appId = null, string? exe = null, long monitor = 1, bool active = false) =>
        new(h, "Window " + h, appId, exe, monitor, active);

    [Fact]
    public void StartButtonStandsAtItsItem()
    {
        var items = new[] { BarItem.ForApp("a", null), new BarItem { Kind = BarItemKind.Start }, BarItem.ForApp("b", null) };
        var shown = BarModel.Build(items, [Win(1, appId: "c")], groupWindows: true, showStart: true);
        Assert.Equal([BarEntryKind.App, BarEntryKind.Start, BarEntryKind.App, BarEntryKind.App], shown.Select(e => e.Kind));
        Assert.DoesNotContain(BarModel.Build(items, [], groupWindows: true), e => e.Kind == BarEntryKind.Start);
    }

    [Fact]
    public void PinsComeFirstAndCollectTheirWindows()
    {
        var edge = BarItem.ForApp("MSEdge", @"C:\Program Files\Edge\msedge.exe", "Edge");
        var calc = BarItem.ForApp("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", null, "Calculator");
        var windows = new[]
        {
            Win(1, exe: @"c:/program files/edge/msedge.exe"),
            Win(2, appId: "MSEdge"),
            Win(3, exe: @"C:\Windows\notepad.exe", active: true),
        };

        var entries = BarModel.Build([edge, calc], windows, groupWindows: true);

        Assert.Equal(3, entries.Count);
        Assert.Equal("pin:" + edge.Id, entries[0].Key);
        Assert.Equal([1L, 2L], entries[0].Windows.Select(w => w.Handle));
        Assert.True(entries[0].IsPinned && entries[0].IsRunning);
        Assert.False(entries[1].IsRunning);
        Assert.False(entries[2].IsPinned);
        Assert.True(entries[2].IsActive);
        Assert.Equal("Window 3", entries[2].Title);
    }

    [Fact]
    public void FolderWindowsBelongToThePinnedExplorer()
    {
        const string exe = @"C:\WINDOWS\Explorer.EXE";
        var pin = BarItem.ForApp("Microsoft.Windows.Explorer", "::{52205FD8-5DFB-447D-801A-D0B52F2E83E1}");
        var windows = new[] { Win(1, RunningWindow.AppIdOf("", exe), exe), Win(2, RunningWindow.AppIdOf("Microsoft.Windows.ControlPanel", exe), exe) };
        var entries = BarModel.Build([pin], windows, groupWindows: true);
        Assert.Equal([1L], entries[0].Windows.Select(w => w.Handle));
        Assert.Equal([2L], Assert.Single(entries.Skip(1)).Windows.Select(w => w.Handle));
        Assert.Null(RunningWindow.AppIdOf(null, @"C:\Tools\MyExplorer.exe"));
    }

    [Fact]
    public void UnpinnedWindowsAreGroupedPerAppOrListedSingly()
    {
        var windows = new[] { Win(1, appId: "A"), Win(2, appId: "a"), Win(3, exe: "x.exe"), Win(4) };

        var grouped = BarModel.Build([], windows, groupWindows: true);
        Assert.Equal(3, grouped.Count);
        Assert.Equal(2, grouped[0].Windows.Count);

        var single = BarModel.Build([], windows, groupWindows: false);
        Assert.Equal(["window:1", "window:2", "window:3", "window:4"], single.Select(e => e.Key));
    }

    [Fact]
    public void GroupsContainTheirAppsAndReportRunningState()
    {
        var teams = BarItem.ForApp("Teams", null, "Teams");
        var mail = BarItem.ForApp("Mail", null, "Mail");
        var group = BarItem.Group("Comms", "#3478F6", [teams, mail]);

        var entries = BarModel.Build([group], [Win(7, appId: "mail", active: true)], groupWindows: true);

        var g = Assert.Single(entries);
        Assert.Equal(BarEntryKind.Group, g.Kind);
        Assert.Equal("Comms", g.Title);
        Assert.Equal(2, g.Children.Count);
        Assert.True(g.IsRunning);
        Assert.True(g.IsActive);
        Assert.Empty(g.Windows);
    }

    [Fact]
    public void FiltersWindowsByMonitor()
    {
        var windows = new[] { Win(1, monitor: 1), Win(2, monitor: 2), Win(3, monitor: 1) };
        Assert.Equal([1L, 3L], BarModel.OnMonitor(windows, 1).Select(w => w.Handle));
    }
}
