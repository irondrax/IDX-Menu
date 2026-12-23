using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarContentLayoutTests
{
    [Theory]
    [InlineData(BarAlignment.Center, 400)] // middle of the whole bar
    [InlineData(BarAlignment.Start, 50)]   // right after the start button
    public void AppsFollowTheAlignment(BarAlignment alignment, double offset)
    {
        var p = BarContentLayout.Compute(1000, 50, 200, 150, alignment);
        Assert.Equal(new BarContentPlacement(offset, 200, 850), p);
    }

    [Fact]
    public void CenteredAppsMoveAsideForTheTray()
    {
        var p = BarContentLayout.Compute(1000, 50, 600, 300, BarAlignment.Center);
        Assert.Equal(new BarContentPlacement(100, 600, 700), p);
    }

    [Theory]
    [InlineData(BarAlignment.Center)]
    [InlineData(BarAlignment.Start)]
    public void TooManyAppsGetOnlyTheFreeSpace(BarAlignment alignment)
    {
        var p = BarContentLayout.Compute(1000, 50, 2000, 300, alignment);
        Assert.Equal(new BarContentPlacement(50, 650, 700), p);
    }

    [Fact]
    public void NoSpaceLeftIsNotAnError()
    {
        var p = BarContentLayout.Compute(100, 80, 200, 60, BarAlignment.Center);
        Assert.Equal(0, p.AppsLength);
        Assert.Equal(80, p.AppsOffset);
    }
}
