using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Taskbar;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Some apps open the small window of their tray icon at a wrong screen edge when the taskbar is not at the bottom,
/// although they are told where the bar is (Lenovo Vantage: at the left while the bar is at the right). For a moment
/// after the click such a window is brought beside the bar, next to the icon. It may belong to a program that the app
/// of the icon starts for it (Lenovo: QSHelper.exe starts QuickSettingEx.exe).
/// Use on a thread with a message loop.
/// </summary>
public static class TrayWindowPlacer
{
    private const int Near = 24, Gap = 8; // DIP
    private const int MinSize = 80;       // pixels; anything smaller is no window to read
    private const int MaxMoves = 6;       // per click: never fight with an app that insists
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(5);

    private static readonly WinEventProc s_callback = OnEvent;
    private static IntPtr s_hook;
    private static Watched? s_watched;

    private sealed record Watched(uint Process, BarEdge Edge, double Thickness, ScreenRect Icon)
    {
        public int Moves { get; set; }

        private readonly Dictionary<uint, bool> _known = [];

        /// <summary>The process is the app of the icon or was started by it.</summary>
        public bool Includes(uint process)
        {
            if (!_known.TryGetValue(process, out var included))
                _known[process] = included = process == Process || (process != 0 && WindowInfo.ParentProcessId(process) == Process);
            return included;
        }
    }

    /// <summary>A tray icon of the window <paramref name="owner"/> is about to be clicked.</summary>
    /// <param name="thickness">Thickness of the bar (DIP).</param>
    /// <param name="icon">Where the icon is (physical pixels).</param>
    public static void Watch(IntPtr owner, BarEdge edge, double thickness, ScreenRect icon)
    {
        Stop();
        var process = WindowInfo.ProcessId(owner);
        if (process == 0) return;
        s_watched = new Watched(process, edge, thickness, icon);
        s_hook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, s_callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        _ = StopLater(s_watched);
    }

    private static async Task StopLater(Watched watched)
    {
        await Task.Delay(Duration);
        if (ReferenceEquals(s_watched, watched)) Stop();
    }

    private static void Stop()
    {
        s_watched = null;
        if (s_hook == IntPtr.Zero) return;
        UnhookWinEvent(s_hook);
        s_hook = IntPtr.Zero;
    }

    private static void OnEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (s_watched is not { } watched || hwnd == IntPtr.Zero || idObject != OBJID_WINDOW || idChild != CHILDID_SELF) return;
        if (eventType is not (EVENT_OBJECT_SHOW or EVENT_OBJECT_LOCATIONCHANGE) || watched.Moves >= MaxMoves) return;
        if (!watched.Includes(WindowInfo.ProcessId(hwnd))) return;
        if (!IsSmallWindow(hwnd) || !GetWindowRect(hwnd, out var window)) return;

        var monitors = BarMonitors.All();
        var own = monitors.FirstOrDefault(m => m.Handle == BarMonitors.FromWindow(hwnd));
        var clicked = monitors.FirstOrDefault(m => m.Bounds.Contains(watched.Icon.Left, watched.Icon.Top)) ?? own;
        if (own is null || clicked is null || Correct(watched.Edge, watched.Thickness, window, own, clicked, watched.Icon) is not { } place) return;
        watched.Moves++;
        SetWindowPos(hwnd, IntPtr.Zero, place.Left, place.Top, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS);
    }

    /// <summary>A visible window without title bar and frame to resize: no main window, no menu, no tooltip.</summary>
    private static bool IsSmallWindow(IntPtr hwnd)
    {
        const long child = 0x40000000, thickFrame = 0x00040000;
        var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        return (style & (child | thickFrame)) == 0 && (style & WS_CAPTION) != WS_CAPTION && IsWindowVisible(hwnd) && !WindowInfo.IsCloaked(hwnd)
               && WindowInfo.ClassName(hwnd) is not ("#32768" or "tooltips_class32");
    }

    /// <summary>
    /// The right place for a window at the edge opposite to the bar; null when it is fine: beside the bar already, or
    /// somewhere in the middle, where an app puts it on purpose.
    /// </summary>
    /// <param name="own">The monitor the window is on.</param>
    /// <param name="clicked">The monitor with the icon.</param>
    public static ScreenRect? Correct(BarEdge edge, double thickness, ScreenRect window, BarMonitor own, BarMonitor clicked, ScreenRect icon)
    {
        var area = own.Bounds;
        if (window.Width < MinSize || window.Height < MinSize) return null;
        if (window.Width > area.Width * 2 / 3 || window.Height > area.Height * 19 / 20) return null;
        var near = Near * own.Scale;
        var isOpposite = edge switch
        {
            BarEdge.Right => window.Left <= area.Left + near,
            BarEdge.Left => window.Right >= area.Right - near,
            BarEdge.Top => window.Bottom >= area.Bottom - near,
            _ => window.Top <= area.Top + near,
        };
        if (!isOpposite) return null;

        var target = clicked.Bounds;
        var away = (int)Math.Round((thickness + Gap) * clicked.Scale);
        var gap = (int)Math.Round(Gap * clicked.Scale);
        var x = (icon.Left + icon.Right - window.Width) / 2;
        var y = (icon.Top + icon.Bottom - window.Height) / 2;
        switch (edge)
        {
            case BarEdge.Right: x = target.Right - away - window.Width; break;
            case BarEdge.Left: x = target.Left + away; break;
            case BarEdge.Top: y = target.Top + away; break;
            default: y = target.Bottom - away - window.Height; break;
        }
        if (edge is BarEdge.Left or BarEdge.Right) y = Math.Max(target.Top + gap, Math.Min(y, target.Bottom - gap - window.Height));
        else x = Math.Max(target.Left + gap, Math.Min(x, target.Right - gap - window.Width));
        return new ScreenRect { Left = x, Top = y, Right = x + window.Width, Bottom = y + window.Height };
    }
}
