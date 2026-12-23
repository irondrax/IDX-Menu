using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Taskbar;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Makes maximized windows on one monitor end exactly at the IDX bar by setting the monitor's work area
/// (see <see cref="WorkAreaPlan"/>). Newer Windows builds ignore the request to switch their taskbar to auto-hide, so
/// Explorer keeps a band for the hidden taskbar – too wide, or even at another edge than the IDX bar.
/// Explorer only computes the work area anew when an app bar or the taskbar changes. That is why the IDX bar must not
/// register as an app bar itself: each registration made Explorer undo the work area again.
/// </summary>
public sealed class WorkAreaReservation : IDisposable
{
    /// <summary>More corrections than this within <see cref="FightWindow"/> mean another program insists on its own work area.</summary>
    private const int MaxCorrections = 8;
    private static readonly TimeSpan FightWindow = TimeSpan.FromSeconds(10);
    /// <summary>Largest invisible frame of a maximized window beyond the work area (px, at high DPI).</summary>
    private const int MaxFrame = 32;
    private const int MaxAreas = 8;

    private readonly HwndSource _window;
    private readonly BarMonitor _monitor;
    private readonly DispatcherTimer _debounce;
    private readonly DispatcherTimer _recheck;
    private readonly Queue<DateTime> _corrections = new();
    private BarEdge _edge = BarEdge.Bottom;
    private int _wanted;
    private bool _active;
    private int _rechecks;
    private ScreenRect _explorer;   // the work area as Explorer computed it
    private ScreenRect? _target;    // the work area set by this class
    private string? _lastLog;
    private readonly List<ScreenRect> _areas = new(); // work areas so far, newest first

    /// <summary>
    /// Pixels that maximized windows leave free without need; only above 0 when another program keeps changing the work area
    /// back and this class gave up.
    /// </summary>
    public int Gap { get; private set; }

    public event EventHandler? GapChanged;

