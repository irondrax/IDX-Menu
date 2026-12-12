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

    /// <summary>
    /// Window, visibility and saved settings (StuckRects3: edge, auto-hide) of Explorer's taskbar. Read from the
    /// window and the registry: while the IDX bar runs, app bar queries are answered by ManagedShell instead.
    /// </summary>
    public static string TaskbarState()
    {
        var tray = Taskbar.WindowInfo.FindExplorerTray();
        if (tray == IntPtr.Zero) return "Windows taskbar: not found";
        GetWindowRect(tray, out var r);
        var saved = "?";
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3");
            if (key?.GetValue("Settings") is byte[] { Length: > 12 } bytes)
                saved = $"auto-hide {((bytes[8] & 1) != 0 ? "on" : "off")}, edge {bytes[12]} (0 left, 1 top, 2 right, 3 bottom)";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
        return $"Windows taskbar: window {r.Left},{r.Top}-{r.Right},{r.Bottom}, visible {IsWindowVisible(tray)}, saved {saved}";
    }

    private static int s_workAreaChanges;
    private static DateTime s_countSince = DateTime.UtcNow;

    /// <summary>Counts work area changes and logs how many there were every 10 seconds (a storm means a fight).</summary>
    public static void CountWorkAreaChange()
    {
        s_workAreaChanges++;
        var now = DateTime.UtcNow;
        if (now - s_countSince < TimeSpan.FromSeconds(10)) return;
        Write($"work area changed {s_workAreaChanges} times in {(now - s_countSince).TotalSeconds:0} s");
        s_workAreaChanges = 0;
        s_countSince = now;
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
