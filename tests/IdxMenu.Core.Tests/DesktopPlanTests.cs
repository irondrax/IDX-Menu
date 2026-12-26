using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class DesktopPlanTests
{
    private static readonly IReadOnlySet<IntPtr> NoneStays = new HashSet<IntPtr>();

    [Fact]
    public void SecondClickBringsBackWhatTheFirstHid()
    {
        var first = DesktopPlan.For([1, 2, 3], [], NoneStays);
        Assert.Equal([1, 2, 3], first.Hide);
        Assert.Empty(first.Show);
        var second = DesktopPlan.For([], first.Hidden, NoneStays);
        Assert.Empty(second.Hide);
        Assert.Equal([1, 2, 3], second.Show);
        Assert.Empty(second.Hidden);
    }

    [Fact]
    public void WindowOpenedMeanwhileGoesTooAndAllComeBack()
    {
        var plan = DesktopPlan.For([9, 2], [1, 3], NoneStays); // 9 is new, 2 was opened again by the user
        Assert.Equal([9, 2], plan.Hide);
        Assert.Equal([9, 2, 1, 3], DesktopPlan.For([], plan.Hidden, NoneStays).Show);
    }

    [Fact]
    public void WindowThatStaysDoesNotKeepTheOthersAway() =>
        Assert.Equal([1, 3], DesktopPlan.For([2], [1, 3], new HashSet<IntPtr> { 2 }).Show);

    [Fact]
    public void NothingOpenAndNothingHiddenDoesNothing()
    {
        var plan = DesktopPlan.For([], [], NoneStays);
        Assert.Empty(plan.Hide);
        Assert.Empty(plan.Show);
    }
}
