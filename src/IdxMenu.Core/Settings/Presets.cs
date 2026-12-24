using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>
/// A ready-made look ("Vorlage"): menu style, material, colors and the look of the bar. It sets all of them, so nothing
/// of the look before shines through. What is personal stays: pins, groups, sizes, the edge of the bar, its symbols and
/// buttons, and whether the bar of Windows is used at all (unless the preset needs the own one).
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
        Presets.Reset(settings);
        settings.Style = Style;
        settings.Appearance.Backdrop = Backdrop;
        Configure(settings);
        settings.Taskbar.Bar.SetForm(Form);
        if (UsesIdxBar) settings.Taskbar.Mode = TaskbarMode.IdxBar;
        SettingsStore.Sanitize(settings);
    }

    /// <summary>True when the settings currently look like this preset (style, material and the bar's shape and fill).</summary>
    public bool IsActive(AppSettings settings) =>
        settings.Style == Style && settings.Appearance.Backdrop == Backdrop && settings.Appearance.MatchBar
        && (!UsesIdxBar || settings.Taskbar.Mode == TaskbarMode.IdxBar)
        && (settings.Taskbar.Mode != TaskbarMode.IdxBar
            || settings.Taskbar.Bar.Form() == Form && settings.Taskbar.Bar.Fill == Fill);

    private BarFill? _fill;
    private BarFill Fill
    {
        get
        {
            if (_fill is { } known) return known;
            var sample = new AppSettings();
            Configure(sample);
            return (_fill = sample.Taskbar.Bar.Fill).Value;
        }
    }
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
                Marks(s, BarMarkStyle.LineAndArea, BarMarkStyle.Dot);
                s.Layout.AllAppsView = AllAppsView.Grid;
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
                Marks(s, BarMarkStyle.Area, BarMarkStyle.Dot);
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
                Marks(s, BarMarkStyle.Dot, BarMarkStyle.Dot);
            },
        },
        new()
        {
            Id = "Islands", Style = MenuStyle.Modern, Backdrop = BackdropKind.Acrylic, UsesIdxBar = true,
            Configure = s =>
            {
                Look(s, tint: 0.45, corner: 8, border: false);
                Bar(s, BarFill.Solid, "#1C1C1C", 1);
                Marks(s, BarMarkStyle.LineAndArea, BarMarkStyle.ShortLine);
                s.Layout.AllAppsView = AllAppsView.Grid;
            },
        },
        new()
        {
            Id = "Classic7", Style = MenuStyle.Windows7, Backdrop = BackdropKind.Glass,
            Configure = s =>
            {
                Look(s, tint: 0.30, corner: 4, border: true);
                Bar(s, BarFill.Glass, "#202020", 0.35);
                s.Taskbar.Bar.Alignment = BarAlignment.Start;
                s.Layout.AllAppsView = AllAppsView.Folders;
                Marks(s, BarMarkStyle.Frame, BarMarkStyle.Frame);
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
                Marks(s, BarMarkStyle.LineAndArea, BarMarkStyle.LongLine);
                s.Layout.AllAppsView = AllAppsView.List;
            },
        },
        new()
        {
            Id = "Minimal", Style = MenuStyle.Modern, Backdrop = BackdropKind.Solid,
            Configure = s =>
            {
                Look(s, tint: 1, corner: 6, border: false);
                Bar(s, BarFill.Solid, "#202020", 1);
                Marks(s, BarMarkStyle.ShortLine, BarMarkStyle.Dot);
                s.Layout.AllAppsView = AllAppsView.List;
            },
        },
    ];

    public static Preset? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    /// <summary>Everything a preset may set, as in a new installation.</summary>
    internal static void Reset(AppSettings s)
    {
        var fresh = new AppSettings();
        var (look, bar, freshBar) = (s.Appearance, s.Taskbar.Bar, fresh.Taskbar.Bar);
        look.MatchBar = true; // menu and bar are of one piece; with the bar of Windows the menu has the look below
        look.TintColor = null;
        s.Layout.AllAppsView = fresh.Layout.AllAppsView;
        bar.PillRoundness = freshBar.PillRoundness;
        bar.OpaqueWhenMaximized = freshBar.OpaqueWhenMaximized;
        Marks(s, freshBar.ActiveMark, freshBar.OpenMark);
    }

    private static void Marks(AppSettings s, BarMarkStyle active, BarMarkStyle open)
    {
        s.Taskbar.Bar.ActiveMark = active;
        s.Taskbar.Bar.OpenMark = open;
        s.Taskbar.Bar.ClosedMark = BarMarkStyle.None;
    }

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
