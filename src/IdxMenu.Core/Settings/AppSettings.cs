using IdxMenu.Core.Taskbar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Core.Models;

namespace IdxMenu.Core.Settings;

/// <summary>Root of all user settings. Serialized to %AppData%\IDX-Menu\settings.json.</summary>
public sealed class AppSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>"auto", "de" or "en".</summary>
    public string Language { get; set; } = "auto";

    public MenuStyle Style { get; set; } = MenuStyle.Modern;

    public GeneralSettings General { get; set; } = new();
    public AppearanceSettings Appearance { get; set; } = new();
    public SearchSettings Search { get; set; } = new();
    public LayoutSettings Layout { get; set; } = new();
    public TaskbarSettings Taskbar { get; set; } = new();

    /// <summary>Pinned items / favorites shared by all menu styles.</summary>
    public List<PinEntry> Pins { get; set; } = new();


    public List<QuickLinkSetting> QuickLinks { get; set; } = Models.QuickLinks.Defaults();

    /// <summary>User chosen category per app id (overrides the automatic classification).</summary>
    public Dictionary<string, AppCategory> CategoryOverrides { get; set; } = new();

    /// <summary>App ids hidden from all lists.</summary>
    public HashSet<string> HiddenApps { get; set; } = new();

    /// <summary>True until the first run initialised the default pins.</summary>
    public bool FirstRun { get; set; } = true;
}

public sealed class GeneralSettings
{
    public bool StartWithWindows { get; set; } = true;

    /// <summary>Open IDX-Menu when the Windows key is pressed alone.</summary>
    public bool ReplaceWinKey { get; set; } = true;

    /// <summary>Open IDX-Menu when the Windows 11 start button is clicked.</summary>
    public bool ReplaceStartButton { get; set; } = true;

    /// <summary>Modifier that, held together with Win, opens the original start menu.</summary>
    public OriginalMenuModifier OriginalMenuModifier { get; set; } = OriginalMenuModifier.Shift;

    /// <summary>Also handle Ctrl+Esc.</summary>
    public bool ReplaceCtrlEsc { get; set; } = true;

    public bool CloseOnFocusLoss { get; set; } = true;

    public bool HideUninstallers { get; set; } = true;

    /// <summary>Show recently opened files ("Recommended").</summary>
    public bool ShowRecentFiles { get; set; } = true;

    /// <summary>Show most used apps (Kickoff: "Frequently used").</summary>
    public bool ShowMostUsed { get; set; } = true;

    /// <summary>Kickoff: switch category when hovering it (KDE default).</summary>
    public bool SwitchCategoryOnHover { get; set; } = true;

    /// <summary>Release caches when the menu was hidden for this many seconds (0 = never).</summary>
    public int TrimMemoryAfterSeconds { get; set; } = 30;

    /// <summary>Look for a new version on GitHub once a day.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Also offer pre-releases (all versions below 1.0 are pre-releases).</summary>
    public bool IncludePrereleases { get; set; } = true;

    /// <summary>When the last automatic check ran (UTC).</summary>
    public DateTime? LastUpdateCheck { get; set; }
}

public sealed class AppearanceSettings
{
    /// <summary>Take material, color and opacity from the IDX bar (see <see cref="MenuAppearance"/>).</summary>
    public bool MatchBar { get; set; }

    public ThemeMode Theme { get; set; } = ThemeMode.System;
    public BackdropKind Backdrop { get; set; } = BackdropKind.Acrylic;

    /// <summary>Opacity of the tint layer above the backdrop (0 = fully see-through, 1 = solid).</summary>
    public double TintOpacity { get; set; } = 0.55;

    public bool UseSystemAccent { get; set; } = true;

    /// <summary>Custom accent color (#RRGGBB) when <see cref="UseSystemAccent"/> is false.</summary>
    public string AccentColor { get; set; } = "#0078D4";

    /// <summary>Optional custom tint color (#RRGGBB). Null = derived from theme.</summary>
    public string? TintColor { get; set; }

    public double CornerRadius { get; set; } = 8;

    /// <summary>Icon size in the app lists (DIP).</summary>
    public int IconSize { get; set; } = 24;

    /// <summary>Icon size of pinned items / grids (DIP).</summary>
    public int GridIconSize { get; set; } = 32;

    public double FontScale { get; set; } = 1.0;

    /// <summary>Multiplier for the menu size of the current style.</summary>
    public double MenuScale { get; set; } = 1.0;

    /// <summary>Additional factors for one direction only.</summary>
    public double MenuWidth { get; set; } = 1.0;
    public double MenuHeight { get; set; } = 1.0;

    /// <summary>Distance between the menu and the taskbar (DIP).</summary>
    public int MenuGap { get; set; } = 12;

    public MenuPlacement Placement { get; set; } = MenuPlacement.FollowTaskbar;

    public bool Animations { get; set; } = true;

    /// <summary>The previews of the bar grow out of their symbol and close back into it.</summary>
    public bool GrowingPreviews { get; set; }

