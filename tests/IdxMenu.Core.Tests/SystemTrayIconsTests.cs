using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class SystemTrayIconsTests
{
    [Theory]
    [InlineData("7820ae73-23e3-4229-82c1-e41cb67d5b9c", true)]  // volume
    [InlineData("7820ae74-23e3-4229-82c1-e41cb67d5b9c", true)]  // network
    [InlineData("7820ae75-23e3-4229-82c1-e41cb67d5b9c", true)]  // battery
    [InlineData("7820ae76-23e3-4229-82c1-e41cb67d5b9c", false)] // Windows Security has no symbol of its own on the bar
    [InlineData("00000000-0000-0000-0000-000000000000", false)] // most apps
    public void OnlyVolumeNetworkAndBatteryAreStatusIcons(string id, bool expected) =>
        Assert.Equal(expected, SystemTrayIcons.IsStatusIcon(Guid.Parse(id)));

    [Theory]
    [InlineData(1, 0, null)]  // Lenovo Vantage: "hidden" without a mask does not count
    [InlineData(0, 0, null)]
    [InlineData(3, 2, null)]  // only the shared icon is meant
    [InlineData(1, 1, true)]
    [InlineData(3, 3, true)]  // hidden and shared
    [InlineData(2, 3, false)]
    [InlineData(0, 1, false)] // shown again
    public void HiddenOnlyCountsWithItsMask(int state, int mask, bool? expected) =>
        Assert.Equal(expected, SystemTrayIcons.HiddenState(state, mask));
}
