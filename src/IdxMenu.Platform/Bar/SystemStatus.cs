using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>Battery state as a Segoe Fluent Icons glyph for the tray island.</summary>
public sealed record SystemStatusSnapshot(string? BatteryGlyph, int BatteryPercent, bool Charging);

public static class SystemStatus
{
    public static SystemStatusSnapshot Read() =>
        new(BatteryGlyph(out var percent, out var charging), percent, charging);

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
