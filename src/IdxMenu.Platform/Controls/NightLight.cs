using IdxMenu.Core.Taskbar;
using Microsoft.Win32;

namespace IdxMenu.Platform.Controls;

/// <summary>The Windows night light (see <see cref="NightLightData"/>).</summary>
public static class NightLight
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\"
        + @"default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";

    /// <summary>Null when it was never used or this Windows stores it differently.</summary>
    public static bool? IsOn => NightLightData.IsOn(Load());

    public static bool Set(bool on)
    {
        var data = Load();
        if (NightLightData.IsOn(data) is not { } current) return false;
        if (current == on) return true;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key, writable: true);
            if (key is null) return false;
            key.SetValue("Data", NightLightData.Toggle(data)!, RegistryValueKind.Binary);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static byte[]? Load()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue("Data") as byte[];
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
