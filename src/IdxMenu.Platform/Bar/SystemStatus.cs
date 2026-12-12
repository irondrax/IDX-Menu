using System.Net.NetworkInformation;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>Network, volume and battery state as Segoe Fluent Icons glyphs for the tray island.</summary>
public sealed record SystemStatusSnapshot(string NetworkGlyph, string VolumeGlyph, string? BatteryGlyph, int BatteryPercent, bool Charging);

public static class SystemStatus
{
    public static SystemStatusSnapshot Read() =>
        new(NetworkGlyph(), VolumeGlyph(), BatteryGlyph(out var percent, out var charging), percent, charging);

    private static string NetworkGlyph()
    {
        try
        {
            if (!NetworkInterface.GetIsNetworkAvailable()) return ""; // no internet
            var up = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                .ToList();
            if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet && !IsVirtual(n))) return ""; // ethernet
            if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)) return ""; // wifi
            return up.Count > 0 ? "" : "";
        }
        catch (NetworkInformationException)
        {
            return "";
        }
    }

    private static bool IsVirtual(NetworkInterface n) =>
        n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
        || n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
        || n.Description.Contains("VPN", StringComparison.OrdinalIgnoreCase);

    private static string VolumeGlyph()
    {
        try
        {
            if (ManagedShell.Common.Helpers.VolumeHelper.IsVolumeMuted()) return "";
            var volume = ManagedShell.Common.Helpers.VolumeHelper.GetMasterVolume();
            return volume <= 0.01f ? "" : volume < 0.34f ? "" : volume < 0.67f ? "" : "";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            return "";
        }
    }

    /// <summary>Battery glyph or null on machines without a battery.</summary>
    private static string? BatteryGlyph(out int percent, out bool charging)
    {
        percent = 0;
        charging = false;
        if (!GetSystemPowerStatus(out var s)) return null;
        // 128 = no system battery, 255 = unknown.
        if ((s.BatteryFlag & 128) != 0 || s.BatteryFlag == 255 || s.BatteryLifePercent > 100) return null;
        percent = s.BatteryLifePercent;
        charging = s.ACLineStatus == 1;
        var level = Math.Clamp((int)Math.Round(percent / 10.0), 0, 10);
        // Battery0..Battery10 = EBA0..EBAA, BatteryCharging0..10 = EBAB..EBB5.
        return ((char)((charging ? 0xEBAB : 0xEBA0) + level)).ToString();
    }
}
