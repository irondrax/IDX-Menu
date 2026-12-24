using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarAutoHideTests
{
    private static readonly LayoutRect Left = new(-1920, 0, 1920, 1080);
    private static readonly LayoutRect Main = new(0, 0, 1920, 1080);

    private static bool Shows(BarEdge edge, LayoutRect monitor, (int, int) before, (int, int) now) =>
        BarAutoHide.ShouldShow(edge, monitor, [monitor == Left ? Main : Left], 1, before, now);

    [Theory]
    [InlineData(1919, true)]
    [InlineData(1918, true)]
    [InlineData(1917, false)]
    public void AtTheOuterEdgeThePointerHasToTouchIt(int x, bool shows) =>
        Assert.Equal(shows, Shows(BarEdge.Right, Main, (1800, 500), (x, 500)));

    [Fact]
    public void TheDockComesBackOnlyBesideItself()
    {
        var dock = new LayoutRect(1870, 370, 42, 400);
        Assert.True(BarAutoHide.IsAlong(BarEdge.Right, dock, (1919, 500)));
        Assert.False(BarAutoHide.IsAlong(BarEdge.Right, dock, (1919, 100)));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(-10, true)]
    [InlineData(5, true)] // just over the border
    [InlineData(-20, false)] // the close button of a maximized window stays usable
    [InlineData(200, false)]
    public void BetweenTwoMonitorsAStripIsEnough(int x, bool shows) =>
        Assert.Equal(shows, Shows(BarEdge.Right, Left, (-400, 500), (x, 500)));

    [Fact]
    public void GoingOverTheBorderSlowlyShowsTheBarQuicklyDoesNot()
    {
        Assert.True(Shows(BarEdge.Right, Left, (-15, 500), (30, 500)));
        Assert.False(Shows(BarEdge.Right, Left, (-90, 500), (90, 500)));
        Assert.False(Shows(BarEdge.Right, Left, (30, 500), (-15, 500))); // coming from the main monitor
    }

    [Fact]
    public void LooksOftenOnlyNearABorder()
    {
        Assert.True(BarAutoHide.IsNearBorder(BarEdge.Right, Left, [Main], 1, (-300, 500)));
        Assert.False(BarAutoHide.IsNearBorder(BarEdge.Right, Left, [Main], 1, (-1500, 500)));
        Assert.False(BarAutoHide.IsNearBorder(BarEdge.Right, Main, [Left], 1, (1900, 500)));
    }

    [Fact]
    public void WorksAtTheLeftEdgeToo()
    {
        Assert.True(Shows(BarEdge.Left, Main, (60, 500), (4, 500)));
        Assert.True(Shows(BarEdge.Left, Left, (-1900, 500), (-1920, 500)));
        Assert.False(Shows(BarEdge.Left, Left, (-1900, 500), (-1910, 500)));
    }

    [Fact]
    public void NextToAShorterMonitorTheFreePartIsAnOuterEdge()
    {
        LayoutRect[] others = [new(0, 0, 1280, 720)];
        Assert.True(BarAutoHide.IsBorder(BarEdge.Right, Left, others, -1, 700));
        Assert.False(BarAutoHide.IsBorder(BarEdge.Right, Left, others, -1, 900));
        Assert.False(BarAutoHide.ShouldShow(BarEdge.Right, Left, others, 1, (-50, 900), (-8, 900)));
        Assert.True(BarAutoHide.ShouldShow(BarEdge.Right, Left, others, 1, (-50, 900), (-1, 900)));
    }
}
