using System.Runtime.InteropServices;
using System.Text;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Taskbar;
using ManagedShell.Common.Helpers;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Shell;

/// <summary>What is known about the app that is started, to recognize its window.</summary>
/// <param name="AppId">AppUserModelID.</param>
/// <param name="Exe">Path of its program.</param>
public sealed record LaunchedApp(string? AppId, string? Exe)
{
    private static readonly string s_windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    /// <summary>Programs in these folders have nothing to do with each other.</summary>
    private static readonly string[] s_shared =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    ];

    /// <param name="target">What the shell is asked to open.</param>
    /// <param name="exe">The program, when it is known.</param>
    public static LaunchedApp For(string target, string? exe = null)
    {
        const string apps = @"shell:AppsFolder\";
        var explorer = Path.Combine(s_windows, "explorer.exe");
        if (exe is not null && (exe.Length == 0 || exe.StartsWith("::", StringComparison.Ordinal))) exe = null; // a place of the shell, no file
        if (target.StartsWith(apps, StringComparison.OrdinalIgnoreCase))
        {
            var id = target[apps.Length..];
            return new(id, exe ?? (id.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase) ? explorer : null));
        }
        if (target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase))
            return new("windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel", null);
        if (exe is not null) return new(null, exe);
        if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || target.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)
            || target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) // without a program: leads to a place of the shell
            || Directory.Exists(target)) return new(null, explorer);
        if (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return new(null, target);
        if (!File.Exists(target)) return new(null, null);
        // A document: the program that opens it.
        var program = new StringBuilder(1024);
        return new(null, FindExecutable(target, null, program) > 32 ? program.ToString() : null);
    }

    /// <summary>A window with this id and program is one of the app.</summary>
    public bool Owns(string? appId, string? exe)
    {
        if (!string.IsNullOrEmpty(AppId) && string.Equals(AppId, appId, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.IsNullOrEmpty(Exe) || string.IsNullOrEmpty(exe)) return false;
        if (string.Equals(Exe, exe, StringComparison.OrdinalIgnoreCase)) return true;
        // Some start through a small program beside or above their own one.
        var folder = Path.GetDirectoryName(Exe);
        return !string.IsNullOrEmpty(folder) && folder.Length > 3
               && !IsIn(Exe, s_windows) && !s_shared.Contains(folder, StringComparer.OrdinalIgnoreCase) && IsIn(exe, folder);
    }

    private static bool IsIn(string path, string folder) => path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Apps open on the monitor where they were clicked. Windows is told which one it is, but most apps open where they were
/// closed: for a moment after the start their new window is brought over. Windows that were open before stay.
/// Games always open on the main monitor, wherever they were started.
/// None of it while <see cref="Applies"/> says no: then apps open where they like.
/// Use on a thread with a message loop.
/// </summary>
public static class LaunchPlacer
{
    private const int MinSize = 80;  // pixels; anything smaller is no window to use
    private const int MaxMoves = 3;  // per window: never fight with an app that insists
    private const int Border = 16;   // pixels; windows are a little larger than what is seen of them
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(20);
    /// <summary>Some apps move their window to its old place only after showing it.</summary>
    private static readonly int[] Checks = [150, 350, 1000];
    /// <summary>Games take longer until they fill the screen.</summary>
    private static readonly int[] GameChecks = [150, 350, 1000, 2500];
    /// <summary>
    /// A window that was taken back at once: programs that arrange windows put a new one beside the last used one, and
    /// take a move for the wish of the user only when it comes a while after their own.
    /// </summary>
    private const int Patience = 900;

    private static readonly WinEventProc s_callback = OnEvent;
    private static readonly List<IntPtr> s_hooks = [];
    private static readonly List<Started> s_started = [];

    /// <summary>Asked before every start and window.</summary>
    public static Func<bool> Applies { get; set; } = () => true;

    private static Func<string, bool>? s_isGame;
    /// <summary>Windows of games that are placed or were there before: moved by the user, they stay.</summary>
    private static readonly HashSet<(uint Process, IntPtr Window)> s_gameWindows = [];

    private sealed class Started(LaunchedApp app, IntPtr monitor)
    {
        public LaunchedApp App { get; } = app;
        public IntPtr Monitor { get; } = monitor;
        public long Time { get; } = DateTime.UtcNow.ToFileTimeUtc();
        public HashSet<IntPtr> Before { get; } = VisibleWindows();
        public HashSet<IntPtr> Placed { get; } = [];
        private IntPtr _main;
        private bool _hadWindow;

        /// <summary>It has its window. Others that follow, e.g. of a restored session, stay where the app puts them.</summary>
        public bool IsDone => _main != IntPtr.Zero && IsWindowVisible(_main);
        /// <summary>It never had one. False once a window was closed again: a sign-in is often followed by the real one.</summary>
        public bool IsWaiting => !_hadWindow;
        /// <param name="isMain">Not just a small one that asks something first.</param>
        public void Found(IntPtr window, bool isMain)
        {
            _hadWindow = true;
            if (isMain) _main = window;
        }
    }

    /// <summary>
    /// The monitor an app is started from: the one with the pointer on the bar or menu, or that of the menu when it was
    /// started with the keyboard.
    /// </summary>
    public static IntPtr CurrentMonitor()
    {
        GetCursorPos(out var p);
        var foreground = GetForegroundWindow();
        return !Visuals.WindowActivator.IsOwnWindowAtCursor() && WindowInfo.ProcessId(foreground) == Environment.ProcessId
            ? MonitorFromWindow(foreground, MONITOR_DEFAULTTONEAREST)
            : MonitorFromPoint(p, MONITOR_DEFAULTTONEAREST);
    }

    /// <summary>The app is about to be started: its window belongs on this monitor.</summary>
    public static void Expect(LaunchedApp app, IntPtr monitor)
    {
        if (monitor == IntPtr.Zero || !Applies() || SynchronizationContext.Current is null || BarMonitors.All().Count < 2) return;
        var started = new Started(app, monitor);
        s_started.Add(started);
        Hook();
        _ = StopLater(started);
    }

    /// <summary>From now on games are brought to the main monitor.</summary>
    /// <param name="isGame">Tells it from the path of the program.</param>
    public static void WatchGames(Func<string, bool> isGame)
    {
        s_isGame = isGame;
        s_gameWindows.Clear();
        foreach (var window in VisibleWindows()) s_gameWindows.Add((WindowInfo.ProcessId(window), window));
        Hook();
    }

    /// <summary>Where a program is told to open; zero when it is left to Windows.</summary>
    public static IntPtr MonitorFor(LaunchedApp app) =>
        !Applies() ? IntPtr.Zero
        : app.Exe is { } exe && s_isGame?.Invoke(exe) == true && MainMonitor() is { } main ? main.Handle : CurrentMonitor();

    private static BarMonitor? MainMonitor() => BarMonitors.All().FirstOrDefault(m => m.IsPrimary);

    private static void Hook()
    {
        if (s_hooks.Count > 0) return;
        foreach (var e in (uint[])[EVENT_OBJECT_SHOW, EVENT_OBJECT_UNCLOAKED])
            s_hooks.Add(SetWinEventHook(e, e, IntPtr.Zero, s_callback, 0, 0, WINEVENT_OUTOFCONTEXT));
    }

    private static async Task StopLater(Started started)
    {
        await Task.Delay(Duration);
        s_started.Remove(started);
        if (s_started.Count == 0 && s_isGame is null) Stop();
    }

    /// <summary>Forgets all apps that were started, and the games.</summary>
    public static void Stop()
    {
        s_started.Clear();
        s_isGame = null;
        foreach (var hook in s_hooks) UnhookWinEvent(hook);
        s_hooks.Clear();
    }

    private static HashSet<IntPtr> VisibleWindows()
    {
        var result = new HashSet<IntPtr>();
        EnumWindows((hwnd, _) =>
        {
            if (IsWindowVisible(hwnd) && !WindowInfo.IsCloaked(hwnd)) result.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return result;
    }

    private static void OnEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == IntPtr.Zero || idObject != OBJID_WINDOW || idChild != CHILDID_SELF) return;
        // A packaged app gets its id a moment after its frame is shown.
        if (!Consider(hwnd) && s_started.Count > 0 && WindowInfo.ClassName(hwnd) == "ApplicationFrameWindow") _ = ConsiderLater(hwnd);
    }

    private static async Task ConsiderLater(IntPtr hwnd)
    {
        await Task.Delay(150);
        Consider(hwnd);
    }

    private static bool Consider(IntPtr hwnd)
    {
        if (!IsAppWindow(hwnd, out var hasTitle, out var canResize) || !Applies()) return true;
        if (ConsiderGame(hwnd)) return true;
        if (FindStart(hwnd, hasTitle || canResize) is not { } started) return false;
        if (hasTitle || canResize) started.Found(hwnd, isMain: canResize);
        if (started.Placed.Add(hwnd)) _ = Follow(hwnd, started.Monitor);
        return true;
    }

    private static bool ConsiderGame(IntPtr hwnd)
    {
        if (s_isGame is null) return false;
        var process = WindowInfo.ProcessId(hwnd);
        if (ProcessOf(process).Exe is not { } exe || !s_isGame(exe)) return false;
        if (s_gameWindows.Count > 500) s_gameWindows.Clear(); // most are long gone
        if (s_gameWindows.Add((process, hwnd)) && MainMonitor() is { } main) _ = Follow(hwnd, main.Handle, isGame: true);
        return true;
    }

    /// <summary>A window of its own: no menu, tooltip, dialog of another window or part of the shell.</summary>
    private static bool IsAppWindow(IntPtr hwnd, out bool hasTitle, out bool canResize)
    {
        const long child = 0x40000000, thickFrame = 0x00040000;
        var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        hasTitle = (style & WS_CAPTION) == WS_CAPTION;
        canResize = (style & thickFrame) != 0;
        return (style & child) == 0 && (GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) == 0
               && !BelongsToAnother(hwnd) && IsWindowVisible(hwnd) && !IsIconic(hwnd) && !WindowInfo.IsCloaked(hwnd)
               && GetWindowRect(hwnd, out var r) && r.Width >= MinSize && r.Height >= MinSize
               && WindowInfo.ClassName(hwnd) is not ("#32768" or "tooltips_class32");
    }

    /// <summary>
    /// A dialog of another window. Older programs hang their main window on an empty one that nobody sees
    /// (PhotoFiltre), which does not count.
    /// </summary>
    private static bool BelongsToAnother(IntPtr hwnd)
    {
        var owner = GetWindow(hwnd, 4 /* owner */);
        return owner != IntPtr.Zero && (GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() & WS_EX_APPWINDOW) == 0
               && IsWindowVisible(owner) && GetWindowRect(owner, out var r) && r.Width > 0 && r.Height > 0;
    }

    private static Started? FindStart(IntPtr hwnd, bool isMain)
    {
        var open = s_started.Where(s => !s.IsDone && !s.Before.Contains(hwnd)).ToList();
        if (open.Count == 0) return null;
        var (exe, created) = ProcessOf(WindowInfo.ProcessId(hwnd));
        // A program started since then, whatever it is called: apps often start through another one.
        var fresh = open.LastOrDefault(s => created >= s.Time);
        if (!isMain) return fresh; // a picture shown while the app starts
        var appId = AppIdOf(hwnd);
        var own = open.Where(s => s.App.Owns(appId, exe)).ToList();
        return own.FirstOrDefault(s => s.IsWaiting) ?? own.LastOrDefault() ?? fresh;
    }

    private static string? AppIdOf(IntPtr hwnd)
    {
        try
        {
            return ShellHelper.GetAppUserModelIdPropertyForHandle(hwnd) is { Length: > 0 } id ? id : ShellHelper.GetAppUserModelIdForHandle(hwnd);
        }
        catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException or NullReferenceException)
        {
            return null; // the window is gone already
        }
    }

    private static (string? Exe, long Created) ProcessOf(uint pid)
    {
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return default;
        try
        {
            var path = new StringBuilder(1024);
            var size = (uint)path.Capacity;
            var exe = QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString(0, (int)size) : null;
            return (exe, GetProcessTimes(process, out var created, out _, out _, out _) ? created : 0);
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static async Task Follow(IntPtr hwnd, IntPtr monitor, bool isGame = false)
    {
        var checks = isGame ? GameChecks : Checks;
        var (moves, patient) = (0, false);
        for (var i = 0; ; i++)
        {
            var all = BarMonitors.All();
            var own = all.FirstOrDefault(m => m.Handle == BarMonitors.FromWindow(hwnd));
            var wanted = all.FirstOrDefault(m => m.Handle == monitor);
            if (own is null || wanted is null || !IsWindowVisible(hwnd) || !GetWindowRect(hwnd, out var window)) return;
            if (own != wanted)
            {
                if (moves > 0 && !patient)
                {
                    patient = true;
                    await Task.Delay(Patience);
                    if (GetAsyncKeyState(1) < 0) return;
                    i--;
                    continue;
                }
                patient = false;
                if (moves++ == MaxMoves || !Move(hwnd, window, own, wanted, isGame)) return;
            }
            else if (moves > 0) Fit(hwnd, window, wanted);
            if (i == checks.Length) return;
            await Task.Delay(checks[i]);
            if (GetAsyncKeyState(1) < 0) return; // the user may be moving it
        }
    }

    private static bool Move(IntPtr hwnd, ScreenRect window, BarMonitor from, BarMonitor to, bool isGame)
    {
        var maximized = IsZoomed(hwnd);
        const uint quiet = SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS;
        if (!maximized && IsFullScreen(hwnd, window, from))
        {
            // A video that chose its screen, or a game that has the screen for itself: moving would throw it out.
            if (!isGame || (SHQueryUserNotificationState(out var state) == 0 && state == QUNS_RUNNING_D3D_FULL_SCREEN)) return false;
            return SetWindowPos(hwnd, IntPtr.Zero, to.Bounds.Left, to.Bounds.Top, to.Bounds.Width, to.Bounds.Height, quiet);
        }
        if (!maximized)
        {
            var place = PlaceOn(window, from, to);
            // It takes the scale of the new monitor itself.
            return SetWindowPos(hwnd, IntPtr.Zero, place.Left, place.Top, 0, 0, quiet | SWP_NOSIZE);
        }
        var placement = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (!GetWindowPlacement(hwnd, ref placement)) return false;
        placement.flags = 4; // do not wait for the app
        placement.rcNormalPosition = PlaceOn(placement.rcNormalPosition, from, to);
        placement.showCmd = SW_MAXIMIZE;
        // The new place to restore it alone does not move it, and moving alone does not change where it is restored.
        return SetWindowPos(hwnd, IntPtr.Zero, to.WorkArea.Left, to.WorkArea.Top, to.WorkArea.Width, to.WorkArea.Height, quiet)
               && SetWindowPlacement(hwnd, ref placement);
    }

    private static bool IsFullScreen(IntPtr hwnd, ScreenRect window, BarMonitor monitor) =>
        (GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64() & WS_CAPTION) != WS_CAPTION
        && window.Left <= monitor.Bounds.Left && window.Top <= monitor.Bounds.Top && window.Right >= monitor.Bounds.Right && window.Bottom >= monitor.Bounds.Bottom;

    /// <summary>A window from a larger monitor.</summary>
    private static void Fit(IntPtr hwnd, ScreenRect window, BarMonitor monitor)
    {
        var area = monitor.WorkArea;
        if (IsZoomed(hwnd) || !IsAppWindow(hwnd, out _, out var canResize) || !canResize) return;
        if (window.Width <= area.Width + Border && window.Height <= area.Height + Border) return;
        var place = PlaceOn(window, monitor, monitor);
        SetWindowPos(hwnd, IntPtr.Zero, place.Left, place.Top, place.Width, place.Height, SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }

    /// <summary>The same place on another monitor, inside of its work area: what was in the middle or at a side is there again.</summary>
    public static ScreenRect PlaceOn(ScreenRect window, BarMonitor from, BarMonitor to)
    {
        var scale = to.Scale / from.Scale;
        var (left, width) = Along(window.Left, window.Width, from.WorkArea.Left, from.WorkArea.Width, to.WorkArea.Left, to.WorkArea.Width);
        var (top, height) = Along(window.Top, window.Height, from.WorkArea.Top, from.WorkArea.Height, to.WorkArea.Top, to.WorkArea.Height);
        return new ScreenRect { Left = left, Top = top, Right = left + width, Bottom = top + height };

        (int Start, int Size) Along(int start, int size, int fromStart, int fromSize, int toStart, int toSize)
        {
            var newSize = Math.Min(toSize, (int)Math.Round(size * scale));
            var part = fromSize > size ? Math.Clamp((start - fromStart) / (double)(fromSize - size), 0, 1) : 0.5;
            return (toStart + (int)Math.Round((toSize - newSize) * part), newSize);
        }
    }
}
