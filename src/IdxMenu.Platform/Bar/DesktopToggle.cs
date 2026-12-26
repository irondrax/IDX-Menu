using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Taskbar;
using IdxMenu.Platform.Visuals;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Shows the desktop and brings the windows back as they were. Explorer's own switch only hides them reliably: with the
/// Windows taskbar replaced it does not bring them back. Windows the user had minimized stay minimized.
/// </summary>
internal sealed class DesktopToggle
{
    private const int StepMilliseconds = 25, MostSteps = 24;

    private IReadOnlyList<IntPtr> _hidden = [];
    private readonly HashSet<IntPtr> _staying = [];
    private IntPtr _active;
    private bool _busy;

    /// <summary>False: nothing to bring back, without asking for the windows.</summary>
    public bool HasHidden => _hidden.Count > 0;

    /// <summary>The next click brings windows back.</summary>
    public bool IsShown(IReadOnlyCollection<IntPtr> apps) => Plan(apps).Show.Count > 0;

    private DesktopPlan Plan(IReadOnlyCollection<IntPtr> apps) => DesktopPlan.For(
        InOrder(apps).Where(w => !IsIconic(w)).ToList(), _hidden.Where(w => apps.Contains(w) && IsIconic(w)).ToList(), _staying);

    /// <param name="apps">All app windows, also minimized ones.</param>
    public async Task Toggle(IReadOnlyCollection<IntPtr> apps)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var plan = Plan(apps);
            _hidden = plan.Hidden;
            if (plan.Hide.Count > 0) await Hide(plan.Hide);
            else if (plan.Show.Count > 0) await Show(plan.Show);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task Hide(IReadOnlyList<IntPtr> windows)
    {
        _active = GetForegroundWindow();
        // From the bottom up, so none of them appears before it goes. Asynchronous: an app that hangs must not stop the bar.
        foreach (var window in windows.Reverse()) ShowWindowAsync(window, SW_SHOWMINNOACTIVE);
        // Keys must not go to a window that cannot be seen.
        var desktop = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
        if (desktop != IntPtr.Zero) WindowActivator.Activate(desktop);
        await Until(() => windows.All(IsIconic));
        _staying.Clear();
        _staying.UnionWith(windows.Where(w => !IsIconic(w)));
    }

    private async Task Show(IReadOnlyList<IntPtr> windows)
    {
        // Maximized ones become maximized again.
        foreach (var window in windows.Reverse()) ShowWindowAsync(window, SW_RESTORE);
        await Until(() => !windows.Any(IsIconic));
        // Each app shows its windows in its own time: put them in their old order.
        var above = IntPtr.Zero; // the top
        foreach (var window in windows.Where(w => !IsIconic(w) && !IsHungAppWindow(w)))
        {
            SetWindowPos(window, above, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            above = window;
        }
        var active = windows.Contains(_active) ? _active : windows[0];
        if (!IsIconic(active)) WindowActivator.Activate(active);
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < MostSteps && !done(); i++) await Task.Delay(StepMilliseconds);
    }

    /// <summary>The visible ones of these windows, topmost first; without those of other virtual desktops.</summary>
    private static List<IntPtr> InOrder(IReadOnlyCollection<IntPtr> windows)
    {
        var ordered = new List<IntPtr>();
        EnumWindows((window, _) =>
        {
            if (windows.Contains(window) && IsWindowVisible(window) && !WindowInfo.IsCloaked(window)) ordered.Add(window);
            return true;
        }, IntPtr.Zero);
        return ordered;
    }
}
