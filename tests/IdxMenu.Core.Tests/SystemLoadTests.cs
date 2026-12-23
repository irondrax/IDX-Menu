using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class SystemLoadTests
{
    [Fact]
    public void CpuIsTheTimeThatWasNotIdle()
    {
        var before = new CpuTimes(1000, 1500, 500);
        Assert.Equal(25, SystemLoad.CpuPercent(before, new CpuTimes(1750, 2300, 700))); // 1000 passed, 750 idle
        Assert.Equal(0, SystemLoad.CpuPercent(before, before)); // asked twice at once
        Assert.Equal(100, SystemLoad.CpuPercent(before, new CpuTimes(1000, 1600, 900)));
    }

    [Theory]
    [InlineData(79.9, LoadLevel.Normal)]
    [InlineData(80, LoadLevel.High)]
    [InlineData(92, LoadLevel.Critical)]
    public void LevelFollowsTheLoad(double percent, LoadLevel level) => Assert.Equal(level, SystemLoad.LevelOf(percent));

    [Fact]
    public void ProcessesOfAProgramCountTogether()
    {
        ProcessSample[] before = [new(1, 1, "a", 100, 5), new(2, 1, "A", 0, 50), new(3, 1, "b", 1000, 10), new(4, 1, "gone", 0, 1)];
        ProcessSample[] after = [new(1, 1, "a", 200, 5), new(2, 1, "A", 100, 50), new(3, 1, "b", 1100, 10), new(4, 2, "new", 20, 99)];
        var busy = SystemLoad.Busiest(before, after, TimeSpan.FromTicks(500), 2, 3);
        Assert.Equal(["a", "b", "new"], busy.Select(p => p.Name));
        Assert.Equal([20, 10, 2], busy.Select(p => p.Percent));
        Assert.Equal(["new", "a"], SystemLoad.Largest(after, 2).Select(p => p.Name));
        Assert.Equal((2, 55L), (busy[0].Id, busy[0].Memory));
    }
}
