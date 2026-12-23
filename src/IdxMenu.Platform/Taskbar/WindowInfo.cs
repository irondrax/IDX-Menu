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
        DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    public static uint ProcessId(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid;
    }

    /// <summary>The process that started this one; 0 = unknown.</summary>
    public static uint ParentProcessId(uint pid)
    {
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return 0;
        try
        {
            var info = new PROCESS_BASIC_INFORMATION();
            return NtQueryInformationProcess(process, 0, ref info, System.Runtime.InteropServices.Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out _) == 0
                ? (uint)info.ParentProcessId : 0;
        }
        finally
        {
            CloseHandle(process);
        }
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

    /// <summary>
    /// Explorer's primary taskbar. The IDX bar's notification area creates its own "Shell_TrayWnd" in this
    /// process (so tray icons register with us), which must not be mistaken for Explorer's.
    /// </summary>
    public static IntPtr FindExplorerTray()
    {
        var own = (uint)Environment.ProcessId;
        var hwnd = IntPtr.Zero;
        while ((hwnd = FindWindowEx(IntPtr.Zero, hwnd, "Shell_TrayWnd", null)) != IntPtr.Zero)
            if (ProcessId(hwnd) != own) return hwnd;
        return IntPtr.Zero;
    }

    public static ScreenRect MonitorRect(IntPtr monitor)
    {
        var info = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfo(monitor, ref info) ? info.rcMonitor : default;
    }
}
