using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace IdxMenu.App.Views.Bar;

/// <summary>A small sheet of a calendar: white with a head in the color of the calendar, so it is seen on any bar. The day is its child.</summary>
public sealed class CalendarLeaf : Decorator
{
    private const double Head = 0.28;

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color), typeof(Brush), typeof(CalendarLeaf),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(CalendarLeaf),
        new FrameworkPropertyMetadata(new CornerRadius(6), FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Color { get => (Brush?)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    /// <summary>Corners as everywhere in the design.</summary>
    public CornerRadius CornerRadius { get => (CornerRadius)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var sheet = new Rect(RenderSize);
        var radius = Math.Min(CornerRadius.TopLeft, sheet.Height / 4);
        dc.PushClip(new RectangleGeometry(sheet, radius, radius));
        dc.DrawRectangle(Brushes.White, null, sheet);
        dc.DrawRectangle(Color, null, new Rect(0, 0, sheet.Width, Math.Round(sheet.Height * Head)));
        dc.Pop();
    }

    protected override Size MeasureOverride(Size available)
    {
        // Only the white part belongs to the day, or it would be cut off.
        if (double.IsInfinity(available.Height)) return base.MeasureOverride(available);
        var head = Math.Round(available.Height * Head);
        Child?.Measure(new Size(available.Width, Math.Max(0, available.Height - head)));
        return Child is null ? default : new Size(Child.DesiredSize.Width, Child.DesiredSize.Height + head);
    }

    protected override Size ArrangeOverride(Size size)
    {
        // In the middle of the white part.
        var head = Math.Round(size.Height * Head);
        Child?.Arrange(new Rect(0, head, size.Width, Math.Max(0, size.Height - head)));
        return size;
    }
}
