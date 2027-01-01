using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace IdxMenu.Platform.Session;

/// <summary>What the setup program (tools/setup) needs from the app.</summary>
public static class Installation
{
    /// <summary>Entry under "Installed apps", written by the setup program.</summary>
    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Shimsho Shell";

    /// <summary>
    /// Ends every other instance of this program in the session, wherever it was started from. They end as they do
    /// when Windows shuts down: settings are saved and the Windows taskbar comes back. Never kills a process.
    /// Returns false when one is still running after <paramref name="timeout"/>.
    /// </summary>
    public static bool CloseOthers(string processName, TimeSpan timeout)
    {
        using var self = Process.GetCurrentProcess();
        var closed = true;
        foreach (var process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                if (process.Id == self.Id || process.SessionId != self.SessionId) continue;
                closed &= Close(process, timeout);
            }
        }
        return closed;
    }

    /// <summary>Asks one program to end through the Windows restart manager and waits for it.</summary>
    public static bool Close(Process process, TimeSpan timeout)
    {
        try
        {
            var start = process.StartTime.ToFileTimeUtc();
            var target = new RM_UNIQUE_PROCESS
            {
                ProcessId = process.Id,
                StartTime = new FILETIME { dwLowDateTime = (int)start, dwHighDateTime = (int)(start >> 32) },
            };
            if (RmStartSession(out var session, 0, new StringBuilder(64)) != 0) return process.HasExited;
            try
            {
                if (RmRegisterResources(session, 0, null, 1, [target], 0, null) == 0) _ = RmShutdown(session, 0, IntPtr.Zero);
            }
            finally
            {
                _ = RmEndSession(session);
            }
            return process.WaitForExit(timeout);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return HasEnded(process); // ended meanwhile, or not ours to close
        }
    }

    private static bool HasEnded(Process process)
    {
        try { return process.HasExited; }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    /// <summary>
    /// The app updates itself without the setup program: keeps the version under "Installed apps" right.
    /// Does nothing for a copy that was only unpacked. Never throws.
    /// </summary>
    public static void RefreshVersion(string directory, string version)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallKey, writable: true);
            if (key?.GetValue("InstallLocation") is not string installed || !IsSameDirectory(installed, directory)) return;
            if (key.GetValue("DisplayVersion") as string != version) key.SetValue("DisplayVersion", version);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Debug.WriteLine("Installed version: " + ex.Message);
        }
    }

    public static bool IsSameDirectory(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    [StructLayout(LayoutKind.Sequential)]
    private struct RM_UNIQUE_PROCESS
    {
        public int ProcessId;
        public FILETIME StartTime;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint session, int flags, StringBuilder key);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(uint session, uint fileCount, string[]? files, uint processCount,
        RM_UNIQUE_PROCESS[] processes, uint serviceCount, string[]? services);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmShutdown(uint session, uint flags, IntPtr progress);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint session);
}
