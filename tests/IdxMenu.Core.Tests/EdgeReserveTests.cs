using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class EdgeReserveTests
{
    private static readonly (int, int, int, int) Monitor = (0, 0, 1920, 1080);

    [Fact]
    public void MeasuresTheBandAtEachEdge()
    {
        Assert.Equal(48, EdgeReserve.Deficit(BarEdge.Right, Monitor, (0, 0, 1872, 1080)));
        Assert.Equal(48, EdgeReserve.Deficit(BarEdge.Bottom, Monitor, (0, 0, 1920, 1032)));
        Assert.Equal(30, EdgeReserve.Deficit(BarEdge.Top, Monitor, (0, 30, 1920, 1080)));
        Assert.Equal(0, EdgeReserve.Deficit(BarEdge.Left, Monitor, (0, 0, 1872, 1080)));
    }

    [Fact]
    public void SecondMonitorWithNegativeCoordinates() =>
        Assert.Equal(48, EdgeReserve.Deficit(BarEdge.Right, (-1920, 0, 0, 1080), (-1920, 0, -48, 1080)));

    [Theory]
    [InlineData(44, 48, 0, 0)]   // hidden Windows taskbar (48) is wider than the bar: nothing to add
    [InlineData(64, 48, 0, 16)]  // floating islands need a bit more
    [InlineData(64, 64, 16, 16)] // after reserving 16 the work area shows 64: still 16, no flapping
    [InlineData(44, 0, 0, 44)]   // nobody else at this edge
    [InlineData(44, 44, 44, 44)] // only our own band: keep it
    [InlineData(44, 92, 44, 0)]  // old stacked state (48 + 44): drop our band
    public void ReservesOnlyWhatIsMissing(int wanted, int deficit, int own, int expected) =>
        Assert.Equal(expected, EdgeReserve.Needed(wanted, deficit, own));
}
