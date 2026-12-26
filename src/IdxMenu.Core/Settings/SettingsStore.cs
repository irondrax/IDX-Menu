using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>Loads, validates and saves <see cref="AppSettings"/>.</summary>
public sealed class SettingsStore
{
    private readonly string _path;
    private readonly Lock _gate = new();

    public SettingsStore(string path)
    {
        _path = path;
    }

    public string FilePath => _path;

    /// <summary>Default location: %AppData%\IDX-Menu\settings.json.</summary>
    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IDX-Menu");

    /// <summary>Location for caches: %LocalAppData%\IDX-Menu.</summary>
    public static string CacheDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IDX-Menu");

    public AppSettings Load()
    {
        lock (_gate)
        {
            var settings = JsonStore.Load<AppSettings>(_path) ?? new AppSettings();
            Sanitize(settings);
            return settings;
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            JsonStore.Save(_path, settings);
        }
    }

    private static void SanitizeBar(BarSettings b)
    {
        if (!Calendars.ReminderPlan.Choices.Contains(b.ReminderMinutes)) b.ReminderMinutes = 10;
        if (!Enum.IsDefined(b.CalendarMark)) b.CalendarMark = CalendarMark.Dots;
        b.CalendarMarkSize = Math.Clamp(b.CalendarMarkSize, 4, 8);
        b.AppSpacing = Math.Clamp(b.AppSpacing, 0, 40);
        b.TraySpacing = Math.Clamp(b.TraySpacing, 4, 40);
        b.Size = Math.Clamp(b.Size, 32, 80);
        b.IconSize = Math.Clamp(b.IconSize, 16, 48);
        b.Spacing = Math.Clamp(b.Spacing, 0, 40);
        if (!Enum.IsDefined(b.Edge)) b.Edge = BarEdge.Bottom;
        // Only the full bar is offered (islands and dock flickered); older settings are moved over.
        b.Layout = BarLayoutKind.Full;
        b.Margin = 0;
        b.Rounded = false;
        if (b.Dock) b.Pills = false;
        if (b.Dock) b.Floating = true; // always floats
        b.TopBarSize = Math.Clamp(b.TopBarSize, 26, 44);
        b.PillRoundness = Math.Clamp(b.PillRoundness, 0, 100);
        if (!Enum.IsDefined(b.Fill)) b.Fill = BarFill.Glass;
        if (!ColorUtil.TryParse(b.Color, out var color)) b.Color = "#202020";
        else b.Color = (color with { A = 255 }).ToString();
        b.Opacity = double.IsFinite(b.Opacity) ? Math.Clamp(b.Opacity, 0, 1) : 0.7;
        if (!Enum.IsDefined(b.ActiveMark)) b.ActiveMark = BarMarkStyle.LineAndArea;
        if (!Enum.IsDefined(b.OpenMark)) b.OpenMark = BarMarkStyle.ShortLine;
        if (!Enum.IsDefined(b.ClosedMark)) b.ClosedMark = BarMarkStyle.None;
        if (string.IsNullOrWhiteSpace(b.StartLabel)) b.StartLabel = null;
        if (!Enum.IsDefined(b.StartPlacement)) b.StartPlacement = BarStartPlacement.Beginning;
        b.StartIconFile = string.IsNullOrWhiteSpace(b.StartIconFile) ? null : Path.GetFileName(b.StartIconFile);
        if (!Enum.IsDefined(b.StartIcon) || (b.StartIcon == BarStartIcon.Custom && b.StartIconFile is null)) b.StartIcon = BarStartIcon.Idx;
        QuickButtons.Sanitize(b);
        TrayPins.Clean(b);
        BarScreens.Clean(b);
        b.Items = SanitizeBarItems(b.Items, allowGroups: true);
        BarItemsEditor.PlaceStart(b.Items, b.StartPlacement);
    }

