namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>
/// When the hidden bar comes back. At the outer edge of the desktop the pointer stops, so touching the edge is enough.
/// Where another monitor follows it does not stop: there a strip on both sides of the border counts, and slowly going
/// over it. Going over quickly means the other monitor. All in physical pixels.
/// </summary>
public static class BarAutoHide
{
    /// <summary>Half the width of the strip at a border between two monitors (DIP).</summary>
    public const double Reach = 10;

    /// <summary>The farthest the pointer goes over a border between two looks at it and still means the bar (DIP).</summary>
    public const double SlowStep = 60;

    /// <summary>Another monitor begins right behind the edge at this place.</summary>
    public static bool IsBorder(BarEdge edge, LayoutRect monitor, IEnumerable<LayoutRect> others, double x, double y)
    {
        var (px, py) = edge switch
        {
            BarEdge.Top => (x, monitor.Y - 1),
            BarEdge.Left => (monitor.X - 1, y),
            BarEdge.Right => (monitor.Right, y),
            _ => (x, monitor.Bottom),
        };
        return others.Any(o => px >= o.X && px < o.Right && py >= o.Y && py < o.Bottom);
    }

    public static bool ShouldShow(BarEdge edge, LayoutRect monitor, IEnumerable<LayoutRect> others, double scale,
        (int X, int Y) before, (int X, int Y) now)
    {
        if (!IsBeside(edge, monitor, now)) return false;
        var distance = Inside(edge, monitor, now);
        if (!IsBorder(edge, monitor, others, now.X, now.Y)) return distance is >= 0 and <= 1;
        if (Math.Abs(distance) <= Reach * scale) return true;
        var last = Inside(edge, monitor, before);
        return last >= 0 && distance < 0 && last - distance <= SlowStep * scale;
    }

    /// <summary>The pointer is close enough to a border that it could go over it soon.</summary>
    public static bool IsNearBorder(BarEdge edge, LayoutRect monitor, IEnumerable<LayoutRect> others, double scale, (int X, int Y) pointer) =>
        IsBeside(edge, monitor, pointer) && Math.Abs(Inside(edge, monitor, pointer)) <= 600 * scale
        && IsBorder(edge, monitor, others, pointer.X, pointer.Y);

    /// <summary>The pointer touches the edge from within the monitor.</summary>
    public static bool IsAtEdge(BarEdge edge, LayoutRect monitor, (int X, int Y) pointer) =>
        IsBeside(edge, monitor, pointer) && Inside(edge, monitor, pointer) is >= 0 and <= 1;

    /// <summary>Pixels between the pointer and the edge; negative on the other side of it.</summary>
    private static double Inside(BarEdge edge, LayoutRect monitor, (int X, int Y) p) => edge switch
    {
        BarEdge.Top => p.Y - monitor.Y,
        BarEdge.Left => p.X - monitor.X,
        BarEdge.Right => monitor.Right - 1 - p.X,
        _ => monitor.Bottom - 1 - p.Y,
    };

    /// <summary>The pointer is beside this part of the edge, however far from it.</summary>
    public static bool IsAlong(BarEdge edge, LayoutRect part, (int X, int Y) pointer) => IsBeside(edge, part, pointer);

    private static bool IsBeside(BarEdge edge, LayoutRect monitor, (int X, int Y) p) =>
        edge is BarEdge.Top or BarEdge.Bottom
            ? p.X >= monitor.X && p.X < monitor.Right
            : p.Y >= monitor.Y && p.Y < monitor.Bottom;
}
