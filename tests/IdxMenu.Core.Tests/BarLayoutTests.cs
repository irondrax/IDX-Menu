using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarLayoutTests
{
    private static readonly LayoutRect Monitor = new(0, 0, 1920, 1080);

    [Fact]
    public void IslandsAtTheBottom()
    {
        var s = new BarSettings { Layout = BarLayoutKind.Islands, Size = 48, Margin = 8, Spacing = 8 };
        var r = BarLayout.Compute(s, Monitor, startLength: 48, appsLength: 400, trayLength: 200);

        Assert.Equal(3, r.Islands.Count);
        var start = r.Islands[0].Bounds;
        var apps = r.Islands[1].Bounds;
        var tray = r.Islands[2].Bounds;
        Assert.Equal(new LayoutRect(8, 1080 - 8 - 48, 48, 48), start);
        Assert.Equal((1920 - 400) / 2.0, apps.X);
        Assert.Equal(1920 - 8 - 200, tray.X);
        Assert.Equal(48 + 16, r.Reserve);
    }

    [Fact]
    public void AppsStartRightAfterTheStartIslandWhenAlignedToStart()
    {
        var s = new BarSettings { Layout = BarLayoutKind.Islands, Alignment = BarAlignment.Start, Margin = 8, Spacing = 6 };
        var r = BarLayout.Compute(s, Monitor, 48, 400, 200);
        Assert.Equal(8 + 48 + 6, r.Islands.Single(i => i.Kind == IslandKind.Apps).Bounds.X);
    }

    [Fact]
    public void AppsNeverOverlapStartOrTray()
    {
        var s = new BarSettings { Layout = BarLayoutKind.Islands, Margin = 0, Spacing = 10 };
        var r = BarLayout.Compute(s, new LayoutRect(0, 0, 800, 600), 100, 5000, 200);
        var apps = r.Islands.Single(i => i.Kind == IslandKind.Apps).Bounds;
        Assert.Equal(110, apps.X);
        Assert.Equal(800 - 200 - 10, apps.Right);
    }

    [Fact]
    public void DockIsOneCenteredIsland()
    {
        var s = new BarSettings { Layout = BarLayoutKind.Dock, Margin = 10, Spacing = 8, Size = 56 };
        var r = BarLayout.Compute(s, Monitor, 56, 300, 150);
        var dock = Assert.Single(r.Islands);
        Assert.Equal(IslandKind.All, dock.Kind);
        Assert.Equal(56 + 300 + 150 + 16, dock.Bounds.Width);
        Assert.Equal((1920 - dock.Bounds.Width) / 2, dock.Bounds.X);
        Assert.Equal(1080 - 10 - 56, dock.Bounds.Y);
    }

    [Fact]
    public void FullWidthIgnoresMarginAndRespectsEdge()
    {
        var s = new BarSettings { Layout = BarLayoutKind.Full, Edge = BarEdge.Left, Margin = 20, Size = 40 };
        var r = BarLayout.Compute(s, new LayoutRect(100, 0, 1920, 1080), 40, 300, 100);
        Assert.Equal(new LayoutRect(100, 0, 40, 1080), Assert.Single(r.Islands).Bounds);
        Assert.Equal(40, r.Reserve);
    }

    [Fact]
    public void RightAndTopEdges()
    {
        var right = BarLayout.Compute(new BarSettings { Layout = BarLayoutKind.Islands, Edge = BarEdge.Right, Margin = 8, Size = 48 }, Monitor, 48, 100, 100);
        Assert.All(right.Islands, i => Assert.Equal(1920 - 8 - 48, i.Bounds.X));
        var top = BarLayout.Compute(new BarSettings { Layout = BarLayoutKind.Islands, Edge = BarEdge.Top, Margin = 8, Size = 48 }, Monitor, 48, 100, 100);
        Assert.All(top.Islands, i => Assert.Equal(8, i.Bounds.Y));
    }

    [Fact]
    public void AutoHideReservesNothingAndHiddenStartIsSkipped()
    {
        var s = new BarSettings { Layout = BarLayoutKind.Islands, AutoHide = true, ShowStartButton = false };
        var r = BarLayout.Compute(s, Monitor, 48, 300, 100);
        Assert.Equal(0, r.Reserve);
        Assert.DoesNotContain(r.Islands, i => i.Kind == IslandKind.Start);
    }
}
