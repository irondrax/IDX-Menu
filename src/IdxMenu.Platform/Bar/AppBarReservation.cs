using System.Runtime.InteropServices;
using System.Windows.Interop;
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
    }

    public void Release()
    {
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
                case ABN_POSCHANGED:
                    SetPosition();
                    break;
                case ABN_FULLSCREENAPP:
                    FullScreenChanged?.Invoke(this, lParam != IntPtr.Zero);
                    break;
            }
            handled = true;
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
