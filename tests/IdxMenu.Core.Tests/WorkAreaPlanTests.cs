using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class WorkAreaPlanTests
{
    [Fact]
    public void ADockAndASlimBarAtTheTopBothKeepTheirPlace() =>
        Assert.Equal(new EdgeInsets(0, 30, 42, 0),
            WorkAreaPlan.Compute(new(0, 0, 48, 0), (BarEdge.Right, 48), default(EdgeInsets).With(BarEdge.Top, 30).With(BarEdge.Right, 42)));

    private static readonly EdgeInsets TaskbarRight = new(0, 0, 48, 0);

    [Theory]
    [InlineData(BarEdge.Right, 0, 0, 42, 0)]  // same edge, thinner than the Windows taskbar: no gap
    [InlineData(BarEdge.Left, 42, 0, 0, 0)]   // another edge: the band of the hidden taskbar is free
    [InlineData(BarEdge.Top, 0, 42, 0, 0)]
    [InlineData(BarEdge.Bottom, 0, 0, 0, 42)]
    public void OnlyTheBarKeepsSpace(BarEdge edge, int left, int top, int right, int bottom) =>
        Assert.Equal(new EdgeInsets(left, top, right, bottom), WorkAreaPlan.Compute(TaskbarRight, (BarEdge.Right, 48), edge, 42));

    [Fact]
    public void ABarWithoutReservedSpaceFreesTheWholeMonitor() =>
        Assert.Equal(default, WorkAreaPlan.Compute(TaskbarRight, (BarEdge.Right, 48), BarEdge.Bottom, 0));

    [Fact]
    public void OtherAppBarsKeepTheirPlace()
    {
        Assert.Equal(new EdgeInsets(0, 30, 42, 0), WorkAreaPlan.Compute(new(0, 30, 48, 0), (BarEdge.Right, 48), BarEdge.Right, 42));
        Assert.Equal(new EdgeInsets(0, 0, 78, 42), WorkAreaPlan.Compute(new(0, 0, 78, 0), (BarEdge.Right, 48), BarEdge.Bottom, 42));
        Assert.Equal(new EdgeInsets(0, 0, 0, 60), WorkAreaPlan.Compute(new(0, 0, 0, 60), null, BarEdge.Bottom, 42));
    }

    [Fact]
    public void RecognizesAWorkAreaLeftBehind()
    {
        Assert.True(WorkAreaPlan.OnlyTaskbar(TaskbarRight, (BarEdge.Right, 48)));
        Assert.True(WorkAreaPlan.OnlyTaskbar(default, (BarEdge.Right, 48))); // auto-hide
        Assert.False(WorkAreaPlan.OnlyTaskbar(new(0, 0, 42, 0), (BarEdge.Right, 48)));
        Assert.False(WorkAreaPlan.OnlyTaskbar(new(0, 0, 0, 42), (BarEdge.Right, 48)));
    }
}
