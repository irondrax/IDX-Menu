using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Taskbar;

/// <summary>Desktop states that can change the taskbar appearance, lowest priority first.</summary>
public enum TaskbarCondition { Desktop, VisibleWindow, MaximizedWindow, StartMenuOpen, SearchOpen, TaskViewOpen }

/// <summary>What is currently going on on one monitor.</summary>
[Flags]
public enum MonitorActivity
{
    None = 0,
    VisibleWindow = 1,
    MaximizedWindow = 2,
    StartMenuOpen = 4,
    SearchOpen = 8,
    TaskViewOpen = 16,
}

/// <summary>Resolved appearance of one taskbar.</summary>
public readonly record struct TaskbarLook(TaskbarEffect Effect, byte A, byte R, byte G, byte B, bool HideBorder)
{
    public static readonly TaskbarLook Default = new(TaskbarEffect.Default, 0, 0, 0, 0, false);

    public bool IsDefault => Effect == TaskbarEffect.Default;

    /// <summary>Color in the 0xAABBGGRR layout used by ACCENT_POLICY.GradientColor.</summary>
    public uint AccentColor => (uint)A << 24 | (uint)B << 16 | (uint)G << 8 | R;
}

/// <summary>Pure rules deciding which appearance a taskbar gets – kept free of Win32 so it can be tested.</summary>
public static class TaskbarRules
{
    /// <summary>Highest priority first: an open task view wins over everything else.</summary>
    private static readonly (TaskbarCondition Condition, MonitorActivity Flag)[] Priority =
    [
        (TaskbarCondition.TaskViewOpen, MonitorActivity.TaskViewOpen),
        (TaskbarCondition.SearchOpen, MonitorActivity.SearchOpen),
        (TaskbarCondition.StartMenuOpen, MonitorActivity.StartMenuOpen),
        (TaskbarCondition.MaximizedWindow, MonitorActivity.MaximizedWindow),
        (TaskbarCondition.VisibleWindow, MonitorActivity.VisibleWindow),
    ];

    /// <summary>The condition whose appearance applies for the given activity.</summary>
    public static TaskbarCondition Resolve(TaskbarSettings settings, MonitorActivity activity)
    {
        foreach (var (condition, flag) in Priority)
        {
            if ((activity & flag) != 0 && settings.Get(condition).Enabled)
                return condition;
        }
        return TaskbarCondition.Desktop;
    }

    public static TaskbarLook LookFor(TaskbarSettings settings, MonitorActivity activity)
    {
        if (!settings.Enabled) return TaskbarLook.Default;
        return ToLook(settings.Get(Resolve(settings, activity)), settings.HideBorderLine);
    }

    public static TaskbarLook ToLook(TaskbarStateAppearance appearance, bool hideBorder)
    {
        if (appearance.Effect == TaskbarEffect.Default) return TaskbarLook.Default with { HideBorder = hideBorder };
        ColorUtil.TryParse(appearance.Color, out var c);
        var alpha = appearance.Effect switch
        {
            TaskbarEffect.Opaque => 255,
            // Acrylic with a fully transparent tint renders glitchy on some builds; 1/255 is invisible.
            TaskbarEffect.Acrylic => Math.Max(1, (int)Math.Round(appearance.Opacity * 255)),
            _ => (int)Math.Round(Math.Clamp(appearance.Opacity, 0, 1) * 255),
        };
        return new TaskbarLook(appearance.Effect, (byte)alpha, c.R, c.G, c.B, hideBorder);
    }

    /// <summary>Combines the activity of all monitors (used when per-monitor evaluation is off).</summary>
    public static MonitorActivity Combine(IEnumerable<MonitorActivity> activities) =>
        activities.Aggregate(MonitorActivity.None, (all, a) => all | a);
}
