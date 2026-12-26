using System.Windows;
using System.Windows.Media;

namespace IdxMenu.App.Views.Settings;

/// <summary>A small picture of how the monitors stand, with one of them marked: tells apart two of the same model.</summary>
public sealed class MonitorMap : FrameworkElement
{
    public static readonly DependencyProperty MonitorsProperty = Register<IReadOnlyList<Rect>?>(nameof(Monitors), null);
    public static readonly DependencyProperty CurrentProperty = Register(nameof(Current), Rect.Empty);
    public static readonly DependencyProperty ForegroundProperty = Register<Brush>(nameof(Foreground), Brushes.White);

    private static DependencyProperty Register<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(MonitorMap),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<Rect>? Monitors { get => (IReadOnlyList<Rect>?)GetValue(MonitorsProperty); set => SetValue(MonitorsProperty, value); }
    public Rect Current { get => (Rect)GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Monitors is not { Count: > 0 } monitors) return;
        var all = Rect.Empty;
        foreach (var m in monitors) all.Union(m);
        if (all.Width <= 0 || all.Height <= 0) return;
        var scale = Math.Min(ActualWidth / all.Width, ActualHeight / all.Height);
        var (left, top) = ((ActualWidth - all.Width * scale) / 2, (ActualHeight - all.Height * scale) / 2);
        foreach (var m in monitors)
        {
            var r = new Rect(left + (m.X - all.X) * scale, top + (m.Y - all.Y) * scale, m.Width * scale, m.Height * scale);
            if (r.Width > 3 && r.Height > 3) r.Inflate(-0.75, -0.75); // a gap between neighbours
            dc.PushOpacity(m == Current ? 1 : 0.3);
            dc.DrawRoundedRectangle(Foreground, null, r, 1.5, 1.5);
            dc.Pop();
        }
    }
}
