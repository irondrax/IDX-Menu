using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Visuals;

/// <summary>
/// Brings a window to the foreground even when another app is active. Windows only lets the
/// foreground process do that, so we briefly attach to the foreground thread's input queue.
/// </summary>
public static class WindowActivator
{
    public static void Activate(IntPtr hwnd)
    {
        var foreground = GetForegroundWindow();
        if (foreground == hwnd) return;

        var currentThread = GetCurrentThreadId();
        var foregroundThread = foreground == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foreground, out _);
        var attached = foregroundThread != 0 && foregroundThread != currentThread
                       && AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            SetFocus(hwnd);
        }
        finally
        {
            if (attached) AttachThreadInput(currentThread, foregroundThread, false);
        }
    }

    public static IntPtr Foreground => GetForegroundWindow();
    public static bool IsForeground(IntPtr hwnd) => GetForegroundWindow() == hwnd;

    /// <summary>Window rectangle in physical pixels, or null when the window is gone.</summary>
    public static ScreenRect? BoundsOf(IntPtr hwnd) => GetWindowRect(hwnd, out var r) ? r : null;

    /// <summary>Work area and DPI scale of the monitor containing the point (physical pixels).</summary>
    public static (ScreenRect WorkArea, ScreenRect Monitor, double Scale) MonitorAt(int x, int y)
    {
        var monitor = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        var scale = 1.0;
        try
        {
            if (GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out var dpiX, out _) == 0) scale = dpiX / 96.0;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        return (info.rcWork, info.rcMonitor, scale);
    }

    /// <summary>Moves/sizes a window in physical pixels and makes it topmost without activating it.</summary>
    public static void PlaceTopmost(IntPtr hwnd, int x, int y, int width, int height) =>
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, x, y, width, height, NativeMethods.SWP_NOACTIVATE);

    /// <summary>Moves a window (physical pixels) directly below <paramref name="above"/> in the window order.</summary>
    public static void PlaceBelow(IntPtr hwnd, IntPtr above, int x, int y, int width, int height) =>
        NativeMethods.SetWindowPos(hwnd, above, x, y, width, height, NativeMethods.SWP_NOACTIVATE);

    public static bool IsDirectlyBelow(IntPtr hwnd, IntPtr above) => NativeMethods.GetWindow(above, 2 /* the next one */) == hwnd;

    /// <summary>The one of these windows that lies below all the others; zero without any.</summary>
    public static IntPtr LowestOf(IReadOnlyCollection<IntPtr> windows)
    {
        if (windows.Count == 0) return IntPtr.Zero;
        var lowest = windows.First();
        var left = windows.Count;
        // The number only guards against an endless loop when windows change their order meanwhile.
        for (var (w, i) = (NativeMethods.GetWindow(lowest, 0 /* the topmost one */), 0); w != IntPtr.Zero && left > 0 && i < 5000; i++)
        {
            if (windows.Contains(w)) (lowest, left) = (w, left - 1);
            w = NativeMethods.GetWindow(w, 2);
        }
        return lowest;
    }

    /// <summary>The taskbar of Windows on the monitor with this point; zero when there is none to be seen.</summary>
    public static IntPtr TaskbarAt(int x, int y)
    {
        var monitor = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);
        foreach (var name in (string[])["Shell_TrayWnd", "Shell_SecondaryTrayWnd"])
            for (var w = FindWindowEx(IntPtr.Zero, IntPtr.Zero, name, null); w != IntPtr.Zero; w = FindWindowEx(IntPtr.Zero, w, name, null))
                if (IsWindowVisible(w) && GetWindowRect(w, out var r)
                    && MonitorFromPoint(new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 }, MONITOR_DEFAULTTONEAREST) == monitor) return w;
        return IntPtr.Zero;
    }

    /// <summary>Moves a window (physical pixels) above normal windows, keeping its size.</summary>
    public static void MoveTopmost(IntPtr hwnd, int x, int y) =>
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, x, y, 0, 0, NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSIZE);

    /// <summary>
    /// Moves a window one pixel and back at once. Windows then draws the blur behind it again; redrawing the window or
    /// setting the effect again does not do that.
    /// </summary>
    public static void RefreshBlur(IntPtr hwnd)
    {
        const uint flags = NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER;
        if (!NativeMethods.IsWindowVisible(hwnd) || !NativeMethods.GetWindowRect(hwnd, out var r)) return;
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, r.Left + 1, r.Top, 0, 0, flags);
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, 0, 0, flags);
    }

    /// <summary>True when the window already has exactly this rectangle (physical pixels).</summary>
    public static bool IsAt(IntPtr hwnd, int x, int y, int width, int height) =>
        NativeMethods.GetWindowRect(hwnd, out var r) && r.Left == x && r.Top == y && r.Width == width && r.Height == height;

    /// <summary>Shows or hides a window without activating it. Does nothing if it is in that state already.</summary>
    public static void SetVisible(IntPtr hwnd, bool visible)
    {
        if (NativeMethods.IsWindowVisible(hwnd) == visible) return;
        NativeMethods.ShowWindow(hwnd, visible ? NativeMethods.SW_SHOWNA : NativeMethods.SW_HIDE);
    }

    /// <summary>The left or right mouse button is down or was pressed since the last call, in any window.</summary>
    public static bool MouseWasPressed() => (GetAsyncKeyState(1) | GetAsyncKeyState(2)) != 0;

    /// <summary>The pointer is on a window of this program.</summary>
    public static bool IsOwnWindowAtCursor()
    {
        GetCursorPos(out var p);
        var window = WindowFromPoint(p);
        if (window == IntPtr.Zero) return false;
        GetWindowThreadProcessId(window, out var process);
        return process == Environment.ProcessId;
    }

    public static (int X, int Y) CursorPosition()
    {
        GetCursorPos(out var p);
        return (p.X, p.Y);
    }
}
