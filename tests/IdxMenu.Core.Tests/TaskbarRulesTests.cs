using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar;
using Xunit;

namespace IdxMenu.Core.Tests;

public class TaskbarRulesTests
{
    private static TaskbarSettings Settings() => new() { Enabled = true };

    [Fact]
    public void Disabled_customization_keeps_windows_default()
    {
        var s = Settings();
        s.Enabled = false;
        Assert.True(TaskbarRules.LookFor(s, MonitorActivity.MaximizedWindow).IsDefault);
    }

    [Fact]
    public void Empty_desktop_uses_desktop_appearance()
    {
        var s = Settings();
        Assert.Equal(TaskbarCondition.Desktop, TaskbarRules.Resolve(s, MonitorActivity.None));
        Assert.Equal(TaskbarEffect.Clear, TaskbarRules.LookFor(s, MonitorActivity.None).Effect);
    }

    [Fact]
    public void Disabled_state_falls_through_to_lower_priority()
    {
        var s = Settings();
        s.VisibleWindow.Enabled = false;
        Assert.Equal(TaskbarCondition.Desktop, TaskbarRules.Resolve(s, MonitorActivity.VisibleWindow));
        s.VisibleWindow.Enabled = true;
        Assert.Equal(TaskbarCondition.VisibleWindow, TaskbarRules.Resolve(s, MonitorActivity.VisibleWindow));
    }

    [Theory]
    [InlineData(MonitorActivity.VisibleWindow | MonitorActivity.MaximizedWindow, TaskbarCondition.MaximizedWindow)]
    [InlineData(MonitorActivity.MaximizedWindow | MonitorActivity.StartMenuOpen, TaskbarCondition.StartMenuOpen)]
    [InlineData(MonitorActivity.StartMenuOpen | MonitorActivity.SearchOpen, TaskbarCondition.SearchOpen)]
    [InlineData(MonitorActivity.SearchOpen | MonitorActivity.TaskViewOpen | MonitorActivity.MaximizedWindow, TaskbarCondition.TaskViewOpen)]
    public void Higher_priority_state_wins(MonitorActivity activity, TaskbarCondition expected)
    {
        var s = Settings();
        s.VisibleWindow.Enabled = true;
        Assert.Equal(expected, TaskbarRules.Resolve(s, activity));
    }

    [Fact]
    public void Accent_color_is_abgr_with_opacity()
    {
        var look = TaskbarRules.ToLook(new TaskbarStateAppearance { Effect = TaskbarEffect.Clear, Color = "#112233", Opacity = 0.5 }, false);
        Assert.Equal(128, look.A);
        Assert.Equal(0x80332211u, look.AccentColor);
    }

    [Fact]
    public void Opaque_is_always_fully_opaque_and_acrylic_never_zero()
    {
        var opaque = TaskbarRules.ToLook(new TaskbarStateAppearance { Effect = TaskbarEffect.Opaque, Opacity = 0 }, false);
        Assert.Equal(255, opaque.A);
        var acrylic = TaskbarRules.ToLook(new TaskbarStateAppearance { Effect = TaskbarEffect.Acrylic, Opacity = 0 }, false);
        Assert.Equal(1, acrylic.A);
    }

    [Fact]
    public void Default_effect_keeps_border_option()
    {
        var s = Settings();
        s.HideBorderLine = true;
        s.Desktop.Effect = TaskbarEffect.Default;
        var look = TaskbarRules.LookFor(s, MonitorActivity.None);
        Assert.True(look.IsDefault);
        Assert.True(look.HideBorder);
    }

    [Fact]
    public void Combine_merges_all_monitors()
    {
        Assert.Equal(MonitorActivity.MaximizedWindow | MonitorActivity.StartMenuOpen,
            TaskbarRules.Combine([MonitorActivity.MaximizedWindow, MonitorActivity.None, MonitorActivity.StartMenuOpen]));
    }

    [Fact]
    public void Sanitize_repairs_taskbar_values()
    {
        var s = new AppSettings();
        s.Taskbar.MaximizedWindow = null!;
        s.Taskbar.Desktop.Opacity = 7;
        s.Taskbar.Desktop.Enabled = false;
        s.Taskbar.VisibleWindow.Color = "nope";
        s.Taskbar.SearchOpen.Color = "#80FF0000";
        s.Taskbar.RefreshIntervalMs = 5;
        SettingsStore.Sanitize(s);
        Assert.NotNull(s.Taskbar.MaximizedWindow);
        Assert.Equal(1, s.Taskbar.Desktop.Opacity);
        Assert.True(s.Taskbar.Desktop.Enabled);
        Assert.Equal("#000000", s.Taskbar.VisibleWindow.Color);
        Assert.Equal("#FF0000", s.Taskbar.SearchOpen.Color);
        Assert.Equal(100, s.Taskbar.RefreshIntervalMs);
    }

    [Fact]
    public void Taskbar_settings_survive_a_save_roundtrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "idx-tb-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(Path.Combine(dir, "settings.json"));
            var s = new AppSettings();
            s.Taskbar.Enabled = true;
            s.Taskbar.TaskViewOpen = new TaskbarStateAppearance { Enabled = false, Effect = TaskbarEffect.Blur, Color = "#336699", Opacity = 0.25 };
            store.Save(s);
            var loaded = store.Load();
            Assert.True(loaded.Taskbar.Enabled);
            Assert.False(loaded.Taskbar.TaskViewOpen.Enabled);
            Assert.Equal(TaskbarEffect.Blur, loaded.Taskbar.TaskViewOpen.Effect);
            Assert.Equal("#336699", loaded.Taskbar.TaskViewOpen.Color);
            Assert.Equal(0.25, loaded.Taskbar.TaskViewOpen.Opacity);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
