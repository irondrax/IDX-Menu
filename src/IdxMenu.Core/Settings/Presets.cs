using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>
/// A ready-made look ("Vorlage"): menu style, material, colors and – for some – the IDX bar. Applying a preset
/// never touches pins, groups, hidden apps or behavior settings.
/// </summary>
public sealed class Preset
{
    public required string Id { get; init; }
    public required MenuStyle Style { get; init; }
    public required BackdropKind Backdrop { get; init; }
    /// <summary>True when the preset switches to the IDX bar.</summary>
    public bool UsesIdxBar { get; init; }
    public required Action<AppSettings> Configure { get; init; }

    public string NameKey => "Preset_" + Id;
    public string DescriptionKey => "Preset_" + Id + "_Desc";

    public void Apply(AppSettings settings)
    {
        settings.Style = Style;
        settings.Appearance.Backdrop = Backdrop;
        Configure(settings);
        if (UsesIdxBar) settings.Taskbar.Mode = TaskbarMode.IdxBar;
        SettingsStore.Sanitize(settings);
    }

    /// <summary>True when the settings currently look like this preset (style and material).</summary>
    public bool IsActive(AppSettings settings) =>
        settings.Style == Style && settings.Appearance.Backdrop == Backdrop
        && (!UsesIdxBar || settings.Taskbar.Mode == TaskbarMode.IdxBar);
}

public static class Presets
{
    public static readonly IReadOnlyList<Preset> All =
    [
        new()
        {
            Id = "Windows11", Style = MenuStyle.Windows11Current, Backdrop = BackdropKind.Acrylic,
            Configure = s =>
            {
                Look(s, tint: 0.55, corner: 8, border: false);
                Bar(s, BarLayoutKind.Islands, rounded: true, margin: 8);
            },
        },
        new()
        {
            Id = "GlassDock", Style = MenuStyle.Windows11Current, Backdrop = BackdropKind.Glass, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.18, corner: 8, border: false);
                Bar(s, BarLayoutKind.Dock, rounded: true, margin: 10);
                s.Taskbar.Enabled = false; // the bar uses the glass material of the menu
            },
        },
        new()
        {
            Id = "Islands", Style = MenuStyle.Modern, Backdrop = BackdropKind.Acrylic, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.45, corner: 8, border: false);
                Bar(s, BarLayoutKind.Islands, rounded: true, margin: 8);
            },
        },
        new()
        {
            Id = "Classic7", Style = MenuStyle.Windows7, Backdrop = BackdropKind.Glass,
            Configure = s => Look(s, tint: 0.30, corner: 4, border: true),
        },
        new()
        {
            Id = "Tiles10", Style = MenuStyle.Windows10, Backdrop = BackdropKind.Acrylic,
            Configure = s => Look(s, tint: 0.75, corner: 0, border: false),
        },
        new()
        {
            Id = "KdePlasma", Style = MenuStyle.Kickoff, Backdrop = BackdropKind.Blur, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.80, corner: 4, border: true);
                Bar(s, BarLayoutKind.Full, rounded: false, margin: 0);
                s.Taskbar.Bar.Alignment = BarAlignment.Start;
                s.Taskbar.Bar.ShowTitles = true;
            },
        },
        new()
        {
            Id = "Minimal", Style = MenuStyle.Modern, Backdrop = BackdropKind.Solid,
            Configure = s => Look(s, tint: 1, corner: 6, border: false),
        },
    ];

    public static Preset? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    private static void Look(AppSettings s, double tint, double corner, bool border)
    {
        s.Appearance.TintOpacity = tint;
        s.Appearance.CornerRadius = corner;
        s.Appearance.ShowBorder = border;
    }

    private static void Bar(AppSettings s, BarLayoutKind layout, bool rounded, int margin)
    {
        s.Taskbar.Bar.Layout = layout;
        s.Taskbar.Bar.Rounded = rounded;
        s.Taskbar.Bar.Margin = margin;
        s.Taskbar.Bar.Alignment = BarAlignment.Center;
        s.Taskbar.Bar.ShowTitles = false;
    }
}
