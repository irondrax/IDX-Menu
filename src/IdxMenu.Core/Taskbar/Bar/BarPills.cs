namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>What the bar looks like: at the screen edge, floating in one piece, pills (floating or at the edge), or a dock with a slim bar at the top.</summary>
public enum BarForm { Attached, Floating, Pills, AttachedPills, Dock }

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
/// 0 (one closed bar at the screen edge) to 1 (pills); in between the pill in the
/// middle grows to both ends and takes in the others on its way.
/// </summary>
public static class BarPills
{
    /// <summary>How far a pill reaches beyond its content, so nothing touches the round ends.</summary>
    public const double Padding = 8;

    /// <summary>The least distance between the contents of two pills.</summary>
    public const double PartGap = 2 * Padding + BarFloating.Gap;

    /// <param name="gap">Distance to the screen edge as pills; 0 = they stay at it.</param>
    public static IReadOnlyList<LayoutRect> Compute(BarEdge edge, LayoutRect monitor, double thickness, IReadOnlyList<BarSpan> parts, double amount, double gap = BarFloating.Gap) =>
        Around(edge, monitor, thickness, parts, amount, gap * amount);

    /// <summary>A dock keeps its size and only moves across the edge.</summary>
    /// <param name="shown">1 = in its place, 0 = beyond the screen edge.</param>
    public static LayoutRect Dock(BarEdge edge, LayoutRect monitor, double thickness, BarSpan apps, double shown)
    {
        var margin = BarFloating.Gap * shown - thickness * (1 - shown);
        return Around(edge, monitor, thickness, [apps], 1, margin).FirstOrDefault();
    }

    private static IReadOnlyList<LayoutRect> Around(BarEdge edge, LayoutRect monitor, double thickness, IReadOnlyList<BarSpan> parts, double amount, double margin)
    {
        // One piece, not three that touch: no seams can show.
        if (amount <= 0) return [BarFloating.Panel(edge, monitor, thickness, 0)];

        var total = edge is BarEdge.Bottom or BarEdge.Top ? monitor.Width : monitor.Height;
        var pills = parts.Where(p => p.Length > 0).OrderBy(p => p.From).Select(p => Around(p, thickness)).ToList();
        if (pills.Count == 0) return [];
        var middle = pills.MinBy(p => Math.Abs((p.From + p.To - total) / 2));
        var (from, to) = (middle.From * amount, total + (middle.To - total) * amount);
        var others = new List<BarSpan>();
        // From the middle outwards: a pill that is reached becomes part of it at once, so no seam shows between them.
        foreach (var pill in pills.Where(p => p != middle).OrderBy(p => Math.Abs((p.From + p.To - middle.From - middle.To) / 2)))
        {
            if (pill.To >= from && pill.From <= to) (from, to) = (Math.Min(from, pill.From), Math.Max(to, pill.To));
            else others.Add(pill);
        }
        return others.Append(new BarSpan(from, to)).OrderBy(p => p.From)
            .Select(p => BarLayout.Place(edge, monitor, p.From, p.Length, thickness, margin)).ToList();
    }

    /// <summary>The chosen corners as pills, square ones as a closed bar.</summary>
    /// <param name="roundness">See <see cref="BarSettings.PillRoundness"/>.</param>
    public static double Radius(double thickness, double amount, int roundness) =>
        thickness / 2 * roundness / 100 * Math.Clamp(amount, 0, 1);

    /// <summary>The dock is a rectangle with round corners, also with the roundest ones: not a pill.</summary>
    public static double DockRadius(double thickness, int roundness) => Radius(thickness, 1, roundness) * 0.65;

    /// <summary>The pill of a part; a single symbol gets at least a circle.</summary>
    private static BarSpan Around(BarSpan part, double thickness)
    {
        var padding = Math.Max(Padding, (thickness - part.Length) / 2);
        return new BarSpan(part.From - padding, part.To + padding);
    }
}
