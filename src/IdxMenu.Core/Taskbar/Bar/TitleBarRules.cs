namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>What the slim bar at the top does with the title bar of a window of another program.</summary>
public enum TitleBarStep { None, Take, GiveBack }

/// <summary>Where a window goes that is let go after it was pulled off the bar.</summary>
public enum DropPlace { Stay, Maximize, LeftHalf, RightHalf }

/// <summary>State of a window, as far as its title bar is concerned.</summary>
/// <param name="CoversMonitor">Over the whole monitor: a full screen window looks after its frame itself.</param>
public readonly record struct FramedWindow(bool Maximized, bool Minimized, bool CoversMonitor);

/// <summary>
/// The slim bar at the top takes over the title bar of a maximized window, if Windows draws it. Programs with a
/// title bar of their own (tabs, menus) keep it.
/// </summary>
public static class TitleBarRules
{
    /// <param name="wanted">Switched on, and there is a slim bar on the monitor of the window.</param>
    /// <param name="onTop">No other maximized window of the monitor is above it.</param>
    public static TitleBarStep StepFor(FramedWindow window, bool taken, bool wanted, bool onTop)
    {
        if (taken)
        {
            if (!wanted || window.Minimized) return TitleBarStep.GiveBack;
            if (window.CoversMonitor) return TitleBarStep.None;
            return window.Maximized ? TitleBarStep.None : TitleBarStep.GiveBack;
        }
        return wanted && onTop && window is { Maximized: true, Minimized: false, CoversMonitor: false } ? TitleBarStep.Take : TitleBarStep.None;
    }

    /// <summary>
    /// Whether Windows draws the title bar: only then the content begins below it. Programs that draw their own let
    /// the content begin at the top of the window.
    /// </summary>
    /// <param name="contentTop">From the top of the window to its content (pixels).</param>
    public static bool IsDrawnByWindows(bool hasCaptionStyle, int contentTop, int captionHeight) =>
        hasCaptionStyle && captionHeight > 0 && contentTop >= captionHeight;

    /// <summary>Like Windows does it: at the top it is maximized again, at the sides it takes half of the screen.</summary>
    /// <param name="workTop">Where the slim bar ends.</param>
    public static DropPlace DropAt(LayoutRect monitor, double workTop, int pointerX, int pointerY) =>
        pointerY < workTop ? DropPlace.Maximize
        : pointerX <= monitor.X ? DropPlace.LeftHalf
        : pointerX >= monitor.Right - 1 ? DropPlace.RightHalf
        : DropPlace.Stay;

    /// <summary>Where a maximized window goes when it is pulled off the bar: below the pointer, at the same part of its width.</summary>
    public static LayoutRect PulledOff(LayoutRect maximized, double width, double height, int pointerX, int pointerY, double grip)
    {
        var part = maximized.Width <= 0 ? 0.5 : Math.Clamp((pointerX - maximized.X) / maximized.Width, 0, 1);
        return new LayoutRect(Math.Round(pointerX - part * width), Math.Round(pointerY - grip), width, height);
    }
}
