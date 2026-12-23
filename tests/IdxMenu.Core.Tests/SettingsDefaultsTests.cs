using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using Xunit;

namespace IdxMenu.Core.Tests;

public class SettingsDefaultsTests
{
    [Fact]
    public void ResettingTheTaskbarKeepsPinnedApps()
    {
        var s = new AppSettings();
        s.Taskbar.Mode = TaskbarMode.IdxBar;
        s.Taskbar.Bar.Size = 70;
        s.Taskbar.Bar.Items.Add(BarItem.ForApp("app", null));
        s.Taskbar.Bar.ImportedWindowsPins = true;

        s.Taskbar.Bar.OwnCalendar = true;
        s.Taskbar.Bar.IconSize = 40;

        SettingsDefaults.Reset(s, SettingsPage.Taskbar);
        Assert.True(s.Taskbar.Bar.OwnCalendar); // on a page of its own
        Assert.Equal(40, s.Taskbar.Bar.IconSize);
        SettingsDefaults.Reset(s, SettingsPage.BarApps);
        Assert.Equal(new BarSettings().IconSize, s.Taskbar.Bar.IconSize);
        Assert.True(s.Taskbar.Bar.OwnCalendar);
        SettingsDefaults.Reset(s, SettingsPage.Calendar);
        Assert.False(s.Taskbar.Bar.OwnCalendar);

        Assert.Equal(TaskbarMode.Windows, s.Taskbar.Mode);
        Assert.Equal(new BarSettings().Size, s.Taskbar.Bar.Size);
        Assert.Single(s.Taskbar.Bar.Items);
        Assert.True(s.Taskbar.Bar.ImportedWindowsPins);
    }

    [Fact]
    public void ResettingTheStartMenuKeepsPinsAndLeavesOtherPagesAlone()
    {
        var s = new AppSettings { Style = MenuStyle.Kickoff };
        s.Layout.PinnedColumns = 9;
        s.Pins.Add(PinEntry.ForApp("app"));
        s.Appearance.CornerRadius = 20;
        s.General.ShowRecentFiles = false;
        s.General.ReplaceWinKey = false;

        SettingsDefaults.Reset(s, SettingsPage.StartMenu);

        Assert.Equal(new AppSettings().Style, s.Style);
        Assert.Equal(new LayoutSettings().PinnedColumns, s.Layout.PinnedColumns);
        Assert.True(s.General.ShowRecentFiles);
        Assert.Single(s.Pins);
        Assert.Equal(20, s.Appearance.CornerRadius);
        Assert.False(s.General.ReplaceWinKey);
    }

    [Fact]
    public void ResettingAppearanceAndGeneral()
    {
        var s = new AppSettings { Language = "de" };
        s.Appearance.Backdrop = BackdropKind.Glass;
        s.General.ReplaceWinKey = false;

        SettingsDefaults.Reset(s, SettingsPage.Appearance);
        Assert.Equal(new AppearanceSettings().Backdrop, s.Appearance.Backdrop);
        Assert.Equal("de", s.Language);

        SettingsDefaults.Reset(s, SettingsPage.General);
        Assert.Equal("auto", s.Language);
        Assert.True(s.General.ReplaceWinKey);
    }

    [Fact]
    public void OverviewAndAboutHaveNoReset()
    {
        Assert.False(SettingsDefaults.CanReset(SettingsPage.Overview));
        Assert.False(SettingsDefaults.CanReset(SettingsPage.About));
        Assert.True(SettingsDefaults.CanReset(SettingsPage.Taskbar));
    }
}
