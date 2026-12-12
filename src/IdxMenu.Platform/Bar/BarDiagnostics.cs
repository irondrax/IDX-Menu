using System.Diagnostics;
using System.Runtime.InteropServices;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// A short log of what the IDX bar finds on this PC (%LocalAppData%\IDX-Menu\bar.log), for problems that only
/// show up with certain setups – e.g. tools that move the Windows taskbar. Small, rewritten on every start.
/// </summary>
public static class BarDiagnostics
{
    private const long MaxBytes = 64 * 1024;
    private static string LogPath => Path.Combine(SettingsStore.CacheDirectory, "bar.log");

    /// <summary>Starts a new log with the basics: monitors, the Windows taskbar and known taskbar tools.</summary>
    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.CacheDirectory);
            File.WriteAllText(LogPath, $"IDX bar started {DateTime.Now:O}\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        foreach (var m in BarMonitors.All())
            Write($"monitor {m.Bounds.Left},{m.Bounds.Top}-{m.Bounds.Right},{m.Bounds.Bottom} work {m.WorkArea.Left},{m.WorkArea.Top}-{m.WorkArea.Right},{m.WorkArea.Bottom} scale {m.Scale:0.##}{(m.IsPrimary ? " primary" : "")}");
        Write(TaskbarState());
        Write("taskbar tools: " + KnownTools());
    }

    public static void Write(string line)
    {
        try
        {
            var info = new FileInfo(LogPath);
            if (info.Exists && info.Length > MaxBytes) return;
            File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {line}\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Position, auto-hide state and visibility of the Windows taskbar.</summary>
    public static string TaskbarState()
    {
        var data = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
        var pos = SHAppBarMessage(ABM_GETTASKBARPOS, ref data) != IntPtr.Zero
            ? $"edge {data.uEdge} rect {data.rc.Left},{data.rc.Top}-{data.rc.Right},{data.rc.Bottom}"
            : "position unknown";
        var state = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
        var flags = SHAppBarMessage(ABM_GETSTATE, ref state).ToInt64();
        var tray = FindWindow("Shell_TrayWnd", null);
        var visible = tray != IntPtr.Zero && IsWindowVisible(tray);
        return $"Windows taskbar: {pos}, state {flags} (1 = auto-hide), visible {visible}";
    }

    private static string KnownTools()
    {
        string[] names = ["windhawk", "StartAllBack", "StartAllBackCfg", "ExplorerPatcher", "ep_setup", "TranslucentTB",
            "TaskbarX", "Start11", "Start11Srv", "StartIsBack", "RetroBar", "SmartTaskbar", "DisplayFusion"];
        var found = new List<string>();
        foreach (var name in names)
        {
            try
            {
                var processes = Process.GetProcessesByName(name);
                if (processes.Length > 0) found.Add(name);
                foreach (var p in processes) p.Dispose();
            }
            catch (InvalidOperationException) { }
        }
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (File.Exists(Path.Combine(windows, "dxgi.dll"))) found.Add("dxgi.dll in Windows folder (ExplorerPatcher?)");
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        foreach (var dir in new[] { "ExplorerPatcher", "StartAllBack", "Windhawk" })
            if (Directory.Exists(Path.Combine(programs, dir))) found.Add(dir + " installed");
        return found.Count == 0 ? "none found" : string.Join(", ", found.Distinct());
    }
}
