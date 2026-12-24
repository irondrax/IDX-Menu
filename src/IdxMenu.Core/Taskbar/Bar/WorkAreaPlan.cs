namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Pixels kept free at each edge of a monitor.</summary>
public readonly record struct EdgeInsets(int Left, int Top, int Right, int Bottom)
{
    public int this[BarEdge edge] => edge switch
    {
        BarEdge.Left => Left,
        BarEdge.Top => Top,
        BarEdge.Right => Right,
        _ => Bottom,
    };

    public EdgeInsets With(BarEdge edge, int value) => edge switch
    {
        BarEdge.Left => this with { Left = value },
        BarEdge.Top => this with { Top = value },
        BarEdge.Right => this with { Right = value },
        _ => this with { Bottom = value },
    };
}

/// <summary>
/// The space maximized windows leave free while the IDX bar replaces the Windows taskbar: exactly the bar, not the
/// band that Explorer keeps for its hidden taskbar (possibly at another edge), plus what other app bars reserve.
/// </summary>
public static class WorkAreaPlan
{
    /// <summary>Tolerance between the taskbar window and the band Explorer reserves for it (rounding).</summary>
    private const int Slack = 2;

    /// <param name="explorer">What Explorer keeps free by itself.</param>
    /// <param name="taskbar">Edge and thickness of the hidden Windows taskbar on this monitor, if it has one.</param>
    /// <param name="barThickness">Space for the IDX bar; 0 if it hides automatically or may cover windows.</param>
    public static EdgeInsets Compute(EdgeInsets explorer, (BarEdge Edge, int Thickness)? taskbar, BarEdge barEdge, int barThickness) =>
        Compute(explorer, taskbar, default(EdgeInsets).With(barEdge, barThickness));

    /// <param name="bars">Space for the bars of the program at every edge.</param>
    public static EdgeInsets Compute(EdgeInsets explorer, (BarEdge Edge, int Thickness)? taskbar, EdgeInsets bars)
    {
        var result = explorer;
        // More than the taskbar at its edge: another app bar sits next to it and keeps its place.
        if (taskbar is { } t && explorer[t.Edge] <= t.Thickness + Slack) result = result.With(t.Edge, 0);
        foreach (var edge in Enum.GetValues<BarEdge>()) result = result.With(edge, Math.Max(result[edge], bars[edge]));
        return result;
    }

    /// <summary>True when Explorer reserves nothing but its taskbar (or less, with auto-hide).</summary>
    public static bool OnlyTaskbar(EdgeInsets explorer, (BarEdge Edge, int Thickness)? taskbar)
    {
        var rest = taskbar is { } t && (explorer[t.Edge] == 0 || Math.Abs(explorer[t.Edge] - t.Thickness) <= Slack)
            ? explorer.With(t.Edge, 0)
            : explorer;
        return rest == default;
    }
}
