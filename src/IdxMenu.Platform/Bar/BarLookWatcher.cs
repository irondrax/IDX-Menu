using System.Windows.Threading;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Taskbar;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Watches the desktop (maximized windows, start menu, …) like the Windows taskbar styler does, so the IDX bar
/// can turn solid while a window on its monitor is maximized, and the floating bar can go back to the screen edge.
/// </summary>
public sealed class BarLookWatcher : IDisposable
{
    private readonly DesktopWatcher _watcher;
    private Dictionary<IntPtr, MonitorActivity> _activity = new();
    private IntPtr _menuMonitor;

    public BarLookWatcher(Dispatcher dispatcher)
    {
        _watcher = new DesktopWatcher(dispatcher);
        _watcher.Changed += (_, _) => Evaluate();
    }

    /// <summary>Raised when the desktop state changed (debounced).</summary>
    public event EventHandler? Changed;

    public void Start()
    {
        _watcher.Start();
        Evaluate();
    }

    public void Stop() => _watcher.Stop();

    public void SetStartMenuMonitor(IntPtr monitor)
    {
        if (_menuMonitor == monitor) return;
        _menuMonitor = monitor;
        Evaluate();
    }

    /// <summary>A window on this monitor is maximized.</summary>
    public bool HasMaximizedWindow(IntPtr monitor) =>
        _activity.TryGetValue(monitor, out var a) && (a & MonitorActivity.MaximizedWindow) != 0;

    /// <summary>The topmost maximized window of the monitor; zero = none.</summary>
    public IntPtr MaximizedWindow(IntPtr monitor) => _watcher.MaximizedWindows.GetValueOrDefault(monitor);

    /// <summary>An app window covers part of this area (physical pixels).</summary>
    public bool HasWindowIn(ScreenRect area) => _watcher.WindowBounds.Any(w =>
        w.Left < area.Right && w.Right > area.Left && w.Top < area.Bottom && w.Bottom > area.Top);

    public TaskbarLook LookFor(TaskbarSettings settings, IntPtr monitor)
    {
        var activity = settings.PerMonitor
            ? _activity.TryGetValue(monitor, out var a) ? a : MonitorActivity.None
            : TaskbarRules.Combine(_activity.Values);
        return TaskbarRules.LookFor(settings, activity);
    }

    private void Evaluate()
    {
        var activity = _watcher.Snapshot();
        if (_menuMonitor != IntPtr.Zero)
            activity[_menuMonitor] = (activity.TryGetValue(_menuMonitor, out var a) ? a : MonitorActivity.None) | MonitorActivity.StartMenuOpen;
        _activity = activity;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _watcher.Dispose();
}
