using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Session;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Taskbar;
using IdxMenu.Core.Taskbar;
using ThemeMode = IdxMenu.Core.Models.ThemeMode;

namespace IdxMenu.App.ViewModels;

/// <summary>
/// Backs the settings window. Every change is applied immediately (live preview) and saved debounced.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly App _app;

    public SettingsViewModel(App app)
    {
        _app = app;
        TaskbarStates = Enum.GetValues<TaskbarCondition>()
            .Select(c => new TaskbarStateItem(c, () => S.Taskbar, () => _app.OnSettingsChanged(rebuildMenu: false)))
            .ToList();
        _app.Taskbar.HelperStateChanged += OnHelperStateChanged;
        RebuildLists();
    }

    private AppSettings S => _app.Settings;

    // ------------------------------------------------------------------ option lists
    public IReadOnlyList<string> Languages => Loc.SupportedLanguages;
    public IReadOnlyList<MenuStyle> Styles { get; } = Enum.GetValues<MenuStyle>();
    public IReadOnlyList<ThemeMode> Themes { get; } = Enum.GetValues<ThemeMode>();
    public IReadOnlyList<BackdropKind> Backdrops { get; } = Enum.GetValues<BackdropKind>();
    public IReadOnlyList<MenuPlacement> Placements { get; } = Enum.GetValues<MenuPlacement>();
    public IReadOnlyList<OriginalMenuModifier> Modifiers { get; } = Enum.GetValues<OriginalMenuModifier>();
    public IReadOnlyList<TaskbarEffect> Effects { get; } = Enum.GetValues<TaskbarEffect>();

    [ObservableProperty] public partial int PageIndex { get; set; }

    // ------------------------------------------------------------------ general
    public string Language { get => S.Language; set => Set(value, s => s.Language, (s, v) => s.Language = v); }
    public bool StartWithWindows { get => S.General.StartWithWindows; set => Set(value, s => s.General.StartWithWindows, (s, v) => s.General.StartWithWindows = v, rebuild: false); }
    public bool ReplaceWinKey { get => S.General.ReplaceWinKey; set => Set(value, s => s.General.ReplaceWinKey, (s, v) => s.General.ReplaceWinKey = v, rebuild: false); }
    public bool ReplaceStartButton { get => S.General.ReplaceStartButton; set => Set(value, s => s.General.ReplaceStartButton, (s, v) => s.General.ReplaceStartButton = v, rebuild: false); }
    public bool ReplaceCtrlEsc { get => S.General.ReplaceCtrlEsc; set => Set(value, s => s.General.ReplaceCtrlEsc, (s, v) => s.General.ReplaceCtrlEsc = v, rebuild: false); }
    public OriginalMenuModifier OriginalModifier { get => S.General.OriginalMenuModifier; set => Set(value, s => s.General.OriginalMenuModifier, (s, v) => s.General.OriginalMenuModifier = v, rebuild: false); }
    public bool CloseOnFocusLoss { get => S.General.CloseOnFocusLoss; set => Set(value, s => s.General.CloseOnFocusLoss, (s, v) => s.General.CloseOnFocusLoss = v, rebuild: false); }
    public bool HideUninstallers { get => S.General.HideUninstallers; set => Set(value, s => s.General.HideUninstallers, (s, v) => s.General.HideUninstallers = v); }
    public bool ShowRecentFiles { get => S.General.ShowRecentFiles; set => Set(value, s => s.General.ShowRecentFiles, (s, v) => s.General.ShowRecentFiles = v); }
    public bool ShowMostUsed { get => S.General.ShowMostUsed; set => Set(value, s => s.General.ShowMostUsed, (s, v) => s.General.ShowMostUsed = v); }
    public bool SwitchCategoryOnHover { get => S.General.SwitchCategoryOnHover; set => Set(value, s => s.General.SwitchCategoryOnHover, (s, v) => s.General.SwitchCategoryOnHover = v, rebuild: false); }
    public int TrimMemoryAfterSeconds { get => S.General.TrimMemoryAfterSeconds; set => Set(value, s => s.General.TrimMemoryAfterSeconds, (s, v) => s.General.TrimMemoryAfterSeconds = v, rebuild: false); }

    // ------------------------------------------------------------------ style & layout
    public MenuStyle Style { get => S.Style; set => Set(value, s => s.Style, (s, v) => s.Style = v, rebuild: false); }
    public int PinnedColumns { get => S.Layout.PinnedColumns; set => Set(value, s => s.Layout.PinnedColumns, (s, v) => s.Layout.PinnedColumns = v); }
    public int PinnedRows { get => S.Layout.PinnedRows; set => Set(value, s => s.Layout.PinnedRows, (s, v) => s.Layout.PinnedRows = v); }
    public int RecentCount { get => S.Layout.RecentCount; set => Set(value, s => s.Layout.RecentCount, (s, v) => s.Layout.RecentCount = v); }
    public int MostUsedCount { get => S.Layout.MostUsedCount; set => Set(value, s => s.Layout.MostUsedCount, (s, v) => s.Layout.MostUsedCount = v); }
    public int DashboardIconSize { get => S.Layout.DashboardIconSize; set => Set(value, s => s.Layout.DashboardIconSize, (s, v) => s.Layout.DashboardIconSize = v); }

    // ------------------------------------------------------------------ appearance
    public ThemeMode Theme { get => S.Appearance.Theme; set => Set(value, s => s.Appearance.Theme, (s, v) => s.Appearance.Theme = v, rebuild: false); }
    public BackdropKind Backdrop { get => S.Appearance.Backdrop; set => Set(value, s => s.Appearance.Backdrop, (s, v) => s.Appearance.Backdrop = v, rebuild: false); }
    public double TintOpacity { get => S.Appearance.TintOpacity; set => Set(Math.Round(value, 2), s => s.Appearance.TintOpacity, (s, v) => s.Appearance.TintOpacity = v, rebuild: false); }
    public bool UseSystemAccent { get => S.Appearance.UseSystemAccent; set => Set(value, s => s.Appearance.UseSystemAccent, (s, v) => s.Appearance.UseSystemAccent = v, rebuild: false); }
    public double CornerRadius { get => S.Appearance.CornerRadius; set => Set(Math.Round(value), s => s.Appearance.CornerRadius, (s, v) => s.Appearance.CornerRadius = v, rebuild: false); }
    public int IconSize { get => S.Appearance.IconSize; set => Set(value, s => s.Appearance.IconSize, (s, v) => s.Appearance.IconSize = v); }
    public int GridIconSize { get => S.Appearance.GridIconSize; set => Set(value, s => s.Appearance.GridIconSize, (s, v) => s.Appearance.GridIconSize = v); }
    public double FontScale { get => S.Appearance.FontScale; set => Set(Math.Round(value, 2), s => s.Appearance.FontScale, (s, v) => s.Appearance.FontScale = v, rebuild: false); }
    public double MenuScale { get => S.Appearance.MenuScale; set => Set(Math.Round(value, 2), s => s.Appearance.MenuScale, (s, v) => s.Appearance.MenuScale = v, rebuild: false); }
    public MenuPlacement Placement { get => S.Appearance.Placement; set => Set(value, s => s.Appearance.Placement, (s, v) => s.Appearance.Placement = v, rebuild: false); }
    public bool Animations { get => S.Appearance.Animations; set => Set(value, s => s.Appearance.Animations, (s, v) => s.Appearance.Animations = v, rebuild: false); }
    public bool ShowBorder { get => S.Appearance.ShowBorder; set => Set(value, s => s.Appearance.ShowBorder, (s, v) => s.Appearance.ShowBorder = v, rebuild: false); }

    public string AccentColor
    {
        get => S.Appearance.AccentColor;
        set
        {
            if (!ColorUtil.TryParse(value, out var c)) return; // keep typing until it is valid
            Set(c.ToString(), s => s.Appearance.AccentColor, (s, v) => s.Appearance.AccentColor = v, rebuild: false);
        }
    }

    public string TintColor
    {
        get => S.Appearance.TintColor ?? string.Empty;
        set
        {
            string? normalized = null;
            if (!string.IsNullOrWhiteSpace(value))
            {
                if (!ColorUtil.TryParse(value, out var c)) return;
                normalized = c.ToString();
            }
            Set(normalized, s => s.Appearance.TintColor, (s, v) => s.Appearance.TintColor = v, rebuild: false);
        }
    }

    // ------------------------------------------------------------------ search
    public bool SearchApps { get => S.Search.Apps; set => Set(value, s => s.Search.Apps, (s, v) => s.Search.Apps = v, rebuild: false); }
    public bool SearchSettings { get => S.Search.SystemSettings; set => Set(value, s => s.Search.SystemSettings, (s, v) => s.Search.SystemSettings = v, rebuild: false); }
    public bool SearchCalculator { get => S.Search.Calculator; set => Set(value, s => s.Search.Calculator, (s, v) => s.Search.Calculator = v, rebuild: false); }
    public bool SearchCommands { get => S.Search.Commands; set => Set(value, s => s.Search.Commands, (s, v) => s.Search.Commands = v, rebuild: false); }
    public bool SearchWeb { get => S.Search.WebSearch; set => Set(value, s => s.Search.WebSearch, (s, v) => s.Search.WebSearch = v, rebuild: false); }
    public int MaxResults { get => S.Search.MaxResults; set => Set(value, s => s.Search.MaxResults, (s, v) => s.Search.MaxResults = v, rebuild: false); }

    public string WebSearchUrl
    {
        get => S.Search.WebSearchUrl;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || !value.Contains("{0}") || !Uri.TryCreate(value.Replace("{0}", "x"), UriKind.Absolute, out _)) return;
            Set(value.Trim(), s => s.Search.WebSearchUrl, (s, v) => s.Search.WebSearchUrl = v, rebuild: false);
        }
    }

    // ------------------------------------------------------------------ taskbar
    public bool TaskbarSupported => _app.Taskbar.IsSupported;
    public bool TaskbarHelperRequired => TaskbarStyler.HelperRequired;
    public bool TaskbarEnabled { get => S.Taskbar.Enabled; set => Set(value, s => s.Taskbar.Enabled, (s, v) => s.Taskbar.Enabled = v, rebuild: false); }
    public bool TaskbarUseHelper { get => S.Taskbar.UseExplorerHelper; set => Set(value, s => s.Taskbar.UseExplorerHelper, (s, v) => s.Taskbar.UseExplorerHelper = v, rebuild: false); }
    public bool TaskbarHideBorder { get => S.Taskbar.HideBorderLine; set => Set(value, s => s.Taskbar.HideBorderLine, (s, v) => s.Taskbar.HideBorderLine = v, rebuild: false); }
    public bool TaskbarPerMonitor { get => S.Taskbar.PerMonitor; set => Set(value, s => s.Taskbar.PerMonitor, (s, v) => s.Taskbar.PerMonitor = v, rebuild: false); }

    public string TaskbarHelperStatus
    {
        get
        {
            var state = _app.Taskbar.HelperState;
            var text = state == TaskbarHelperState.Failed
                ? Loc.Format("TaskbarHelper_Failed", _app.Taskbar.HelperError)
                : Loc.Get("TaskbarHelper_" + state);
            return Loc.Format("Set_TaskbarHelperStatus", text);
        }
    }

    public IReadOnlyList<TaskbarStateItem> TaskbarStates { get; }

    private void OnHelperStateChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(TaskbarHelperStatus));

    /// <summary>Stops listening to the (long-lived) taskbar styler when the settings window closes.</summary>
    public void Detach() => _app.Taskbar.HelperStateChanged -= OnHelperStateChanged;

    // ------------------------------------------------------------------ pins, places, hidden apps
    public ObservableCollection<EditableItem> Pins { get; } = new();
    public ObservableCollection<QuickLinkItem> QuickLinkItems { get; } = new();
    public ObservableCollection<EditableItem> HiddenApps { get; } = new();
    public bool HasHiddenApps => HiddenApps.Count > 0;

    private void RebuildLists()
    {
        Pins.Clear();
        for (var i = 0; i < S.Pins.Count; i++)
        {
            var pin = S.Pins[i];
            var title = pin.IsFolder
                ? $"{pin.Title} ({pin.Children!.Count})"
                : _app.Services.Catalog.Find(pin.Target)?.Name ?? pin.Title ?? pin.Target ?? "?";
            var index = i;
            Pins.Add(new EditableItem(title, pin.IsFolder ? "" : "",
                () => { S.Pins.RemoveAt(index); ListChanged(); },
                index > 0 ? () => { Move(S.Pins, index, -1); ListChanged(); } : null,
                index < S.Pins.Count - 1 ? () => { Move(S.Pins, index, 1); ListChanged(); } : null));
        }

        QuickLinkItems.Clear();
        for (var i = 0; i < S.QuickLinks.Count; i++)
        {
            var index = i;
            QuickLinkItems.Add(new QuickLinkItem(S.QuickLinks[i],
                () => _app.OnSettingsChanged(),
                index > 0 ? () => { Move(S.QuickLinks, index, -1); ListChanged(); } : null,
                index < S.QuickLinks.Count - 1 ? () => { Move(S.QuickLinks, index, 1); ListChanged(); } : null));
        }

        HiddenApps.Clear();
        foreach (var id in S.HiddenApps.ToList())
        {
            var name = _app.Services.Catalog.Find(id)?.Name ?? id;
            HiddenApps.Add(new EditableItem(name, "", () => { S.HiddenApps.Remove(id); ListChanged(); }, null, null));
        }
        OnPropertyChanged(nameof(HasHiddenApps));
    }

    private void ListChanged()
    {
        _app.OnSettingsChanged();
        RebuildLists();
    }

    private static void Move<T>(List<T> list, int index, int delta)
    {
        var target = index + delta;
        if (target < 0 || target >= list.Count) return;
        (list[index], list[target]) = (list[target], list[index]);
    }

    [RelayCommand]
    private void ResetPins()
    {
        S.Pins.Clear();
        S.TileGroups.Clear();
        S.FirstRun = true;
        _app.OnSettingsChanged();
        _app.ReloadApps(); // re-applies the default pins once the index is ready
        RebuildLists();
    }

    // ------------------------------------------------------------------ about
    public string Version =>
        Loc.Format("About_Version", Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "?");

    public string SettingsFolder => SettingsStore.DefaultDirectory;

    [ObservableProperty] public partial string MemoryText { get; set; } = string.Empty;

    [RelayCommand]
    private void RefreshMemory() => MemoryText = Loc.Format("About_Memory", MemoryTrimmer.CurrentMegabytes());

    [RelayCommand]
    private void OpenSettingsFolder() => Launcher.Launch(SettingsStore.DefaultDirectory);

    [RelayCommand]
    private void OpenProjectPage() => Launcher.Launch("https://github.com/irondrax/IDX-Menu");

    [RelayCommand]
    private void Preview() => _app.ShowMenuPreview();

    /// <summary>Re-reads every value (after the language changed the lists need new texts).</summary>
    public void RefreshAll()
    {
        RebuildLists();
        foreach (var state in TaskbarStates) state.Refresh();
        OnPropertyChanged(string.Empty);
    }

    // ------------------------------------------------------------------ helper
    private void Set<T>(T value, Func<AppSettings, T> getter, Action<AppSettings, T> setter, bool rebuild = true, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(getter(S), value)) return;
        setter(S, value);
        OnPropertyChanged(name);
        _app.OnSettingsChanged(rebuild);
    }
}