    /// <summary>A dragged item floats under the pointer on a surface of its own while the others make room.</summary>
    public bool MakingRoom { get; set; }

    /// <summary>What lies around an open menu, preview or popup is veiled.</summary>
    public bool Veil { get; set; }

    /// <summary>Show a thin accent colored border around the menu.</summary>
    public bool ShowBorder { get; set; } = true;
}

public sealed class SearchSettings
{
    public bool Apps { get; set; } = true;
    public bool SystemSettings { get; set; } = true;
    public bool Calculator { get; set; } = true;
    public bool Commands { get; set; } = true;
    public bool WebSearch { get; set; } = true;
    public int MaxResults { get; set; } = 12;

    /// <summary>Web search URL; {0} is replaced by the URL encoded query.</summary>
    public string WebSearchUrl { get; set; } = "https://www.google.com/search?q={0}";
}

public sealed class LayoutSettings
{
    /// <summary>Columns of the pinned grid (Windows 11 and Modern style).</summary>
    public int PinnedColumns { get; set; } = 6;

    /// <summary>Rows of the pinned grid (Modern: per page, Windows 11: before "Show all").</summary>
    public int PinnedRows { get; set; } = 3;

    /// <summary>Number of recent files shown.</summary>
    public int RecentCount { get; set; } = 6;

    /// <summary>Number of most used apps shown.</summary>
    public int MostUsedCount { get; set; } = 8;


    /// <summary>How all apps are shown, in every style.</summary>
    public AllAppsView AllAppsView { get; set; } = AllAppsView.Category;

    /// <summary>
    /// Only read from older settings, where the section needed a switch of its own besides
    /// <see cref="GeneralSettings.ShowRecentFiles"/>; see <see cref="SettingsStore.Sanitize"/>.
    /// </summary>
    public bool? ShowRecommended { get; set; }
}

/// <summary>Taskbar customisation (TranslucentTB-like): one appearance per desktop state.</summary>
public sealed class TaskbarSettings
{
    /// <summary>Keep the Windows taskbar (optionally with effects) or replace it with the IDX bar.</summary>
    public TaskbarMode Mode { get; set; } = TaskbarMode.Windows;

    /// <summary>Layout and content of the IDX bar.</summary>
    public BarSettings Bar { get; set; } = new();

    /// <summary>Use the effects per situation below (Windows taskbar, or the IDX bar islands).</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Windows 11 22H2+ draws its own XAML background on the taskbar, which hides every effect.
    /// When enabled, IDX-Menu loads a small helper into Explorer (via the XAML diagnostics interface)
    /// that makes this background transparent while the customisation is active.
    /// </summary>
    public bool UseExplorerHelper { get; set; } = true;

    /// <summary>Hides the thin line at the top edge of the Windows 11 taskbar (needs the Explorer helper).</summary>
    public bool HideBorderLine { get; set; }

    /// <summary>Evaluate windows per monitor (a maximized window only affects the taskbar on its monitor).</summary>
    public bool PerMonitor { get; set; } = true;

    /// <summary>Re-applies the effect at this interval because Explorer resets it now and then (ms, 0 = events only).</summary>
    public int RefreshIntervalMs { get; set; } = 250;

    public TaskbarStateAppearance Desktop { get; set; } = new() { Effect = TaskbarEffect.Clear, Color = "#000000", Opacity = 0 };
    public TaskbarStateAppearance VisibleWindow { get; set; } = new() { Enabled = false, Effect = TaskbarEffect.Blur, Color = "#000000", Opacity = 0.1 };
    public TaskbarStateAppearance MaximizedWindow { get; set; } = new() { Effect = TaskbarEffect.Acrylic, Color = "#202020", Opacity = 0.6 };
    public TaskbarStateAppearance StartMenuOpen { get; set; } = new() { Effect = TaskbarEffect.Default };
    public TaskbarStateAppearance SearchOpen { get; set; } = new() { Effect = TaskbarEffect.Default };
    public TaskbarStateAppearance TaskViewOpen { get; set; } = new() { Effect = TaskbarEffect.Default };

    public TaskbarStateAppearance Get(TaskbarCondition condition) => condition switch
    {
        TaskbarCondition.VisibleWindow => VisibleWindow,
        TaskbarCondition.MaximizedWindow => MaximizedWindow,
        TaskbarCondition.StartMenuOpen => StartMenuOpen,
        TaskbarCondition.SearchOpen => SearchOpen,
        TaskbarCondition.TaskViewOpen => TaskViewOpen,
        _ => Desktop,
    };
}

public sealed class TaskbarStateAppearance
{
    /// <summary>Whether this state overrides the lower ones (ignored for <see cref="TaskbarCondition.Desktop"/>).</summary>
    public bool Enabled { get; set; } = true;
    public TaskbarEffect Effect { get; set; } = TaskbarEffect.Default;
    /// <summary>Tint color #RRGGBB.</summary>
    public string Color { get; set; } = "#000000";
    /// <summary>Tint opacity 0..1 (Opaque always uses 1).</summary>
    public double Opacity { get; set; }
}
