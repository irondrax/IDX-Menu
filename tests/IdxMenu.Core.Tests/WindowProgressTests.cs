using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class WindowProgressTests
{
    /// <summary>Flags and values as measured: Windows sends 0..65534, and "nothing" with any value.</summary>
    [Theory]
    [InlineData(0, 40000, ProgressKind.None, 0)]
    [InlineData(1, 32767, ProgressKind.Unknown, 0.5)]
    [InlineData(2, 16384, ProgressKind.Running, 0.25)]
    [InlineData(2, 65534, ProgressKind.Running, 1)]
    [InlineData(8, 32767, ProgressKind.Paused, 0.5)]
    [InlineData(4, 99999, ProgressKind.Error, 1)]
    public void ReadsWhatTheTaskbarGets(int flags, int value, ProgressKind kind, double part)
    {
        var progress = WindowProgress.From(flags, value);
        Assert.Equal(kind, progress.Kind);
        Assert.Equal(part, progress.Part, 3);
    }

    [Fact]
    public void ButtonOfSeveralWindowsShowsTheMostImportant()
    {
        WindowProgress running = new(ProgressKind.Running, 0.9), paused = new(ProgressKind.Paused, 0.1);
        Assert.Equal(paused, WindowProgress.Of([default, running, paused]));
        Assert.False(WindowProgress.Of([]).IsShown);
    }

    [Fact]
    public void ReadsTheStateOfAPlayer()
    {
        Assert.Null(PlayerState.From(0));
        Assert.Null(PlayerState.From(40 << 8)); // no video
        var state = PlayerState.From(10251)!;
        Assert.Equal(new PlayerState(true, false, true, 0.4), state);
        Assert.False(state.Can(MediaCommand.Previous));
        Assert.True(state.Can(MediaCommand.PlayPause) && state.Can(MediaCommand.Next));
        Assert.Equal(new WindowProgress(ProgressKind.Paused, 1), PlayerState.From(1 | 250 << 8)!.Progress);
    }
}
