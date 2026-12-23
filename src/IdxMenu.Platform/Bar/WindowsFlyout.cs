using System.Diagnostics;
using ManagedShell.Common.Helpers;
using IdxMenu.Platform.Visuals;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

public enum WindowsFlyoutKind { None, QuickSettings, Notifications }

/// <summary>
/// The quick settings and the notifications of Windows close when another window becomes active. The IDX bar never
/// does on a click, so it has to close them itself.
/// </summary>
public static class WindowsFlyout
{
    /// <summary>What the last press of the mouse on the bar closed: a click on its own symbol must not open it again.</summary>
    private static WindowsFlyoutKind _closed;

    /// <summary>The mouse was pressed on the bar <paramref name="bar"/>.</summary>
    public static void OnBarPressed(IntPtr bar)
    {
        _closed = Open();
        if (_closed == WindowsFlyoutKind.QuickSettings) WindowActivator.Activate(bar);
        // The notifications keep the focus; asking for them again closes them.
        else if (_closed == WindowsFlyoutKind.Notifications) ShellHelper.ShowNotificationCenter();
    }

    /// <summary>True once when this press already closed <paramref name="kind"/>.</summary>
    public static bool WasClosed(WindowsFlyoutKind kind)
    {
        var closed = _closed == kind;
        _closed = WindowsFlyoutKind.None;
        return closed;
    }

    private static WindowsFlyoutKind Open()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return WindowsFlyoutKind.None;
        var buffer = new char[64];
        var length = GetClassName(window, buffer, buffer.Length);
        switch (new string(buffer, 0, length))
        {
            case "ControlCenterWindow":
                return WindowsFlyoutKind.QuickSettings;
            case "Windows.UI.Core.CoreWindow":
                GetWindowThreadProcessId(window, out var id);
                try
                {
                    using var process = Process.GetProcessById((int)id);
                    return process.ProcessName == "ShellExperienceHost" ? WindowsFlyoutKind.Notifications : WindowsFlyoutKind.None;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return WindowsFlyoutKind.None; }
            default:
                return WindowsFlyoutKind.None;
        }
    }
}
