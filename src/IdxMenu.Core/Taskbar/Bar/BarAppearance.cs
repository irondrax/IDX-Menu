using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Turns the look chosen for the IDX bar into window effects and a matching text color.</summary>
public static class BarAppearance
{
    private static readonly ColorUtil.Argb Fallback = new(255, 0x20, 0x20, 0x20);

    /// <summary>The fill actually shown: solid while a window is maximized, if wanted.</summary>
    public static BarFill EffectiveFill(BarSettings settings, bool maximized) =>
        maximized && settings.OpaqueWhenMaximized ? BarFill.Solid : settings.Fill;

    /// <summary>The window effect for the bar.</summary>
    public static TaskbarLook LookFor(BarSettings settings, bool maximized)
    {
        var c = ColorOf(settings);
        var alpha = (byte)Math.Round(Math.Clamp(settings.Opacity, 0, 1) * 255);
        return EffectiveFill(settings, maximized) switch
        {
            BarFill.Solid => new TaskbarLook(TaskbarEffect.Opaque, 255, c.R, c.G, c.B, false),
            BarFill.Transparent => new TaskbarLook(TaskbarEffect.Clear, alpha, c.R, c.G, c.B, false),
            // Acrylic with a fully transparent tint renders glitchy on some builds; 1/255 is invisible.
            _ => new TaskbarLook(TaskbarEffect.Acrylic, Math.Max((byte)1, alpha), c.R, c.G, c.B, false),
        };
    }

    /// <summary>
    /// True when the bar color is dark, so text and icons should be light. For an almost clear bar the desktop
    /// shows through; the chosen color still decides, so picking a light color gives dark text.
    /// </summary>
    public static bool IsDarkSurface(BarSettings settings) => ColorOf(settings).Luminance < 0.4;

    private static ColorUtil.Argb ColorOf(BarSettings settings) =>
        ColorUtil.TryParse(settings.Color, out var c) ? c : Fallback;
}
