using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Bar;

/// <summary>A pin of the Windows taskbar (a shortcut in "User Pinned\TaskBar").</summary>
public sealed record WindowsTaskbarPin(string LinkPath, string Title, string? TargetPath, string? AppUserModelId);

public static class TaskbarPinImport
{
    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    /// <summary>Reads the Windows taskbar pins (only shortcuts; File Explorer is skipped because the bar has it via Start).</summary>
    public static IReadOnlyList<WindowsTaskbarPin> Read()
    {
        var result = new List<WindowsTaskbarPin>();
        try
        {
            if (!Directory.Exists(Folder)) return result;
            foreach (var lnk in Directory.EnumerateFiles(Folder, "*.lnk").Order(StringComparer.OrdinalIgnoreCase))
            {
                // One broken shortcut must not stop the import (nor the start of the IDX bar).
                try
                {
                    var link = ShellApi.ReadShortcut(lnk);
                    string? aumid = null;
                    var item = ShellApi.CreateItem(lnk);
                    if (item is not null)
                    {
                        try { aumid = ShellApi.GetString(item, PROPERTYKEY.AppUserModelId); }
                        finally { System.Runtime.InteropServices.Marshal.ReleaseComObject(item); }
                    }
                    result.Add(new WindowsTaskbarPin(lnk, Path.GetFileNameWithoutExtension(lnk), link?.TargetPath, aumid));
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    System.Diagnostics.Debug.WriteLine($"Taskbar pin {lnk}: {ex.Message}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return result;
    }
}
