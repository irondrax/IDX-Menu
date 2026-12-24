using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>
/// A ready-made look ("Vorlage"): menu style, material, colors and – for some – the IDX bar. Applying a preset
/// never touches pins, groups, hidden apps or behavior settings (except how the classic menu lists all programs).
/// </summary>
public sealed class Preset
{
    public required string Id { get; init; }
    public required MenuStyle Style { get; init; }
    public required BackdropKind Backdrop { get; init; }
    /// <summary>True when the preset switches to the IDX bar.</summary>
    public bool UsesIdxBar { get; init; }
    /// <summary>The shape of its bar; at the screen edge unless the preset is about another one.</summary>
    public BarForm Form { get; init; } = BarForm.Attached;
    public required Action<AppSettings> Configure { get; init; }

    public string NameKey => "Preset_" + Id;
    public string DescriptionKey => "Preset_" + Id + "_Desc";

    public void Apply(AppSettings settings)
    {
        settings.Style = Style;
        settings.Appearance.Backdrop = Backdrop;
        settings.Appearance.MatchBar = false; // the preset brings its own menu look
        Configure(settings);
        settings.Taskbar.Bar.SetForm(Form);
        if (UsesIdxBar) settings.Taskbar.Mode = TaskbarMode.IdxBar;
        SettingsStore.Sanitize(settings);
    }

    /// <summary>True when the settings currently look like this preset (style and material).</summary>
    public bool IsActive(AppSettings settings) =>
        settings.Style == Style && settings.Appearance.Backdrop == Backdrop && !MenuAppearance.FollowsBar(settings)
        && (!UsesIdxBar || settings.Taskbar.Mode == TaskbarMode.IdxBar)
        && (settings.Taskbar.Mode != TaskbarMode.IdxBar || settings.Taskbar.Bar.Form() == Form);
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
                Bar(s, BarFill.Glass, "#202020", 0.6);
            },
        },
        new()
        {
            Id = "GlassDock", Style = MenuStyle.Windows11Current, Backdrop = BackdropKind.Glass, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.18, corner: 8, border: false);
                Bar(s, BarFill.Glass, "#202020", 0.25);
            },
        },
        new()
        {
            Id = "Floating", Style = MenuStyle.Modern, Backdrop = BackdropKind.Glass, UsesIdxBar = true, Form = BarForm.Floating,
            Configure = s =>
            {
                Look(s, tint: 0.25, corner: 8, border: false);
                Bar(s, BarFill.Glass, "#1C1C1C", 0.25);
            },
        },
        new()
        {
            Id = "Pills", Style = MenuStyle.Tiles, Backdrop = BackdropKind.Glass, UsesIdxBar = true, Form = BarForm.Pills,
            Configure = s =>
            {
                Look(s, tint: 0.30, corner: 8, border: false);
                Bar(s, BarFill.Glass, "#1C1C1C", 0.25);
                s.Taskbar.Bar.PillRoundness = 100;
            },
        },
        new()
        {
            Id = "Dock", Style = MenuStyle.Tiles, Backdrop = BackdropKind.Acrylic, UsesIdxBar = true, Form = BarForm.Dock,
            Configure = s =>
            {
                Look(s, tint: 0.45, corner: 8, border: false);
                Bar(s, BarFill.Glass, "#1C1C1C", 0.35);
                s.Taskbar.Bar.PillRoundness = 60;
            },
        },
        new()
        {
            Id = "Islands", Style = MenuStyle.Modern, Backdrop = BackdropKind.Acrylic, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.45, corner: 8, border: false);
                Bar(s, BarFill.Solid, "#1C1C1C", 1);
            },
        },
        new()
        {
            Id = "Classic7", Style = MenuStyle.Windows7, Backdrop = BackdropKind.Glass,
            Configure = s =>
            {
                Look(s, tint: 0.30, corner: 4, border: true);
                s.Layout.AllAppsView = AllAppsView.Folders;
            },
        },
        new()
        {
            Id = "KdePlasma", Style = MenuStyle.Kickoff, Backdrop = BackdropKind.Blur, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.80, corner: 4, border: true);
                Bar(s, BarFill.Glass, "#2A2E32", 0.85);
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

    private static void Bar(AppSettings s, BarFill fill, string color, double opacity)
    {
        s.Taskbar.Bar.Fill = fill;
        s.Taskbar.Bar.Color = color;
        s.Taskbar.Bar.Opacity = opacity;
        s.Taskbar.Bar.Alignment = BarAlignment.Center;
        s.Taskbar.Bar.ShowTitles = false;
    }
}
