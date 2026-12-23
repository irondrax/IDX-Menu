namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>A rectangle in device independent pixels.</summary>
public readonly record struct LayoutRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

public enum IslandKind { Start, Apps, Tray, All }

public readonly record struct IslandPlacement(IslandKind Kind, LayoutRect Bounds);

/// <summary>Result of <see cref="BarLayout.Compute"/>: where the islands go and how much screen edge to reserve.</summary>
public sealed record BarLayoutResult(IReadOnlyList<IslandPlacement> Islands, double Reserve);

/// <summary>
/// Computes the position of the bar islands on one monitor. Lengths are measured along the bar
/// (width for top/bottom, height for left/right); the platform passes the desired lengths of the
/// start, apps and tray content.
/// </summary>
public static class BarLayout
{
    public static BarLayoutResult Compute(BarSettings settings, LayoutRect monitor, double startLength, double appsLength, double trayLength)
    {
        var horizontal = settings.Edge is BarEdge.Bottom or BarEdge.Top;
        var thickness = Math.Max(24, settings.Size);
        var margin = settings.Layout == BarLayoutKind.Full ? 0 : Math.Max(0, settings.Margin);
        var spacing = Math.Max(0, settings.Spacing);
        var total = horizontal ? monitor.Width : monitor.Height;
        var available = Math.Max(0, total - 2 * margin);
        if (!settings.ShowStartButton) startLength = 0;

        var islands = new List<IslandPlacement>();
        switch (settings.Layout)
        {
            case BarLayoutKind.Full:
                islands.Add(new(IslandKind.All, Place(settings.Edge, monitor, 0, total, thickness, 0)));
                break;

            case BarLayoutKind.Dock:
            {
                var gaps = (startLength > 0 ? spacing : 0) + (trayLength > 0 ? spacing : 0);
                var length = Math.Min(available, startLength + appsLength + trayLength + gaps);
                var offset = margin + (available - length) / 2;
                islands.Add(new(IslandKind.All, Place(settings.Edge, monitor, offset, length, thickness, margin)));
                break;
            }

            default:
            {
                // Start at the beginning, tray at the end, apps centered (or right after start) in between.
                startLength = Math.Min(startLength, available);
                trayLength = Math.Min(trayLength, Math.Max(0, available - startLength - (startLength > 0 ? spacing : 0)));
                var freeFrom = margin + (startLength > 0 ? startLength + spacing : 0);
                var freeTo = margin + available - (trayLength > 0 ? trayLength + spacing : 0);
                var free = Math.Max(0, freeTo - freeFrom);
                var appsLen = Math.Min(appsLength, free);
                var appsOffset = settings.Alignment == BarAlignment.Start
                    ? freeFrom
                    : Math.Clamp(margin + (available - appsLen) / 2, freeFrom, Math.Max(freeFrom, freeTo - appsLen));

                if (startLength > 0)
                    islands.Add(new(IslandKind.Start, Place(settings.Edge, monitor, margin, startLength, thickness, margin)));
                if (appsLen > 0)
                    islands.Add(new(IslandKind.Apps, Place(settings.Edge, monitor, appsOffset, appsLen, thickness, margin)));
                if (trayLength > 0)
                    islands.Add(new(IslandKind.Tray, Place(settings.Edge, monitor, margin + available - trayLength, trayLength, thickness, margin)));
                break;
            }
        }

        // Floating islands keep the same gap above them as below.
        var reserve = settings.ReserveSpace && !settings.AutoHide ? thickness + 2 * margin : 0;
        return new BarLayoutResult(islands, reserve);
    }

    /// <summary>Places a piece of the bar: <paramref name="offset"/> along the bar, <paramref name="margin"/> away from the edge.</summary>
    internal static LayoutRect Place(BarEdge edge, LayoutRect monitor, double offset, double length, double thickness, double margin) => edge switch
    {
        BarEdge.Top => new(monitor.X + offset, monitor.Y + margin, length, thickness),
        BarEdge.Left => new(monitor.X + margin, monitor.Y + offset, thickness, length),
        BarEdge.Right => new(monitor.Right - margin - thickness, monitor.Y + offset, thickness, length),
        _ => new(monitor.X + offset, monitor.Bottom - margin - thickness, length, thickness),
    };
}
