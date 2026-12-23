using Microsoft.Win32;

namespace IdxMenu.Platform.Visuals;

/// <summary>Reads the Windows light/dark mode and accent colors from the registry.</summary>
public static class SystemTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AccentKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";

    /// <summary>"Windows mode" (start menu, taskbar) is dark.</summary>
    public static bool IsSystemDark => ReadDword(PersonalizeKey, "SystemUsesLightTheme") == 0;

    /// <summary>"App mode" is dark.</summary>
    public static bool IsAppsDark => ReadDword(PersonalizeKey, "AppsUseLightTheme") == 0;

    /// <summary>Switches Windows and the apps to dark or light. Tells every window, so not on the UI thread.</summary>
    public static bool SetDark(bool dark)
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(PersonalizeKey))
            {
                key.SetValue("AppsUseLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
                key.SetValue("SystemUsesLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
            }
            const uint WM_SETTINGCHANGE = 0x001A, SMTO_ABORTIFHUNG = 2;
            SendMessageTimeout(new IntPtr(0xFFFF), WM_SETTINGCHANGE, IntPtr.Zero, "ImmersiveColorSet", SMTO_ABORTIFHUNG, 300, out _);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

    /// <summary>Whether transparency effects are enabled in the Windows settings.</summary>
    public static bool TransparencyEnabled => ReadDword(PersonalizeKey, "EnableTransparency") != 0;

    /// <summary>
    /// The accent palette (8 colors, light to dark, 0xRRGGBB). Index 3 is the accent itself,
    /// 0..2 are lighter, 4..6 darker variants – as used by Windows itself.
    /// </summary>
    public static uint[] AccentPalette
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(AccentKey);
                if (key?.GetValue("AccentPalette") is byte[] { Length: >= 32 } data)
                {
                    var colors = new uint[8];
                    for (var i = 0; i < 8; i++)
                        colors[i] = (uint)(data[i * 4] << 16 | data[i * 4 + 1] << 8 | data[i * 4 + 2]);
                    return colors;
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
            }
            return [0x99EBFF, 0x4CC2FF, 0x0091F8, 0x0078D4, 0x005FB8, 0x004275, 0x003153, 0x88179B];
        }
    }

    /// <summary>The accent color 0xRRGGBB.</summary>
    public static uint Accent => AccentPalette[3];

    private static int? ReadDword(string path, string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(path);
            return key?.GetValue(name) as int?;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
