using System.Windows.Threading;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar;
using IdxMenu.Platform.Visuals;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Taskbar;

/// <summary>Customizes the Windows taskbar (TranslucentTB-like).</summary>
public interface ITaskbarStyler : IDisposable
{
    bool IsSupported { get; }
    TaskbarHelperState HelperState { get; }
    /// <summary>HRESULT of the last failed attempt to load the Explorer helper.</summary>
    int HelperError { get; }
    event EventHandler? HelperStateChanged;

    void Apply(TaskbarSettings settings);
    /// <summary>Tells the styler that the IDX-Menu start menu was opened/closed (window = the menu window).</summary>
    void SetStartMenuOpen(bool open, IntPtr window);
    /// <summary>Explorer restarted or the monitor layout changed.</summary>
    void Refresh();
    /// <summary>Restores the original Windows appearance.</summary>
    void Restore();
    /// <summary>
    /// The IDX bar hid the Explorer taskbar (<paramref name="originalState"/> = its ABS_* state before):
    /// keeps the Explorer helper loaded so it can show the taskbar again should IDX-Menu crash.
    /// </summary>
    void SetCrashGuard(bool taskbarHidden, int originalState);
}

/// <summary>Keeps the Windows default appearance (used when the styler cannot run).</summary>
public sealed class NullTaskbarStyler : ITaskbarStyler
{
    public bool IsSupported => false;
    public TaskbarHelperState HelperState => TaskbarHelperState.Off;
    public int HelperError => 0;
    public event EventHandler? HelperStateChanged { add { } remove { } }
    public void Apply(TaskbarSettings settings) { }
    public void SetStartMenuOpen(bool open, IntPtr window) { }
    public void Refresh() { }
    public void Restore() { }
    public void SetCrashGuard(bool taskbarHidden, int originalState) { }
    public void Dispose() { }
}

/// <summary>
/// Applies an accent policy (clear / blur / acrylic / opaque + tint) to Shell_TrayWnd and every
/// Shell_SecondaryTrayWnd with SetWindowCompositionAttribute, chosen per monitor from the desktop state
/// (see <see cref="TaskbarRules"/>). On Windows 11 22H2+ the XAML background of the taskbar is hidden by the
/// Explorer helper (<see cref="ExplorerTap"/>). Explorer occasionally resets the accent itself, so the current
/// look is re-applied on every window event and, while customized, at a low fixed interval.
/// </summary>
public sealed class TaskbarStyler : ITaskbarStyler
{
    /// <summary>File name of the native Explorer helper shipped next to IDX-Menu.exe.</summary>
    public const string HelperDllName = ExplorerTap.DllName;

    private readonly DesktopWatcher _watcher;
    private readonly ExplorerTap _tap;
    private readonly DispatcherTimer _refresh;
    private readonly Dictionary<IntPtr, TaskbarLook> _applied = new();
    private List<TaskbarWindow> _taskbars = new();
    private TaskbarSettings _settings = new();
    private IntPtr _menuMonitor;
    private bool _active;
    private bool _guard;
    private int _guardState;
    private int _lookFlags;

    /// <param name="helperDll">Full path of IdxMenu.TaskbarTap.dll (next to IDX-Menu.exe).</param>
    /// <param name="cacheDirectory">Writable folder the helper is copied to before loading it into Explorer.</param>
    public TaskbarStyler(Dispatcher dispatcher, string helperDll, string cacheDirectory)
    {
        _watcher = new DesktopWatcher(dispatcher);
        _watcher.Changed += (_, _) => Evaluate();
        _tap = new ExplorerTap(dispatcher, helperDll, cacheDirectory);
        _tap.StateChanged += (_, _) => HelperStateChanged?.Invoke(this, EventArgs.Empty);
        _refresh = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        _refresh.Tick += (_, _) => Reapply();
    }

    public bool IsSupported => Environment.OSVersion.Version.Build >= 22000;
    public TaskbarHelperState HelperState => _tap.State;
    public int HelperError => _tap.LastError;

    /// <summary>True on Windows builds whose taskbar paints a XAML background (Windows 11 22H2+).</summary>
    public static bool HelperRequired => ExplorerTap.IsRequired;
    public event EventHandler? HelperStateChanged;

    public void Apply(TaskbarSettings settings)
    {
        var wasEnabled = _settings.Enabled;
        _settings = settings;
        if (!settings.Enabled || settings.Mode != Core.Taskbar.Bar.TaskbarMode.Windows || !IsSupported)
        {
            if (_active) Restore();
            return;
        }

        if (!wasEnabled) _tap.Reset(); // turning it on again retries a helper that failed before
        _active = true;
        _taskbars = DesktopWatcher.FindTaskbars();
        _watcher.Start();
        _refresh.Interval = TimeSpan.FromMilliseconds(Math.Max(100, settings.RefreshIntervalMs));
        Evaluate();
    }

