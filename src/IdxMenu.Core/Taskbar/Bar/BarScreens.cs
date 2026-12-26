namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Which of the connected monitors have a bar.</summary>
public static class BarScreens
{
    /// <summary>
    /// The monitors with a bar, in the given order. Never none: when all connected ones are switched off (e.g. the
    /// others were unplugged), the first one keeps it.
    /// </summary>
    /// <param name="connected">Ids of the connected monitors, the primary one first.</param>
    public static IReadOnlyList<string> Shown(BarSettings bar, IReadOnlyList<string> connected)
    {
        var shown = connected.Where((id, i) => (bar.AllMonitors || i == 0) && !bar.HiddenMonitors.Contains(id)).ToList();
        return shown.Count > 0 ? shown : connected.Take(1).ToList();
    }

    /// <summary>Switches the bar of one monitor on or off; monitors that are not connected keep their choice.</summary>
    /// <returns>False when nothing changes: it was so already, or it is the last one with a bar.</returns>
    public static bool Set(BarSettings bar, IReadOnlyList<string> connected, string id, bool show)
    {
        var shown = Shown(bar, connected);
        if (!connected.Contains(id) || shown.Contains(id) == show || (!show && shown.Count == 1)) return false;
        // Starting from what is on the screen, so the other bars stay as they are.
        var hidden = connected.Where(c => c == id ? !show : !shown.Contains(c));
        bar.HiddenMonitors = bar.HiddenMonitors.Except(connected).Concat(hidden).ToList();
        bar.AllMonitors = true;
        return true;
    }

    /// <summary>Makes a list from a settings file usable.</summary>
    public static void Clean(BarSettings bar) =>
        bar.HiddenMonitors = (bar.HiddenMonitors ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
}
