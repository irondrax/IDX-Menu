using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Settings;

/// <summary>A small drawing of an app with one of the marks of the bar. Readable on light and dark alike.</summary>
public sealed class MarkPreview : FrameworkElement
{
    public static readonly DependencyProperty MarkProperty = DependencyProperty.Register(
        nameof(Mark), typeof(BarMarkStyle), typeof(MarkPreview), new FrameworkPropertyMetadata(BarMarkStyle.None, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush Area = StylePreview.Frozen(new SolidColorBrush(Color.FromArgb(0x60, 0x2E, 0x9B, 0xE0)));
    private static readonly Brush App = StylePreview.Frozen(new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA2)));
    private static readonly Brush Line = StylePreview.Frozen(new SolidColorBrush(Color.FromRgb(0x2E, 0x9B, 0xE0)));
    private static readonly Pen Frame = new(Line, 1.5);

    static MarkPreview() => Frame.Freeze();

    public BarMarkStyle Mark { get => (BarMarkStyle)GetValue(MarkProperty); set => SetValue(MarkProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(24, 24);

    protected override void OnRender(DrawingContext dc)
    {
        if (Mark is BarMarkStyle.Area or BarMarkStyle.LineAndArea) dc.DrawRoundedRectangle(Area, null, new Rect(0, 0, 24, 24), 5, 5);
        if (Mark == BarMarkStyle.Frame) dc.DrawRoundedRectangle(null, Frame, new Rect(1, 1, 22, 22), 5, 5);
        dc.DrawRoundedRectangle(App, null, new Rect(6, 4, 12, 12), 3, 3);
        var length = Mark switch
        {
            BarMarkStyle.Dot => 5,
            BarMarkStyle.ShortLine or BarMarkStyle.LineAndArea => 10,
            BarMarkStyle.LongLine => 24,
            _ => 0,
        };
        var thickness = Mark == BarMarkStyle.Dot ? 5 : 3;
        if (length > 0) dc.DrawRoundedRectangle(Line, null, new Rect(12 - length / 2.0, 24 - thickness, length, thickness), thickness / 2.0, thickness / 2.0);
    }
}
