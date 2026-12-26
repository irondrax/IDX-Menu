using System.Windows;
using System.Windows.Media;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// The symbol of "show desktop": a stack of windows, and while the desktop is shown the same windows folded flat with
/// an arrow that brings them back. Drawn on whole pixels of a 16 x 16 grid, so it is as sharp as the other symbols.
/// </summary>
public sealed class DesktopSymbol : FrameworkElement
{
    private const double Side = 16, Middle = 0.7, Back = 0.4;

    private static readonly Rect FrontWindow = new(0, 7, 10, 8), MiddleWindow = new(3, 4, 10, 8), BackWindow = new(6, 1, 10, 8);
    // What lies behind shows only its rest: the bar is see-through, so nothing can simply be painted over.
    private static readonly Geometry MiddleRest = Rest(MiddleWindow, FrontWindow), BackRest = Rest(BackWindow, MiddleWindow);
    private static readonly Geometry Arrow = Frozen(Geometry.Parse("M 4.5,4.5 L 8,1 L 11.5,4.5"));

    public static readonly DependencyProperty IsDesktopShownProperty = Register(nameof(IsDesktopShown), false);
    public static readonly DependencyProperty ForegroundProperty = Register<Brush>(nameof(Foreground), Brushes.White);

    private static DependencyProperty Register<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(DesktopSymbol),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool IsDesktopShown { get => (bool)GetValue(IsDesktopShownProperty); set => SetValue(IsDesktopShownProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override Size MeasureOverride(Size available) => new(Side, Side);

    protected override void OnRender(DrawingContext dc)
    {
        if (IsDesktopShown)
        {
            var pen = new Pen(Foreground, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, pen, Arrow);
            Draw(dc, Back, Folded(7));
            Draw(dc, Middle, Folded(10));
            Draw(dc, 1, Folded(13));
        }
        else
        {
            Draw(dc, Back, BackRest);
            Draw(dc, Middle, MiddleRest);
            Draw(dc, 1, new RectangleGeometry(FrontWindow, 2, 2));
        }
    }

    private void Draw(DrawingContext dc, double opacity, Geometry shape)
    {
        dc.PushOpacity(opacity);
        dc.DrawGeometry(Foreground, null, shape);
        dc.Pop();
    }

    private static RectangleGeometry Folded(double top) => new(new Rect(1, top, 14, 2), 1, 1);

    private static Geometry Rest(Rect window, Rect before)
    {
        before.Inflate(1, 1);
        return Frozen(Geometry.Combine(new RectangleGeometry(window, 2, 2), new RectangleGeometry(before, 3, 3), GeometryCombineMode.Exclude, null));
    }

    private static Geometry Frozen(Geometry geometry)
    {
        geometry.Freeze();
        return geometry;
    }
}
