using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class MenuAppearanceTests
{
    private static AppSettings WithBar(BarFill fill)
    {
        var s = new AppSettings();
        s.Appearance.MatchBar = true;
        s.Taskbar.Mode = TaskbarMode.IdxBar;
        s.Taskbar.Bar.Fill = fill;
        s.Taskbar.Bar.Color = "#123456";
        s.Taskbar.Bar.Opacity = 0.3;
        return s;
    }

    [Theory]
    [InlineData(BarFill.Glass, BackdropKind.Blur, 0.3)]
    [InlineData(BarFill.Transparent, BackdropKind.Transparent, 0.3)]
    [InlineData(BarFill.Solid, BackdropKind.Solid, 1.0)]
    public void TakesTheLookOfTheBar(BarFill fill, BackdropKind backdrop, double alpha) =>
        Assert.Equal(new MenuLook(backdrop, "#123456", alpha), MenuAppearance.LookFor(WithBar(fill)));

    [Fact]
    public void KeepsItsOwnLookWithoutTheIdxBar()
    {
        var s = WithBar(BarFill.Glass);
        s.Taskbar.Mode = TaskbarMode.Windows;
        s.Appearance.Backdrop = BackdropKind.Mica;
        Assert.Equal(BackdropKind.Mica, MenuAppearance.LookFor(s).Backdrop);
    }

    [Fact]
    public void TheMenuOfEveryPresetLooksLikeItsBar()
    {
        foreach (var preset in Presets.All)
        {
            var s = WithBar(BarFill.Glass);
            s.Appearance.MatchBar = false;
            Assert.False(preset.IsActive(s));
            preset.Apply(s);
            Assert.True(preset.IsActive(s));
            var (look, bar) = (MenuAppearance.LookFor(s), s.Taskbar.Bar);
            Assert.Equal((bar.Fill == BarFill.Solid ? BackdropKind.Solid : BackdropKind.Blur, bar.Color, bar.Opacity), (look.Backdrop, look.TintColor, look.TintAlpha));
        }
    }

    [Fact]
    public void SizeAndGapAreKeptInRange()
    {
        var s = new AppSettings();
        s.Appearance.MenuWidth = 9;
        s.Appearance.MenuHeight = 0;
        s.Appearance.MenuGap = -5;
        SettingsStore.Sanitize(s);
        Assert.Equal((1.6, 0.6, 0), (s.Appearance.MenuWidth, s.Appearance.MenuHeight, s.Appearance.MenuGap));
    }
}
