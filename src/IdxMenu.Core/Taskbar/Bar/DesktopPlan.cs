namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>What a click on "show desktop" does.</summary>
/// <param name="Hide">Windows to minimize, topmost first.</param>
/// <param name="Show">Windows to bring back, topmost first.</param>
/// <param name="Hidden">Windows to remember for the next click, topmost first.</param>
public sealed record DesktopPlan(IReadOnlyList<IntPtr> Hide, IReadOnlyList<IntPtr> Show, IReadOnlyList<IntPtr> Hidden)
{
    /// <param name="open">Windows on the screen, topmost first.</param>
    /// <param name="hidden">Windows an earlier click has hidden and that are still minimized, topmost first.</param>
    /// <param name="staying">Windows that did not go away at the earlier click: they must not keep the others from coming back.</param>
    public static DesktopPlan For(IReadOnlyList<IntPtr> open, IReadOnlyList<IntPtr> hidden, IReadOnlySet<IntPtr> staying)
    {
        var hide = open.Where(w => !staying.Contains(w)).ToList();
        // A window opened meanwhile goes as well, and all come back together.
        return hide.Count > 0
            ? new DesktopPlan(hide, [], [.. hide, .. hidden.Except(hide)])
            : new DesktopPlan([], hidden, []);
    }
}
