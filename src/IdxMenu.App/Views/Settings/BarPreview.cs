using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Settings;

/// <summary>A small drawing of a screen with one of the taskbars of the building kit, like <see cref="StylePreview"/>.</summary>
public sealed class BarPreview : FrameworkElement
{
    public static readonly DependencyProperty BarProperty = DependencyProperty.Register(
        nameof(Bar), typeof(KitBar), typeof(BarPreview), new FrameworkPropertyMetadata(KitBar.Full, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush Panel = StylePreview.Frozen(new SolidColorBrush(Color.FromArgb(0xE6, 0x24, 0x24, 0x2A)));
    private static readonly Brush Icon = StylePreview.Frozen(new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));
    private static readonly Brush Logo = StylePreview.Frozen(new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0xFF)));

    public KitBar Bar { get => (KitBar)GetValue(BarProperty); set => SetValue(BarProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize), 5, 5));
        dc.DrawRectangle(StylePreview.Wallpaper, null, new Rect(RenderSize));
        var middle = Math.Round(w / 2);
        switch (Bar)
        {
            case KitBar.Pills:
                Box(6, h - 19, 18, 13, 6.5);
                Box(middle - 25, h - 19, 50, 13, 6.5);
                Box(w - 32, h - 19, 26, 13, 6.5);
                Dot(15, h - 12.5, Logo);
                Apps(middle, h - 12.5);
                Dot(w - 23, h - 12.5, Icon, 1.5);
                Dot(w - 15, h - 12.5, Icon, 1.5);
                break;
            case KitBar.Dock:
                Box(0, 0, w, 9, 0);
                dc.DrawRectangle(Icon, null, new Rect(middle - 8, 3.5, 16, 2));
                Dot(w - 14, 4.5, Icon, 1.5);
                Dot(w - 7, 4.5, Icon, 1.5);
                Box(middle - 32, h - 22, 64, 16, 5);
                Dot(middle - 23, h - 14, Logo);
                Apps(middle + 6, h - 14);
                break;
            default:
                Box(0, h - 15, w, 15, 0);
                if (Bar == KitBar.Windows)
                {
                    // The four panes of the Start button of Windows.
                    foreach (var (x, y) in new[] { (0, 0), (4, 0), (0, 4), (4, 4) })
                        dc.DrawRectangle(Logo, null, new Rect(middle - 27 + x, h - 11 + y, 3, 3));
                }
                else Dot(middle - 24, h - 7.5, Logo);
                Apps(middle + 5, h - 7.5);
                Dot(w - 16, h - 7.5, Icon, 1.5);
                Dot(w - 8, h - 7.5, Icon, 1.5);
                break;
        }
        dc.Pop();

        void Box(double x, double y, double width, double height, double radius) =>
            dc.DrawRoundedRectangle(Panel, null, new Rect(x, y, width, height), radius, radius);
        void Dot(double x, double y, Brush brush, double radius = 3) => dc.DrawEllipse(brush, null, new Point(x, y), radius, radius);
        void Apps(double x, double y)
        {
            for (var i = -1; i <= 1; i++) Dot(x + i * 11, y, Icon);
        }
    }
}
