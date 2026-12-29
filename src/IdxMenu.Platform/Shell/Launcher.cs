using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Shell;

/// <summary>Starts apps, files, folders and URIs through the shell.</summary>
public static class Launcher
{
    /// <summary>
    /// Opens <paramref name="target"/> (path, shell: location, URI or shell:AppsFolder\id).
    /// Returns false if the shell refused (missing file, user cancelled UAC, ...).
    /// The window opens on the monitor where the user started it (see <see cref="LaunchPlacer"/>).
    /// </summary>
    public static bool Launch(string target, string? arguments = null, bool runAsAdmin = false, string? workingDirectory = null, string? exe = null)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        target = Environment.ExpandEnvironmentVariables(target);
        var app = LaunchedApp.For(target, exe);
        var monitor = LaunchPlacer.MonitorFor(app);
        LaunchPlacer.Expect(app, monitor);
        var info = new NativeMethods.SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<NativeMethods.SHELLEXECUTEINFO>(),
            fMask = NativeMethods.SEE_MASK_INVOKEIDLIST | (monitor != IntPtr.Zero ? NativeMethods.SEE_MASK_HMONITOR : 0),
            hIcon = monitor,
            lpVerb = runAsAdmin ? "runas" : null,
            lpFile = target,
            lpParameters = arguments,
            lpDirectory = workingDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            nShow = NativeMethods.SW_SHOWNORMAL,
        };
        if (NativeMethods.ShellExecuteEx(ref info)) return true;

        var error = Marshal.GetLastWin32Error();
        const int ERROR_CANCELLED = 1223;
        if (error != ERROR_CANCELLED)
            Debug.WriteLine($"ShellExecuteEx failed for {target}: {new Win32Exception(error).Message}");
        return false;
    }

    /// <summary>Starts an app. Packaged apps cannot be elevated, so "run as admin" falls back to the target exe.</summary>
    public static bool Launch(AppEntry app, bool runAsAdmin = false)
    {
        if (runAsAdmin && app.Kind == AppKind.Desktop)
        {
            var elevatable = app.ShortcutPath ?? app.TargetPath;
            if (elevatable is not null) return Launch(elevatable, runAsAdmin: true, exe: app.TargetPath);
        }
        return Launch(app.LaunchTarget, exe: app.TargetPath);
    }

    public static bool CanRunAsAdmin(AppEntry app) =>
        app.Kind == AppKind.Desktop && (app.ShortcutPath ?? app.TargetPath) is not null;

    public static bool CanOpenLocation(AppEntry app) => (app.ShortcutPath ?? app.TargetPath) is { } p && p.Contains('\\');

    /// <summary>Opens Explorer with the shortcut (or exe) selected.</summary>
    public static bool OpenFileLocation(AppEntry app) => OpenFileLocation(app.ShortcutPath ?? app.TargetPath);

    public static bool OpenFileLocation(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        return Launch("explorer.exe", $"/select,\"{path}\"");
    }

    /// <summary>Opens the Windows page to uninstall apps (the only supported way for all app types).</summary>
    public static bool OpenUninstall(AppEntry app) => Launch("ms-settings:appsfeatures");

    /// <summary>Opens the original Windows start menu.</summary>
    public static void OpenWindowsStartMenu()
    {
        var tray = Taskbar.WindowInfo.FindExplorerTray();
        if (tray != IntPtr.Zero)
            NativeMethods.PostMessage(tray, NativeMethods.WM_SYSCOMMAND, NativeMethods.SC_TASKLIST, IntPtr.Zero);
    }
}
