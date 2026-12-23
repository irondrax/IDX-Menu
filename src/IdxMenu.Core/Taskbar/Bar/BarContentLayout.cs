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
    public static double AppsSpace(double total, double start, double tray) => Math.Max(0, total - start - tray);

    /// <summary>
    /// Centered apps stay in the middle of the whole bar as long as that fits, and move aside when the start button
    /// or the tray would be in the way.
    /// </summary>
    public static BarContentPlacement Compute(double total, double start, double apps, double tray, BarAlignment alignment)
    {
        var length = Math.Min(apps, AppsSpace(total, start, tray));
        var trayOffset = Math.Max(start, total - tray);
        var offset = alignment == BarAlignment.Start
            ? start
            : Math.Clamp((total - length) / 2, start, Math.Max(start, trayOffset - length));
        return new BarContentPlacement(offset, length, trayOffset);
    }
}
