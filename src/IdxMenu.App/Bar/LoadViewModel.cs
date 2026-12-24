using System.Diagnostics;
using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Bar;

public sealed record ProgramRow(string Name, string Value);

/// <summary>
/// Load of processor and memory at the beginning of the bar, shared by all monitors. Which programs cause it is only
/// read while the pointer is on it.
/// </summary>
public sealed partial class LoadViewModel : ObservableObject, IDisposable
{
    private const int Rows = 3;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2), First = TimeSpan.FromMilliseconds(450);

    private readonly DispatcherTimer _timer, _programs;
    private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private CpuTimes _times;
    private double _cpu;
    private bool _reading, _watched;
    private (IReadOnlyList<ProcessSample> Processes, long Time)? _before;

    public LoadViewModel(Dispatcher dispatcher)
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = Interval };
        _timer.Tick += (_, _) => Read();
        _programs = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        _programs.Tick += (_, _) => _ = ReadProgramsAsync();
    }

    /// <summary>Shown on the bar.</summary>
    [ObservableProperty] public partial bool IsShown { get; private set; }
    [ObservableProperty] public partial int Cpu { get; private set; }
    [ObservableProperty] public partial int Memory { get; private set; }
    [ObservableProperty] public partial LoadLevel CpuLevel { get; private set; }
    [ObservableProperty] public partial LoadLevel MemoryLevel { get; private set; }
    [ObservableProperty] public partial string CpuText { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MemoryText { get; private set; } = string.Empty;
    /// <summary>Both in words, for screen readers.</summary>
    [ObservableProperty] public partial string Summary { get; private set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<ProgramRow> Busiest { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<ProgramRow> Largest { get; private set; } = [];

    /// <param name="paused">A full screen window covers every bar.</param>
    public void Update(bool shown, bool paused)
    {
        IsShown = shown;
        var run = shown && !paused;
        if (run == _timer.IsEnabled) return;
        _timer.IsEnabled = run;
        if (!run)
        {
            Watch(false);
            return;
        }
        _times = default; // since the start of Windows: a calm value until the first interval is over
        _cpu = -1;
        Read();
    }

    private void Read()
    {
        var times = SystemLoadReader.Cpu();
        var cpu = SystemLoad.CpuPercent(_times, times);
        _times = times;
        // Half of the value before: short peaks do not make the bar jump.
        _cpu = _cpu < 0 ? cpu : (_cpu + cpu) / 2;
        var memory = SystemLoadReader.Memory();
        Cpu = (int)Math.Round(_cpu);
        Memory = (int)Math.Round(memory.Percent);
        CpuLevel = SystemLoad.LevelOf(_cpu);
        MemoryLevel = SystemLoad.LevelOf(memory.Percent);
        CpuText = Loc.Format("Load_Percent", Cpu);
        MemoryText = Loc.Format("Load_Used", Memory, Gigabytes(memory.Used), Gigabytes(memory.Total));
        Summary = $"{Loc.Get("Load_Cpu")} {CpuText}, {Loc.Get("Load_Memory")} {Loc.Format("Load_Percent", Memory)}";
    }

    /// <summary>The pointer came or left.</summary>
    public void Watch(bool watched)
    {
        if (watched == _watched || (watched && !_timer.IsEnabled)) return;
        _watched = watched;
        _programs.Stop();
        _before = null;
        if (!watched) return;
        _programs.Interval = First; // the second reading is there when the tooltip opens
        _programs.Start();
        _ = ReadProgramsAsync();
    }

    private async Task ReadProgramsAsync()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var before = _before;
            var (now, time, busiest, largest) = await Task.Run<(IReadOnlyList<ProcessSample>, long, List<ProgramRow>?, List<ProgramRow>?)>(() =>
            {
                var processes = SystemLoadReader.Processes();
                var stamp = Stopwatch.GetTimestamp();
                if (before is not { } b) return (processes, stamp, null, null);
                var busy = SystemLoad.Busiest(b.Processes, processes, Stopwatch.GetElapsedTime(b.Time, stamp), Environment.ProcessorCount, Rows);
                return (processes, stamp,
                    busy.Select(p => new ProgramRow(NameOf(p), p.Percent < 0.5 ? Loc.Get("Load_Little") : Loc.Format("Load_Percent", (int)Math.Round(p.Percent)))).ToList(),
                    SystemLoad.Largest(processes, Rows).Select(p => new ProgramRow(NameOf(p), Size(p.Memory))).ToList());
            });
            if (!_watched) return;
            _before = (now, time);
            if (busiest is null || largest is null) return;
            _programs.Interval = Interval;
            Busiest = busiest;
            Largest = largest;
        }
        finally
        {
            _reading = false;
        }
    }

    // Only one reading at a time, so the names need no lock.
    private string NameOf(ProgramLoad program)
    {
        if (!_names.TryGetValue(program.Name, out var name)) _names[program.Name] = name = SystemLoadReader.DisplayName(program.Id) ?? program.Name;
        return name;
    }

    private static string Gigabytes(long bytes) => (bytes / (double)(1L << 30)).ToString("0.0", CultureInfo.CurrentCulture);
    private static string Size(long bytes) => bytes >= 1L << 30 ? Gigabytes(bytes) + " GB" : (bytes >> 20) + " MB";

    public void Dispose()
    {
        Watch(false);
        _timer.Stop();
    }
}
