using System.Runtime.InteropServices;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// A window that hangs on the pointer since it was pulled off the slim bar. The bar leads it itself: Windows takes over
/// a move from the window of another program only now and then.
/// </summary>
/// <param name="window">The window.</param>
/// <param name="gripX">From its left side to the pointer (pixels).</param>
/// <param name="gripY">From its top to the pointer.</param>
public sealed class PulledWindow(IntPtr window, int gripX, int gripY)
{
    private const uint Quiet = SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS;

    public void Follow()
    {
        var (x, y) = WindowActivator.CursorPosition();
        SetWindowPos(window, IntPtr.Zero, x - gripX, y - gripY, 0, 0, Quiet | SWP_NOSIZE);
    }

    /// <summary>Let go: it stays, is maximized again or takes half of the screen (see <see cref="TitleBarRules.DropAt"/>).</summary>
    public void Drop()
    {
        Follow();
        var (x, y) = WindowActivator.CursorPosition();
        var (work, monitor, _) = WindowActivator.MonitorAt(x, y);
        switch (TitleBarRules.DropAt(new LayoutRect(monitor.Left, monitor.Top, monitor.Width, monitor.Height), work.Top, x, y))
        {
            case DropPlace.Maximize: ShowWindowAsync(window, SW_MAXIMIZE); break;
            case DropPlace.LeftHalf: Fill(work.Left, work.Left + work.Width / 2, work); break;
            case DropPlace.RightHalf: Fill(work.Left + work.Width / 2, work.Right, work); break;
        }
    }

    private void Fill(int left, int right, ScreenRect work)
    {
        // The window is larger than what is seen of it: an invisible border to resize it.
        var (l, r, b) = (0, 0, 0);
        if (GetWindowRect(window, out var all)
            && DwmGetWindowAttribute(window, DWMWA_EXTENDED_FRAME_BOUNDS, out ScreenRect seen, Marshal.SizeOf<ScreenRect>()) == 0)
            (l, r, b) = (seen.Left - all.Left, all.Right - seen.Right, all.Bottom - seen.Bottom);
        SetWindowPos(window, IntPtr.Zero, left - l, work.Top, right - left + l + r, work.Height + b, Quiet);
    }
}
