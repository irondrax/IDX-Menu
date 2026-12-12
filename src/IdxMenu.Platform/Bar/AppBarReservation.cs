using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Reserves a band at one edge of a monitor (SHAppBarMessage), so maximized windows stop at the IDX bar.
/// Uses its own invisible tool window, independent of the island windows that come and go.
/// </summary>
public sealed class AppBarReservation : IDisposable
{
    private static readonly uint CallbackMessage = RegisterWindowMessage("IdxMenu.AppBar.Callback");

    private readonly HwndSource _window;
    private readonly BarMonitor _monitor;
    private BarEdge _edge = BarEdge.Bottom;
    private int _thickness;
    private bool _registered;
    private bool _applying;
    private int _corrections;
    private DateTime _correctionWindow;
    private readonly DispatcherTimer _recheck;
    private int _rechecks;

    /// <summary>Raised when a full screen app opens (true) or closes (false) on any monitor.</summary>
    public event EventHandler<bool>? FullScreenChanged;

    public AppBarReservation(BarMonitor monitor)
    {
        _monitor = monitor;
        var parameters = new HwndSourceParameters("IdxMenu.AppBar")
        {
            WindowStyle = WS_POPUP,
            ExtendedWindowStyle = WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_LAYERED,
            PositionX = monitor.Bounds.Left,
            PositionY = monitor.Bounds.Top,
            Width = 0,
            Height = 0,
            UsesPerPixelOpacity = true,
        };
        _window = new HwndSource(parameters);
        _window.AddHook(WndProc);

        // The Windows taskbar gives up its space only a moment after it is hidden, and Windows does not always tell
        // the other app bars. Until then the shell puts this band next to it (a gap as wide as the taskbar
        // between maximized windows and the IDX bar), so look again a few times after registering.
        _recheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
        _recheck.Tick += (_, _) =>
        {
            SetPosition();
            if (++_rechecks >= 6) _recheck.Stop();
        };
    }

    public IntPtr Handle => _window.Handle;

    /// <summary>Reserves <paramref name="thicknessPx"/> physical pixels at the edge (0 = release).</summary>
    public void Reserve(BarEdge edge, int thicknessPx)
    {
        _edge = edge;
        _thickness = Math.Max(0, thicknessPx);
        if (_thickness == 0)
        {
            Release();
            return;
        }
        if (!_registered)
        {
            var data = NewData();
            data.uCallbackMessage = CallbackMessage;
            _registered = SHAppBarMessage(ABM_NEW, ref data) != IntPtr.Zero;
            if (!_registered) return;
        }
        SetPosition();
        _rechecks = 0;
        _recheck.Start();
    }

    private void SetPosition()
    {
        if (!_registered || _applying) return;
        _applying = true;
        try
        {
            var data = NewData();
            var b = _monitor.Bounds;
            data.uEdge = _edge switch
            {
                BarEdge.Top => ABE_TOP,
                BarEdge.Left => ABE_LEFT,
                BarEdge.Right => ABE_RIGHT,
                _ => ABE_BOTTOM,
            };
            data.rc = b;
            switch (_edge)
            {
                case BarEdge.Top: data.rc.Bottom = b.Top + _thickness; break;
                case BarEdge.Left: data.rc.Right = b.Left + _thickness; break;
                case BarEdge.Right: data.rc.Left = b.Right - _thickness; break;
                default: data.rc.Top = b.Bottom - _thickness; break;
            }
            // Let the shell move the band away from other app bars at the same edge, then keep our thickness.
            SHAppBarMessage(ABM_QUERYPOS, ref data);
            switch (_edge)
            {
                case BarEdge.Top: data.rc.Bottom = data.rc.Top + _thickness; break;
                case BarEdge.Left: data.rc.Right = data.rc.Left + _thickness; break;
                case BarEdge.Right: data.rc.Left = data.rc.Right - _thickness; break;
                default: data.rc.Top = data.rc.Bottom - _thickness; break;
            }
            SHAppBarMessage(ABM_SETPOS, ref data);
        }
        finally
        {
            _applying = false;
        }
        EnsureWorkArea();
    }

    /// <summary>
    /// Maximized windows must reach the bar. Some taskbar tools (e.g. ones that put the Windows taskbar on the
    /// right) keep its space reserved even while it is hidden and set to auto-hide, so the work area ends a
    /// taskbar's width before the IDX bar. Then the work area is corrected directly – only at the bar's edge,
    /// and only a few times in a row, so this never fights with another program.
    /// </summary>
    private void EnsureWorkArea()
    {
        if (!_registered || _thickness == 0) return;
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(_monitor.Handle, ref info)) return;
        var b = info.rcMonitor;
        var work = info.rcWork;
        var wanted = work;
        switch (_edge)
        {
            case BarEdge.Top: if (work.Top > b.Top + _thickness) wanted.Top = b.Top + _thickness; break;
            case BarEdge.Left: if (work.Left > b.Left + _thickness) wanted.Left = b.Left + _thickness; break;
            case BarEdge.Right: if (work.Right < b.Right - _thickness) wanted.Right = b.Right - _thickness; break;
            default: if (work.Bottom < b.Bottom - _thickness) wanted.Bottom = b.Bottom - _thickness; break;
        }
        if (wanted.Equals(work)) return;

        var now = DateTime.UtcNow;
        if (now - _correctionWindow > TimeSpan.FromSeconds(30))
        {
            _correctionWindow = now;
            _corrections = 0;
        }
        if (++_corrections > 5)
        {
            if (_corrections == 6)
                BarDiagnostics.Write($"work area: giving up after 5 corrections (something keeps resetting it to {Format(work)})");
            return;
        }
        BarDiagnostics.Write($"work area {Format(work)} → {Format(wanted)} (monitor {Format(b)}, edge {_edge}, band {_thickness}px); {BarDiagnostics.TaskbarState()}");
        SystemParametersInfo(SPI_SETWORKAREA, 0, ref wanted, SPIF_SENDCHANGE);
    }

    private static string Format(ScreenRect r) => $"{r.Left},{r.Top}-{r.Right},{r.Bottom}";

    public void Release()
    {
        _recheck.Stop();
        if (!_registered) return;
        var data = NewData();
        SHAppBarMessage(ABM_REMOVE, ref data);
        _registered = false;
    }

    private APPBARDATA NewData() => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _window.Handle };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == (int)CallbackMessage && CallbackMessage != 0)
        {
            switch (wParam.ToInt32())
            {
                case ABN_STATECHANGE: // e.g. the Windows taskbar switched to auto-hide and freed its space
                case ABN_POSCHANGED:
                    SetPosition();
                    break;
                case ABN_FULLSCREENAPP:
                    FullScreenChanged?.Invoke(this, lParam != IntPtr.Zero);
                    break;
            }
            handled = true;
        }
        else if (msg == WM_SETTINGCHANGE && wParam.ToInt64() == SPI_SETWORKAREA && !_applying)
        {
            BarDiagnostics.CountWorkAreaChange();
            EnsureWorkArea(); // someone changed the work area: still reaching the bar?
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Release();
        _window.RemoveHook(WndProc);
        _window.Dispose();
    }
}
