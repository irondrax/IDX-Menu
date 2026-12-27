using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Motion;

/// <summary>
/// A value on a spring that never swings beyond its target. When the target changes on the way, it goes on from where
/// it is and as fast as it is.
/// </summary>
public struct Spring(double value)
{
    /// <summary>A spring that takes this many times its lag has covered 99 % of the way.</summary>
    private const double LagsToArrive = 3.32;
    /// <summary>The axis that goes first needs this part of the time: things move on arcs, not on straight lines.</summary>
    public const double LeadingPart = 0.6;

    public double Value { get; private set; } = value;
    public double Speed { get; private set; }

    /// <param name="duration">Seconds from standstill until 99 % of the way.</param>
    public void Step(double target, double duration, double seconds) =>
        (Value, Speed) = DockWave.Follow(Value, Speed, target, duration / LagsToArrive, seconds);

    public void Set(double value) => (Value, Speed) = (value, 0);

    public readonly bool IsAt(double target, double tolerance) =>
        Math.Abs(Value - target) <= tolerance && Math.Abs(Speed) <= tolerance * 20;

    /// <summary>A long way takes longer, but far from as much longer as it is.</summary>
    public static double Duration(double distance) => 0.16 + 0.14 * Math.Clamp(distance / 600, 0, 1);
}
