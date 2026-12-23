using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>Marks a day of the month in the colors of the calendars that have an appointment on it.</summary>
public sealed class DayMarks : FrameworkElement
{
    public const int MaxColors = 3;

    /// <summary>Side of the marked square of a day: room for the number in its middle and the marks below.</summary>
    public const double Side = 42;
    private const double Gap = 2, Bottom = 4;

    public static readonly DependencyProperty ColorsProperty = Register<IReadOnlyList<Brush>?>(nameof(Colors), null);
    public static readonly DependencyProperty KindProperty = Register(nameof(Kind), CalendarMark.Dots);
    public static readonly DependencyProperty SizeProperty = Register(nameof(Size), 6);
    public static readonly DependencyProperty OutlineProperty = Register<Brush?>(nameof(Outline), null);

    public static readonly DependencyProperty CornerRadiusProperty = Register(nameof(CornerRadius), new CornerRadius(6));

    private static DependencyProperty Register<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(DayMarks),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<Brush>? Colors { get => (IReadOnlyList<Brush>?)GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }
    public CalendarMark Kind { get => (CalendarMark)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public int Size { get => (int)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    /// <summary>Corners of the area, as everywhere in the design.</summary>
    public CornerRadius CornerRadius { get => (CornerRadius)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }

    /// <summary>Set on a day that is filled itself (today): the marks get an edge, and an area would not be seen.</summary>
    public Brush? Outline { get => (Brush?)GetValue(OutlineProperty); set => SetValue(OutlineProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Colors is not { Count: > 0 } colors) return;
        var count = Math.Min(colors.Count, MaxColors);
        if (Kind == CalendarMark.Area && Outline is null) DrawArea(dc, colors, count);
        else if (Kind == CalendarMark.Dots) DrawRow(dc, colors, count, Size, Size);
        else
        {
            // Lines share the same length, whatever the number of calendars.
            var height = Kind == CalendarMark.Area ? 3 : Size / 2.0 + 0.5;
            DrawRow(dc, colors, count, (20 - Gap * (count - 1)) / count, height);
        }
    }

    private void DrawRow(DrawingContext dc, IReadOnlyList<Brush> colors, int count, double width, double height)
    {
        var x = (ActualWidth - count * width - (count - 1) * Gap) / 2;
        var y = ActualHeight - Bottom - height;
        var radius = height / 2;
        for (var i = 0; i < count; i++, x += width + Gap)
        {
            if (Outline is { } outline) dc.DrawRoundedRectangle(outline, null, new Rect(x - 1, y - 1, width + 2, height + 2), radius + 1, radius + 1);
            dc.DrawRoundedRectangle(colors[i], null, new Rect(x, y, width, height), radius, radius);
        }
    }

    private void DrawArea(DrawingContext dc, IReadOnlyList<Brush> colors, int count)
    {
        var size = Math.Min(Side, Math.Min(ActualWidth, ActualHeight));
        var area = new Rect((ActualWidth - size) / 2, (ActualHeight - size) / 2, size, size);
        var radius = Math.Min(CornerRadius.TopLeft, size / 2);
        dc.PushClip(new RectangleGeometry(area, radius, radius));
        dc.PushOpacity(0.45);
        for (var i = 0; i < count; i++) dc.DrawRectangle(colors[i], null, new Rect(area.X + i * size / count, area.Y, size / count, size));
        dc.Pop();
        dc.Pop();
    }
}
