using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarScreensTests
{
    private static readonly string[] Three = ["laptop", "left", "small"];

    [Fact]
    public void EveryMonitorHasABarUntilItIsSwitchedOff()
    {
        var bar = new BarSettings();
        Assert.Equal(Three, BarScreens.Shown(bar, Three));
        Assert.True(BarScreens.Set(bar, Three, "small", show: false));
        Assert.False(BarScreens.Set(bar, Three, "small", show: false));
        Assert.Equal(["laptop", "left"], BarScreens.Shown(bar, Three));
        Assert.True(BarScreens.Set(bar, Three, "small", show: true));
        Assert.Empty(bar.HiddenMonitors);
    }

    [Fact]
    public void TheLastBarStays()
    {
        var bar = new BarSettings();
        BarScreens.Set(bar, Three, "laptop", show: false);
        BarScreens.Set(bar, Three, "left", show: false);
        Assert.False(BarScreens.Set(bar, Three, "small", show: false));
        Assert.Equal(["small"], BarScreens.Shown(bar, Three));
    }

    [Fact]
    public void WithoutTheOthersASwitchedOffMonitorGetsTheBarBack()
    {
        var bar = new BarSettings { HiddenMonitors = ["laptop"] };
        Assert.Equal(["laptop"], BarScreens.Shown(bar, ["laptop"]));
        Assert.Equal(["left"], BarScreens.Shown(bar, ["laptop", "left"])); // and gives it away again
    }

    [Fact]
    public void MonitorsThatAreNotConnectedKeepTheirChoice()
    {
        var bar = new BarSettings { HiddenMonitors = ["office"] };
        BarScreens.Set(bar, Three, "left", show: false);
        Assert.Equal(["office", "left"], bar.HiddenMonitors);
    }

    /// <summary>Settings from before the choice per monitor.</summary>
    [Fact]
    public void OnlyThePrimaryMonitorStaysSoUntilAnotherIsChosen()
    {
        var bar = new BarSettings { AllMonitors = false };
        Assert.Equal(["laptop"], BarScreens.Shown(bar, Three));
        Assert.True(BarScreens.Set(bar, Three, "left", show: true));
        Assert.Equal(["laptop", "left"], BarScreens.Shown(bar, Three));
    }

    [Fact]
    public void OwnPresetsLeaveTheMonitorsAlone()
    {
        var directory = Directory.CreateTempSubdirectory("idx-screens").FullName;
        try
        {
            var presets = new UserPresets(directory);
            var saved = new AppSettings();
            saved.Taskbar.Bar.HiddenMonitors = ["left"];
            presets.Save("Mine", saved, directory, DateTime.Now);
            var current = new AppSettings();
            current.Taskbar.Bar.HiddenMonitors = ["small"];
            var preset = Assert.Single(presets.Load());
            Assert.True(preset.IsActive(current));
            Assert.Equal(["small"], preset.For(current).Settings!.Taskbar.Bar.HiddenMonitors);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void UnusableEntriesAreDropped()
    {
        var bar = new BarSettings { HiddenMonitors = ["a", "", "a", null!] };
        BarScreens.Clean(bar);
        Assert.Equal(["a"], bar.HiddenMonitors);
        bar.HiddenMonitors = null!;
        BarScreens.Clean(bar);
        Assert.Empty(bar.HiddenMonitors);
    }
}
