using System.Runtime.InteropServices;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Taskbar;

/// <summary>One taskbar window and the monitor it belongs to.</summary>
internal readonly record struct TaskbarWindow(IntPtr Handle, IntPtr Monitor);

/// <summary>
/// Watches window events (foreground, show/hide, move, minimize, cloak) through SetWinEventHook – no polling –
/// and computes what is visible on each monitor. Must be created on a thread with a message loop (the UI thread).
/// </summary>
internal sealed class DesktopWatcher : IDisposable
{
    private static readonly HashSet<string> IgnoredClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "XamlExplorerHostIslandWindow",
        "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow", "Shell_InputSwitchTopLevelWindow",
        "ApplicationManager_ImmersiveShellWindow", "ForegroundStaging", "TaskListThumbnailWnd",
        "Windows.UI.Composition.DesktopWindowContentBridge", "EdgeUiInputTopWndClass", "IME", "MSCTFIME UI",
    };

    private const string CoreWindowClass = "Windows.UI.Core.CoreWindow";
    private const string TaskViewClass = "XamlExplorerHostIslandWindow";

    private readonly WinEventProc _callback;
    private readonly List<IntPtr> _hooks = new();
    private readonly DispatcherTimer _debounce;
    private readonly Dictionary<uint, string> _processNames = new();

    /// <summary>Raised (debounced, on the UI thread) when something on the desktop changed.</summary>
    public event EventHandler? Changed;

    public DesktopWatcher(Dispatcher dispatcher)
    {
        _callback = OnWinEvent;
        _debounce = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(60) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>Visible bounds of all app windows, from the last <see cref="Snapshot"/>.</summary>
    public IReadOnlyList<ScreenRect> WindowBounds { get; private set; } = [];

    /// <summary>The topmost maximized window of each monitor, from the last <see cref="Snapshot"/>.</summary>
    public IReadOnlyDictionary<IntPtr, IntPtr> MaximizedWindows { get; private set; } = new Dictionary<IntPtr, IntPtr>();

    public bool IsRunning => _hooks.Count > 0;

    public void Start()
    {
        if (IsRunning) return;
        Hook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND);
        Hook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND);
        Hook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_HIDE);
        Hook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE);
        Hook(EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED);
    }

    public void Stop()
    {
        foreach (var hook in _hooks) UnhookWinEvent(hook);
        _hooks.Clear();
        _debounce.Stop();
    }

    private void Hook(uint min, uint max)
    {
        var hook = SetWinEventHook(min, max, IntPtr.Zero, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (hook != IntPtr.Zero) _hooks.Add(hook);
    }

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == IntPtr.Zero) return;
        if (eventType != EVENT_SYSTEM_FOREGROUND)
        {
            if (idObject != OBJID_WINDOW || idChild != CHILDID_SELF) return;
            if (GetAncestor(hwnd, GA_ROOT) != hwnd) return;
        }
        if (!_debounce.IsEnabled) _debounce.Start();
    }

    /// <summary>All taskbars: the primary one and one per additional monitor.</summary>
    public static List<TaskbarWindow> FindTaskbars()
    {
        var result = new List<TaskbarWindow>();
        var primary = WindowInfo.FindExplorerTray();
        if (primary != IntPtr.Zero) result.Add(new(primary, MonitorFromWindow(primary, MONITOR_DEFAULTTONEAREST)));
        var secondary = IntPtr.Zero;
        while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            result.Add(new(secondary, MonitorFromWindow(secondary, MONITOR_DEFAULTTONEAREST)));
        return result;
    }

    /// <summary>Computes the activity on every monitor.</summary>
    public Dictionary<IntPtr, MonitorActivity> Snapshot()
    {
        var activity = new Dictionary<IntPtr, MonitorActivity>();
        var monitorRects = new Dictionary<IntPtr, ScreenRect>();
        var bounds = new List<ScreenRect>();
        var maximized = new Dictionary<IntPtr, IntPtr>();

        void Add(IntPtr monitor, MonitorActivity flag) =>
            activity[monitor] = (activity.TryGetValue(monitor, out var current) ? current : MonitorActivity.None) | flag;

        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd)) return true;
            var className = WindowInfo.ClassName(hwnd);

            if (className == CoreWindowClass)
            {
                // The Windows start menu and search stay alive while closed – they are only cloaked.
                if (WindowInfo.IsCloaked(hwnd)) return true;
                var process = ProcessNameOf(WindowInfo.ProcessId(hwnd));
                var flag = process switch
                {
                    "StartMenuExperienceHost.exe" => MonitorActivity.StartMenuOpen,
                    "SearchHost.exe" or "SearchApp.exe" => MonitorActivity.SearchOpen,
                    _ => MonitorActivity.None,
                };
                if (flag != MonitorActivity.None) Add(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), flag);
                return true;
            }

            if (IgnoredClasses.Contains(className) || IsIconic(hwnd) || WindowInfo.IsCloaked(hwnd)) return true;
            var exStyle = (long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_APPWINDOW) == 0) return true;
            if (GetWindowTextLength(hwnd) == 0) return true;
            if (!GetWindowRect(hwnd, out var rect) || rect.Width <= 0 || rect.Height <= 0) return true;

            // Click-through windows over the whole screen are overlays (graphics driver, widgets), no app windows.
            var overlay = (exStyle & WS_EX_TRANSPARENT) != 0;
            // Without the invisible resize border around it.
            if (!overlay) bounds.Add(DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out ScreenRect visible, Marshal.SizeOf<ScreenRect>()) == 0 ? visible : rect);

            var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (!monitorRects.TryGetValue(monitor, out var screen))
                monitorRects[monitor] = screen = WindowInfo.MonitorRect(monitor);

            var fullScreen = !overlay && rect.Left <= screen.Left && rect.Top <= screen.Top && rect.Right >= screen.Right && rect.Bottom >= screen.Bottom;
            if (!overlay && IsZoomed(hwnd)) maximized.TryAdd(monitor, hwnd); // the topmost comes first
            Add(monitor, IsZoomed(hwnd) || fullScreen ? MonitorActivity.VisibleWindow | MonitorActivity.MaximizedWindow : MonitorActivity.VisibleWindow);
            return true;
        }, IntPtr.Zero);
        WindowBounds = bounds;
        MaximizedWindows = maximized;

        // Task view / Alt+Tab are hosted by Explorer and cover every monitor while in the foreground.
        var foreground = GetForegroundWindow();
        if (foreground != IntPtr.Zero && WindowInfo.ClassName(foreground) == TaskViewClass)
        {
            foreach (var taskbar in FindTaskbars()) Add(taskbar.Monitor, MonitorActivity.TaskViewOpen);
        }
        return activity;
    }

    private string ProcessNameOf(uint pid)
    {
        if (_processNames.TryGetValue(pid, out var name)) return name;
        if (_processNames.Count > 64) _processNames.Clear();
        return _processNames[pid] = WindowInfo.ProcessName(pid);
    }

    public void Dispose() => Stop();
}
