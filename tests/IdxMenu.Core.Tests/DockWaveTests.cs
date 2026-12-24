using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class DockWaveTests
{
    private static readonly DockWave Wave = new(200, 120, 0.6);

    [Fact]
    public void SymbolsGrowTowardsThePointer()
    {
        Assert.Equal(1.6, Wave.Scale(200), 9);
        Assert.Equal(Wave.Scale(160), Wave.Scale(240), 9);
        Assert.InRange(Wave.Scale(248), 1.2, 1.5);
        Assert.Equal(1, Wave.Scale(320), 9);
        Assert.Equal(1, Wave.Scale(500));
    }

    [Fact]
    public void ThePointerStaysOnItsSymbol() => Assert.Equal(200, Wave.Map(200));

    [Fact]
    public void EveryPlaceGetsTheRoomItsSizeNeeds()
    {
        for (var at = 0.0; at < 400; at += 5)
        {
            var room = (Wave.Map(at + 0.01) - Wave.Map(at)) / 0.01;
            Assert.Equal(Wave.Scale(at + 0.005), room, 3);
        }
        Assert.Equal(400 + 36, Wave.Map(400), 9);
        Assert.Equal(-36, Wave.Map(0), 9);
    }

    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 144.0)]
    public void TheWaveFollowsGentlyAndNeverSwingsBeyond(double step)
    {
        var (value, speed, first) = (0.0, 0.0, 0.0);
        for (var t = 0.0; t < 0.4; t += step)
        {
            var before = value;
            (value, speed) = DockWave.Follow(value, speed, 100, 0.04, step);
            Assert.InRange(value, before, 100);
            if (t == 0) first = value;
        }
        Assert.InRange(first, 0.1, 25); // no jump at the beginning
        Assert.InRange(value, 99.9, 100);
    }

    [Fact]
    public void HowOftenItIsDrawnDoesNotMatter()
    {
        var once = DockWave.Follow(0, 0, 100, 0.04, 0.02);
        var half = DockWave.Follow(0, 0, 100, 0.04, 0.01);
        half = DockWave.Follow(half.Value, half.Speed, 100, 0.04, 0.01);
        Assert.Equal(once.Value, half.Value, 9);
        Assert.Equal(once.Speed, half.Speed, 6);
    }

    [Fact]
    public void AtRestNothingMoves()
    {
        var rest = new DockWave(200, 120, 0);
        Assert.Equal(77, rest.Map(77));
        Assert.Equal(1, rest.Scale(200));
    }

    [Theory]
    [InlineData(1000, 0.6)]
    [InlineData(36, 0.3)]
    [InlineData(0, 0)]
    public void AFullDockGrowsLess(double room, double growth) => Assert.Equal(growth, DockWave.GrowthFor(room, 120), 9);

    [Fact]
    public void AJumpIsFinishedWhenTheAppIsThere()
    {
        Assert.Equal(1, DockWave.Jump(0.3, null), 9);
        Assert.Equal(0, DockWave.Jump(0.6, null), 9);
        Assert.False(DockWave.HasLanded(1.1, 0.7));
        Assert.True(DockWave.Jump(1.1, 0.7) > 0);
        Assert.True(DockWave.HasLanded(1.2, 0.7));
        Assert.True(DockWave.HasLanded(DockWave.LongestJump, null));
    }
}
