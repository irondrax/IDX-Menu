using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public sealed class UserPresetsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("idx-tests-").FullName;
    private readonly UserPresets _presets;

    public UserPresetsTests() => _presets = new UserPresets(Path.Combine(_dir, "presets"));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static AppSettings Custom()
    {
        var s = new AppSettings { Style = MenuStyle.Tiles, FirstRun = false, Pins = [PinEntry.ForApp("secret-app")], HiddenApps = ["hidden-app"] };
        s.General.ShowMostUsed = false;
        s.Taskbar.Mode = TaskbarMode.IdxBar;
        s.Taskbar.Bar.Edge = BarEdge.Right;
        s.Taskbar.Bar.SetForm(BarForm.Pills);
        s.Taskbar.Bar.Items = [BarItem.ForApp("bar-app", null)];
        s.Taskbar.Bar.QuickTiles = [QuickButton.Calculator];
        SettingsStore.Sanitize(s);
        return s;
    }

    private UserPreset Saved(AppSettings settings, string name = "Mine")
    {
        _presets.Save(name, settings, _dir, DateTime.Now);
        return _presets.Load().Single(p => p.Name == name);
    }

    [Fact]
    public void BringsBackTheSettingsAndLeavesTheAppsAlone()
    {
        var preset = Saved(Custom());
        var current = new AppSettings { Language = "de", Pins = [PinEntry.ForApp("other")] };
        current.General.StartWithWindows = false;
        current.Taskbar.Bar.Items = [BarItem.ForApp("other-bar", null)];
        SettingsStore.Sanitize(current);
        Assert.False(preset.IsActive(current));

        SettingsBackup.Apply(current, preset.For(current).Settings!);

        Assert.True(preset.IsActive(current));
        Assert.Equal(MenuStyle.Tiles, current.Style);
        Assert.False(current.General.ShowMostUsed);
        Assert.Equal((BarEdge.Right, BarForm.Pills), (current.Taskbar.Bar.Edge, current.Taskbar.Bar.Form()));
        Assert.Equal([QuickButton.Calculator], current.Taskbar.Bar.QuickTiles);
        Assert.Equal("other", Assert.Single(current.Pins).Target);
        Assert.Contains(current.Taskbar.Bar.Items, i => i.AppId == "other-bar");
        Assert.DoesNotContain(current.Taskbar.Bar.Items, i => i.AppId == "bar-app");
        Assert.Equal("de", current.Language);
        Assert.False(current.General.StartWithWindows);
    }

    [Fact]
    public void ChangingTheSettingsAfterwardsDoesNotChangeThePreset()
    {
        var current = Custom();
        var preset = Saved(current);
        SettingsBackup.Apply(current, preset.For(current).Settings!);
        current.Taskbar.Bar.Size = 60;
        Assert.False(preset.IsActive(current));
        Assert.NotEqual(60, preset.Settings.Taskbar.Bar.Size);
    }

    [Fact]
    public void OtherAppsDoNotMakeItInactive()
    {
        var current = Custom();
        var preset = Saved(current);
        current.Pins.Clear();
        current.HiddenApps.Add("another");
        current.General.LastUpdateCheck = DateTime.UtcNow; // not a setting, either
        current.Taskbar.Bar.Items.Add(BarItem.ForApp("new", null));
        Assert.True(preset.IsActive(current));
    }

    [Fact]
    public void TheFileNamesNoApps()
    {
        var text = File.ReadAllText(Saved(Custom()).Path);
        Assert.DoesNotContain("secret-app", text);
        Assert.DoesNotContain("hidden-app", text);
        Assert.DoesNotContain("bar-app", text);
    }

    [Fact]
    public void CanBeRenamedReplacedAndDeleted()
    {
        var settings = Custom();
        var preset = Saved(settings);
        UserPresets.Rename(preset, "Other");
        preset = Assert.Single(_presets.Load());
        Assert.Equal("Other", preset.Name);
        Assert.True(preset.IsActive(settings));

        settings.Style = MenuStyle.Kickoff;
        _presets.Save(preset.Name, settings, _dir, DateTime.Now, preset.Path);
        Assert.Equal(MenuStyle.Kickoff, Assert.Single(_presets.Load()).Settings.Style);

        UserPresets.Delete(preset);
        Assert.Empty(_presets.Load());
    }

    [Fact]
    public void DamagedFilesAreLeftOut()
    {
        Saved(Custom());
        File.WriteAllText(Path.Combine(_dir, "presets", "broken.json"), "{ not json");
        Assert.Single(_presets.Load());
    }
}
