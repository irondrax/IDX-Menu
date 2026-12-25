using System.Runtime.InteropServices;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>A monitor in physical pixels with its DPI scale.</summary>
public sealed record BarMonitor(IntPtr Handle, ScreenRect Bounds, ScreenRect WorkArea, double Scale, bool IsPrimary)
{
    /// <summary>Stable key across calls (monitor handles stay valid until the layout changes).</summary>
    public long Key => Handle.ToInt64();
}

public static class BarMonitors
{
    public static IReadOnlyList<BarMonitor> All()
    {
        var result = new List<BarMonitor>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr _, ref ScreenRect _, IntPtr _) =>
        {
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info)) return true;
            var scale = 1.0;
            try
            {
                if (GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0) scale = dpi / 96.0;
            }
            catch (EntryPointNotFoundException) { }
            result.Add(new BarMonitor(monitor, info.rcMonitor, info.rcWork, scale, (info.dwFlags & MONITORINFOF_PRIMARY) != 0));
            return true;
        }, IntPtr.Zero);
        // Primary first: it gets the bar when only one is shown.
        return result.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Bounds.Left).ToList();
    }

    public static IntPtr FromWindow(IntPtr hwnd) => MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

    /// <summary>The monitor a window is on; for a minimized one, that where it comes back.</summary>
    public static ScreenRect BoundsAt(IntPtr hwnd) => Taskbar.WindowInfo.MonitorRect(FromWindow(hwnd));
}
