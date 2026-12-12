using System.Runtime.InteropServices;
using Microsoft.Win32;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Visuals;

public enum TaskbarEdge { Left, Top, Right, Bottom }

/// <summary>Position and alignment of the Windows taskbar.</summary>
public static class TaskbarInfo
{
    /// <summary>Edge and rectangle (physical pixels) of the primary taskbar.</summary>
    public static (TaskbarEdge Edge, ScreenRect Rect)? Primary
    {
        get
        {
            var data = new NativeMethods.APPBARDATA { cbSize = Marshal.SizeOf<NativeMethods.APPBARDATA>() };
            if (NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETTASKBARPOS, ref data) == IntPtr.Zero) return null;
            var edge = data.uEdge switch
            {
                NativeMethods.ABE_LEFT => TaskbarEdge.Left,
                NativeMethods.ABE_TOP => TaskbarEdge.Top,
                NativeMethods.ABE_RIGHT => TaskbarEdge.Right,
                _ => TaskbarEdge.Bottom,
            };
            return (edge, data.rc);
        }
    }

    /// <summary>
    /// Edge and auto-hide as Explorer saved them (StuckRects3). Unlike app bar queries this is not answered by
    /// ManagedShell while the IDX bar runs.
    /// </summary>
    public static (TaskbarEdge Edge, bool AutoHide)? Saved
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3");
                if (key?.GetValue("Settings") is not byte[] { Length: > 12 } bytes) return null;
                var edge = bytes[12] switch
                {
                    0 => TaskbarEdge.Left,
                    1 => TaskbarEdge.Top,
                    2 => TaskbarEdge.Right,
                    _ => TaskbarEdge.Bottom,
                };
                return (edge, (bytes[8] & 1) != 0);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                return null;
            }
        }
    }

    /// <summary>True when the taskbar icons are centered (Windows 11 default).</summary>
    public static bool IsCentered
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
                return key?.GetValue("TaskbarAl") is not int value || value != 0;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                return true;
            }
        }
    }
}
