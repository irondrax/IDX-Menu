namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Where the parts of the bar go, measured along the bar (DIP from its beginning).</summary>
public readonly record struct BarContentPlacement(double AppsOffset, double AppsLength, double TrayOffset);

/// <summary>
/// Arranges start button, apps and tray inside the bar so they never cover each other: start sits at the beginning,
/// the tray at the end, and the apps get the space between them.
/// </summary>
public static class BarContentLayout
{
    /// <summary>Space left for the apps between start and tray.</summary>
    /// <param name="gap">The least distance between the parts, where there is something next to the apps.</param>
    public static double AppsSpace(double total, double start, double tray, double gap = 0) =>
        Math.Max(0, total - WithGap(start, gap) - WithGap(tray, gap));

    private static double WithGap(double length, double gap) => length > 0 ? length + gap : 0;

    /// <summary>
    /// Centered apps stay in the middle of the whole bar as long as that fits, and move aside when the start button
    /// or the tray would be in the way.
    /// </summary>
    public static BarContentPlacement Compute(double total, double start, double apps, double tray, BarAlignment alignment, double gap = 0)
    {
        var length = Math.Min(apps, AppsSpace(total, start, tray, gap));
        var trayOffset = Math.Max(start, total - tray);
        var first = WithGap(start, gap);
        var last = Math.Max(first, total - WithGap(tray, gap));
        var offset = alignment == BarAlignment.Start
            ? first
            : Math.Clamp((total - length) / 2, first, Math.Max(first, last - length));
        return new BarContentPlacement(offset, length, trayOffset);
    }
}
