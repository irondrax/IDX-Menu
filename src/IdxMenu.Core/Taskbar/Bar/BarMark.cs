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
/// <param name="Length">Length of one piece of the line along the bar; 0 = none.</param>
/// <param name="Thickness">Its thickness.</param>
/// <param name="Pieces">Equal pieces of the line, one for each window; three stand for three and more.</param>
public readonly record struct BarMark(double Length, double Thickness, int Pieces, bool HasArea, bool HasFrame)
{
    private const int MostPieces = 3;

    public bool HasLine => Pieces > 0;
    public bool HasSecond => Pieces > 1;
    public bool HasThird => Pieces > 2;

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
        var pieces = length > 0 ? Math.Clamp(windows, 1, MostPieces) : 0;
        // With the gaps of 4 between them, the pieces are never longer than the longest line. A dot stays a dot.
        if (style != BarMarkStyle.Dot && pieces > 1)
            length = pieces > 2 ? 6 : style == BarMarkStyle.LongLine ? 11 : 7;
        return new BarMark(length, thickness, pieces,
            style is BarMarkStyle.Area or BarMarkStyle.LineAndArea, style == BarMarkStyle.Frame);
    }

    /// <summary>The mark of an app in its state, as set.</summary>
    public static BarMark For(BarSettings settings, int windows, bool active)
    {
        var style = windows == 0 ? settings.ClosedMark : active ? settings.ActiveMark : settings.OpenMark;
        var mark = For(style, windows);
        if (windows < 2 || mark.HasLine || style == BarMarkStyle.None) return mark;

        // An area or a frame cannot show several windows: the pieces come with it, as at the other open apps.
        var line = For(settings.OpenMark, windows);
        if (!line.HasLine) line = For(BarMarkStyle.ShortLine, windows);
        return line with { HasArea = mark.HasArea, HasFrame = mark.HasFrame };
    }
}
