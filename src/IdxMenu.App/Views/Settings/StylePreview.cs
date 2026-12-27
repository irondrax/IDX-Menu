using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Models;

namespace IdxMenu.App.Views.Settings;

/// <summary>A small drawing of how a menu style is laid out. Vector only, so it stays sharp on every screen.</summary>
public sealed class StylePreview : FrameworkElement
{
    public static readonly DependencyProperty MenuProperty = DependencyProperty.Register(
        nameof(Menu), typeof(MenuStyle), typeof(StylePreview), new FrameworkPropertyMetadata(MenuStyle.Modern, FrameworkPropertyMetadataOptions.AffectsRender));

    internal static readonly Brush Wallpaper = Frozen(new LinearGradientBrush(
        [new(Color.FromRgb(0x3A, 0x6F, 0xD8), 0), new(Color.FromRgb(0x7A, 0x4F, 0xC9), 0.55), new(Color.FromRgb(0xE0, 0x73, 0x9B), 1)], new Point(0, 0), new Point(1, 1)));
    private static readonly Brush Panel = Frozen(new SolidColorBrush(Color.FromArgb(0xE6, 0x24, 0x24, 0x2A)));
    private static readonly Brush Solid = Frozen(new SolidColorBrush(Color.FromRgb(0x33, 0x35, 0x3C)));
    private static readonly Brush Accent = Frozen(new SolidColorBrush(Color.FromRgb(0x4C, 0x9C, 0xF0)));
    private static readonly Brush Part = Frozen(new SolidColorBrush(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF)));
    private static readonly Brush Line = Frozen(new SolidColorBrush(Color.FromArgb(0xA0, 0xFF, 0xFF, 0xFF)));
    private static readonly Brush Icon = Frozen(new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));

    public MenuStyle Menu { get => (MenuStyle)GetValue(MenuProperty); set => SetValue(MenuProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Wallpaper, null, new Rect(RenderSize), 5, 5);
        const double w = 100, h = 80; // all measures below are inside of the menu
        dc.PushTransform(new TranslateTransform(Math.Round((ActualWidth - w) / 2), Math.Round((ActualHeight - h) / 2)));
        Box(Panel, 0, 0, w, h, 5);
        switch (Menu)
        {
            case MenuStyle.Tiles:
                for (var row = 0; row < 3; row++)
                    for (var column = 0; column < 4; column++)
                    {
                        Box(Part, 8 + column * 21.5, 7 + row * 18, 19.5, 16, 3);
                        Dot(17.75 + column * 21.5, 15 + row * 18);
                    }
                Box(Part, 8, 64, 84, 9, 4.5);
                break;
            case MenuStyle.Windows7:
                Box(Part, 5, 5, 56, 70, 3);
                Lines(10, 11, 7, 5, 34);
                Box(Part, 9, 64, 48, 7, 3.5);
                Dot(80, 14, 6);
                Lines(68, 28, 0, 5, 24);
                break;
            case MenuStyle.Kickoff:
                Box(Part, 0, 0, w, 14, 5);
                Box(Part, 38, 4, 56, 6, 3);
                Lines(6, 20, 0, 5, 22);
                Box(Part, 34, 18, 1, 46, 0);
                Lines(41, 20, 7, 5, 38);
                Box(Part, 0, 68, w, 12, 5);
                break;
            case MenuStyle.Tokamak:
                Box(Part, 0, 0, w, 14, 5);
                Dot(9, 7, 3);
                Box(Part, 32, 4, 60, 6, 3);
                Box(Solid, 0, 14, w, 52, 0);
                Box(Accent, 4, 18, 22, 7, 1.5);
                Lines(6, 28, 0, 4, 17);
                Box(Part, 30, 14, 1, 52, 0);
                for (var row = 0; row < 3; row++)
                    for (var column = 0; column < 4; column++) Box(Icon, 36 + column * 15.5, 19 + row * 15.5, 10, 10, 2.5);
                Box(Solid, 6, 65, 26, 10, 2);
                Box(Line, 10, 69, 18, 2.5, 1.25);
                Box(Line, 62, 71, 14, 2.5, 1.25);
                Box(Line, 80, 71, 14, 2.5, 1.25);
                break;
            case MenuStyle.Windows11Current:
                Box(Part, 8, 6, 84, 8, 4);
                Dots(2, 22);
                // Below the pins the page goes on with categories.
                for (var column = 0; column < 4; column++) Box(Part, 9 + column * 21.5, 48, 17, 17, 3);
                Box(Line, 95, 20, 1.5, 18, 0.75);
                Box(Part, 0, 71, w, 9, 5);
                break;
            default:
                Box(Part, 8, 6, 84, 8, 4);
                Dots(3, 22);
                Dot(47, 58, 1.5);
                Dot(53, 58, 1.5);
                Box(Part, 0, 66, w, 14, 5);
                break;
        }
        dc.Pop();

        void Box(Brush brush, double x, double y, double width, double height, double radius) =>
            dc.DrawRoundedRectangle(brush, null, new Rect(x, y, width, height), radius, radius);
        void Dot(double x, double y, double radius = 3.2) => dc.DrawEllipse(Icon, null, new Point(x, y), radius, radius);
        void Dots(int rows, double top)
        {
            for (var row = 0; row < rows; row++)
                for (var column = 0; column < 5; column++) Dot(16 + column * 17, top + row * 13);
        }
        void Lines(double x, double y, double icon, int count, double width)
        {
            for (var i = 0; i < count; i++)
            {
                if (icon > 0) Box(Icon, x, y + i * 9.5, 5, 5, 1.5);
                Box(Line, x + icon, y + 1 + i * 9.5, width - i % 3 * 5, 3, 1.5);
            }
        }
    }

    internal static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
