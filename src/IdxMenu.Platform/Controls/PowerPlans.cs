using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Controls;

public sealed record PowerPlan(Guid Id, string Name, bool IsActive)
{
    public bool IsBalanced => Id == PowerPlans.Balanced;
}

/// <summary>
/// The power plans of Windows. Where there are several, they decide: the <see cref="PowerMode"/> of the settings only
/// has an effect within the balanced one.
/// </summary>
public static class PowerPlans
{
    internal static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");

    private static readonly Guid NoGroup = new("fea3413e-7e05-4911-9a71-700331f1c294");
    private static readonly Guid Personality = new("245d8541-3943-4422-b025-13a784f679b7");
    private static readonly Guid Processor = new("54533251-82be-4824-96c1-47b60b740d00");
    private static readonly Guid MaximumState = new("bc5038f7-23e0-4960-96da-33abaf5935ec");
    private static readonly Guid MinimumState = new("893dee8e-2bef-41e0-89c6-b55d0929964c");

    /// <summary>All plans, from the most economical to the fastest.</summary>
    public static IReadOnlyList<PowerPlan> Read()
    {
        var active = ActiveId();
        var plans = new List<PowerPlan>();
        const uint accessScheme = 16;
        for (uint i = 0; ; i++)
        {
            uint size = 16;
            if (PowerEnumerate(0, 0, 0, accessScheme, i, out var id, ref size) != 0) break;
            plans.Add(new PowerPlan(id, NameOf(id), id == active));
        }
        return plans.OrderBy(p => Kind(p.Id)).ThenBy(p => Value(p.Id, Processor, MaximumState)).ThenBy(p => Value(p.Id, Processor, MinimumState)).ToList();
    }

    /// <summary>The next plan, after the last one the first again.</summary>
    public static bool Next()
    {
        var plans = Read();
        if (plans.Count < 2) return false;
        var active = plans.ToList().FindIndex(p => p.IsActive);
        var next = plans[(active + 1) % plans.Count].Id;
        return PowerSetActiveScheme(0, in next) == 0;
    }

    /// <summary>Windows numbers them saver 0, fast 1, balanced 2.</summary>
    private static int Kind(Guid plan) => Value(plan, NoGroup, Personality) switch { 0 => 0, 1 => 2, _ => 1 };

    private static uint Value(Guid plan, Guid group, Guid setting) =>
        PowerReadACValueIndex(0, in plan, in group, in setting, out var value) == 0 ? value : uint.MaxValue;

    private static Guid ActiveId()
    {
        if (PowerGetActiveScheme(0, out var pointer) != 0) return Guid.Empty;
        try { return Marshal.PtrToStructure<Guid>(pointer); }
        finally { LocalFree(pointer); }
    }

    private static string NameOf(Guid plan)
    {
        uint size = 0;
        _ = PowerReadFriendlyName(0, in plan, 0, 0, null, ref size);
        if (size < 2) return plan.ToString();
        var bytes = new byte[size];
        return PowerReadFriendlyName(0, in plan, 0, 0, bytes, ref size) == 0
            ? System.Text.Encoding.Unicode.GetString(bytes, 0, (int)size).TrimEnd('\0')
            : plan.ToString();
    }

    [DllImport("powrprof.dll")] private static extern uint PowerEnumerate(nint root, nint scheme, nint subgroup, uint access, uint index, out Guid buffer, ref uint size);
    [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(nint root, out nint scheme);
    [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(nint root, in Guid scheme);
    [DllImport("powrprof.dll")] private static extern uint PowerReadFriendlyName(nint root, in Guid scheme, nint subgroup, nint setting, byte[]? buffer, ref uint size);
    [DllImport("powrprof.dll")] private static extern uint PowerReadACValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, out uint value);
    [DllImport("kernel32.dll")] private static extern nint LocalFree(nint memory);
}
