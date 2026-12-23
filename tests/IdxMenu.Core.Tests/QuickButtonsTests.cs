using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using Xunit;

namespace IdxMenu.Core.Tests;

public class QuickButtonsTests
{
    private static BarSettings Bar() => new()
    {
        QuickTop = [QuickButton.Lock, QuickButton.Power],
        QuickTiles = [QuickButton.Wifi, QuickButton.Bluetooth, QuickButton.NightLight],
    };

    [Fact]
    public void ButtonTakesThePlaceOfTheTarget()
    {
        var bar = Bar();
        QuickButtons.Place(bar, QuickButton.Wifi, top: false, QuickButton.NightLight);
        Assert.Equal([QuickButton.Bluetooth, QuickButton.NightLight, QuickButton.Wifi], bar.QuickTiles);
        QuickButtons.Place(bar, QuickButton.Wifi, top: false, QuickButton.Bluetooth);
        Assert.Equal([QuickButton.Wifi, QuickButton.Bluetooth, QuickButton.NightLight], bar.QuickTiles);
        QuickButtons.Place(bar, QuickButton.Wifi, top: false, QuickButton.Wifi);
        Assert.Equal(3, bar.QuickTiles.Count);
    }

    [Fact]
    public void ButtonMovesBetweenTheRows()
    {
        var bar = Bar();
        QuickButtons.Place(bar, QuickButton.Wifi, top: true, QuickButton.Power);
        Assert.Equal([QuickButton.Lock, QuickButton.Wifi, QuickButton.Power], bar.QuickTop);
        Assert.DoesNotContain(QuickButton.Wifi, bar.QuickTiles);
        QuickButtons.Place(bar, QuickButton.Lock, top: false, null);
        Assert.Equal(QuickButton.Lock, bar.QuickTiles[^1]);
    }

    [Fact]
    public void RemovedButtonCanBeAddedAgain()
    {
        var bar = Bar();
        QuickButtons.Remove(bar, QuickButton.Power);
        Assert.Contains(QuickButton.Power, QuickButtons.Unused(bar));
        QuickButtons.Place(bar, QuickButton.Power, top: false, null);
        Assert.DoesNotContain(QuickButton.Power, QuickButtons.Unused(bar));
        QuickButtons.Reset(bar);
        Assert.Equal(QuickButtons.DefaultTop(), bar.QuickTop);
        Assert.Equal(QuickButtons.DefaultTiles(), bar.QuickTiles);
    }

    [Fact]
    public void SanitizeKeepsEmptyRowsAndDropsDoubles()
    {
        var settings = new AppSettings();
        settings.Taskbar.Bar.QuickTop = [];
        settings.Taskbar.Bar.QuickTiles = [QuickButton.Wifi, QuickButton.Wifi, (QuickButton)999];
        SettingsStore.Sanitize(settings);
        Assert.Empty(settings.Taskbar.Bar.QuickTop);
        Assert.Equal([QuickButton.Wifi], settings.Taskbar.Bar.QuickTiles);

        settings.Taskbar.Bar.QuickTop = null!;
        settings.Taskbar.Bar.QuickTiles = null!;
        SettingsStore.Sanitize(settings);
        Assert.Contains(QuickButton.Power, settings.Taskbar.Bar.QuickTop);
        Assert.DoesNotContain(QuickButton.Wifi, settings.Taskbar.Bar.QuickTop);
        Assert.Contains(QuickButton.Wifi, settings.Taskbar.Bar.QuickTiles);
    }
}
