namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>
/// How much screen edge the IDX bar still has to reserve for itself. Other app bars at the same edge – above all
/// the hidden Windows taskbar, whose space some Windows versions keep reserved – already keep maximized windows
/// away from the edge; the IDX bar sits inside that band and only adds what is missing, instead of stacking a
/// second band next to it (which left a taskbar-wide gap).
/// </summary>
public static class EdgeReserve
{
    /// <summary>Pixels between the monitor edge and the work area at <paramref name="edge"/>.</summary>
    public static int Deficit(BarEdge edge, (int Left, int Top, int Right, int Bottom) monitor, (int Left, int Top, int Right, int Bottom) work) =>
        Math.Max(0, edge switch
        {
            BarEdge.Top => work.Top - monitor.Top,
            BarEdge.Left => work.Left - monitor.Left,
            BarEdge.Right => monitor.Right - work.Right,
            _ => monitor.Bottom - work.Bottom,
        });

    /// <summary>
    /// The band the IDX bar reserves itself: <paramref name="wanted"/> minus what others already reserve at the edge
    /// (<paramref name="deficit"/> without the bar's own current band <paramref name="own"/>).
    /// </summary>
    public static int Needed(int wanted, int deficit, int own) =>
        Math.Max(0, wanted - Math.Max(0, deficit - Math.Max(0, own)));
}