/// <summary>A row in an editable list (pins, hidden apps).</summary>
public sealed partial class EditableItem(string title, string glyph, Action remove, Action? moveUp, Action? moveDown) : ObservableObject
{
    public string Title { get; } = title;
    public string Glyph { get; } = glyph;
    public bool CanMoveUp => moveUp is not null;
    public bool CanMoveDown => moveDown is not null;

    [RelayCommand] private void Remove() => remove();
    [RelayCommand] private void MoveUp() => moveUp?.Invoke();
    [RelayCommand] private void MoveDown() => moveDown?.Invoke();
}

/// <summary>A place/system link with a visibility toggle.</summary>
public sealed partial class QuickLinkItem(QuickLinkSetting setting, Action changed, Action? moveUp, Action? moveDown) : ObservableObject
{
    public string Title => Loc.Get("QuickLink_" + setting.Kind);
    public string Glyph => QuickLinks.Glyph(setting.Kind);
    public bool CanMoveUp => moveUp is not null;
    public bool CanMoveDown => moveDown is not null;

    public bool Visible
    {
        get => setting.Visible;
        set
        {
            if (setting.Visible == value) return;
            setting.Visible = value;
            OnPropertyChanged();
            changed();
        }
    }

    [RelayCommand] private void MoveUp() => moveUp?.Invoke();
    [RelayCommand] private void MoveDown() => moveDown?.Invoke();
}

