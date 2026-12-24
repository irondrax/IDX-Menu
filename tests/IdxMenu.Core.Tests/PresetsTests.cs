using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class PresetsTests
{
    [Fact]
    public void IdsAreUniqueAndHaveTexts()
    {
        Assert.Equal(Presets.All.Count, Presets.All.Select(p => p.Id).Distinct().Count());
        foreach (var p in Presets.All)
        {
            Assert.True(Loc.Exists(p.NameKey), p.NameKey);
            Assert.True(Loc.Exists(p.DescriptionKey), p.DescriptionKey);
        }
    }

    [Fact]
    public void ApplyingKeepsPinsAndMarksThePresetActive()
    {
        var settings = new AppSettings();
        settings.Pins.Add(PinEntry.ForApp("notepad"));
        var preset = Presets.Find("GlassDock")!;

        preset.Apply(settings);

        Assert.True(preset.IsActive(settings));
        Assert.Equal(BackdropKind.Glass, settings.Appearance.Backdrop);
        Assert.Equal(TaskbarMode.IdxBar, settings.Taskbar.Mode);
        Assert.Equal(BarLayoutKind.Full, settings.Taskbar.Bar.Layout);
        Assert.Equal(BarFill.Glass, settings.Taskbar.Bar.Fill);
        Assert.Single(settings.Pins);
    }

    [Fact]
    public void ThePillPresetTurnsThePillsOnAndTheOthersOff()
    {
        var settings = new AppSettings();
        var pills = Presets.Find("Pills")!;
        pills.Apply(settings);
        Assert.True(settings.Taskbar.Bar.Floating && settings.Taskbar.Bar.Pills);
        settings.Taskbar.Bar.Pills = false; // another shape chosen
        Assert.False(pills.IsActive(settings));

        pills.Apply(settings);
        Presets.Find("KdePlasma")!.Apply(settings);
        Assert.False(settings.Taskbar.Bar.Pills);
    }

    [Theory]
    [InlineData("Pills", BarForm.Pills)]
    [InlineData("Dock", BarForm.Dock)]
    public void ShapesGoAwayWithAnotherPreset(string id, BarForm form)
    {
        var settings = new AppSettings();
        Presets.Find(id)!.Apply(settings);
        Assert.Equal(form, settings.Taskbar.Bar.Form());
        Presets.Find("GlassDock")!.Apply(settings);
        Assert.Equal(BarForm.Attached, settings.Taskbar.Bar.Form());
    }

    [Fact]
    public void OnlyDockFloatingAndPillsFloat()
    {
        foreach (var p in Presets.All)
        {
            var s = new AppSettings();
            s.Taskbar.Mode = TaskbarMode.IdxBar;
            s.Taskbar.Bar.SetForm(BarForm.Floating);
            p.Apply(s);
            Assert.Equal(p.Id is "Dock" or "Floating" or "Pills", s.Taskbar.Bar.Floating);
        }
    }

    [Fact]
    public void NothingOfTheLookBeforeIsLeft()
    {
        static string After(Preset preset, Action<AppSettings> before)
        {
            var s = new AppSettings();
            s.Taskbar.Mode = TaskbarMode.IdxBar;
            before(s);
            preset.Apply(s);
            s.Taskbar.Bar.Items.Clear(); // the Start button has another id each time
            return System.Text.Json.JsonSerializer.Serialize(s, JsonStore.Options);
        }
        foreach (var preset in Presets.All)
        {
            var expected = After(preset, _ => { });
            foreach (var other in Presets.All) Assert.Equal(expected, After(preset, other.Apply));
            Assert.Equal(expected, After(preset, s =>
            {
                s.Appearance.MatchBar = true;
                s.Appearance.TintColor = "#FF0000";
                s.Taskbar.Bar.ActiveMark = s.Taskbar.Bar.ClosedMark = BarMarkStyle.Frame;
                s.Taskbar.Bar.OpaqueWhenMaximized = false;
            }));
        }
    }

    [Fact]
    public void MinimalIsSolidAndClassicIsGlass()
    {
        var s = new AppSettings();
        s.Taskbar.Mode = TaskbarMode.IdxBar;
        Presets.Find("GlassDock")!.Apply(s);
        Presets.Find("Minimal")!.Apply(s);
        Assert.Equal((BarFill.Solid, 1.0), (s.Taskbar.Bar.Fill, s.Taskbar.Bar.Opacity));
        Presets.Find("Classic7")!.Apply(s);
        Assert.Equal(BarFill.Glass, s.Taskbar.Bar.Fill);
    }

    [Fact]
    public void EveryPresetProducesValidSettings()
    {
        foreach (var p in Presets.All)
        {
            var s = new AppSettings();
            p.Apply(s);
            Assert.InRange(s.Appearance.TintOpacity, 0, 1);
            Assert.True(p.IsActive(s), p.Id);
            Assert.Single(Presets.All, x => x.IsActive(s));
        }
    }
}
