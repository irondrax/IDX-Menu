using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarFloatingTests
{
    private static readonly LayoutRect Monitor = new(-1920, 0, 1920, 1080);

    [Theory]
    [InlineData(BarEdge.Bottom)]
    [InlineData(BarEdge.Top)]
    [InlineData(BarEdge.Left)]
    [InlineData(BarEdge.Right)]
    public void AttachedBarIsTheNormalBar(BarEdge edge)
    {
        var normal = BarLayout.Compute(new BarSettings { Edge = edge, Size = 44 }, Monitor, 0, 0, 0).Islands[0].Bounds;
        Assert.Equal(normal, BarFloating.Panel(edge, Monitor, 44, 0));
        Assert.Equal(normal, BarFloating.MouseArea(edge, Monitor, 44, 0));
    }

    [Fact]
    public void FloatingBarHasAGapOnEverySideButTheMouseAreaReachesTheEdge()
    {
        Assert.Equal(new LayoutRect(-52, 8, 44, 1064), BarFloating.Panel(BarEdge.Right, Monitor, 44, 1));
        Assert.Equal(new LayoutRect(-52, 0, 52, 1080), BarFloating.MouseArea(BarEdge.Right, Monitor, 44, 1));
        Assert.Equal(new LayoutRect(-1912, 1028, 1904, 44), BarFloating.Panel(BarEdge.Bottom, Monitor, 44, 1));
        Assert.Equal(new LayoutRect(-1920, 1028, 1920, 52), BarFloating.MouseArea(BarEdge.Bottom, Monitor, 44, 1));
    }

    [Fact]
    public void FloatingReservesNoMoreThanTheBarAtTheEdge() =>
        Assert.Equal(44, BarLayout.Compute(new BarSettings { Size = 44, Floating = true }, Monitor, 0, 0, 0).Reserve);
}
