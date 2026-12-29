namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>In the order of importance: what the button of several windows shows.</summary>
public enum ProgressKind { None, Unknown, Running, Paused, Error }

/// <summary>The progress a window reports to the taskbar (ITaskbarList3).</summary>
/// <param name="Part">0..1; of no meaning while it is <see cref="ProgressKind.Unknown"/>.</param>
public readonly record struct WindowProgress(ProgressKind Kind, double Part)
{
    /// <summary>What Windows sends for "finished", however the app counts.</summary>
    private const double Whole = 65534;

    public bool IsShown => Kind != ProgressKind.None;

    /// <param name="flags">TBPFLAG.</param>
    /// <param name="value">As the taskbar gets it.</param>
    public static WindowProgress From(int flags, int value)
    {
        var kind = (flags & 4) != 0 ? ProgressKind.Error
            : (flags & 8) != 0 ? ProgressKind.Paused
            : (flags & 2) != 0 ? ProgressKind.Running
            : (flags & 1) != 0 ? ProgressKind.Unknown
            : ProgressKind.None;
        return kind == ProgressKind.None ? default : new WindowProgress(kind, Math.Clamp(value / Whole, 0, 1));
    }

    /// <summary>One for the button of several windows.</summary>
    public static WindowProgress Of(IEnumerable<WindowProgress> windows) => windows.DefaultIfEmpty().MaxBy(p => p.Kind);
}

public enum MediaCommand { Previous = 1, PlayPause = 2, Next = 3 }

/// <summary>What a player says about its video in the window property "MediaTaskbarState".</summary>
public sealed record PlayerState(bool IsPlaying, bool HasPrevious, bool HasNext, double Part)
{
    /// <returns>Null: no video, or a window that says nothing.</returns>
    public static PlayerState? From(long property) => (property & 1) == 0 ? null
        : new PlayerState((property & 2) != 0, (property & 4) != 0, (property & 8) != 0, Math.Clamp((property >> 8) & 0xFF, 0, 100) / 100.0);

    public bool Can(MediaCommand command) => command switch
    {
        MediaCommand.Previous => HasPrevious,
        MediaCommand.Next => HasNext,
        _ => true,
    };

    public WindowProgress Progress => new(IsPlaying ? ProgressKind.Running : ProgressKind.Paused, Part);
}
