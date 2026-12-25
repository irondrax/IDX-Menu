using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class MonitorOrderTests
{
    private static readonly LayoutRect Laptop = new(0, 0, 1920, 1080);
    private static readonly LayoutRect Left = new(-1920, 0, 1920, 1080);
    private static readonly LayoutRect Right = new(1920, 300, 2560, 1440);
    private static readonly LayoutRect Above = new(200, -1440, 2560, 1440);

    /// <summary>Rows divided by "/", monitors by "|".</summary>
    private static string Order(params (string Name, LayoutRect Monitor)[] windows) =>
        string.Join("/", MonitorOrder.Arrange(windows, w => w.Monitor)
            .Select(row => string.Join("|", row.Select(m => string.Join(" ", m.Select(w => w.Name))))));

    [Fact]
    public void WindowsStandLikeTheirMonitors()
    {
        Assert.Equal("b|a", Order(("a", Laptop), ("b", Left)));
        Assert.Equal("c|a|b", Order(("a", Laptop), ("b", Right), ("c", Left)));
        Assert.Equal("b/a", Order(("a", Laptop), ("b", Above)));
        Assert.Equal("c/b|a", Order(("a", Laptop), ("b", Left), ("c", Above)));
    }

    [Fact]
    public void WindowsOfOneMonitorKeepTheirOrder()
    {
        Assert.Equal("a b c", Order(("a", Laptop), ("b", Laptop), ("c", Laptop)));
        Assert.Equal("b d|a c", Order(("a", Laptop), ("b", Left), ("c", Laptop), ("d", Left)));
        Assert.Equal("", Order());
    }
}