    public WorkAreaReservation(BarMonitor monitor)
    {
        _monitor = monitor;
        // Invisible top level window: receives the broadcast when the work area changes.
        _window = new HwndSource(new HwndSourceParameters("IdxMenu.WorkArea")
        {
            WindowStyle = WS_POPUP,
            ExtendedWindowStyle = WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_LAYERED,
            PositionX = monitor.Bounds.Left,
            PositionY = monitor.Bounds.Top,
            Width = 0,
            Height = 0,
            UsesPerPixelOpacity = true,
        });
        _window.AddHook(WndProc);

        // Explorer announces its own change and answers that message about 0.4 s later. Correcting before that made
        // it start over, again and again: wait until it is quiet.
        _debounce = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Update();
        };
        // Explorer moves maximized windows a moment after changing the work area: look again shortly after.
        _recheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        _recheck.Tick += (_, _) =>
        {
            if (++_rechecks >= 3) _recheck.Stop();
            if (Displaced()) Schedule();
            else FitMaximizedWindows();
        };
    }

    /// <summary>True when this belongs to exactly this monitor (same handle, position and size).</summary>
    public bool IsFor(BarMonitor monitor) => _monitor.Handle == monitor.Handle && _monitor.Bounds.Equals(monitor.Bounds);

    /// <summary>Keeps <paramref name="thicknessPx"/> physical pixels free at the edge and nothing for the Windows taskbar.</summary>
    public void Reserve(BarEdge edge, int thicknessPx)
    {
        var wanted = Math.Max(0, thicknessPx);
        if (_active && edge == _edge && wanted == _wanted) return;
        _edge = edge;
        _wanted = wanted;
        if (!_active)
        {
            _active = true;
            // IDX-Menu ended unexpectedly and left its work area behind: let Explorer compute it anew.
            if (WorkArea() is { } left && !WorkAreaPlan.OnlyTaskbar(InsetsOf(left), WindowsTaskbar()))
            {
                AskExplorer();
                Schedule();
                return;
            }
        }
        _corrections.Clear();
        Update();
    }

    /// <summary>Updates once nobody has changed the work area for a moment.</summary>
    private void Schedule()
    {
        _debounce.Stop();
        _debounce.Start();
    }

    /// <summary>True when somebody else changed the work area since it was set here.</summary>
    private bool Displaced() => _active && _target is { } target && WorkArea() is { } current && !current.Equals(target);

    private void Update()
    {
        if (!_active || WorkArea() is not { } current) return;
        if (_target is not { } set || !current.Equals(set)) _explorer = current;
        Remember(current);

        var taskbar = WindowsTaskbar();
        var insets = WorkAreaPlan.Compute(InsetsOf(_explorer), taskbar, _edge, _wanted);
        var b = _monitor.Bounds;
        var target = new ScreenRect { Left = b.Left + insets.Left, Top = b.Top + insets.Top, Right = b.Right - insets.Right, Bottom = b.Bottom - insets.Bottom };

        var log = $"monitor {b.Left},{b.Top}-{b.Right},{b.Bottom}: Explorer keeps {InsetsOf(_explorer)}, taskbar {(taskbar is { } t ? $"{t.Edge} {t.Thickness}" : "none")}, IDX bar {_edge} {_wanted} -> {insets}";
        if (log != _lastLog)
        {
            _lastLog = log;
            BarDiagnostics.Write(log);
        }

        if (current.Equals(target))
        {
            _target = target;
            SetGap(0);
            return;
        }
        if (!MayCorrect())
        {
            SetGap(Difference(InsetsOf(current), insets));
            return;
        }
        if (!SetWorkArea(target))
        {
            BarDiagnostics.Write($"setting the work area failed: error {Marshal.GetLastWin32Error()}");
            SetGap(Difference(InsetsOf(current), insets));
            return;
        }
        _target = target;
        Remember(target);
        SetGap(0);
        FitMaximizedWindows();
        _rechecks = 0;
        _recheck.Stop();
        _recheck.Start();
    }

    /// <summary>Never fight another program for the work area: maximized windows would keep jumping.</summary>
    private bool MayCorrect()
    {
        var now = DateTime.UtcNow;
        while (_corrections.Count > 0 && now - _corrections.Peek() > FightWindow) _corrections.Dequeue();
        if (_corrections.Count >= MaxCorrections)
        {
            BarDiagnostics.Write("work area keeps being changed back: leaving it alone for now");
            return false;
        }
        _corrections.Enqueue(now);
        return true;
    }

    /// <summary>Widest strip that stays free without need.</summary>
    private static int Difference(EdgeInsets actual, EdgeInsets wanted) => Math.Max(0, Math.Max(
        Math.Max(actual.Left - wanted.Left, actual.Top - wanted.Top),
        Math.Max(actual.Right - wanted.Right, actual.Bottom - wanted.Bottom)));

    private void SetGap(int gap)
    {
        if (gap == Gap) return;
        Gap = gap;
        GapChanged?.Invoke(this, EventArgs.Empty);
    }

    // ------------------------------------------------------------------ Windows
    /// <summary>The current work area; null when the monitor is gone or has changed.</summary>
    private ScreenRect? WorkArea()
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfo(_monitor.Handle, ref info) && info.rcMonitor.Equals(_monitor.Bounds) ? info.rcWork : null;
    }

    private EdgeInsets InsetsOf(ScreenRect work)
    {
        var b = _monitor.Bounds;
        return new(work.Left - b.Left, work.Top - b.Top, b.Right - work.Right, b.Bottom - work.Bottom);
    }

    /// <summary>Edge and thickness of the (hidden) Windows taskbar on this monitor.</summary>
    private (BarEdge Edge, int Thickness)? WindowsTaskbar()
    {
        foreach (var taskbar in DesktopWatcher.FindTaskbars())
        {
            if (taskbar.Monitor != _monitor.Handle || !GetWindowRect(taskbar.Handle, out var r)) continue;
            var b = _monitor.Bounds;
            return r.Height > r.Width
                ? (r.Left + r.Right < b.Left + b.Right ? BarEdge.Left : BarEdge.Right, r.Width)
                : (r.Top + r.Bottom < b.Top + b.Bottom ? BarEdge.Top : BarEdge.Bottom, r.Height);
        }
        return null;
    }

    private static bool SetWorkArea(ScreenRect area)
        // Never announce it (neither SPIF_SENDCHANGE nor an own WM_SETTINGCHANGE): Explorer answers the message by
        // computing the work area anew, taskbar band included, and by showing the second taskbar again. Windows read
        // the work area when they are maximized; those that are maximized already are fitted by FitMaximizedWindows.
        => SystemParametersInfo(SPI_SETWORKAREA, 0, ref area, 0);

    /// <summary>Registers and removes an app bar for a moment: Explorer then computes the work area itself.</summary>
    private void AskExplorer()
    {
        var data = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _window.Handle };
        if (SHAppBarMessage(ABM_NEW, ref data) == IntPtr.Zero) return;
        data.uEdge = ABE_TOP;
        data.rc = _monitor.Bounds;
        data.rc.Bottom = data.rc.Top + 1;
        SHAppBarMessage(ABM_SETPOS, ref data);
        SHAppBarMessage(ABM_REMOVE, ref data);
    }

    /// <summary>
    /// Windows that are maximized already keep their size when a program sets the work area; only Explorer moves
    /// them. Fits them to the work area, including the invisible frame they have beyond it.
    /// </summary>
    private void FitMaximizedWindows()
    {
        if (WorkArea() is not { } work) return;
        var monitor = _monitor.Bounds;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || !IsZoomed(hwnd) || IsIconic(hwnd) || WindowInfo.IsCloaked(hwnd)) return true;
            if (MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST) != _monitor.Handle || !GetWindowRect(hwnd, out var r)) return true;
            // Full screen (video, F11): stays over the whole monitor.
            var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            if (r.Equals(monitor) && (style & WS_CAPTION) != WS_CAPTION) return true;

            // Only windows that fill the current or an earlier work area; others chose their size themselves.
            if (Frame(r, work) is not null) return true;
            var frame = _areas.Select(area => Frame(r, area)).FirstOrDefault(f => f is not null);
            if (frame is not { } f) return true;
            var fit = new ScreenRect { Left = work.Left - f, Top = work.Top - f, Right = work.Right + f, Bottom = work.Bottom + f };
            SetWindowPos(hwnd, IntPtr.Zero, fit.Left, fit.Top, fit.Width, fit.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS);
            return true;
        }, IntPtr.Zero);
    }

    /// <summary>Width of the frame a maximized window has beyond this work area; null if it does not fill the area.</summary>
    private static int? Frame(ScreenRect window, ScreenRect area)
    {
        var frame = area.Left - window.Left;
        return frame is >= 0 and <= MaxFrame && area.Top - window.Top == frame
            && window.Right - area.Right == frame && window.Bottom - area.Bottom == frame ? frame : null;
    }

    private void Remember(ScreenRect area)
    {
        _areas.Remove(area);
        _areas.Insert(0, area);
        if (_areas.Count > MaxAreas) _areas.RemoveAt(MaxAreas);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_SETTINGCHANGE && wParam.ToInt64() == SPI_SETWORKAREA && (Displaced() || _debounce.IsEnabled))
        {
            BarDiagnostics.CountWorkAreaChange();
            Schedule();
        }
        return IntPtr.Zero;
    }

    /// <summary>Gives the monitor the work area back that Explorer computed.</summary>
    public void Dispose()
    {
        _debounce.Stop();
        _recheck.Stop();
        if (_active && _target is { } target && WorkArea() is { } current && current.Equals(target) && !target.Equals(_explorer) && SetWorkArea(_explorer))
        {
            FitMaximizedWindows();
        }
        _active = false;
        _window.RemoveHook(WndProc);
        _window.Dispose();
    }
}
