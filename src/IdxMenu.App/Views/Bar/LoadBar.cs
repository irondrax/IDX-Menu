using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>A flat bar that fills with the load, orange when it gets high and red at the limit.</summary>
public sealed class LoadBar : FrameworkElement
{
    private static readonly Brush High = Frozen(0xFF, 0x95, 0x00), Critical = Frozen(0xFF, 0x3B, 0x30);

    public static readonly DependencyProperty PercentProperty = Register(nameof(Percent), 0);
    public static readonly DependencyProperty LevelProperty = Register(nameof(Level), LoadLevel.Normal);
    public static readonly DependencyProperty ForegroundProperty = Register<Brush>(nameof(Foreground), Brushes.White);
    public static readonly DependencyProperty CornerRadiusProperty = Register(nameof(CornerRadius), new CornerRadius(6));

    private static DependencyProperty Register<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(LoadBar),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public int Percent { get => (int)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
    public LoadLevel Level { get => (LoadLevel)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    /// <summary>Corners as everywhere in the design.</summary>
    public CornerRadius CornerRadius { get => (CornerRadius)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var all = new Rect(RenderSize);
        var radius = Math.Min(CornerRadius.TopLeft, all.Height / 2);
        dc.PushOpacity(0.25);
        dc.DrawRoundedRectangle(Foreground, null, all, radius, radius);
        dc.Pop();
        // Never quite empty: a dot shows that it works.
        var width = Math.Max(all.Height, all.Width * Math.Clamp(Percent, 0, 100) / 100);
        var fill = Level switch { LoadLevel.High => High, LoadLevel.Critical => Critical, _ => Foreground };
        dc.DrawRoundedRectangle(fill, null, new Rect(0, 0, Math.Min(width, all.Width), all.Height), radius, radius);
    }
}
