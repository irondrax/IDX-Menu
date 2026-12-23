using System.Runtime.InteropServices;
using IdxMenu.Platform.Bar;

namespace IdxMenu.Platform.Controls;

public sealed record AudioDevice(string Id, string Name, bool IsDefault);

/// <summary>The playback devices and which one is used.</summary>
public static class AudioDevices
{
    public static IReadOnlyList<AudioDevice> Read()
    {
        var result = new List<AudioDevice>();
        try
        {
            var enumerator = CoreAudio.CreateEnumerator();
            string? current = null;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out var active) >= 0 && active is not null) active.GetId(out current);
            if (enumerator.EnumAudioEndpoints(0, 1 /* active */, out var devices) < 0 || devices is null) return result;
            devices.GetCount(out var count);
            for (uint i = 0; i < count; i++)
            {
                if (devices.Item(i, out var device) < 0 || device is null || device.GetId(out var id) < 0) continue;
                result.Add(new AudioDevice(id, NameOf(device) ?? id, id == current));
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { }
        return result;
    }

    /// <summary>Makes a device the default one, like a choice in the Windows quick settings.</summary>
    public static bool Use(string id)
    {
        try
        {
            var config = (IPolicyConfig)new PolicyConfig();
            var ok = true;
            for (var role = 0; role < 3; role++) ok &= config.SetDefaultEndpoint(id, role) >= 0; // console, multimedia, calls
            return ok;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            return false;
        }
    }

    private static string? NameOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(0 /* read */, out var store) < 0 || store is null) return null;
        var key = new PropertyKey { Id = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Number = 14 }; // PKEY_Device_FriendlyName
        if (store.GetValue(ref key, out var value) < 0) return null;
        try { return value.Type == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(value.Pointer) : null; }
        finally { _ = PropVariantClear(ref value); }
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfig;

    // Not documented, but unchanged since Windows 7. The first ten methods only hold their place.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void M1(); void M2(); void M3(); void M4(); void M5(); void M6(); void M7(); void M8(); void M9(); void M10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
}
