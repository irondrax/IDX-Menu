using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Shell;

/// <summary>Puts shortcuts on the desktop, as Explorer does with "Create shortcut".</summary>
public static class DesktopShortcut
{
    /// <param name="target">Path, shell: location, URI or shell:AppsFolder\id.</param>
    /// <param name="shortcut">Shortcut of the Start menu, copied if it exists: it knows arguments, icon and folder.</param>
    /// <param name="folder">Only for tests; otherwise the desktop.</param>
    public static bool Create(string target, string name, string? shortcut = null, string? folder = null)
    {
        folder ??= Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(folder) || string.IsNullOrWhiteSpace(target)) return false;
        try
        {
            if (shortcut is not null && File.Exists(shortcut) && Path.GetExtension(shortcut).ToLowerInvariant() is ".lnk" or ".url")
            {
                File.Copy(shortcut!, FreePath(folder, name, Path.GetExtension(shortcut!)));
                return true;
            }
            target = Environment.ExpandEnvironmentVariables(target);
            if (IsUri(target))
            {
                File.WriteAllText(FreePath(folder, name, ".url"), $"[InternetShortcut]\r\nURL={target}\r\n");
                return true;
            }
            return SaveLink(target, FreePath(folder, name, ".lnk"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Never replaces a file: the next one is called "Name (2)".</summary>
    private static string FreePath(string folder, string name, string extension)
    {
        name = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim().TrimEnd('.');
        if (name.Length == 0) name = "App";
        var path = Path.Combine(folder, name + extension);
        for (var i = 2; File.Exists(path); i++) path = Path.Combine(folder, $"{name} ({i}){extension}");
        return path;
    }

    private static bool IsUri(string target) =>
        target.IndexOf(':') is > 1 and var colon && !target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
        && target[..colon].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '+' or '.');

    /// <summary>With the item itself and not its path: Store apps have none.</summary>
    private static bool SaveLink(string target, string path)
    {
        if (NativeMethods.SHParseDisplayName(target, IntPtr.Zero, out var item, 0, out _) != 0 || item == IntPtr.Zero) return false;
        object? link = null;
        try
        {
            link = Activator.CreateInstance(Type.GetTypeFromCLSID(ShellIids.CLSID_ShellLink, throwOnError: true)!)!;
            ((IShellLinkW)link).SetIDList(item);
            ((IPersistFile)link).Save(path, true);
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            return false;
        }
        finally
        {
            if (link is not null) Marshal.ReleaseComObject(link);
            Marshal.FreeCoTaskMem(item);
        }
    }
}
