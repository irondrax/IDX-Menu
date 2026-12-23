using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Visuals;
using ThemeMode = IdxMenu.Core.Models.ThemeMode;

namespace IdxMenu.App.Services;

/// <summary>
/// Turns appearance settings plus the Windows theme into application wide resources. All views use
/// DynamicResource, so a change is visible immediately (live preview from the settings window).
/// </summary>
public sealed class ThemeManager
{
    public bool IsDark { get; private set; }

    /// <summary>Accent color as 0xRRGGBB (used for the DWM window border).</summary>
    public uint AccentRgb { get; private set; }

    public event EventHandler? Changed;

    public void Apply(AppSettings settings)
    {
        var a = settings.Appearance;
        IsDark = a.Theme switch
        {
            ThemeMode.Dark => true,
            ThemeMode.Light => false,
            _ => SystemTheme.IsSystemDark,
        };

        // Accent: Windows uses a lighter shade on dark and a darker shade on light backgrounds.
        Color accentBase, accentFill;
        if (a.UseSystemAccent)
        {
            var palette = SystemTheme.AccentPalette;
            accentBase = FromRgb(palette[3]);
            accentFill = FromRgb(IsDark ? palette[1] : palette[4]);
        }
        else
        {
            ColorUtil.TryParse(a.AccentColor, out var c);
            accentBase = Color.FromRgb(c.R, c.G, c.B);
            accentFill = IsDark ? Blend(accentBase, Colors.White, 0.35) : Blend(accentBase, Colors.Black, 0.15);
        }
        AccentRgb = (uint)(accentBase.R << 16 | accentBase.G << 8 | accentBase.B);
        var onAccent = Luminance(accentFill) > 0.45 ? Colors.Black : Colors.White;

        // Tint: the layer above the backdrop. Solid backdrop → fully opaque.
        var tintBase = IsDark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3);
        if (a.TintColor is not null && ColorUtil.TryParse(a.TintColor, out var tc)) tintBase = Color.FromRgb(tc.R, tc.G, tc.B);
        var glass = a.Backdrop == BackdropKind.Glass;
        var tintAlpha = a.Backdrop switch
        {
            BackdropKind.Solid => 1.0,
            // Glass stays see-through but keeps a minimum scrim so text remains readable on bright wallpapers.
            BackdropKind.Glass => Math.Clamp(a.TintOpacity, 0.12, 0.6),
            _ => a.TintOpacity,
        };
        var tint = WithAlpha(tintBase, tintAlpha);

        // Text color follows the tint brightness (a custom light tint in dark mode stays readable).
        var darkSurface = a.TintColor is null ? IsDark : Luminance(tintBase) < 0.4;
        var fg = darkSurface ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A);
        var overlayBase = darkSurface ? Colors.White : Colors.Black;

        var r = Application.Current.Resources;
        Set(r, "Menu.Tint", tint);
        Set(r, "Menu.TintSolid", WithAlpha(tintBase, Math.Max(0.92, tintAlpha)));
        Set(r, "Menu.Border", a.ShowBorder ? WithAlpha(accentBase, 0.55) : WithAlpha(overlayBase, darkSurface ? 0.10 : 0.12));
        Set(r, "Text.Primary", fg);
        Set(r, "Text.Secondary", WithAlpha(fg, darkSurface ? 0.72 : 0.66));
        Set(r, "Text.Disabled", WithAlpha(fg, 0.40));
        Set(r, "Item.Hover", WithAlpha(overlayBase, darkSurface ? 0.08 : 0.05));
        Set(r, "Item.Pressed", WithAlpha(overlayBase, darkSurface ? 0.05 : 0.03));
        Set(r, "Item.Selected", WithAlpha(accentFill, darkSurface ? 0.22 : 0.16));
        Set(r, "Card.Background", WithAlpha(darkSurface ? Colors.White : Colors.White, darkSurface ? 0.05 : 0.60));
        Set(r, "Card.Border", WithAlpha(overlayBase, darkSurface ? 0.08 : 0.08));
        Set(r, "Input.Background", WithAlpha(darkSurface ? Colors.Black : Colors.White, darkSurface ? 0.28 : 0.80));
        Set(r, "Divider", WithAlpha(overlayBase, darkSurface ? 0.10 : 0.10));
        Set(r, "Overlay.Background", WithAlpha(darkSurface ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xF9, 0xF9, 0xF9), 0.97));
        Set(r, "Dashboard.Background", WithAlpha(darkSurface ? Colors.Black : Colors.White, Math.Max(0.35, tintAlpha * 0.8)));
        Set(r, "Accent", accentFill);
        Set(r, "Accent.Base", accentBase);
        Set(r, "Accent.Foreground", onAccent);
        Set(r, "Accent.Subtle", WithAlpha(accentFill, 0.18));
        Set(r, "Tile.Background", WithAlpha(accentBase, darkSurface ? 0.55 : 0.75));
        Set(r, "Tile.Foreground", Colors.White);
        Set(r, "Scroll.Thumb", WithAlpha(overlayBase, 0.35));

        // Glass layers (edge light, sheen); collapsed for every other material.
        r["Glass.Visibility"] = glass ? Visibility.Visible : Visibility.Collapsed;
        r["Glass.Edge"] = Frozen(new LinearGradientBrush(
            [
                new GradientStop(WithAlpha(Colors.White, darkSurface ? 0.42 : 0.85), 0),
                new GradientStop(WithAlpha(Colors.White, darkSurface ? 0.10 : 0.35), 0.45),
                new GradientStop(WithAlpha(Colors.White, darkSurface ? 0.18 : 0.55), 1),
            ], 90));
        // Sheen at the top, clear middle, a little depth at the bottom.
        r["Glass.Sheen"] = Frozen(new LinearGradientBrush(
            [
                new GradientStop(WithAlpha(Colors.White, darkSurface ? 0.16 : 0.30), 0),
                new GradientStop(WithAlpha(Colors.White, 0), 0.38),
                new GradientStop(WithAlpha(Colors.Black, 0), 0.55),
                new GradientStop(WithAlpha(Colors.Black, darkSurface ? 0.16 : 0.06), 1),
            ], 90));

        r["Menu.CornerRadius"] = new CornerRadius(a.CornerRadius);
        r["Item.CornerRadius"] = new CornerRadius(Math.Min(a.CornerRadius, 6));
        r["Card.CornerRadius"] = new CornerRadius(Math.Min(a.CornerRadius, 8));

        var f = a.FontScale;
        r["Font.Small"] = 12.0 * f;
        r["Font.Base"] = 14.0 * f;
        r["Font.Title"] = 16.0 * f;
        r["Font.Large"] = 20.0 * f;
        r["Font.Huge"] = 28.0 * f;
        r["Icon.Small"] = (double)a.IconSize;
        r["Icon.Grid"] = (double)a.GridIconSize;
        r["Icon.Huge"] = (double)settings.Layout.DashboardIconSize;

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void Set(ResourceDictionary r, string key, Color color)
    {
        // Runs on every click in the settings: an unchanged color must not make every window look it up again.
        if (r[key] is SolidColorBrush current && current.Color == color) return;
        // Replace the brush (frozen brushes are cheaper and thread-safe).
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        r[key] = brush;
        r[key + ".Color"] = color;
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static Color FromRgb(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Color WithAlpha(Color c, double alpha) =>
        Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);

    private static Color Blend(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static double Luminance(Color c) =>
        new ColorUtil.Argb(255, c.R, c.G, c.B).Luminance;
}
