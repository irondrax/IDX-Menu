using Microsoft.Win32;

namespace IdxMenu.Platform.Session;

/// <summary>Registers IDX-Menu in HKCU\...\Run (per user, no admin rights needed).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "IDX-Menu";

    public static void Apply(bool enabled, string executablePath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (enabled) key.SetValue(ValueName, $"\"{executablePath}\" --autostart");
            else if (key.GetValue(ValueName) is not null) key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            System.Diagnostics.Debug.WriteLine("Autostart: " + ex.Message);
        }
    }
}
