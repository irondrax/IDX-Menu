using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Reserves a band at one edge of a monitor (SHAppBarMessage), so maximized windows stop at the IDX bar.
/// Space that others already reserve at that edge is shared, not stacked (see <see cref="EdgeReserve"/>):
/// some Windows versions ignore the auto-hide request, so the hidden Windows taskbar keeps its band – the IDX bar
/// then sits inside it and only adds what is missing. The work area itself is never changed directly: Explorer
/// resets it at once, and fighting over it made maximized windows flicker.
/// Uses its own invisible tool window, independent of the island windows that come and go.
/// </summary>
public sealed class AppBarReservation : IDisposable
{
    private static readonly uint CallbackMessage = RegisterWindowMessage("IdxMenu.AppBar.Callback");

    private readonly HwndSource _window;
    private readonly BarMonitor _monitor;
    private readonly DispatcherTimer _recheck;
    private BarEdge _edge = BarEdge.Bottom;
    private int _wanted;    // band the bar needs (px)
    private int _reserved;  // band reserved by this window right now (px)
    private bool _registered;
    private bool _applying;
    private int _rechecks;
    private string? _lastLog;

    /// <summary>
    /// Pixels that others reserve at the edge beyond what the bar needs: with a bar thinner than the hidden Windows
    /// taskbar, maximized windows stop this far before the bar. Only Windows can free it (auto-hide).
    /// </summary>
    public int Gap { get; private set; }

    public event EventHandler? GapChanged;

    /// <summary>Raised when a full screen app opens (true) or closes (false) on any monitor (only while a band is reserved).</summary>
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

        // Hiding the Windows taskbar changes the work area a moment later: look again a few times after starting.
        _recheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
        _recheck.Tick += (_, _) =>
        {
            Update();
            if (++_rechecks >= 6) _recheck.Stop();
        };
    }

    public IntPtr Handle => _window.Handle;

    /// <summary>True when this reserves space on exactly this monitor (same handle, position and size).</summary>
    public bool IsFor(BarMonitor monitor) => _monitor.Handle == monitor.Handle && _monitor.Bounds.Equals(monitor.Bounds);

    /// <summary>Reserves <paramref name="thicknessPx"/> physical pixels at the edge (0 = release).</summary>
    public void Reserve(BarEdge edge, int thicknessPx)
    {
        var wanted = Math.Max(0, thicknessPx);
        if (edge == _edge && wanted == _wanted) return; // changes by others arrive as messages
        if (edge != _edge) SetBand(0); // a band at the old edge would be counted wrongly
        _edge = edge;
        _wanted = wanted;
        if (_wanted == 0)
        {
            Release();
            return;
        }
        Update();
        _rechecks = 0;
        _recheck.Start();
    }

    /// <summary>Reserves what is missing at the edge, given what others reserve there now.</summary>
    private void Update()
    {
        if (_applying || _wanted == 0) return;
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(_monitor.Handle, ref info)) return;
        var m = info.rcMonitor;
        var w = info.rcWork;
        var deficit = EdgeReserve.Deficit(_edge, (m.Left, m.Top, m.Right, m.Bottom), (w.Left, w.Top, w.Right, w.Bottom));
        var needed = EdgeReserve.Needed(_wanted, deficit, _reserved);
        var gap = Math.Max(0, deficit - _reserved - _wanted);
        if (gap != Gap)
        {
            Gap = gap;
            GapChanged?.Invoke(this, EventArgs.Empty);
        }

        var log = $"edge {_edge} on monitor {m.Left},{m.Top}-{m.Right},{m.Bottom}: others reserve {Math.Max(0, deficit - _reserved)} px, IDX bar reserves {needed} px (wants {_wanted})";
        if (log != _lastLog)
        {
            _lastLog = log;
            BarDiagnostics.Write(log);
        }

        if (needed != _reserved || (needed > 0 && !_registered)) SetBand(needed);
    }

    private void SetBand(int band)
    {
        _applying = true;
        try
        {
            if (band == 0)
            {
                if (_registered)
                {
                    var remove = NewData();
                    SHAppBarMessage(ABM_REMOVE, ref remove);
                    _registered = false;
                }
                _reserved = 0;
                return;
            }
            if (!_registered)
            {
                var create = NewData();
                create.uCallbackMessage = CallbackMessage;
                _registered = SHAppBarMessage(ABM_NEW, ref create) != IntPtr.Zero;
                if (!_registered) return;
            }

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
                case BarEdge.Top: data.rc.Bottom = b.Top + band; break;
                case BarEdge.Left: data.rc.Right = b.Left + band; break;
                case BarEdge.Right: data.rc.Left = b.Right - band; break;
                default: data.rc.Top = b.Bottom - band; break;
            }
            // The shell moves the band inside other app bars at this edge; keep its thickness.
            SHAppBarMessage(ABM_QUERYPOS, ref data);
            switch (_edge)
            {
                case BarEdge.Top: data.rc.Bottom = data.rc.Top + band; break;
                case BarEdge.Left: data.rc.Right = data.rc.Left + band; break;
                case BarEdge.Right: data.rc.Left = data.rc.Right - band; break;
                default: data.rc.Top = data.rc.Bottom - band; break;
            }
            SHAppBarMessage(ABM_SETPOS, ref data);
            _reserved = band;
        }
        finally
        {
            _applying = false;
        }
    }

    public void Release()
    {
        _recheck.Stop();
        _wanted = 0;
        SetBand(0);
        if (Gap != 0)
        {
            Gap = 0;
            GapChanged?.Invoke(this, EventArgs.Empty);
        }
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
                    Update();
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
            Update(); // others changed their space (e.g. auto-hide switched in Windows)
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