/// <summary>One row of the taskbar page: the appearance used in one desktop situation.</summary>
public sealed class TaskbarStateItem(TaskbarCondition condition, Func<TaskbarSettings> settings, Action changed) : ObservableObject
{
    private TaskbarStateAppearance Look => settings().Get(condition);

    public TaskbarCondition Condition => condition;
    public string Title => Loc.Get("TaskbarState_" + condition);
    /// <summary>The desktop state is the fallback and always applies.</summary>
    public bool CanDisable => condition != TaskbarCondition.Desktop;

    public bool Enabled
    {
        get => Look.Enabled;
        set => Update(Look.Enabled, value, v => Look.Enabled = v);
    }

    public TaskbarEffect Effect
    {
        get => Look.Effect;
        set
        {
            if (!Update(Look.Effect, value, v => Look.Effect = v)) return;
            OnPropertyChanged(nameof(HasColor));
            OnPropertyChanged(nameof(HasOpacity));
        }
    }

    public string Color
    {
        get => Look.Color;
        set
        {
            if (!ColorUtil.TryParse(value, out var c)) return;
            Update(Look.Color, new ColorUtil.Argb(255, c.R, c.G, c.B).ToString(), v => Look.Color = v);
        }
    }

    public double Opacity
    {
        get => Look.Opacity;
        set => Update(Look.Opacity, Math.Round(Math.Clamp(value, 0, 1), 2), v => Look.Opacity = v);
    }

    public bool HasColor => Effect != TaskbarEffect.Default;
    public bool HasOpacity => Effect is TaskbarEffect.Clear or TaskbarEffect.Blur or TaskbarEffect.Acrylic;

    public void Refresh() => OnPropertyChanged(string.Empty);

    private bool Update<T>(T current, T value, Action<T> apply, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value)) return false;
        apply(value);
        OnPropertyChanged(name);
        changed();
        return true;
    }
}