    private static List<BarItem> SanitizeBarItems(List<BarItem>? items, bool allowGroups)
    {
        var result = new List<BarItem>();
        var ids = new HashSet<string>();
        foreach (var item in items ?? new())
        {
            if (item is null) continue;
            if (string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id)) item.Id = Guid.NewGuid().ToString("N");
            if (item.Kind == BarItemKind.Group)
            {
                if (!allowGroups)
                {
                    // Groups cannot be nested: keep their apps instead.
                    result.AddRange(SanitizeBarItems(item.Children, allowGroups: false));
                    continue;
                }
                item.Children = SanitizeBarItems(item.Children, allowGroups: false);
                if (string.IsNullOrWhiteSpace(item.Title)) item.Title = Localization.Loc.Get("Default_GroupName");
                item.Color = item.Color is not null && ColorUtil.TryParse(item.Color, out var c)
                    ? new ColorUtil.Argb(255, c.R, c.G, c.B).ToString()
                    : null;
                result.Add(item);
            }
            else if (item.Kind == BarItemKind.Start)
            {
                if (!allowGroups) continue; // only between the apps, not in a group
                item.Children = null;
                result.Add(item);
            }
            else if (!string.IsNullOrWhiteSpace(item.AppId) || !string.IsNullOrWhiteSpace(item.Path))
            {
                item.Children = null;
                result.Add(item);
            }
        }
        return result;
    }

    private static TaskbarStateAppearance SanitizeLook(TaskbarStateAppearance? look, TaskbarStateAppearance fallback)
    {
        if (look is null) return fallback;
        look.Opacity = double.IsFinite(look.Opacity) ? Math.Clamp(look.Opacity, 0, 1) : 0;
        if (!Enum.IsDefined(look.Effect)) look.Effect = TaskbarEffect.Default;
        look.Color = ColorUtil.TryParse(look.Color, out var c) ? new ColorUtil.Argb(255, c.R, c.G, c.B).ToString() : "#000000";
        return look;
    }

    /// <summary>Clamps values into valid ranges and repairs missing collections after deserialisation.</summary>
    public static void Sanitize(AppSettings s)
    {
        s.General ??= new GeneralSettings();
        s.Appearance ??= new AppearanceSettings();
        s.Search ??= new SearchSettings();
        s.Layout ??= new LayoutSettings();
        s.Taskbar ??= new TaskbarSettings();
        s.Pins ??= new List<PinEntry>();
        s.CategoryOverrides ??= new Dictionary<string, AppCategory>();
        s.HiddenApps ??= new HashSet<string>();
        if (string.IsNullOrWhiteSpace(s.Language)) s.Language = "auto";

        var a = s.Appearance;
        a.TintOpacity = Math.Clamp(a.TintOpacity, 0, 1);
        a.CornerRadius = Math.Clamp(a.CornerRadius, 0, 24);
        a.IconSize = Math.Clamp(a.IconSize, 16, 48);
        a.GridIconSize = Math.Clamp(a.GridIconSize, 16, 64);
        a.FontScale = Math.Clamp(a.FontScale, 0.8, 1.5);
        a.MenuScale = Math.Clamp(a.MenuScale, 0.7, 1.6);
        a.MenuWidth = Math.Clamp(a.MenuWidth, 0.6, 1.6);
        a.MenuHeight = Math.Clamp(a.MenuHeight, 0.6, 1.6);
        a.MenuGap = Math.Clamp(a.MenuGap, 0, 48);
        if (!ColorUtil.TryParse(a.AccentColor, out _)) a.AccentColor = "#0078D4";
        if (a.TintColor is not null && !ColorUtil.TryParse(a.TintColor, out _)) a.TintColor = null;

        var l = s.Layout;
        l.PinnedColumns = Math.Clamp(l.PinnedColumns, 3, 10);
        l.PinnedRows = Math.Clamp(l.PinnedRows, 1, 8);
        l.RecentCount = Math.Clamp(l.RecentCount, 0, 20);
        l.MostUsedCount = Math.Clamp(l.MostUsedCount, 0, 20);
        // Two switches became one: who had hidden the files on the start page does not get them back.
        // The categories showed them in the history all the same.
        if (l.ShowRecommended == false && s.Style != MenuStyle.Kickoff) s.General.ShowRecentFiles = false;
        l.ShowRecommended = null;

        s.Search.MaxResults = Math.Clamp(s.Search.MaxResults, 3, 50);
        if (string.IsNullOrWhiteSpace(s.Search.WebSearchUrl) || !s.Search.WebSearchUrl.Contains("{0}"))
            s.Search.WebSearchUrl = new SearchSettings().WebSearchUrl;
        s.General.TrimMemoryAfterSeconds = Math.Clamp(s.General.TrimMemoryAfterSeconds, 0, 3600);

        var t = s.Taskbar;
        var defaults = new TaskbarSettings();
        t.Desktop = SanitizeLook(t.Desktop, defaults.Desktop);
        t.VisibleWindow = SanitizeLook(t.VisibleWindow, defaults.VisibleWindow);
        t.MaximizedWindow = SanitizeLook(t.MaximizedWindow, defaults.MaximizedWindow);
        t.StartMenuOpen = SanitizeLook(t.StartMenuOpen, defaults.StartMenuOpen);
        t.SearchOpen = SanitizeLook(t.SearchOpen, defaults.SearchOpen);
        t.TaskViewOpen = SanitizeLook(t.TaskViewOpen, defaults.TaskViewOpen);
        t.Desktop.Enabled = true;
        t.RefreshIntervalMs = t.RefreshIntervalMs <= 0 ? 0 : Math.Clamp(t.RefreshIntervalMs, 100, 5000);
        if (!Enum.IsDefined(t.Mode)) t.Mode = TaskbarMode.Windows;
        SanitizeBar(t.Bar ??= new BarSettings());

        // Quick links: keep user order, add kinds introduced by newer versions, drop duplicates.
        s.QuickLinks ??= new List<QuickLinkSetting>();
        var seen = new HashSet<QuickLinkKind>();
        s.QuickLinks.RemoveAll(q => !Enum.IsDefined(q.Kind) || !seen.Add(q.Kind));
        foreach (var def in QuickLinks.Defaults())
            if (seen.Add(def.Kind)) s.QuickLinks.Add(def);

        RemoveInvalidPins(s.Pins, depth: 0);
    }

    private static void RemoveInvalidPins(List<PinEntry> pins, int depth)
    {
        pins.RemoveAll(p => p is null || (!p.IsFolder && string.IsNullOrWhiteSpace(p.Target)));
        foreach (var p in pins.Where(p => p.IsFolder))
        {
            if (depth > 0)
            {
                // Nested folders are not supported: they are dropped below (no target).
                p.Children = null;
                continue;
            }
            RemoveInvalidPins(p.Children!, depth + 1);
        }
        pins.RemoveAll(p => !p.IsFolder && string.IsNullOrWhiteSpace(p.Target));
    }
}
