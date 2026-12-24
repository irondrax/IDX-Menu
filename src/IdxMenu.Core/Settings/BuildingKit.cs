using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>The taskbars of the building kit. Whether the full one floats is a brick of its own.</summary>
public enum KitBar { Windows, Full, Pills, Dock }

/// <summary>
/// The first page of the settings: taskbar, start menu, floating and transparency, four choices that fit together
/// whatever is chosen. A choice changes only its own part; everything finer stays as set on the other pages.
/// </summary>
public static class BuildingKit
{
    public static KitBar Bar(AppSettings s) => s.Taskbar.Mode != TaskbarMode.IdxBar ? KitBar.Windows : s.Taskbar.Bar.Form() switch
    {
        BarForm.Pills or BarForm.AttachedPills => KitBar.Pills,
        BarForm.Dock => KitBar.Dock,
        _ => KitBar.Full,
    };

    public static void SetBar(AppSettings s, KitBar bar)
    {
        if (Bar(s) == bar) return;
        var transparent = IsTransparent(s);
        s.Taskbar.Mode = bar == KitBar.Windows ? TaskbarMode.Windows : TaskbarMode.IdxBar;
        if (bar != KitBar.Windows) s.Taskbar.Bar.SetForm(FormOf(bar, s.Taskbar.Bar.Floating));
        SetTransparent(s, transparent);
    }

    private static BarForm FormOf(KitBar bar, bool floating) => bar switch
    {
        KitBar.Dock => BarForm.Dock,
        KitBar.Pills => floating ? BarForm.Pills : BarForm.AttachedPills,
        _ => floating ? BarForm.Floating : BarForm.Attached,
    };

    /// <summary>The dock always floats, the taskbar of Windows never does.</summary>
    public static bool CanChooseFloating(AppSettings s) => Bar(s) is KitBar.Full or KitBar.Pills;

    public static bool IsFloating(AppSettings s) => Bar(s) != KitBar.Windows && s.Taskbar.Bar.Floating;

    public static void SetFloating(AppSettings s, bool floating)
    {
        if (CanChooseFloating(s)) s.Taskbar.Bar.SetForm(FormOf(Bar(s), floating));
    }

    public static bool IsTransparent(AppSettings s) => Bar(s) == KitBar.Windows
        ? s.Taskbar.Enabled && s.Appearance.Backdrop != BackdropKind.Solid
        : s.Taskbar.Bar.Fill != BarFill.Solid;

    /// <summary>For bar and menu alike. Colors stay, and so does a transparency that is there already.</summary>
    public static void SetTransparent(AppSettings s, bool transparent)
    {
        var (bar, look) = (s.Taskbar.Bar, s.Appearance);
        if (Bar(s) == KitBar.Windows)
        {
            s.Taskbar.Enabled = transparent;
            if (transparent == (look.Backdrop == BackdropKind.Solid)) look.Backdrop = transparent ? BackdropKind.Acrylic : BackdropKind.Solid;
            if (transparent && look.TintOpacity > MostlyOpaque) look.TintOpacity = Clear;
        }
        else
        {
            if (IsTransparent(s) != transparent)
            {
                look.MatchBar = true; // one switch for both
                bar.Fill = transparent ? BarFill.Glass : BarFill.Solid;
                if (transparent && bar.Opacity > MostlyOpaque) bar.Opacity = Clear; // otherwise nothing would be seen of it
            }
            if (transparent == (MenuAppearance.LookFor(s).Backdrop == BackdropKind.Solid)) look.MatchBar = true;
        }
    }

    private const double MostlyOpaque = 0.9, Clear = 0.5;
}
