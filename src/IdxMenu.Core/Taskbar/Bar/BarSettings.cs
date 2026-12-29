namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Which taskbar is used.</summary>
public enum TaskbarMode
{
    /// <summary>The Windows taskbar (optionally with effects).</summary>
    Windows,
    /// <summary>IDX-Menu's own bar; the Windows taskbar is hidden while IDX-Menu runs.</summary>
    IdxBar,
}

/// <summary>Screen edge of the IDX bar.</summary>
public enum BarEdge { Bottom, Top, Left, Right }

/// <summary>
/// Overall shape of the IDX bar. Only <see cref="Full"/> is used: islands and dock resized themselves with their
/// content and flickered. The other values stay so that older settings files still load.
/// </summary>
public enum BarLayoutKind
{
    Islands,
    Dock,
    /// <summary>A classic bar over the whole screen edge.</summary>
    Full,
}

/// <summary>Look of the IDX bar (its own, independent of the start menu).</summary>
public enum BarFill
{
    /// <summary>Frosted glass: blurred desktop with a color tint.</summary>
    Glass,
    /// <summary>A solid color.</summary>
    Solid,
    /// <summary>Clear, optionally with a light color tint.</summary>
    Transparent,
}

/// <summary>Where the apps sit along the bar.</summary>
public enum BarAlignment { Center, Start }

/// <summary>Where the Start button is.</summary>
public enum BarStartPlacement
{
    /// <summary>At the beginning of the bar (left or top).</summary>
    Beginning,
    /// <summary>In the row of the apps, movable like them (see <see cref="BarItemKind.Start"/>).</summary>
    WithApps,
}

/// <summary>Picture of the Start button.</summary>
public enum BarStartIcon
{
    Idx,
    /// <summary>The symbol of the logo without its background, in two shades of the text color of the bar.</summary>
    ShimshoShades,
    /// <summary>The same, one half golden.</summary>
    ShimshoGold,
    /// <summary>The same, one half in the accent color.</summary>
    ShimshoAccent,
    /// <summary>The same, filled to a square with rounded corners: white and the accent color.</summary>
    ShimshoSquare,
    Windows,
    /// <summary>The Windows logo in the text color of the bar.</summary>
    WindowsPlain,
    Dots,
    /// <summary>An own picture (<see cref="BarSettings.StartIconFile"/>).</summary>
    Custom,
}

/// <summary><see cref="Start"/> marks the place of the Start button between the apps; at most one, never in a group.</summary>
public enum BarItemKind { App, Group, Start }

/// <summary>A pinned app or a named group of pinned apps on the IDX bar.</summary>
public sealed class BarItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public BarItemKind Kind { get; set; } = BarItemKind.App;

    /// <summary>Launch target / app catalog id (AUMID or shell:AppsFolder id).</summary>
    public string? AppId { get; set; }

    /// <summary>Executable path, used to match running windows without an app id.</summary>
    public string? Path { get; set; }

    /// <summary>Display name (group name, or app name override).</summary>
    public string? Title { get; set; }

    /// <summary>Group color #RRGGBB (null = accent color).</summary>
    public string? Color { get; set; }

    /// <summary>Apps of a group.</summary>
    public List<BarItem>? Children { get; set; }

    public static BarItem ForApp(string? appId, string? path, string? title = null) =>
        new() { Kind = BarItemKind.App, AppId = appId, Path = path, Title = title };

    public static BarItem Group(string title, string? color, IEnumerable<BarItem>? children = null) =>
        new() { Kind = BarItemKind.Group, Title = title, Color = color, Children = children?.ToList() ?? new() };
}

/// <summary>How the own calendar marks days with appointments.</summary>
public enum CalendarMark { Dots, Lines, Area }

/// <summary>Layout and content of the IDX bar.</summary>
public sealed class BarSettings
{
    public BarEdge Edge { get; set; } = BarEdge.Bottom;

    /// <summary>The edge of the Windows taskbar was taken over (once, on the first start of the IDX bar).</summary>
    public bool AdoptedWindowsEdge { get; set; }

