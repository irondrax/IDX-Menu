namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>A top-level window as seen by the bar (filled in by the platform layer).</summary>
public sealed record RunningWindow(
    long Handle,
    string Title,
    string? AppId,
    string? ExePath,
    long Monitor,
    bool IsActive = false,
    bool IsMinimized = false,
    bool IsFlashing = false)
{
    /// <summary>
    /// The app id of a window. Folder windows of the Explorer name none, unlike those of the control panel, which
    /// belong to the same program.
    /// </summary>
    public static string? AppIdOf(string? appId, string? exePath) =>
        !string.IsNullOrEmpty(appId) ? appId
        : exePath is not null && exePath.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase) ? "Microsoft.Windows.Explorer"
        : null;
}

public enum BarEntryKind { App, Group, Start }

/// <summary>One button (app) or group pill on the bar, with the windows that belong to it.</summary>
public sealed record BarEntry(
    string Key,
    BarEntryKind Kind,
    BarItem? Pin,
    IReadOnlyList<RunningWindow> Windows,
    IReadOnlyList<BarEntry> Children)
{
    public bool IsPinned => Pin is not null;
    public bool IsRunning => Windows.Count > 0 || Children.Any(c => c.IsRunning);
    public bool IsActive => Windows.Any(w => w.IsActive) || Children.Any(c => c.IsActive);
    public string? Title => Pin?.Title ?? Windows.FirstOrDefault()?.Title;
}

/// <summary>
/// Merges pinned apps, named groups and running windows into the list of bar buttons. Pure logic so it can be
/// unit tested: windows are matched to pins by app id (AUMID) or, failing that, by executable path.
/// </summary>
public static class BarModel
{
    /// <param name="showStart">The Start button stands between the apps (at its <see cref="BarItemKind.Start"/> item).</param>
    public static IReadOnlyList<BarEntry> Build(IReadOnlyList<BarItem> items, IReadOnlyList<RunningWindow> windows, bool groupWindows, bool showStart = false)
    {
        var remaining = windows.ToList();
        var result = new List<BarEntry>();

        foreach (var item in items)
        {
            if (item.Kind == BarItemKind.Group)
            {
                var children = (item.Children ?? new())
                    .Where(c => c.Kind == BarItemKind.App)
                    .Select(c => PinEntry(c, remaining))
                    .ToList();
                result.Add(new BarEntry("group:" + item.Id, BarEntryKind.Group, item, Array.Empty<RunningWindow>(), children));
            }
            else if (item.Kind == BarItemKind.Start)
            {
                if (showStart) result.Add(new BarEntry("start", BarEntryKind.Start, item, Array.Empty<RunningWindow>(), Array.Empty<BarEntry>()));
            }
            else
            {
                result.Add(PinEntry(item, remaining));
            }
        }

        // Windows of apps that are not pinned follow the pins, in the order they were opened.
        if (groupWindows)
        {
            foreach (var byApp in remaining.GroupBy(AppKey, StringComparer.OrdinalIgnoreCase))
                result.Add(new BarEntry("app:" + byApp.Key, BarEntryKind.App, null, byApp.ToList(), Array.Empty<BarEntry>()));
        }
        else
        {
            foreach (var window in remaining)
                result.Add(new BarEntry("window:" + window.Handle, BarEntryKind.App, null, [window], Array.Empty<BarEntry>()));
        }
        return result;
    }

    /// <summary>Only the windows on the given monitor (for per-monitor bars).</summary>
    public static IReadOnlyList<RunningWindow> OnMonitor(IEnumerable<RunningWindow> windows, long monitor) =>
        windows.Where(w => w.Monitor == monitor).ToList();

    /// <summary>True when the window belongs to the pinned app.</summary>
    public static bool Matches(BarItem pin, RunningWindow window)
    {
        if (!string.IsNullOrEmpty(pin.AppId) && !string.IsNullOrEmpty(window.AppId)
            && string.Equals(pin.AppId, window.AppId, StringComparison.OrdinalIgnoreCase))
            return true;
        return !string.IsNullOrEmpty(pin.Path) && !string.IsNullOrEmpty(window.ExePath)
            && string.Equals(NormalizePath(pin.Path), NormalizePath(window.ExePath), StringComparison.OrdinalIgnoreCase);
    }

    private static BarEntry PinEntry(BarItem pin, List<RunningWindow> remaining)
    {
        var mine = remaining.Where(w => Matches(pin, w)).ToList();
        foreach (var w in mine) remaining.Remove(w);
        return new BarEntry("pin:" + pin.Id, BarEntryKind.App, pin, mine, Array.Empty<BarEntry>());
    }

    private static string AppKey(RunningWindow w) =>
        !string.IsNullOrEmpty(w.AppId) ? w.AppId : !string.IsNullOrEmpty(w.ExePath) ? NormalizePath(w.ExePath) : "window:" + w.Handle;

    private static string NormalizePath(string path) => path.Trim().Replace('/', '\\').TrimEnd('\\');
}
