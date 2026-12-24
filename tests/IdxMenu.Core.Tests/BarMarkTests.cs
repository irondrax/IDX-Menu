using IdxMenu.Core.Settings;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarMarkTests
{
    [Fact]
    public void EachStateHasItsOwnStyle()
    {
        var s = new BarSettings { ActiveMark = BarMarkStyle.Frame, OpenMark = BarMarkStyle.Dot, ClosedMark = BarMarkStyle.Area };
        Assert.Equal(BarMark.For(BarMarkStyle.Frame, 1), BarMark.For(s, 1, active: true));
        Assert.Equal(BarMark.For(BarMarkStyle.Dot, 1), BarMark.For(s, 1, active: false));
        Assert.Equal(BarMark.For(BarMarkStyle.Area, 0), BarMark.For(s, 0, active: false));
    }

    [Fact]
    public void StylesDifferAndHaveNames()
    {
        var styles = Enum.GetValues<BarMarkStyle>();
        Assert.Equal(styles.Length, styles.Select(m => BarMark.For(m, 1)).Distinct().Count());
        Assert.All(styles, m => Assert.True(Loc.Exists("BarMark_" + m)));
        Assert.Equal(default, BarMark.For(BarMarkStyle.None, 3));
    }

    /// <summary>Dot, short and long line are each at least twice as long as the one before; the dot is round.</summary>
    [Fact]
    public void LinesAreToldApartAtAGlance()
    {
        var (dot, line, wide) = (BarMark.For(BarMarkStyle.Dot, 1), BarMark.For(BarMarkStyle.ShortLine, 1), BarMark.For(BarMarkStyle.LongLine, 1));
        Assert.Equal(dot.Length, 2 * dot.Radius);
        Assert.True(line.Length >= 2 * dot.Length && wide.Length >= 2 * line.Length);
    }

    [Theory]
    [InlineData(BarMarkStyle.ShortLine, 1, false)]
    [InlineData(BarMarkStyle.ShortLine, 2, true)]
    [InlineData(BarMarkStyle.Frame, 2, false)]
    public void DotForSeveralWindowsFollowsALine(BarMarkStyle style, int windows, bool expected) =>
        Assert.Equal(expected, BarMark.For(style, windows).HasSecond);

    [Fact]
    public void UnknownStylesFallBack()
    {
        var s = new AppSettings();
        s.Taskbar.Bar.ActiveMark = s.Taskbar.Bar.OpenMark = s.Taskbar.Bar.ClosedMark = (BarMarkStyle)99;
        SettingsStore.Sanitize(s);
        Assert.Equal((BarMarkStyle.LineAndArea, BarMarkStyle.ShortLine, BarMarkStyle.None),
            (s.Taskbar.Bar.ActiveMark, s.Taskbar.Bar.OpenMark, s.Taskbar.Bar.ClosedMark));
    }
}
