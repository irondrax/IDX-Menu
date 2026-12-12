using System.Diagnostics;
using System.Windows.Automation;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Input;

/// <summary>
/// Knows where the Windows 11 start button(s) are. The Windows 11 taskbar is XAML based, so the button
/// has no window handle; it is found through UI Automation (AutomationId "StartButton") on every taskbar
/// (primary and secondary monitors). With a centered taskbar the button moves whenever apps are opened
/// or closed, therefore the position is refreshed (throttled, in the background) when the pointer
/// approaches a taskbar – the hook itself only does cheap rectangle checks.
/// </summary>
public sealed class StartButtonLocator
{
    private static readonly TimeSpan MinRefreshInterval = TimeSpan.FromMilliseconds(400);

    private volatile ScreenRect[] _taskbars = [];
    private volatile ScreenRect[] _buttons = [];
    private long _lastRefreshTicks;
    private int _refreshing;
    private bool _pointerWasOnTaskbar;

    /// <summary>Synchronously refreshes all positions (call at startup and on taskbar changes).</summary>
    public void Refresh()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            var taskbars = FindTaskbars();
            var buttons = new List<ScreenRect>();
            var bars = new List<ScreenRect>();
            foreach (var hwnd in taskbars)
            {
                if (!NativeMethods.GetWindowRect(hwnd, out var barRect)) continue;
                bars.Add(barRect);
                var button = FindStartButton(hwnd, barRect);
                if (button is { } r) buttons.Add(r);
            }
            _taskbars = bars.ToArray();
            _buttons = buttons.ToArray();
            Interlocked.Exchange(ref _lastRefreshTicks, Environment.TickCount64);
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            Debug.WriteLine("StartButtonLocator: " + ex.Message);
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    public void RefreshAsync() => ThreadPool.QueueUserWorkItem(_ => ErrorSink.Guard(Refresh));

    /// <summary>Called from the mouse hook for every move; must be very cheap.</summary>
    public void NotifyPointer(int x, int y)
    {
        var onTaskbar = false;
        foreach (var r in _taskbars)
        {
            if (r.Contains(x, y)) { onTaskbar = true; break; }
        }
        if (onTaskbar && !_pointerWasOnTaskbar
            && Environment.TickCount64 - Interlocked.Read(ref _lastRefreshTicks) > MinRefreshInterval.TotalMilliseconds)
        {
            RefreshAsync();
        }
        _pointerWasOnTaskbar = onTaskbar;
    }

    public bool HitTest(int x, int y)
    {
        foreach (var r in _buttons)
        {
            if (r.Contains(x, y)) return true;
        }
        return false;
    }

    /// <summary>Screen rectangle (physical pixels) of the start button closest to the given point.</summary>
    public ScreenRect? ButtonNear(int x, int y)
    {
        ScreenRect? best = null;
        var bestDistance = long.MaxValue;
        foreach (var r in _buttons)
        {
            long dx = (r.Left + r.Right) / 2 - x, dy = (r.Top + r.Bottom) / 2 - y;
            var d = dx * dx + dy * dy;
            if (d < bestDistance) { bestDistance = d; best = r; }
        }
        return best;
    }

    private static List<IntPtr> FindTaskbars()
    {
        var list = new List<IntPtr>();
        var primary = Taskbar.WindowInfo.FindExplorerTray();
        if (primary != IntPtr.Zero) list.Add(primary);
        var buffer = new char[64];
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            var len = NativeMethods.GetClassName(hwnd, buffer, buffer.Length);
            if (len > 0 && new string(buffer, 0, len) == "Shell_SecondaryTrayWnd" && NativeMethods.IsWindowVisible(hwnd))
                list.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static ScreenRect? FindStartButton(IntPtr taskbar, ScreenRect barRect)
    {
        var root = AutomationElement.FromHandle(taskbar);
        var condition = new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton");
        var element = root.FindFirst(TreeScope.Descendants, condition);
        if (element is null) return null;
        var b = element.Current.BoundingRectangle;
        if (b.IsEmpty || b.Width < 4 || b.Height < 4) return null;

        // Use the full taskbar height (Fitts' law: clicking the bottom screen edge must work too).
        var horizontalBar = barRect.Width >= barRect.Height;
        return horizontalBar
            ? new ScreenRect { Left = (int)b.Left, Right = (int)b.Right, Top = barRect.Top, Bottom = barRect.Bottom }
            : new ScreenRect { Left = barRect.Left, Right = barRect.Right, Top = (int)b.Top, Bottom = (int)b.Bottom };
    }
}
