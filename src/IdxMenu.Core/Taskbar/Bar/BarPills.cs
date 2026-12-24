namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>What the bar looks like: at the screen edge, floating in one piece, floating pills, or a dock with a slim bar at the top.</summary>
public enum BarForm { Attached, Floating, Pills, Dock }

/// <summary>What one bar window of a monitor contains.</summary>
public enum BarRole
{
    /// <summary>Everything.</summary>
    Whole,
    /// <summary>The apps, together with a <see cref="TopBar"/>.</summary>
    Dock,
    /// <summary>Everything but the apps, at the top of the screen.</summary>
    TopBar,
}

/// <summary>From where to where something reaches along the bar (DIP from the beginning of the monitor).</summary>
public readonly record struct BarSpan(double From, double To)
{
    public double Length => To - From;
}

/// <summary>
/// Geometry of the pill design: one pill behind every part of the bar that shows something. <c>amount</c> goes from
/// 0 (one closed bar at the screen edge) to 1 (pills); in between they grow along the bar until they meet.
/// </summary>
public static class BarPills
{
    /// <summary>How far a pill reaches beyond its content, so nothing touches the round ends.</summary>
    public const double Padding = 8;

    /// <summary>The least distance between the contents of two pills.</summary>
    public const double PartGap = 2 * Padding + BarFloating.Gap;

    public static IReadOnlyList<LayoutRect> Compute(BarEdge edge, LayoutRect monitor, double thickness, IReadOnlyList<BarSpan> parts, double amount) =>
        Compute(edge, monitor, thickness, parts, amount, BarFloating.Gap * amount);

    /// <summary>A dock keeps its size and only moves across the edge.</summary>
    /// <param name="shown">1 = in its place, 0 = beyond the screen edge.</param>
    public static LayoutRect Dock(BarEdge edge, LayoutRect monitor, double thickness, BarSpan apps, double shown)
    {
        var margin = BarFloating.Gap * shown - thickness * (1 - shown);
        return Compute(edge, monitor, thickness, [apps], 1, margin).FirstOrDefault();
    }

    private static IReadOnlyList<LayoutRect> Compute(BarEdge edge, LayoutRect monitor, double thickness, IReadOnlyList<BarSpan> parts, double amount, double margin)
    {
        // One piece, not three that touch: no seams can show.
        if (amount <= 0) return [BarFloating.Panel(edge, monitor, thickness, 0)];

        var total = edge is BarEdge.Bottom or BarEdge.Top ? monitor.Width : monitor.Height;
        var pills = parts.Where(p => p.Length > 0).OrderBy(p => p.From).Select(p => Around(p, thickness)).ToList();
        var result = new List<LayoutRect>(pills.Count);
        for (var i = 0; i < pills.Count; i++)
        {
            // Where the neighbors meet when the bar is closed.
            var first = i == 0 ? 0 : (pills[i - 1].To + pills[i].From) / 2;
            var last = i == pills.Count - 1 ? total : (pills[i].To + pills[i + 1].From) / 2;
            var from = first + (pills[i].From - first) * amount;
            var to = last + (pills[i].To - last) * amount;
            result.Add(BarLayout.Place(edge, monitor, from, Math.Max(0, to - from), thickness, margin));
        }
        return result;
    }

    /// <summary>The chosen corners as pills, square ones as a closed bar.</summary>
    /// <param name="roundness">See <see cref="BarSettings.PillRoundness"/>.</param>
    public static double Radius(double thickness, double amount, int roundness) =>
        thickness / 2 * roundness / 100 * Math.Clamp(amount, 0, 1);

    /// <summary>The pill of a part; a single symbol gets at least a circle.</summary>
    private static BarSpan Around(BarSpan part, double thickness)
    {
        var padding = Math.Max(Padding, (thickness - part.Length) / 2);
        return new BarSpan(part.From - padding, part.To + padding);
    }
}
