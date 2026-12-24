namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>How the IDX bar marks an app. Chosen separately for the active, the open and the closed apps.</summary>
public enum BarMarkStyle
{
    None,
    Dot,
    ShortLine,
    LongLine,
    /// <summary>A soft area behind the icon.</summary>
    Area,
    LineAndArea,
    /// <summary>An outline around the icon.</summary>
    Frame,
}

/// <summary>What is drawn at an app of the IDX bar.</summary>
/// <param name="Length">Length of the line along the bar; 0 = none.</param>
/// <param name="Thickness">Its thickness, also the size of the dot for further windows.</param>
/// <param name="HasSecond">A dot after the line: the app has several windows.</param>
public readonly record struct BarMark(double Length, double Thickness, bool HasSecond, bool HasArea, bool HasFrame)
{
    public bool HasLine => Length > 0;

    /// <summary>Round ends; a dot is a circle.</summary>
    public double Radius => Thickness / 2;

    public static BarMark For(BarMarkStyle style, int windows)
    {
        var (length, thickness) = style switch
        {
            // Told apart at a glance: a round dot, a line twice as wide as it, one as wide as the icon.
            BarMarkStyle.Dot => (5.0, 5.0),
            BarMarkStyle.ShortLine => (12.0, 3.0),
            BarMarkStyle.LongLine => (26.0, 3.0),
            BarMarkStyle.LineAndArea => (16.0, 3.0),
            _ => (0.0, 0.0),
        };
        return new BarMark(length, thickness, length > 0 && windows > 1,
            style is BarMarkStyle.Area or BarMarkStyle.LineAndArea, style == BarMarkStyle.Frame);
    }

    /// <summary>The mark of an app in its state, as set.</summary>
    public static BarMark For(BarSettings settings, int windows, bool active) =>
        For(windows == 0 ? settings.ClosedMark : active ? settings.ActiveMark : settings.OpenMark, windows);
}
