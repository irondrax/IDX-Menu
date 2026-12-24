namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>
/// Geometry of the floating bar. <c>amount</c> goes from 0 (at the screen edge, like a normal bar) to 1 (floating).
/// The reserved space is that of the bar at the edge, so maximized windows never change their size.
/// </summary>
public static class BarFloating
{
    /// <summary>Gap around the floating bar (DIP).</summary>
    public const double Gap = 8;

    /// <summary>The visible bar.</summary>
    public static LayoutRect Panel(BarEdge edge, LayoutRect monitor, double thickness, double amount, double fullGap = Gap)
    {
        var gap = fullGap * amount;
        return BarLayout.Place(edge, monitor, gap, Math.Max(0, Length(edge, monitor) - 2 * gap), thickness, gap);
    }

    /// <summary>The area that takes the mouse: the bar and the gap up to the screen edge, over the whole edge.</summary>
    public static LayoutRect MouseArea(BarEdge edge, LayoutRect monitor, double thickness, double amount, double fullGap = Gap) =>
        BarLayout.Place(edge, monitor, 0, Length(edge, monitor), thickness + fullGap * amount, 0);

    private static double Length(BarEdge edge, LayoutRect monitor) =>
        edge is BarEdge.Bottom or BarEdge.Top ? monitor.Width : monitor.Height;
}
