using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>
/// Turns the look chosen for the IDX bar into a color, a window effect and a matching text color. The bar paints the
/// color itself; the window effect (<see cref="Underlay"/>) only decides what is behind it.
/// </summary>
public static class BarAppearance
{
    private static readonly ColorUtil.Argb Fallback = new(255, 0x20, 0x20, 0x20);

    /// <summary>The fill actually shown: solid while a window is maximized, if wanted.</summary>
    public static BarFill EffectiveFill(BarSettings settings, bool maximized) =>
        maximized && settings.OpaqueWhenMaximized ? BarFill.Solid : settings.Fill;

    /// <summary>Effect and color (with alpha) for the bar.</summary>
    public static TaskbarLook LookFor(BarSettings settings, bool maximized)
    {
        var c = ColorOf(settings);
        var alpha = (byte)Math.Round(Math.Clamp(settings.Opacity, 0, 1) * 255);
        return EffectiveFill(settings, maximized) switch
        {
            BarFill.Solid => new TaskbarLook(TaskbarEffect.Opaque, 255, c.R, c.G, c.B, false),
            BarFill.Transparent => new TaskbarLook(TaskbarEffect.Clear, alpha, c.R, c.G, c.B, false),
            _ => new TaskbarLook(TaskbarEffect.Acrylic, alpha, c.R, c.G, c.B, false),
        };
    }

    /// <summary>
    /// The window effect behind the painted color, itself without color: Windows versions treat its color differently,
    /// so the chosen color must not depend on it. A solid bar needs no effect at all.
    /// </summary>
    public static TaskbarLook Underlay(TaskbarLook look) => look.Effect switch
    {
        TaskbarEffect.Opaque => TaskbarLook.Default,
        // Plain blur without a tint: newer Windows builds mix the brightness of any tint into acrylic, even at
        // 1/255 alpha, so a black one made the glass bar almost black.
        TaskbarEffect.Acrylic => new TaskbarLook(TaskbarEffect.Blur, 0, 0, 0, 0, false),
        _ => new TaskbarLook(look.Effect, 0, 0, 0, 0, false),
    };

    /// <summary>
    /// True when the bar color is dark, so text and icons should be light. For an almost clear bar the desktop
    /// shows through; the chosen color still decides, so picking a light color gives dark text.
    /// </summary>
    public static bool IsDarkSurface(BarSettings settings) => ColorOf(settings).Luminance < 0.4;

    private static ColorUtil.Argb ColorOf(BarSettings settings) =>
        ColorUtil.TryParse(settings.Color, out var c) ? c : Fallback;
}