    /// <summary>
    /// ABS_* state of the Windows taskbar before the IDX bar switched it to auto-hide; set while the bar runs.
    /// If IDX-Menu ended without restoring it, the next start does.
    /// </summary>
    public int? SavedExplorerState { get; set; }
    public BarLayoutKind Layout { get; set; } = BarLayoutKind.Full;
    public BarAlignment Alignment { get; set; } = BarAlignment.Center;

    /// <summary>Thickness of the bar (DIP).</summary>
    public int Size { get; set; } = 48;

    /// <summary>App icon size (DIP).</summary>
    public int IconSize { get; set; } = 26;

    /// <summary>Distance between the app symbols (DIP).</summary>
    public int AppSpacing { get; set; } = 4;

    /// <summary>Distance between the symbols of the notification area (DIP).</summary>
    public int TraySpacing { get; set; } = 12;

    /// <summary>Distance from the screen edge (DIP); always 0 for the full bar.</summary>
    public int Margin { get; set; }

    /// <summary>Gap between islands (DIP); unused since the bar is always full width.</summary>
    public int Spacing { get; set; } = 8;

    /// <summary>Unused since the bar is always full width (kept for older settings files).</summary>
    public bool Rounded { get; set; }

    /// <summary>Look of the bar: frosted glass, solid color or transparent.</summary>
    public BarFill Fill { get; set; } = BarFill.Glass;

    /// <summary>Color of the bar (#RRGGBB): the tint for glass and transparent, the fill for solid.</summary>
    public string Color { get; set; } = "#202020";

    /// <summary>Strength of the tint (0..1) for glass and transparent; solid is always opaque.</summary>
    public double Opacity { get; set; } = 0.7;

    /// <summary>The bar becomes solid while a window on its monitor is maximized.</summary>
    public bool OpaqueWhenMaximized { get; set; } = true;

    /// <summary>A gap around the bar until a window is maximized or reaches it (see <see cref="BarFloating"/>).</summary>
    public bool Floating { get; set; }

    /// <summary>The bar consists of pills behind its parts (see <see cref="BarPills"/>), at the screen edge or floating.</summary>
    public bool Pills { get; set; }

    /// <summary>
    /// The apps are in a floating dock at the chosen edge; clock, notification area and load are in a slim bar at the
    /// top of the screen.
    /// </summary>
    public bool Dock { get; set; }

    /// <summary>The symbols of the dock grow under the pointer and jump while their app starts (see <see cref="DockWave"/>).</summary>
    public bool DockMotion { get; set; } = true;

    /// <summary>Height of the slim bar above the dock design (DIP).</summary>
    public int TopBarSize { get; set; } = 30;

    /// <summary>
    /// The slim bar at the top shows title and buttons of a maximized window, whose own title bar goes away
    /// (see <see cref="TitleBarRules"/>).
    /// </summary>
    public bool TakeTitleBars { get; set; } = true;

    /// <summary>Where the apps are: the top belongs to the slim bar when there is a dock.</summary>
    public BarEdge AppsEdge() => Dock && Edge == BarEdge.Top ? BarEdge.Bottom : Edge;

    public BarForm Form() => Dock ? BarForm.Dock
        : Pills ? Floating ? BarForm.Pills : BarForm.AttachedPills
        : Floating ? BarForm.Floating : BarForm.Attached;
    public bool HasPills() => Form() is BarForm.Pills or BarForm.AttachedPills;

    public void SetForm(BarForm form) =>
        (Floating, Pills, Dock) = (form is not (BarForm.Attached or BarForm.AttachedPills), form is BarForm.Pills or BarForm.AttachedPills, form == BarForm.Dock);

    /// <summary>How round the ends of the pills and of the dock are, in percent: 0 = square, 100 = half circles (the dock stays a rectangle).</summary>
    public int PillRoundness { get; set; } = 100;

    public bool AutoHide { get; set; }

    /// <summary>Keep maximized windows clear of the bar.</summary>
    public bool ReserveSpace { get; set; } = true;

