using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>Material and color of the start menu as shown.</summary>
/// <param name="TintColor">Null = derived from the light/dark theme.</param>
/// <param name="TintAlpha">0 = clear, 1 = solid.</param>
public readonly record struct MenuLook(BackdropKind Backdrop, string? TintColor, double TintAlpha);

/// <summary>Decides between the menu's own look and the one of the IDX bar.</summary>
public static class MenuAppearance
{
    /// <summary>The menu takes its look from the bar; only while the IDX bar is used.</summary>
    public static bool FollowsBar(AppSettings settings) =>
        settings.Appearance.MatchBar && settings.Taskbar.Mode == TaskbarMode.IdxBar;

    public static MenuLook LookFor(AppSettings settings)
    {
        if (FollowsBar(settings))
        {
            var bar = settings.Taskbar.Bar;
            return bar.Fill switch
            {
                BarFill.Solid => new MenuLook(BackdropKind.Solid, bar.Color, 1),
                BarFill.Transparent => new MenuLook(BackdropKind.Transparent, bar.Color, bar.Opacity),
                _ => new MenuLook(BackdropKind.Blur, bar.Color, bar.Opacity), // the bar's frosted glass is a plain blur, too
            };
        }
        var a = settings.Appearance;
        return new MenuLook(a.Backdrop, a.TintColor, a.Backdrop switch
        {
            BackdropKind.Solid => 1.0,
            // Glass stays see-through but keeps a minimum scrim so text remains readable on bright wallpapers.
            BackdropKind.Glass => Math.Clamp(a.TintOpacity, 0.12, 0.6),
            _ => a.TintOpacity,
        });
    }
}
