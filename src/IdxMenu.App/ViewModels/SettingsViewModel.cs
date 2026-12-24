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
using IdxMenu.Core.Taskbar.Bar;
using System.Windows;
using ThemeMode = IdxMenu.Core.Models.ThemeMode;

namespace IdxMenu.App.ViewModels;

/// <summary>
/// Backs the settings window. Every change is applied immediately (live preview) and saved debounced.
/// The taskbar page lives in SettingsViewModel.Taskbar.cs.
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
        _app.Updates.PropertyChanged += OnUpdatesChanged;
        Calendar.Changed += OnCalendarsChanged;
        if (_app.Bar is { } bar)
        {
            bar.SpaceGapChanged += OnSpaceGapChanged;
            bar.TrayIconsChanged += OnTrayIconsChanged;
        }
        PresetItems = Presets.All.Select(p => new PresetItem(p, this)).ToList();
        RebuildLists();
        RebuildBarItems();
        UpdateTrayIcons();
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
    public IReadOnlyList<AllAppsView> AllAppsViews { get; } = Enum.GetValues<AllAppsView>();

    // ------------------------------------------------------------------ navigation, simple/advanced, search
    /// <summary>Index into <see cref="SettingsPage"/>.</summary>
    [ObservableProperty] public partial int PageIndex { get; set; }

    public SettingsPage Page
    {
        get => (SettingsPage)Math.Clamp(PageIndex, 0, Enum.GetValues<SettingsPage>().Length - 1);
        set => PageIndex = (int)value;
    }

    [RelayCommand] private void OpenTaskbarPage() => Page = SettingsPage.Taskbar;

    partial void OnPageIndexChanged(int value)
    {
        OnPropertyChanged(nameof(Page));
        OnPropertyChanged(nameof(CanResetPage));
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(PageIntro));
    }

    public string PageTitle => Loc.Get(Page == SettingsPage.Overview ? "Set_Welcome" : SettingsPages.TitleKey(Page));

    public string PageIntro => Page switch
    {
        SettingsPage.Overview => Loc.Get("Set_Welcome_Desc"),
        SettingsPage.About => string.Empty,
        _ => Loc.Get($"Page_{Page}_Desc"),
    };

    /// <summary>Remembered for the session: people who turned it on once usually want it again.</summary>
    private static bool s_showAdvanced;

    public bool ShowAdvanced
    {
        get => s_showAdvanced;
        set
        {
            if (s_showAdvanced == value) return;
            s_showAdvanced = value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty] public partial string SearchQuery { get; set; } = string.Empty;

    public ObservableCollection<SettingsSearchHit> SearchResults { get; } = new();
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchQuery);
    public bool HasNoSearchResults => IsSearching && SearchResults.Count == 0;

    partial void OnSearchQueryChanged(string value)
    {
        SearchResults.Clear();
        foreach (var entry in SettingsIndex.Search(value, Loc.Get))
            SearchResults.Add(new SettingsSearchHit(entry, this));
        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(HasNoSearchResults));
    }

    /// <summary>Asks the window to scroll to and flash the card with this key.</summary>
    public event EventHandler<string>? HighlightRequested;

    internal void Open(SettingsEntry entry)
    {
        PageIndex = (int)entry.Page;
        SearchQuery = string.Empty;
        if (entry.IsAdvanced) ShowAdvanced = true;
        HighlightRequested?.Invoke(this, entry.TitleKey);
    }

    public bool CanResetPage => SettingsDefaults.CanReset(Page);

    [RelayCommand]
    private void ResetPage()
    {
        if (!CanResetPage) return;
        if (MessageBox.Show(Loc.Get("Set_ResetPage_Confirm"), Loc.Get("App_Name"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        SettingsDefaults.Reset(S, Page);
        _app.OnSettingsChanged();
        RefreshAll();
    }

    // ------------------------------------------------------------------ overview: presets
    public IReadOnlyList<PresetItem> PresetItems { get; }

    internal void ApplyPreset(Preset preset)
    {
        preset.Apply(S);
        _app.OnSettingsChanged();
        RefreshAll();
    }

    /// <summary>The settings window shows the menu material ("glass settings").</summary>
    public event EventHandler? MaterialChanged;

    public bool SettingsGlass
    {
        get => S.Appearance.SettingsWindowMatchesMenu;
        set
        {
            Set(value, s => s.Appearance.SettingsWindowMatchesMenu, (s, v) => s.Appearance.SettingsWindowMatchesMenu = v, rebuild: false);
            MaterialChanged?.Invoke(this, EventArgs.Empty);
        }
    }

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
    public bool ShowRecommended { get => S.Layout.ShowRecommended; set => Set(value, s => s.Layout.ShowRecommended, (s, v) => s.Layout.ShowRecommended = v); }
    public AllAppsView AllAppsView { get => S.Layout.AllAppsView; set => Set(value, s => s.Layout.AllAppsView, (s, v) => s.Layout.AllAppsView = v); }

    // ------------------------------------------------------------------ appearance
    public ThemeMode Theme
    {
        get => S.Appearance.Theme;
        set
        {
            Set(value, s => s.Appearance.Theme, (s, v) => s.Appearance.Theme = v, rebuild: false);
            MaterialChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A solid background covers everything, the strength of the tint has no effect then.</summary>
    public bool IsTintUsed => HasOwnMenuLook && S.Appearance.Backdrop != BackdropKind.Solid;

    /// <summary>Material and color of the menu come from the IDX bar.</summary>
    public bool MenuMatchesBar
    {
        get => S.Appearance.MatchBar;
        set
        {
            Set(value, s => s.Appearance.MatchBar, (s, v) => s.Appearance.MatchBar = v, rebuild: false);
            OnMenuLookChanged();
        }
    }
    public bool HasOwnMenuLook => !MenuAppearance.FollowsBar(S);

    /// <summary>The menu may show the look of the bar: called when either changed.</summary>
    private void OnMenuLookChanged()
    {
        OnPropertyChanged(nameof(HasOwnMenuLook));
        OnPropertyChanged(nameof(IsTintUsed));
        MaterialChanged?.Invoke(this, EventArgs.Empty);
    }

    public BackdropKind Backdrop
    {
        get => S.Appearance.Backdrop;
        set
        {
            Set(value, s => s.Appearance.Backdrop, (s, v) => s.Appearance.Backdrop = v, rebuild: false);
            OnPropertyChanged(nameof(IsTintUsed));
            MaterialChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public double TintOpacity { get => S.Appearance.TintOpacity; set => Set(Math.Round(value, 2), s => s.Appearance.TintOpacity, (s, v) => s.Appearance.TintOpacity = v, rebuild: false); }
    public bool UseSystemAccent { get => S.Appearance.UseSystemAccent; set => Set(value, s => s.Appearance.UseSystemAccent, (s, v) => s.Appearance.UseSystemAccent = v, rebuild: false); }
    public double CornerRadius { get => S.Appearance.CornerRadius; set => Set(Math.Round(value), s => s.Appearance.CornerRadius, (s, v) => s.Appearance.CornerRadius = v, rebuild: false); }
    public int IconSize { get => S.Appearance.IconSize; set => Set(value, s => s.Appearance.IconSize, (s, v) => s.Appearance.IconSize = v); }
    public int GridIconSize { get => S.Appearance.GridIconSize; set => Set(value, s => s.Appearance.GridIconSize, (s, v) => s.Appearance.GridIconSize = v); }
    public double FontScale { get => S.Appearance.FontScale; set => Set(Math.Round(value, 2), s => s.Appearance.FontScale, (s, v) => s.Appearance.FontScale = v, rebuild: false); }
    public double MenuScale { get => S.Appearance.MenuScale; set => Set(Math.Round(value, 2), s => s.Appearance.MenuScale, (s, v) => s.Appearance.MenuScale = v, rebuild: false); }
    public double MenuWidth { get => S.Appearance.MenuWidth; set => Set(Math.Round(value, 2), s => s.Appearance.MenuWidth, (s, v) => s.Appearance.MenuWidth = v, rebuild: false); }
    public double MenuHeight { get => S.Appearance.MenuHeight; set => Set(Math.Round(value, 2), s => s.Appearance.MenuHeight, (s, v) => s.Appearance.MenuHeight = v, rebuild: false); }
    public int MenuGap { get => S.Appearance.MenuGap; set => Set(value, s => s.Appearance.MenuGap, (s, v) => s.Appearance.MenuGap = v, rebuild: false); }
    public MenuPlacement Placement { get => S.Appearance.Placement; set => Set(value, s => s.Appearance.Placement, (s, v) => s.Appearance.Placement = v, rebuild: false); }
    public bool Animations { get => S.Appearance.Animations; set => Set(value, s => s.Appearance.Animations, (s, v) => s.Appearance.Animations = v, rebuild: false); }
    public bool ShowBorder { get => S.Appearance.ShowBorder; set => Set(value, s => s.Appearance.ShowBorder, (s, v) => s.Appearance.ShowBorder = v, rebuild: false); }

    public string? AccentColor
    {
        get => S.Appearance.AccentColor;
        set
        {
            if (!ColorUtil.TryParse(value, out var c)) return; // keep typing until it is valid
            Set(c.ToString(), s => s.Appearance.AccentColor, (s, v) => s.Appearance.AccentColor = v, rebuild: false);
        }
    }

    /// <summary>Null = automatic (follows light/dark).</summary>
    public string? TintColor
    {
        get => S.Appearance.TintColor;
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
    public void Detach()
    {
        _app.Taskbar.HelperStateChanged -= OnHelperStateChanged;
        _app.Updates.PropertyChanged -= OnUpdatesChanged;
        Calendar.Changed -= OnCalendarsChanged;
        if (_app.Bar is not { } bar) return;
        bar.SpaceGapChanged -= OnSpaceGapChanged;
        bar.TrayIconsChanged -= OnTrayIconsChanged;
    }

    // ------------------------------------------------------------------ updates
    public bool CheckForUpdates { get => S.General.CheckForUpdates; set => Set(value, s => s.General.CheckForUpdates, (s, v) => s.General.CheckForUpdates = v, rebuild: false); }
    public bool IncludePrereleases { get => S.General.IncludePrereleases; set => Set(value, s => s.General.IncludePrereleases, (s, v) => s.General.IncludePrereleases = v, rebuild: false); }

    private Services.UpdateService Updates => _app.Updates;

    public string UpdateStatus => Updates.State switch
    {
        Services.UpdateState.Checking => Loc.Get("Update_Checking"),
        Services.UpdateState.UpToDate => Loc.Format("Update_UpToDate", Services.UpdateService.CurrentVersion),
        Services.UpdateState.Available or Services.UpdateState.Idle when Updates.Available is { } a => Loc.Format("Update_Available", a.Version),
        Services.UpdateState.Downloading => Loc.Format("Update_Downloading", Updates.Progress),
        Services.UpdateState.Installing => Loc.Get("Update_Installing"),
        Services.UpdateState.Failed => Updates.Error ?? string.Empty,
        _ => Loc.Format("Update_StatusIdle", Services.UpdateService.CurrentVersion),
    };

    public bool HasUpdate => Updates.Available is not null;
    public string UpdateButtonText => Updates.Available is { } a ? Loc.Format("Update_Install", a.Version) : string.Empty;
    public string UpdateBanner => Updates.Available is { } a ? Loc.Format("Update_Banner", a.Version) : string.Empty;
    public bool IsDownloading => Updates.State == Services.UpdateState.Downloading;
    public double UpdateProgress => Updates.Progress;
    public bool CanCheckUpdates => !Updates.IsBusy;
    public bool CanInstallUpdate => HasUpdate && !Updates.IsBusy;

    private void OnUpdatesChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(UpdateStatus));
        OnPropertyChanged(nameof(HasUpdate));
        OnPropertyChanged(nameof(UpdateButtonText));
        OnPropertyChanged(nameof(UpdateBanner));
        OnPropertyChanged(nameof(IsDownloading));
        OnPropertyChanged(nameof(UpdateProgress));
        OnPropertyChanged(nameof(CanCheckUpdates));
        OnPropertyChanged(nameof(CanInstallUpdate));
    }

    [RelayCommand] private Task CheckUpdates() => Updates.CheckAsync();
    [RelayCommand] private Task InstallUpdate() => Updates.InstallAsync();

    [RelayCommand]
    private void OpenReleaseNotes()
    {
        var url = Updates.Available?.PageUrl ?? "https://github.com/irondrax/IDX-Menu/releases";
        if (Core.Update.UpdateFeed.IsTrustedUrl(url)) Launcher.Launch(url);
    }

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
        RebuildBarItems();
        UpdateTrayIcons();
        foreach (var state in TaskbarStates) state.Refresh();
        foreach (var preset in PresetItems) preset.Refresh();
        OnSearchQueryChanged(SearchQuery); // result texts follow the language
        OnPropertyChanged(string.Empty);
        MaterialChanged?.Invoke(this, EventArgs.Empty);
    }

    // ------------------------------------------------------------------ helper
    private void Set<T>(T value, Func<AppSettings, T> getter, Action<AppSettings, T> setter, bool rebuild = true, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(getter(S), value)) return;
        setter(S, value);
        OnPropertyChanged(name);
        _app.OnSettingsChanged(rebuild);
        foreach (var preset in PresetItems) preset.RefreshActive();
    }
}

/// <summary>A hit of the settings search: title and the page it is on.</summary>
public sealed partial class SettingsSearchHit(SettingsEntry entry, SettingsViewModel owner) : ObservableObject
{
    public string Title => Loc.Get(entry.TitleKey);
    public string PageName => Loc.Get(SettingsPages.TitleKey(entry.Page));
    public string Glyph => SettingsPages.Glyph(entry.Page);

    [RelayCommand] private void Open() => owner.Open(entry);
}

/// <summary>Titles and symbols of the settings pages (same order as <see cref="SettingsPage"/>).</summary>
public static class SettingsPages
{
    public static string TitleKey(SettingsPage page) => page switch
    {
        SettingsPage.Overview => "Nav_Overview",
        SettingsPage.StartMenu => "Nav_MenuContent",
        SettingsPage.Taskbar => "Nav_Bar",
        SettingsPage.BarApps => "Nav_BarApps",
        SettingsPage.BarTray => "Nav_BarTray",
        SettingsPage.Calendar => "Nav_Calendar",
        SettingsPage.Appearance => "Nav_Look",
        SettingsPage.Search => "Nav_Search",
        SettingsPage.General => "Nav_General",
        _ => "Nav_About",
    };

    public static string Glyph(SettingsPage page) => page switch
    {
        SettingsPage.Overview => "\uE80F",
        SettingsPage.StartMenu => "\uE8FC",
        SettingsPage.Taskbar => "\uE90E",
        SettingsPage.BarApps => "\uE718",
        SettingsPage.BarTray => "\uE9E9",
        SettingsPage.Calendar => "\uE787",
        SettingsPage.Appearance => "\uE790",
        SettingsPage.Search => "\uE721",
        SettingsPage.General => "\uE713",
        _ => "\uE946",
    };
}

/// <summary>A ready-made look on the overview page, with a small drawn preview.</summary>
public sealed partial class PresetItem : ObservableObject
{
    private readonly SettingsViewModel _owner;
    private readonly AppSettings _sample = new();

    public PresetItem(Preset preset, SettingsViewModel owner)
    {
        Preset = preset;
        _owner = owner;
        preset.Apply(_sample);
    }

    public Preset Preset { get; }
    public string Name => Loc.Get(Preset.NameKey);
    public string Description => Loc.Get(Preset.DescriptionKey);
    public bool IsActive => Preset.IsActive(IdxMenu.App.App.Current.Settings);

    /// <summary>"Windows", "Islands" (pills), "Dock" (with the slim bar at the top) or "Full": which bar the preview draws.</summary>
    public string BarShape => _sample.Taskbar.Mode == TaskbarMode.Windows ? "Windows" : Preset.Form switch
    {
        BarForm.Pills => "Islands",
        BarForm.Dock => "Dock",
        _ => "Full",
    };
    public System.Windows.CornerRadius MenuCorner => new(Math.Min(6, _sample.Appearance.CornerRadius / 2));
    public System.Windows.CornerRadius BarCorner => new(BarShape switch { "Islands" => 6, "Dock" => 4, _ => 0 });
    /// <summary>Menu fill of the preview: glass is clear, solid is opaque.</summary>
    public double MenuOpacity => Preset.Backdrop switch
    {
        BackdropKind.Glass => 0.35,
        BackdropKind.Solid => 1,
        BackdropKind.Blur => 0.6,
        _ => 0.25 + _sample.Appearance.TintOpacity * 0.6,
    };
    public bool IsGlass => Preset.Backdrop == BackdropKind.Glass;
    public bool TwoColumns => Preset.Style is MenuStyle.Windows7 or MenuStyle.Kickoff;

    [RelayCommand] private void Apply() => _owner.ApplyPreset(Preset);

    public void RefreshActive() => OnPropertyChanged(nameof(IsActive));
    public void Refresh() => OnPropertyChanged(string.Empty);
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
