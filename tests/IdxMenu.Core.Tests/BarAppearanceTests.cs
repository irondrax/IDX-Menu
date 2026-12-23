using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarAppearanceTests
{
    [Fact]
    public void GlassIsTintedAcrylic()
    {
        var s = new BarSettings { Fill = BarFill.Glass, Color = "#102030", Opacity = 0.5 };
        var look = BarAppearance.LookFor(s, maximized: false);
        Assert.Equal(TaskbarEffect.Acrylic, look.Effect);
        Assert.Equal(128, look.A);
        Assert.Equal((0x10, 0x20, 0x30), (look.R, look.G, look.B));
    }

    [Fact]
    public void TheWindowEffectNeverCarriesTheColor()
    {
        TaskbarLook Underlay(BarFill fill) =>
            BarAppearance.Underlay(BarAppearance.LookFor(new BarSettings { Fill = fill, Color = "#3478F6" }, false));

        Assert.True(Underlay(BarFill.Solid).IsDefault);
        Assert.Equal(new TaskbarLook(TaskbarEffect.Acrylic, 1, 0, 0, 0, false), Underlay(BarFill.Glass));
        Assert.Equal(new TaskbarLook(TaskbarEffect.Clear, 0, 0, 0, 0, false), Underlay(BarFill.Transparent));
    }

    [Fact]
    public void SolidIsAlwaysOpaque()
    {
        var look = BarAppearance.LookFor(new BarSettings { Fill = BarFill.Solid, Opacity = 0.2 }, false);
        Assert.Equal(TaskbarEffect.Opaque, look.Effect);
        Assert.Equal(255, look.A);
    }

    [Fact]
    public void TransparentUsesTheOpacity()
    {
        var look = BarAppearance.LookFor(new BarSettings { Fill = BarFill.Transparent, Opacity = 0 }, false);
        Assert.Equal(TaskbarEffect.Clear, look.Effect);
        Assert.Equal(0, look.A);
    }

    [Theory]
    [InlineData(true, TaskbarEffect.Opaque)]
    [InlineData(false, TaskbarEffect.Clear)]
    public void MaximizedWindowMakesTheBarSolidWhenWanted(bool wanted, TaskbarEffect expected)
    {
        var s = new BarSettings { Fill = BarFill.Transparent, OpaqueWhenMaximized = wanted };
        Assert.Equal(expected, BarAppearance.LookFor(s, maximized: true).Effect);
        Assert.Equal(TaskbarEffect.Clear, BarAppearance.LookFor(s, maximized: false).Effect);
    }

    [Theory]
    [InlineData("#202020", true)]
    [InlineData("#F3F3F3", false)]
    [InlineData("not a color", true)]
    public void TextColorFollowsTheBarColor(string color, bool dark) =>
        Assert.Equal(dark, BarAppearance.IsDarkSurface(new BarSettings { Color = color }));

    [Fact]
    public void SanitizeMovesOldLayoutsToTheFullBar()
    {
        var settings = new AppSettings();
        settings.Taskbar.Bar.Layout = BarLayoutKind.Islands;
        settings.Taskbar.Bar.Margin = 8;
        settings.Taskbar.Bar.Color = "nope";
        settings.Taskbar.Bar.Opacity = 3;
        SettingsStore.Sanitize(settings);
        Assert.Equal(BarLayoutKind.Full, settings.Taskbar.Bar.Layout);
        Assert.Equal(0, settings.Taskbar.Bar.Margin);
        Assert.Equal("#202020", settings.Taskbar.Bar.Color);
        Assert.Equal(1, settings.Taskbar.Bar.Opacity);
    }
}
