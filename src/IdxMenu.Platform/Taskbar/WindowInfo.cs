using System.Text;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Taskbar;

/// <summary>Small helpers to inspect top-level windows.</summary>
internal static class WindowInfo
{
    [ThreadStatic] private static char[]? _classBuffer;

    public static string ClassName(IntPtr hwnd)
    {
        var buffer = _classBuffer ??= new char[256];
        var length = GetClassName(hwnd, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    /// <summary>Cloaked windows (other virtual desktops, suspended UWP views, closed start menu) are invisible.</summary>
    public static bool IsCloaked(IntPtr hwnd) =>
        DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0;

    public static uint ProcessId(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid;
    }

    /// <summary>File name (without path) of a process, e.g. "StartMenuExperienceHost.exe".</summary>
    public static string ProcessName(uint pid)
    {
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return string.Empty;
        try
        {
            var builder = new StringBuilder(1024);
            var size = (uint)builder.Capacity;
            return QueryFullProcessImageName(process, 0, builder, ref size)
                ? Path.GetFileName(builder.ToString(0, (int)size))
                : string.Empty;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    public static ScreenRect MonitorRect(IntPtr monitor)
    {
        var info = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfo(monitor, ref info) ? info.rcMonitor : default;
    }
}
