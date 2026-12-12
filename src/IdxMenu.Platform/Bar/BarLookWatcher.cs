using System.Windows.Threading;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar;
using IdxMenu.Platform.Taskbar;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// "Appearance by situation" for the IDX bar: watches the desktop (maximized windows, start menu, …) like the
/// Windows taskbar styler does and tells each monitor's bar which look applies.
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
