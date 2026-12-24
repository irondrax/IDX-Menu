using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Taskbar;
using IdxMenu.Platform.Visuals;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Takes the title bar off maximized windows while the slim bar at the top shows their buttons (see
/// <see cref="TitleBarRules"/>), and moves such windows. Every window without its title bar is noted in a file, so it
/// gets it back even after a crash (<see cref="GiveBackLeft"/>).
/// </summary>
public sealed class TitleBars : IDisposable
{
    private static string NotesFile => Path.Combine(SettingsStore.CacheDirectory, "titlebars.txt");

    private readonly Dictionary<IntPtr, uint> _taken = new(); // window and its process
    private readonly HashSet<IntPtr> _refused = new(); // e.g. windows of programs run as administrator

    public bool IsTaken(IntPtr window) => _taken.ContainsKey(window);

    /// <summary>Brings all title bars in line with the state of the windows.</summary>
    /// <param name="onTop">The topmost maximized window of every monitor with a slim bar.</param>
    /// <returns>True when a title bar was taken or given back.</returns>
    public bool Update(IReadOnlyCollection<IntPtr> onTop, bool wanted)
    {
        var changed = false;
        foreach (var (window, process) in _taken.ToList())
        {
            if (!IsWindow(window) || WindowInfo.ProcessId(window) != process)
            {
                changed |= _taken.Remove(window);
                continue;
            }
            if (TitleBarRules.StepFor(StateOf(window), taken: true, wanted, onTop.Contains(window)) == TitleBarStep.GiveBack)
                changed |= GiveBack(window);
            else Refit(window);
        }
        if (_refused.Count > 0) _refused.RemoveWhere(w => !IsWindow(w));
        foreach (var window in onTop)
        {
            if (_taken.ContainsKey(window) || _refused.Contains(window)) continue;
            if (TitleBarRules.StepFor(StateOf(window), taken: false, wanted, onTop: true) == TitleBarStep.Take) changed |= Take(window);
        }
        if (changed) Note();
        return changed;
    }

    private static FramedWindow StateOf(IntPtr window)
    {
        var minimized = IsIconic(window);
        var (covers, filled) = (false, false);
        if (!minimized && GetWindowRect(window, out var r))
        {
            var m = WindowInfo.MonitorRect(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST));
            covers = r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
            // On the way there it counts as maximized already, but still has its old size.
            filled = r.Left <= m.Left && r.Right >= m.Right;
        }
        return new FramedWindow(IsZoomed(window) && filled, minimized, covers);
    }

    /// <summary>
    /// Windows maximizes a window without a title bar over the whole monitor, below the slim bar, e.g. when the bar gets
    /// another height: back into the work area.
    /// </summary>
    private static void Refit(IntPtr window)
    {
        if (!IsZoomed(window) || !GetWindowRect(window, out var r)) return;
        var (work, monitor, _) = WindowActivator.MonitorAt((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
        if (r.Top >= monitor.Top || r.Left >= monitor.Left || work.Top <= monitor.Top) return; // exactly the monitor: full screen
        var frame = monitor.Left - r.Left;
        SetWindowPos(window, IntPtr.Zero, work.Left - frame, work.Top - frame, work.Width + 2 * frame, work.Height + 2 * frame,
            SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }

    private bool Take(IntPtr window)
    {
        var process = WindowInfo.ProcessId(window);
        if (process == 0 || process == (uint)Environment.ProcessId || IsHungAppWindow(window)) return false;
        var style = (long)GetWindowLongPtr(window, GWL_STYLE);
        var content = new POINT();
        if (!GetWindowRect(window, out var frame) || !ClientToScreen(window, ref content)) return false;
        var caption = GetSystemMetricsForDpi(SM_CYCAPTION, GetDpiForWindow(window));
        if (!TitleBarRules.IsDrawnByWindows((style & WS_CAPTION) == WS_CAPTION, content.Y - frame.Top, caption)
            || WindowInfo.ClassName(window) == "ApplicationFrameWindow") return false;

        // Noted first: if the program ends right after, the window is known.
        _taken[window] = process;
        Note();
        SetStyle(window, style & ~WS_CAPTION);
        if (((long)GetWindowLongPtr(window, GWL_STYLE) & WS_CAPTION) != WS_CAPTION) return true;
        _taken.Remove(window);
        _refused.Add(window);
        Note();
        return false;
    }

    private bool GiveBack(IntPtr window)
    {
        if (IsHungAppWindow(window)) return false; // later, when it answers again
        Restore(window);
        return _taken.Remove(window);
    }

    private static void Restore(IntPtr window) => SetStyle(window, (long)GetWindowLongPtr(window, GWL_STYLE) | WS_CAPTION);

    private static void SetStyle(IntPtr window, long style)
    {
        SetWindowLongPtr(window, GWL_STYLE, (IntPtr)style);
        SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
            SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }

    // ------------------------------------------------------------------ notes for the case of a crash
    private void Note()
    {
        try
        {
            if (_taken.Count == 0)
            {
                File.Delete(NotesFile);
                return;
            }
            Directory.CreateDirectory(SettingsStore.CacheDirectory);
            File.WriteAllLines(NotesFile, _taken.Select(t => string.Create(CultureInfo.InvariantCulture, $"{(long)t.Key} {t.Value} {StartOf(t.Value)}")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex);
        }
    }

    /// <summary>Tells a process from a later one with the same number; 0 = unknown.</summary>
    private static long StartOf(uint process)
    {
        try
        {
            using var p = Process.GetProcessById((int)process);
            return p.StartTime.Ticks;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return 0;
        }
    }

    /// <summary>Gives the title bars back that are still missing since an unexpected end.</summary>
    public static void GiveBackLeft()
    {
        try
        {
            if (!File.Exists(NotesFile)) return;
            foreach (var line in File.ReadAllLines(NotesFile))
            {
                var parts = line.Split(' ');
                if (parts.Length != 3 || !long.TryParse(parts[0], out var handle) || !uint.TryParse(parts[1], out var process)
                    || !long.TryParse(parts[2], out var start)) continue;
                var window = (IntPtr)handle;
                if (IsWindow(window) && WindowInfo.ProcessId(window) == process && StartOf(process) == start) Restore(window);
            }
            File.Delete(NotesFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex);
        }
    }

    // ------------------------------------------------------------------ what the bar does with the window
    public static void Minimize(IntPtr window) => Command(window, SC_MINIMIZE);
    public static void Close(IntPtr window) => Command(window, SC_CLOSE);

    /// <summary>Back to its size before; its title bar first, so it never shows without one.</summary>
    public void Unmaximize(IntPtr window)
    {
        if (_taken.ContainsKey(window) && GiveBack(window)) Note();
        Command(window, SC_RESTORE);
    }

    private static void Command(IntPtr window, int command) => PostMessage(window, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);

    /// <summary>Pulls a maximized window off the bar, below the pointer; null when the window does not allow it.</summary>
    public PulledWindow? PullOff(IntPtr window)
    {
        if (!IsZoomed(window) || IsHungAppWindow(window) || !GetWindowRect(window, out var max)) return null;
        var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (!GetWindowPlacement(window, ref place)) return null;
        if (_taken.ContainsKey(window) && GiveBack(window)) Note();

        var (x, y) = WindowActivator.CursorPosition();
        var dpi = GetDpiForWindow(window);
        var grip = GetSystemMetricsForDpi(SM_CYSIZEFRAME, dpi) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi)
                   + GetSystemMetricsForDpi(SM_CYCAPTION, dpi) / 2;
        var normal = place.rcNormalPosition;
        var to = TitleBarRules.PulledOff(new LayoutRect(max.Left, max.Top, max.Width, max.Height), normal.Width, normal.Height, x, y, grip);

        // The placement counts from the work area, not from the monitor.
        var (work, monitor, _) = WindowActivator.MonitorAt(x, y);
        var (left, top) = ((int)to.X - (work.Left - monitor.Left), (int)to.Y - (work.Top - monitor.Top));
        place.showCmd = SW_SHOWNORMAL;
        place.flags = 0;
        place.rcNormalPosition = new ScreenRect { Left = left, Top = top, Right = left + normal.Width, Bottom = top + normal.Height };
        if (!SetWindowPlacement(window, ref place)) return null; // e.g. a program run as administrator
        WindowActivator.Activate(window);
        return new PulledWindow(window, x - (int)to.X, y - (int)to.Y);
    }

    /// <summary>Gives all title bars back.</summary>
    public void Dispose()
    {
        foreach (var window in _taken.Keys.ToList())
            if (IsWindow(window) && WindowInfo.ProcessId(window) == _taken[window]) Restore(window);
        _taken.Clear();
        Note();
    }
}

