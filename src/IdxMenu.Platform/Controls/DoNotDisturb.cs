using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Controls;

/// <summary>"Do not disturb" of Windows (the interface the Windows settings use; not documented).</summary>
public static class DoNotDisturb
{
    private const string Off = "Microsoft.QuietHoursProfile.Unrestricted", On = "Microsoft.QuietHoursProfile.PriorityOnly";

    /// <summary>Null when this Windows does not offer it.</summary>
    public static bool? IsOn => Use(s => s.GetProfile(out var profile) >= 0 && profile is not null ? profile != Off : (bool?)null);

    public static bool Set(bool on) => Use(s => s.SetProfile(on ? On : Off) >= 0) == true;

    private static bool? Use(Func<IQuietHoursSettings, bool?> use)
    {
        object? settings = null;
        try
        {
            settings = new QuietHoursSettings();
            return use((IQuietHoursSettings)settings);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or FileNotFoundException)
        {
            return null;
        }
        finally
        {
            if (settings is not null) Marshal.ReleaseComObject(settings);
        }
    }

    [ComImport, Guid("F53321FA-34F8-4B7F-B9A3-361877CB94CF")]
    private class QuietHoursSettings;

    [ComImport, Guid("6BFF4732-81EC-4FFB-AE67-B6C1BC29631F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IQuietHoursSettings
    {
        [PreserveSig] int GetProfile([MarshalAs(UnmanagedType.LPWStr)] out string? profile);
        [PreserveSig] int SetProfile([MarshalAs(UnmanagedType.LPWStr)] string profile);
    }
}
