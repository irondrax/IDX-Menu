namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Arranges windows the way their monitors stand on the desk.</summary>
public static class MonitorOrder
{
    /// <summary>
    /// One group per monitor that has windows: rows from top to bottom, in each the monitors from left to right. The
    /// windows of a monitor keep their order.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<IReadOnlyList<T>>> Arrange<T>(IEnumerable<T> windows, Func<T, LayoutRect> monitorOf)
    {
        var rows = new List<List<(LayoutRect Monitor, IReadOnlyList<T> Windows)>>();
        foreach (var group in windows.GroupBy(monitorOf).OrderBy(g => g.Key.Y).ThenBy(g => g.Key.X))
        {
            var part = (group.Key, (IReadOnlyList<T>)group.ToList());
            // Monitors side by side are rarely at exactly the same height.
            if (rows.FirstOrDefault(r => AreSideBySide(r[0].Monitor, group.Key)) is { } row) row.Add(part);
            else rows.Add([part]);
        }
        return rows.Select(r => (IReadOnlyList<IReadOnlyList<T>>)r.OrderBy(p => p.Monitor.X).Select(p => p.Windows).ToList()).ToList();
    }

    private static bool AreSideBySide(LayoutRect a, LayoutRect b) =>
        Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X) <= 0
        && Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y) > 0;
}