    public void SetStartMenuOpen(bool open, IntPtr window)
    {
        var monitor = open && window != IntPtr.Zero ? MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST) : IntPtr.Zero;
        if (monitor == _menuMonitor) return;
        _menuMonitor = monitor;
        if (_active) Evaluate();
    }

    public void Refresh()
    {
        _applied.Clear();
        _tap.Reset();
        if (!_active)
        {
            if (_guard) SendTap(0); // reload the crash guard into the new Explorer
            return;
        }
        _taskbars = DesktopWatcher.FindTaskbars();
        Evaluate();
    }

    public void Restore()
    {
        _active = false;
        _watcher.Stop();
        _refresh.Stop();
        SendTap(0);
        foreach (var (hwnd, look) in _applied)
        {
            if (look.IsDefault) continue;
            Backdrop.SetAccent(hwnd, AccentState.ACCENT_DISABLED, 0);
            // Makes Explorer re-apply its own composition settings.
            SendNotifyMessage(hwnd, WM_DWMCOMPOSITIONCHANGED, (IntPtr)1, IntPtr.Zero);
        }
        _applied.Clear();
    }

    /// <summary>Recomputes the look of every taskbar from the current desktop state.</summary>
    private void Evaluate()
    {
        if (!_active) return;
        if (_taskbars.Count == 0 || _taskbars.Exists(t => !IsWindowVisible(t.Handle)))
            _taskbars = DesktopWatcher.FindTaskbars();

        var activity = _watcher.Snapshot();
        if (_menuMonitor != IntPtr.Zero)
            activity[_menuMonitor] = (activity.TryGetValue(_menuMonitor, out var a) ? a : MonitorActivity.None) | MonitorActivity.StartMenuOpen;
        var combined = TaskbarRules.Combine(activity.Values);

        var looks = new Dictionary<IntPtr, TaskbarLook>();
        foreach (var taskbar in _taskbars)
        {
            var monitorActivity = _settings.PerMonitor
                ? activity.TryGetValue(taskbar.Monitor, out var m) ? m : MonitorActivity.None
                : combined;
            looks[taskbar.Handle] = TaskbarRules.LookFor(_settings, monitorActivity);
        }

        // The Explorer helper works for all taskbars at once.
        var anyCustom = looks.Values.Any(l => !l.IsDefault);
        var useHelper = _settings.UseExplorerHelper && ExplorerTap.IsRequired;
        var flags = useHelper ? (anyCustom ? ExplorerTap.ClearFill : 0) | (_settings.HideBorderLine ? ExplorerTap.HideStroke : 0) : 0;
        SendTap(flags);
        var backgroundHidden = (flags & ExplorerTap.ClearFill) != 0;

        foreach (var (hwnd, look) in looks)
        {
            // With the XAML background hidden "Windows default" has to be imitated.
            var effective = look.IsDefault && backgroundHidden ? DefaultImitation() : look;
            ApplyLook(hwnd, effective, force: true);
        }

        if (anyCustom && _settings.RefreshIntervalMs > 0) _refresh.Start();
        else _refresh.Stop();
    }

    public void SetCrashGuard(bool taskbarHidden, int originalState)
    {
        // Without the XAML taskbar (Windows 11 21H2) the helper cannot be loaded.
        if (!ExplorerTap.IsRequired) return;
        if (_guard == taskbarHidden && _guardState == originalState) return;
        _guard = taskbarHidden;
        _guardState = originalState;
        SendTap(_lookFlags);
    }

    private void SendTap(int lookFlags)
    {
        _lookFlags = lookFlags;
        _tap.Apply(lookFlags | (_guard ? ExplorerTap.HideTaskbar : 0), _guardState);
    }

    /// <summary>Explorer resets the accent now and then (hover, theme changes): put ours back.</summary>
    private void Reapply()
    {
        foreach (var (hwnd, look) in _applied.ToList())
            ApplyLook(hwnd, look, force: false);
    }

    private void ApplyLook(IntPtr hwnd, TaskbarLook look, bool force)
    {
        _applied.TryGetValue(hwnd, out var previous);
        if (look.IsDefault)
        {
            // Only hand control back once – Explorer manages its default look itself.
            if (_applied.ContainsKey(hwnd) && !previous.IsDefault)
            {
                Backdrop.SetAccent(hwnd, AccentState.ACCENT_DISABLED, 0);
                SendNotifyMessage(hwnd, WM_DWMCOMPOSITIONCHANGED, (IntPtr)1, IntPtr.Zero);
            }
            _applied[hwnd] = look;
            return;
        }

        if (!force && previous != look) return;
        var state = look.Effect switch
        {
            TaskbarEffect.Clear => AccentState.ACCENT_ENABLE_TRANSPARENTGRADIENT,
            TaskbarEffect.Opaque => AccentState.ACCENT_ENABLE_GRADIENT,
            TaskbarEffect.Blur => AccentState.ACCENT_ENABLE_BLURBEHIND,
            TaskbarEffect.Acrylic => AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
            _ => AccentState.ACCENT_DISABLED,
        };
        Backdrop.SetAccent(hwnd, state, look.AccentColor);
        _applied[hwnd] = look;
    }

    /// <summary>Acrylic in the system's taskbar colors – close to the Windows 11 default.</summary>
    private static TaskbarLook DefaultImitation() => SystemTheme.IsSystemDark
        ? new TaskbarLook(TaskbarEffect.Acrylic, 0xC0, 0x1C, 0x1C, 0x1C, false)
        : new TaskbarLook(TaskbarEffect.Acrylic, 0xC0, 0xEE, 0xEE, 0xEE, false);

    public void Dispose()
    {
        if (_active) Restore();
        _watcher.Dispose();
    }
}