    /// <summary>False: only on the primary monitor. From before the choice per monitor (see <see cref="BarScreens"/>).</summary>
    public bool AllMonitors { get; set; } = true;

    /// <summary>Ids of the monitors without a bar.</summary>
    public List<string> HiddenMonitors { get; set; } = [];

    /// <summary>Each bar only lists the windows on its own monitor.</summary>
    public bool OnlyWindowsOfMonitor { get; set; } = true;

    /// <summary>Show window titles next to the icons.</summary>
    public bool ShowTitles { get; set; }

    /// <summary>Combine the windows of one app into one button.</summary>
    public bool GroupWindows { get; set; } = true;

    /// <summary>Live preview of the windows when hovering an app.</summary>
    public bool Previews { get; set; } = true;

    /// <summary>Mark of the app whose window is in use.</summary>
    public BarMarkStyle ActiveMark { get; set; } = BarMarkStyle.LineAndArea;

    /// <summary>Mark of apps with a window in the background.</summary>
    public BarMarkStyle OpenMark { get; set; } = BarMarkStyle.ShortLine;

    /// <summary>Mark of pinned apps that are not open.</summary>
    public BarMarkStyle ClosedMark { get; set; } = BarMarkStyle.None;

    public bool ShowStartButton { get; set; } = true;

    public BarStartPlacement StartPlacement { get; set; } = BarStartPlacement.Beginning;
    public BarStartIcon StartIcon { get; set; } = BarStartIcon.Idx;

    /// <summary>File name of the own Start icon, in the settings folder.</summary>
    public string? StartIconFile { get; set; }

    /// <summary>Optional text next to the start button (e.g. "Start").</summary>
    public string? StartLabel { get; set; }

    /// <summary>The status symbols open IDX-Menu's own quick settings instead of those of Windows.</summary>
    public bool OwnQuickSettings { get; set; }

    /// <summary>The clock opens IDX-Menu's own window with notifications and calendar instead of that of Windows.</summary>
    public bool OwnCalendar { get; set; }

    /// <summary>Minutes before an appointment at which to remind; -1 = never.</summary>
    public int ReminderMinutes { get; set; } = 10;

    public CalendarMark CalendarMark { get; set; } = CalendarMark.Dots;

    /// <summary>Diameter of the dots (DIP); lines are half as thick.</summary>
    public int CalendarMarkSize { get; set; } = 6;

    /// <summary>Round buttons in the first row of the own quick settings, in order.</summary>
    public List<QuickButton> QuickTop { get; set; } = QuickButtons.DefaultTop();

    /// <summary>Tiles of the own quick settings, in order.</summary>
    public List<QuickButton> QuickTiles { get; set; } = QuickButtons.DefaultTiles();

    public bool ShowTrayIcons { get; set; } = true;
    /// <summary>App icons that stand on the bar itself; all others are in the small window behind the arrow.</summary>
    public List<TrayPin> TrayPins { get; set; } = [];
    /// <summary>Keys (<see cref="TrayPin.Key"/>) of the icons on the bar that stand at its beginning, before the clock there.</summary>
    public List<string> TrayPinsAtBeginning { get; set; } = [];

    public bool ShowSystemIcons { get; set; } = true;
    /// <summary>Load of processor and memory at the beginning of the bar.</summary>
    public bool ShowLoad { get; set; } = true;
    public bool ShowClock { get; set; } = true;
    public bool ShowDate { get; set; } = true;
    /// <summary>Clock and date are at the beginning of the bar instead of its end. (The slim bar over a dock has them in the middle.)</summary>
    public bool ClockAtBeginning { get; set; }
    /// <summary>Button at the end of the bar that shows the desktop and brings the windows back.</summary>
    public bool ShowDesktop { get; set; } = true;

    /// <summary>Pinned apps and named groups, in order.</summary>
    public List<BarItem> Items { get; set; } = new();

    /// <summary>True once the pins of the Windows taskbar were imported.</summary>
    public bool ImportedWindowsPins { get; set; }
}
