using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace IdxMenu.Platform.Controls;

/// <summary>
/// Brightness of the built-in display, straight from its driver. (WMI offers it too, but every second query failed.)
/// </summary>
public static class DisplayBrightness
{
    private const uint Query = 0x230498, Change = 0x23049C; // IOCTL_VIDEO_QUERY / SET_DISPLAY_BRIGHTNESS
    private const byte Both = 3; // on battery and plugged in

    /// <summary>Percent, or null without a display that can be dimmed (external monitors, closed lid).</summary>
    public static int? Read()
    {
        using var display = Open();
        if (display.IsInvalid) return null;
        var data = new byte[3]; // policy, plugged in, on battery
        if (!DeviceIoControl(display, Query, null, 0, data, data.Length, out var read, IntPtr.Zero) || read < 3) return null;
        return data[0] == 2 ? data[2] : data[1];
    }

    public static bool Set(int percent)
    {
        using var display = Open();
        if (display.IsInvalid) return false;
        var value = (byte)Math.Clamp(percent, 0, 100);
        return DeviceIoControl(display, Change, [Both, value, value], 3, null, 0, out _, IntPtr.Zero);
    }

    private static SafeFileHandle Open() => CreateFile(@"\\.\LCD", 0x80000000 | 0x40000000, 3, IntPtr.Zero, 3 /* existing */, 0, IntPtr.Zero);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[]? input, int inputSize, byte[]? output, int outputSize, out int returned, IntPtr overlapped);
}
