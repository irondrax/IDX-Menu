namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Time all processors together spent, since the start of Windows. The kernel time contains the idle time.</summary>
public readonly record struct CpuTimes(long Idle, long Kernel, long User);

/// <summary>A running process at one moment. Memory is what only this process uses, as in the Task Manager.</summary>
public readonly record struct ProcessSample(int Id, long Created, string Name, long CpuTicks, long Memory);

/// <summary>What all processes of one program use together.</summary>
/// <param name="Id">One of its processes, to look up its name.</param>
public sealed record ProgramLoad(string Name, int Id, double Percent, long Memory);

public enum LoadLevel { Normal, High, Critical }

/// <summary>Turns what Windows counts into the load the bar shows.</summary>
public static class SystemLoad
{
    /// <summary>Share of the time the processors were busy between two moments, 0..100.</summary>
    public static double CpuPercent(CpuTimes before, CpuTimes after)
    {
        var total = after.Kernel - before.Kernel + after.User - before.User;
        return total <= 0 ? 0 : Math.Clamp(100.0 * (total - (after.Idle - before.Idle)) / total, 0, 100);
    }

    public static LoadLevel LevelOf(double percent) => percent >= 92 ? LoadLevel.Critical : percent >= 80 ? LoadLevel.High : LoadLevel.Normal;

    /// <summary>The programs that kept the processors busiest between two moments.</summary>
    public static IReadOnlyList<ProgramLoad> Busiest(IEnumerable<ProcessSample> before, IEnumerable<ProcessSample> after, TimeSpan elapsed, int processors, int count)
    {
        // The number of an ended process can be given to a new one: the time of its start tells them apart.
        var old = before.ToDictionary(p => (p.Id, p.Created), p => p.CpuTicks);
        var available = Math.Max(1.0, elapsed.Ticks * (double)processors);
        return ByProgram(after, p => 100.0 * Math.Max(0, p.CpuTicks - old.GetValueOrDefault((p.Id, p.Created))) / available)
            .OrderByDescending(p => p.Percent).ThenByDescending(p => p.Memory).Take(count).ToList();
    }

    /// <summary>The programs that use the most memory.</summary>
    public static IReadOnlyList<ProgramLoad> Largest(IEnumerable<ProcessSample> processes, int count) =>
        ByProgram(processes, _ => 0).OrderByDescending(p => p.Memory).Take(count).ToList();

    private static IEnumerable<ProgramLoad> ByProgram(IEnumerable<ProcessSample> processes, Func<ProcessSample, double> percent) =>
        processes.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProgramLoad(g.Key, g.MaxBy(p => p.Memory).Id, Math.Min(100, g.Sum(percent)), g.Sum(p => p.Memory)));
}
