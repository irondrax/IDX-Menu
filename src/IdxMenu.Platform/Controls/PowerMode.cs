using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Controls;

public enum PowerModeKind { Efficiency, Balanced, Performance }

/// <summary>The "power mode" of the Windows settings.</summary>
public static class PowerMode
{
    private static readonly Guid Efficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid Performance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    /// <summary>Null when this Windows has no power modes.</summary>
    public static PowerModeKind? Read()
    {
        try
        {
            if (PowerGetEffectiveOverlayScheme(out var scheme) != 0) return null;
            return scheme == Efficiency ? PowerModeKind.Efficiency : scheme == Performance ? PowerModeKind.Performance : PowerModeKind.Balanced;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    public static bool Set(PowerModeKind mode)
    {
        try
        {
            return PowerSetActiveOverlayScheme(mode switch
            {
                PowerModeKind.Efficiency => Efficiency,
                PowerModeKind.Performance => Performance,
                _ => Guid.Empty,
            }) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("powrprof.dll")] private static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);
    [DllImport("powrprof.dll")] private static extern uint PowerSetActiveOverlayScheme(Guid scheme);
}
