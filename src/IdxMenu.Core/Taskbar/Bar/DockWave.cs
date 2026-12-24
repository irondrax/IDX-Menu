namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>
/// The dock grows around the pointer: symbols there get larger, those beside them less, and all make room. The point
/// under the pointer never moves, so the pointer stays on the same symbol. Lengths are along the dock (DIP).
/// </summary>
/// <param name="Pointer">Where the pointer is.</param>
/// <param name="Reach">How far from it symbols still grow.</param>
/// <param name="Growth">How much larger a symbol under the pointer gets: 0.6 = 1.6 times the size.</param>
public readonly record struct DockWave(double Pointer, double Reach, double Growth)
{
    /// <summary>Growth when the dock has room for it.</summary>
    public const double FullGrowth = 0.6;
    /// <summary>Height of the first jump of a starting app, in sizes of its symbol.</summary>
    public const double JumpHeight = 0.5;
    private const double JumpSeconds = 0.6;
    /// <summary>An app that shows no window stops jumping after this time.</summary>
    public const double LongestJump = 8 * JumpSeconds;

    /// <summary>Size of a symbol at this place.</summary>
    public double Scale(double at)
    {
        var distance = Math.Abs(at - Pointer);
        if (Reach <= 0 || distance >= Reach) return 1;
        var cos = Math.Cos(Math.PI * distance / (2 * Reach));
        return 1 + Growth * cos * cos;
    }

    /// <summary>Where a place of the resting dock is now.</summary>
    public double Map(double at)
    {
        if (Reach <= 0) return at;
        var way = at - Pointer;
        var distance = Math.Min(Math.Abs(way), Reach);
        // The sum of all sizes on the way there.
        var more = Growth * (distance / 2 + Reach / (2 * Math.PI) * Math.Sin(Math.PI * distance / Reach));
        return at + Math.Sign(way) * more;
    }

    /// <summary>
    /// One step of a value that follows its target: it starts and stops gently and never swings beyond it, also when the
    /// target changes on the way. Independent of how often it is called.
    /// </summary>
    /// <param name="time">How far it is behind a target that moves evenly (seconds).</param>
    public static (double Value, double Speed) Follow(double value, double speed, double target, double time, double step)
    {
        var pull = 2 / time;
        var way = value - target;
        var push = (speed + pull * way) * step;
        var rest = Math.Exp(-pull * step);
        return (target + (way + push) * rest, (speed - pull * push) * rest);
    }

    /// <summary>The growth that still fits when the dock may get this much longer.</summary>
    public static double GrowthFor(double room, double reach) => reach <= 0 ? 0 : Math.Clamp(room / reach, 0, FullGrowth);

    /// <summary>How high (0..1) a symbol is that jumps while its app starts.</summary>
    /// <param name="startedAfter">When the app showed a window: that jump is finished, no further one begins.</param>
    public static double Jump(double seconds, double? startedAfter)
    {
        var end = Math.Min(LongestJump, startedAfter is { } s ? Math.Ceiling(s / JumpSeconds) * JumpSeconds : LongestJump);
        if (seconds < 0 || seconds >= end) return 0;
        var part = seconds % JumpSeconds / JumpSeconds;
        return 4 * part * (1 - part);
    }

    public static bool HasLanded(double seconds, double? startedAfter) =>
        seconds >= LongestJump || (startedAfter is { } s && seconds >= Math.Ceiling(s / JumpSeconds) * JumpSeconds);
}
