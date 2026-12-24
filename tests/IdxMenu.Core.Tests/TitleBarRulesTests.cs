using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class TitleBarRulesTests
{
    private static readonly FramedWindow Maximized = new(true, false, false);

    [Fact]
    public void OnlyTheTopmostMaximizedWindowLosesItsTitleBar()
    {
        Assert.Equal(TitleBarStep.Take, TitleBarRules.StepFor(Maximized, taken: false, wanted: true, onTop: true));
        Assert.Equal(TitleBarStep.None, TitleBarRules.StepFor(Maximized, taken: false, wanted: true, onTop: false));
        Assert.Equal(TitleBarStep.None, TitleBarRules.StepFor(Maximized, taken: false, wanted: false, onTop: true));
        Assert.Equal(TitleBarStep.None, TitleBarRules.StepFor(new(false, false, false), taken: false, wanted: true, onTop: true));
        Assert.Equal(TitleBarStep.None, TitleBarRules.StepFor(new(true, false, CoversMonitor: true), taken: false, wanted: true, onTop: true));
    }

    [Fact]
    public void ItKeepsBeingTakenBehindAnotherWindow() =>
        Assert.Equal(TitleBarStep.None, TitleBarRules.StepFor(Maximized, taken: true, wanted: true, onTop: false));

    [Theory]
    [InlineData(false, false, false, true)] // restored
    [InlineData(true, true, false, true)] // minimized
    [InlineData(false, false, true, false)] // full screen: no title bar over the video
    public void ItComesBackWhenTheWindowIsNoLongerMaximized(bool maximized, bool minimized, bool covers, bool back) =>
        Assert.Equal(back ? TitleBarStep.GiveBack : TitleBarStep.None,
            TitleBarRules.StepFor(new(maximized, minimized, covers), taken: true, wanted: true, onTop: true));

    [Fact]
    public void SwitchingItOffGivesEverythingBack() =>
        Assert.Equal(TitleBarStep.GiveBack, TitleBarRules.StepFor(Maximized, taken: true, wanted: false, onTop: true));

    [Theory]
    [InlineData(true, 31, true)]
    [InlineData(true, 51, true)] // with a menu
    [InlineData(true, 8, false)] // draws its own
    [InlineData(true, 0, false)]
    [InlineData(false, 31, false)]
    public void OnlyTitleBarsOfWindowsAreTaken(bool style, int contentTop, bool drawn) =>
        Assert.Equal(drawn, TitleBarRules.IsDrawnByWindows(style, contentTop, 23));

    [Theory]
    [InlineData(500, 10, DropPlace.Maximize)]
    [InlineData(500, 30, DropPlace.Stay)]
    [InlineData(0, 500, DropPlace.LeftHalf)]
    [InlineData(1919, 500, DropPlace.RightHalf)]
    [InlineData(1900, 500, DropPlace.Stay)]
    public void LettingGoAtAnEdgeFillsTheScreen(int x, int y, DropPlace place) =>
        Assert.Equal(place, TitleBarRules.DropAt(new LayoutRect(0, 0, 1920, 1080), 30, x, y));

    [Fact]
    public void APulledWindowHangsBelowThePointerAtTheSamePart()
    {
        var max = new LayoutRect(-1928, 22, 1936, 1066);
        var to = TitleBarRules.PulledOff(max, 800, 600, -960, 40, 19);
        Assert.Equal(new LayoutRect(-1360, 21, 800, 600), to);
        var right = TitleBarRules.PulledOff(max, 800, 600, 8, 40, 19);
        Assert.Equal(8, right.Right);
    }
}
