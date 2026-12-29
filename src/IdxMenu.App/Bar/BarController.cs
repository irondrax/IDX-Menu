using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Services;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Motion;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Taskbar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Bar;

/// <summary>Where the start menu should open when the IDX bar is shown.</summary>
/// <param name="Start">The Start button or, when it stands among the centered apps or at the beginning, the whole bar.</param>
/// <param name="CenterOnStart">Center the menu at <paramref name="Start"/> (the button stands between the apps).</param>
/// <param name="BarIsSolid">The bar is solid at the moment because a window is maximized.</param>
public readonly record struct MenuAnchor(BarEdge Edge, ScreenRect Start, ScreenRect Monitor, bool CenterOnStart, bool BarIsSolid)
{
    /// <summary>A window of the notification area opens at the beginning of the bar, not at its end.</summary>
    public bool AtBeginning { get; init; }

    /// <summary>The symbol the window belongs to and grows out of; null when it is not to be seen.</summary>
    public ScreenRect? Symbol { get; init; }

    /// <param name="window">Where the window stands, in physical pixels.</param>
    public PopupGrowth GrowthOf(ScreenRect window, double scale)
    {
        var upright = Edge is BarEdge.Left or BarEdge.Right;
        var from = upright ? window.Top : window.Left;
        // Without a symbol: out of its middle.
        var (first, last) = Symbol is { } s ? (upright ? (s.Top, s.Bottom) : (s.Left, s.Right))
            : upright ? ((window.Top + window.Bottom) / 2 - 20, (window.Top + window.Bottom) / 2 + 20)
            : ((window.Left + window.Right) / 2 - 20, (window.Left + window.Right) / 2 + 20);
        return new PopupGrowth(Edge, window.Width / scale, window.Height / scale, ((first + last) / 2.0 - from) / scale, (last - first) / scale);
    }
}

/// <summary>
/// The IDX bar: replaces the Windows taskbar with own island windows on every monitor (see <see cref="BarHost"/>).
/// Owns the shell services (<see cref="BarShell"/>), keeps pinned apps / groups in the settings and turns
/// clicks, drags and context menu commands into actions.
/// </summary>
public sealed class BarController : IDisposable
{
    private readonly AppServices _services;
    private readonly ITaskbarStyler _styler;
    private readonly Dispatcher _dispatcher;
    private readonly List<BarHost> _hosts = new();
    private readonly List<WorkAreaReservation> _withoutBar = new();
    private readonly PreviewController _preview;
    private int _originalTaskbarState = 2; // ABS_ALWAYSONTOP
    private bool _running;
    private BarLookWatcher? _looks;
    private WallpaperWatcher? _wallpaper;
    private readonly DispatcherTimer _rebuildTimer;
    private bool _settingsInUse;
    private BarPopupWindow? _quickSettings, _calendar;
    private QuickSettingsViewModel? _quickSettingsModel;

    private readonly bool _isRestart;
    private bool _restartRequested;

    /// <param name="isRestart">This process was started to bring the bar up again (see <see cref="RestartRequired"/>).</param>
    public BarController(AppServices services, ITaskbarStyler styler, Dispatcher dispatcher, bool isRestart = false)
    {
        _isRestart = isRestart;
        _services = services;
        _styler = styler;
        _dispatcher = dispatcher;
        _preview = new PreviewController(this, dispatcher);
        Veil.BarAt = LowestAt;
        _rebuildTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
        _rebuildTimer.Tick += (_, _) =>
        {
            _rebuildTimer.Stop();
            Rebuild();
        };
    }

    /// <summary>The start button of a bar was clicked.</summary>
    public event EventHandler? StartRequested;
    /// <summary>The bar was clicked anywhere but on the Start button.</summary>
    public event EventHandler? Clicked;
    /// <summary>The strip that the hidden Windows taskbar keeps beyond the bar changed (see <see cref="SpaceGap"/>).</summary>
    public event EventHandler? SpaceGapChanged;

    /// <summary>
    /// Physical pixels the hidden Windows taskbar keeps reserved beyond the IDX bar (largest over all monitors):
    /// maximized windows stop that far before the bar.
    /// </summary>
    public int SpaceGap => _hosts.Count == 0 ? 0 : _hosts.Max(h => h.SpaceGap);

    internal void OnSpaceGapChanged() => SpaceGapChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>App icons of the notification area came, went or moved.</summary>
    public event EventHandler? TrayIconsChanged;

    /// <summary>Puts an app icon on the bar or into the small window behind the arrow.</summary>
    public void SetTrayPin(TrayPin icon, bool onBar)
    {
        if (!TrayPins.Set(Settings, icon, onBar)) return;
        ApplyTrayPins();
        _services.SaveSettings();
        TrayIconsChanged?.Invoke(this, EventArgs.Empty); // also for an app that is not running
    }

    /// <summary>Puts an app icon on the bar at its beginning, before the clock there, or back to the others.</summary>
    public void SetTrayPinAtBeginning(TrayPin icon, bool atBeginning)
    {
        if (!TrayPins.SetAtBeginning(Settings, icon.Key, atBeginning)) return;
        ApplyTrayPins();
        _services.SaveSettings();
        TrayIconsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A dock has no beginning for icons: there they all stand on the slim bar at the top.</summary>
    private void ApplyTrayPins() => Shell?.SetTrayPins(Settings.TrayPins, Settings.Form() == BarForm.Dock ? [] : Settings.TrayPinsAtBeginning);

    /// <summary>Opening the bar failed; the Windows taskbar stays.</summary>
    public event EventHandler<string>? Failed;

    /// <summary>
    /// The bar can only start in a new IDX-Menu process (see <see cref="BarShell.CreatedInThisProcess"/>): the app
    /// should restart itself. Raised at most once per process; the settings are saved already.
    /// </summary>
    public event EventHandler? RestartRequired;

    public BarSettings Settings => _services.Settings.Taskbar.Bar;
    public bool IsRunning => _running;
    public BarShell? Shell { get; private set; }
    public TrayViewModel? Tray { get; private set; }
    public IconCache Icons => _services.Icons;
    internal AppServices Services => _services;
    internal IReadOnlyList<BarHost> Hosts => _hosts;

    // ------------------------------------------------------------------ lifecycle
    /// <summary>Starts, updates or stops the bar according to the settings.</summary>
    public void Apply()
    {
        var wanted = _services.Settings.Taskbar.Mode == TaskbarMode.IdxBar;
        if (!_running) TitleBars.GiveBackLeft();
        if (!wanted && !_running) RestoreExplorerStateIfLeft();
        if (wanted && !_running) Start();
        else if (!wanted && _running) Stop();
        else if (_running)
        {
            // Settings change on every click in the settings window: only recreate the windows when the
            // bar itself changed, otherwise just refresh its contents.
            ApplyTrayPins();
            if (Signature() != _signature) RequestRebuild();
            else
            {
                UpdateTitleBars();
                UpdateEntries();
            }
            UpdateLoad();
            Tray?.UpdateDesktopButton();
        }
    }

    private string? _signature, _popupLanguage;

    /// <summary>Bar settings whose change needs no new windows: items (<see cref="UpdateEntries"/>) and the look.</summary>
    private static readonly HashSet<string> LiveProperties =
    [
        nameof(BarSettings.Items), nameof(BarSettings.ImportedWindowsPins), nameof(BarSettings.Fill),
        nameof(BarSettings.Color), nameof(BarSettings.Opacity), nameof(BarSettings.OpaqueWhenMaximized),
        nameof(BarSettings.SavedExplorerState), nameof(BarSettings.AdoptedWindowsEdge),
        nameof(BarSettings.AppSpacing), nameof(BarSettings.TraySpacing), nameof(BarSettings.OwnQuickSettings),
        nameof(BarSettings.ShowDesktop), nameof(BarSettings.ShowLoad), nameof(BarSettings.OwnCalendar), nameof(BarSettings.ReminderMinutes),
        nameof(BarSettings.CalendarMark), nameof(BarSettings.CalendarMarkSize),
        nameof(BarSettings.ActiveMark), nameof(BarSettings.OpenMark), nameof(BarSettings.ClosedMark),
        nameof(BarSettings.QuickTop), nameof(BarSettings.QuickTiles), nameof(BarSettings.TrayPins), nameof(BarSettings.TrayPinsAtBeginning),
        nameof(BarSettings.PillRoundness), nameof(BarSettings.TakeTitleBars),
        nameof(BarSettings.HiddenMonitors), // a list, see Signature
    ];

    /// <summary>
    /// The bar settings that need new windows, as text. The look is applied in place (<see cref="ApplyAppearance"/>)
    /// and the menu material no longer matters for the bar, so clicking through the settings does not rebuild it.
    /// </summary>
    private string Signature()
    {
        var parts = typeof(BarSettings).GetProperties()
            .Where(p => !LiveProperties.Contains(p.Name))
            .Select(p => p.Name + "=" + p.GetValue(Settings));
        return string.Join(";", parts) + $";{string.Join('|', Settings.HiddenMonitors)};{_services.Settings.Language};{HasDockMotion}"; // the latter also depends on the animations of the design
    }

    private void Start()
    {
        if (BarShell.CreatedInThisProcess)
        {
            // The bar ran (or tried to) in this process already; ManagedShell cannot be created twice.
            RequestRestart(TimeSpan.Zero);
            return;
        }
        try
        {
            BarDiagnostics.Begin();
            AdoptWindowsEdgeOnce();
            // After an unexpected end the taskbar is still in our auto-hide state: the saved value is the real one.
            _originalTaskbarState = Settings.SavedExplorerState ?? BarShell.ReadExplorerTaskbarState();
            Settings.SavedExplorerState = _originalTaskbarState;
            _services.SaveSettings();
            // Auto-hide frees the taskbar's space for maximized windows. It must be set before ManagedShell
            // starts (see SetExplorerTaskbarState).
            BarShell.SetExplorerTaskbarState(BarShell.AutoHideState(_originalTaskbarState));
            Shell = new BarShell(_dispatcher, pinnedTrayIcons: null, largeIcons: true);
            ApplyTrayPins();
            Shell.TrayIconsChanged += (_, _) => TrayIconsChanged?.Invoke(this, EventArgs.Empty);
            Shell.WindowsChanged += (_, _) => UpdateEntries();
            Shell.ProgressChanged += (_, window) => UpdateProgress(window);
            Shell.FullScreenChanged += (_, _) => UpdateFullScreen();
            Tray = new TrayViewModel(this, _dispatcher);
            _running = true;
            ImportWindowsPinsOnce();
            Shell.HideExplorerTaskbar = true;
            _styler.SetCrashGuard(true, _originalTaskbarState);
            Rebuild();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            App.LogError(ex);
            Stop();
            // Explorer may still be busy (e.g. right after sign-in): a fresh process tries once more a bit later.
            if (!_isRestart) RequestRestart(TimeSpan.FromSeconds(3));
            else GiveUp(ex);
        }
    }

    private void RequestRestart(TimeSpan delay)
    {
        if (_restartRequested) return;
        _restartRequested = true;
        _services.SaveSettings();
        BarDiagnostics.Write("bar needs a new process: restarting IDX-Menu");
        var timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = delay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            // Still wanted? (The setting may have been switched back in the meantime.)
            if (_services.Settings.Taskbar.Mode == TaskbarMode.IdxBar) RestartRequired?.Invoke(this, EventArgs.Empty);
            else _restartRequested = false;
        };
        timer.Start();
    }

    /// <summary>The bar cannot start: back to the Windows taskbar, with a message.</summary>
    public void GiveUp(Exception ex)
    {
        _services.Settings.Taskbar.Mode = TaskbarMode.Windows;
        _services.SaveSettings();
        Failed?.Invoke(this, Loc.Format("Bar_Failed", ex.GetBaseException().Message));
    }

    /// <summary>IDX-Menu ended while the bar had the Windows taskbar on auto-hide: give it its old state back.</summary>
    private void RestoreExplorerStateIfLeft()
    {
        if (Settings.SavedExplorerState is not { } state) return;
        BarShell.SetExplorerTaskbarState(state);
        Settings.SavedExplorerState = null;
        _services.SaveSettings();
    }

    /// <summary>
    /// The first time the IDX bar starts it goes where the Windows taskbar was (e.g. on the right), unless an
    /// edge was chosen already.
    /// </summary>
    private void AdoptWindowsEdgeOnce()
    {
        if (Settings.AdoptedWindowsEdge) return;
        Settings.AdoptedWindowsEdge = true;
        if (Settings.Edge != BarEdge.Bottom || TaskbarInfo.Primary is not { } windows) return;
        Settings.Edge = windows.Edge switch
        {
            TaskbarEdge.Left => BarEdge.Left,
            TaskbarEdge.Top => BarEdge.Top,
            TaskbarEdge.Right => BarEdge.Right,
            _ => BarEdge.Bottom,
        };
    }

    private void Stop()
    {
        _running = false;
        _rebuildTimer.Stop();
        _titleBars.Dispose();
        _preview.Hide(now: true);
        ClosePopups();
        _looks?.Dispose();
        _looks = null;
        _wallpaper?.Dispose();
        _wallpaper = null;
        foreach (var host in _hosts) host.Dispose();
        _hosts.Clear();
        foreach (var free in _withoutBar) free.Dispose();
        _withoutBar.Clear();
        Tray?.Dispose();
        Tray = null;
        var hadShell = Shell is not null;
        try
        {
            Shell?.Dispose(); // shows the Explorer taskbar again
        }
        finally
        {
            Shell = null;
            // ManagedShell is gone now, so this reaches Explorer (see SetExplorerTaskbarState).
            if (hadShell) BarShell.SetExplorerTaskbarState(_originalTaskbarState);
            if (Settings.SavedExplorerState is not null)
            {
                Settings.SavedExplorerState = null;
                _services.SaveSettings();
            }
            _styler.SetCrashGuard(false, _originalTaskbarState);
        }
    }

    private void ClosePopups()
    {
        _quickSettings?.Close();
        _calendar?.Close();
        _quickSettings = _calendar = null;
        _quickSettingsModel = null;
    }

    /// <summary>
    /// Rebuilds once the changes stop: dragging the height slider or a new monitor raises many of them, and
    /// recreating the bar for each one flickered.
    /// </summary>
    private void RequestRebuild()
    {
        _rebuildTimer.Stop();
        _rebuildTimer.Start();
    }

    /// <summary>Recreates the island windows (layout, monitors or appearance changed).</summary>
    public void Rebuild()
    {
        if (!_running) return;
        _signature = Signature();
        // Their texts were read when they were made; the next click makes them anew.
        if (_popupLanguage != _services.Settings.Language) ClosePopups();
        _popupLanguage = _services.Settings.Language;
        _rebuildTimer.Stop();
        _preview.Hide(now: true);
        // Keep the reserved space of every monitor that stays, so maximized windows do not jump.
        var reservations = new List<WorkAreaReservation>(_withoutBar);
        _withoutBar.Clear();
        foreach (var host in _hosts)
        {
            if (host.DetachReservation() is { } reservation) reservations.Add(reservation);
            host.Dispose();
        }
        _hosts.Clear();

        UpdateLookWatcher();
        var screens = MonitorNames.Of(BarMonitors.All());
        var shown = BarScreens.Shown(Settings, screens.Select(s => s.Id).ToList());
        _mainMonitor = screens.FirstOrDefault(s => shown.Contains(s.Id))?.Monitor.Key ?? 0;
        foreach (var monitor in screens.Where(s => shown.Contains(s.Id)).Select(s => s.Monitor))
        {
            var kept = reservations.Find(r => r.IsFor(monitor));
            if (kept is not null) reservations.Remove(kept);
            if (Settings.Dock) _hosts.Add(new BarHost(this, monitor, BarRole.TopBar, null));
            _hosts.Add(new BarHost(this, monitor, Settings.Dock ? BarRole.Dock : BarRole.Whole, kept));
        }
        // The Windows taskbar is hidden on the monitors without an IDX bar too: free its band there.
        foreach (var monitor in screens.Where(s => !shown.Contains(s.Id)).Select(s => s.Monitor))
        {
            var kept = reservations.Find(r => r.IsFor(monitor));
            if (kept is not null) reservations.Remove(kept);
            var free = kept ?? new WorkAreaReservation(monitor);
            free.Reserve(default);
            _withoutBar.Add(free);
        }
        foreach (var unused in reservations) unused.Dispose();
        Tray?.Refresh();
        UpdateEntries();
        foreach (var host in _hosts) host.Show();
        UpdateFullScreen();
        if (UpdateTitleBars()) UpdateEntries();
        MonitorsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The bars were made anew: other monitors, or other ones with a bar.</summary>
    public event EventHandler? MonitorsChanged;

    private long _mainMonitor;

    /// <summary>The primary monitor, or the first one with a bar when that has none.</summary>
    internal bool IsMain(BarMonitor monitor) => monitor.Key == _mainMonitor;

    // ------------------------------------------------------------------ maximized windows and the slim bar at the top
    private readonly TitleBars _titleBars = new();

    /// <summary>Takes title bars over or gives them back; true when the bars show something else now.</summary>
    private bool UpdateTitleBars()
    {
        var bars = _hosts.Where(h => h.Role == BarRole.TopBar).ToList();
        var onTop = bars.Select(MaximizedWindowOf).Where(w => w != IntPtr.Zero).ToList();
        var changed = _titleBars.Update(onTop, Settings.TakeTitleBars && bars.Count > 0);
        foreach (var bar in bars)
        {
            var window = MaximizedWindowOf(bar);
            if (!_titleBars.IsTaken(window)) window = IntPtr.Zero;
            changed |= bar.ViewModel.Window != window;
            bar.ViewModel.Window = window;
        }
        return changed;
    }

    private IntPtr MaximizedWindowOf(BarHost host) => _looks?.MaximizedWindow(host.Monitor.Handle) ?? IntPtr.Zero;

    /// <summary>The slim bar was pulled: the maximized window below it comes off and hangs on the pointer.</summary>
    internal PulledWindow? PullOffWindow(BarHost host) =>
        MaximizedWindowOf(host) is var window && window != IntPtr.Zero ? _titleBars.PullOff(window) : null;

    internal void UnmaximizeWindow(BarHost host)
    {
        if (MaximizedWindowOf(host) is var window && window != IntPtr.Zero) _titleBars.Unmaximize(window);
    }

    internal void UnmaximizeWindow(IntPtr window) => _titleBars.Unmaximize(window);

    private void UpdateFullScreen()
    {
        if (Shell is null) return;
        foreach (var host in _hosts) host.SetFullScreen(Shell.HasFullScreenApp(host.Monitor.Handle));
        UpdateLoad();
    }

    private void UpdateLoad() => Tray?.Load.Update(Settings.ShowLoad, paused: _hosts.All(h => h.IsFullScreen));

    /// <summary>"Solid while a window is maximized" and the floating bar need the desktop watcher; it only runs for them.</summary>
    private void UpdateLookWatcher()
    {
        if (Settings.Fill != BarFill.Glass)
        {
            _wallpaper?.Dispose();
            _wallpaper = null;
        }
        else if (_wallpaper is null)
        {
            _wallpaper = new WallpaperWatcher(_dispatcher);
            _wallpaper.Refresh += (_, _) =>
            {
                foreach (var host in _hosts) host.RefreshGlass();
            };
        }
        if (Settings.Floating || Settings.Pills || (Settings.OpaqueWhenMaximized && Settings.Fill != BarFill.Solid))
        {
            if (_looks is null)
            {
                _looks = new BarLookWatcher(_dispatcher);
                _looks.Changed += (_, _) =>
                {
                    foreach (var host in _hosts) host.UpdateLook();
                    if (UpdateTitleBars()) UpdateEntries();
                };
                _looks.Start();
            }
        }
        else
        {
            _looks?.Dispose();
            _looks = null;
        }
    }

    /// <summary>
    /// Never while the settings window is in use: a maximized window behind it would keep the bar solid, and choosing
    /// glass or transparent would seem to do nothing.
    /// </summary>
    internal bool HasMaximizedWindow(BarMonitor monitor) =>
        !_settingsInUse && (_looks?.HasMaximizedWindow(monitor.Handle) ?? false);

    /// <summary>The floating bar goes to the screen edge while a window is maximized or reaches its place.</summary>
    internal bool HasWindowAtBar(BarMonitor monitor, ScreenRect floatingBar) =>
        !_settingsInUse && _looks is { } l && (l.HasMaximizedWindow(monitor.Handle) || l.HasWindowIn(floatingBar));

    /// <summary>The settings window got or lost the focus (see <see cref="HasMaximizedWindow"/>).</summary>
    public void SetSettingsInUse(bool inUse)
    {
        if (_settingsInUse == inUse) return;
        _settingsInUse = inUse;
        foreach (var host in _hosts) host.UpdateLook();
    }

    internal bool IsPreviewOpen => _preview.IsOpen;

    /// <summary>The start menu opened (window) or closed (IntPtr.Zero): may change the situation look.</summary>
    public void SetStartMenuOpen(IntPtr menuWindow)
    {
        var monitor = menuWindow == IntPtr.Zero ? IntPtr.Zero : BarMonitors.FromWindow(menuWindow);
        _looks?.SetStartMenuMonitor(monitor);
        foreach (var host in _hosts) host.ViewModel.IsStartOpen = monitor != IntPtr.Zero && host.Monitor.Handle == monitor;
    }

    public void OnDisplayChanged()
    {
        if (_running) RequestRebuild();
    }

    /// <summary>Explorer restarted: hide its new taskbar again.</summary>
    public void OnExplorerRestarted()
    {
        if (!_running || Shell is null) return;
        // The new Explorer comes up with its saved state (auto-hide, set by us): keep the remembered original.
        Shell.HideExplorerTaskbar = false;
        Shell.HideExplorerTaskbar = true;
        Rebuild();
    }

    /// <summary>Appearance (material, colors) changed.</summary>
    /// <param name="force">Windows itself changed its theme: apply the effect again even if the look is the same.</param>
    public void ApplyAppearance(bool force = false)
    {
        UpdateLookWatcher();
        foreach (var host in _hosts) host.ApplyAppearance(force);
    }

    /// <summary>Last resort when IDX-Menu is going down unexpectedly: give the user the Windows taskbar back.</summary>
    public void EmergencyRestore()
    {
        TitleBars.GiveBackLeft();
        try
        {
            if (Shell is not null) Shell.HideExplorerTaskbar = false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Debug.WriteLine(ex);
        }
    }

    // ------------------------------------------------------------------ entries
    private void UpdateEntries()
    {
        if (!_running || Shell is null) return;
        var windows = Shell.Windows();
        Tray?.UpdateDesktopState();
        BarItemsEditor.PlaceStart(Settings.Items, Settings.StartPlacement);
        var showStart = Settings.ShowStartButton && Settings.StartPlacement == BarStartPlacement.WithApps;
        var perMonitor = Settings.OnlyWindowsOfMonitor && _hosts.Count(h => h.HasApps) > 1;
        var active = windows.FirstOrDefault(w => w.IsActive);
        foreach (var host in _hosts)
        {
            if (!host.HasApps)
            {
                // Without its title bar a window shows its title here.
                host.ViewModel.ActiveApp = active is null || active.Monitor != host.Monitor.Key ? null
                    : active.Handle == (long)host.ViewModel.Window ? active.Title : NameOf(active);
                continue;
            }
            var mine = perMonitor ? WindowsFor(host, windows) : windows;
            host.ViewModel.Update(BarModel.Build(Settings.Items, mine, Settings.GroupWindows, showStart));
        }
        _preview.Refresh();
    }

    private void UpdateProgress(long window)
    {
        foreach (var app in _hosts.SelectMany(h => h.ViewModel.Items).SelectMany(i => i.Children.Prepend(i)))
            if (app.Windows.Any(w => w.Handle == window)) app.UpdateProgress();
        _preview.UpdateProgress(window);
    }

    /// <summary>Windows on this monitor; the main bar also takes windows of monitors without a bar.</summary>
    private IReadOnlyList<RunningWindow> WindowsFor(BarHost host, IReadOnlyList<RunningWindow> windows)
    {
        var known = _hosts.Select(h => h.Monitor.Key).ToHashSet();
        return windows.Where(w => w.Monitor == host.Monitor.Key || (IsMain(host.Monitor) && !known.Contains(w.Monitor))).ToList();
    }

    /// <summary>The program of a window, or its title when the program is not known.</summary>
    private string NameOf(RunningWindow window)
    {
        if (window.AppId is { } id && _services.Catalog.Find(id) is { } app) return app.Name;
        if (window.ExePath is not { } path) return window.Title;
        if (_programNames.TryGetValue(path, out var known)) return known ?? window.Title;
        string? name = null;
        try
        {
            name = FileVersionInfo.GetVersionInfo(path).FileDescription;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Debug.WriteLine(ex);
        }
        if (string.IsNullOrWhiteSpace(name)) name = null;
        _programNames[path] = name;
        return name ?? window.Title;
    }

    private readonly Dictionary<string, string?> _programNames = new(StringComparer.OrdinalIgnoreCase);

    internal string TitleOf(BarEntry entry)
    {
        if (entry.Pin?.Title is { Length: > 0 } t) return t;
        var appId = entry.Pin?.AppId ?? entry.Windows.FirstOrDefault()?.AppId;
        if (appId is not null && _services.Catalog.Find(appId) is { } app) return app.Name;
        if (entry.Windows.Count > 0) return entry.Windows[0].Title;
        return entry.Pin?.Path is { } p ? Path.GetFileNameWithoutExtension(p) : string.Empty;
    }

    /// <summary>Shell parsing name and pixel size for the icon of an entry (null = use the window icon).</summary>
    internal (string? Source, int Pixels) IconSourceOf(BarEntry entry)
    {
        var scale = _hosts.Count > 0 ? _hosts.Max(h => h.Monitor.Scale) : 1.0;
        var pixels = IconPixels.LoadSize((int)Math.Round(Settings.IconSize * scale * (HasDockMotion ? 1 + DockWave.FullGrowth : 1)));
        var appId = entry.Pin?.AppId ?? entry.Windows.FirstOrDefault()?.AppId;
        if (appId is not null && _services.Catalog.Find(appId) is { } app) return (app.LaunchTarget, pixels);
        if (entry.Pin?.Path is { } path) return (path, pixels);
        if (entry.Pin?.AppId is { } id && id.Contains('!')) return (@"shell:AppsFolder\" + id, pixels);
        return (null, pixels);
    }

    internal WindowProgress ProgressOf(long handle) => Shell?.ProgressOf(handle) ?? default;

    internal ImageSource? WindowIcon(long handle) => Shell?.IconOf(handle);

    internal Color GroupColor(string? hex)
    {
        if (hex is not null && ColorUtil.TryParse(hex, out var c)) return Color.FromRgb(c.R, c.G, c.B);
        var rgb = _services.Theme.AccentRgb;
        return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    internal IReadOnlyList<BarGroupChoice> GroupChoices(BarButtonViewModel vm) =>
        vm.IsGroup
            ? Array.Empty<BarGroupChoice>()
            : Settings.Items
                .Where(i => i.Kind == BarItemKind.Group && i.Id != vm.Group?.Pin?.Id)
                .Select(i => new BarGroupChoice(i.Id, i.Title ?? Loc.Get("Default_GroupName"), vm))
                .ToList();

    // ------------------------------------------------------------------ actions
    /// <param name="button">The clicked button that opens and closes its window itself; everything else closes them.</param>
    internal void OnClicked(string? button)
    {
        if (button != TrayIslandView.StatusButtonName) _quickSettings?.Leave();
        if (button != TrayIslandView.ClockButtonName) _calendar?.Leave();
        Clicked?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A click on network, volume or battery.</summary>
    internal void ToggleQuickSettings()
    {
        if (!Settings.OwnQuickSettings)
        {
            BarShell.ShowQuickSettings();
            return;
        }
        if (_quickSettings is null)
        {
            _quickSettingsModel = new QuickSettingsViewModel(_dispatcher, () => Settings, _services.SaveSettings) { Floats = () => _services.Settings.Appearance.MakingRoom };
            _quickSettings = Popup("IDX quick settings", new QuickSettingsView(), _quickSettingsModel, (vm, open) => vm.IsQuickSettingsOpen = open);
        }
        Toggle(_quickSettings);
    }

    /// <summary>A click on the clock.</summary>
    internal void ToggleCalendar()
    {
        if (!Settings.OwnCalendar)
        {
            BarShell.ShowNotifications();
            return;
        }
        if (_calendar is null)
        {
            _calendar = Popup("IDX calendar", new CalendarView(),
                new CalendarViewModel(_dispatcher, _services.Calendar, _services.Icons, () => Settings,
                    () => App.Current.ShowSettings(Core.Settings.SettingsPage.Calendar)),
                (vm, open) => vm.IsCalendarOpen = open);
            _calendar.Width = CalendarView.WindowWidth;
        }
        Toggle(_calendar);
    }

    private BarPopupWindow Popup(string title, FrameworkElement view, IBarPopupContent content, Action<BarViewModel, bool> mark)
    {
        var window = new BarPopupWindow(_services, title, view, content);
        window.IsVisibleChanged += (_, e) =>
        {
            foreach (var host in _hosts) mark(host.ViewModel, e.NewValue is true && host == _popupHost);
        };
        return window;
    }

    private BarHost? _popupHost;

    private void Toggle(BarPopupWindow window)
    {
        if (window.IsOpen)
        {
            window.Leave();
            return;
        }
        if (window.HasJustLostFocus) return;
        window.Hide(); // still on its way out: finish that first
        var (x, y) = WindowActivator.CursorPosition();
        if (HostAt(x, y, h => h.HasTray) is not { } host) return;
        _popupHost = host;
        // On the slim bar at the top the clock is in the middle.
        var middle = host.Role == BarRole.TopBar && window == _calendar;
        window.Open(new MenuAnchor(host.Edge, host.BarBounds, host.Monitor.Bounds, middle, IsSolid(host.Monitor))
        {
            AtBeginning = window == _calendar && Settings.ClockAtBeginning, // beside the clock
            Symbol = host.BoundsOf<EdgeButton>(b => b.Name == (window == _calendar ? TrayIslandView.ClockButtonName : TrayIslandView.StatusButtonName)),
        });
    }

    /// <summary>Opens the own quick settings to arrange their buttons.</summary>
    internal void EditQuickSettings()
    {
        if (!Settings.OwnQuickSettings) return;
        if (_quickSettings is not { IsOpen: true }) ToggleQuickSettings();
        if (_quickSettingsModel is { } model) model.IsEditing = true;
    }

    /// <summary>The window of the bar on the monitor with this point that lies below all its others; zero without a bar there.</summary>
    private IntPtr LowestAt(int x, int y) =>
        WindowActivator.LowestOf([.. _hosts.Where(h => h.Monitor.Bounds.Contains(x, y)).SelectMany(h => h.Handles)]);

    private bool IsSolid(BarMonitor monitor) => Settings.OpaqueWhenMaximized && HasMaximizedWindow(monitor);

    /// <summary>The bar on the monitor with this point is solid at the moment because a window is maximized.</summary>
    internal bool IsSolidAt(Point p) => HostAt((int)p.X, (int)p.Y, _ => true) is { } host && IsSolid(host.Monitor);

    public void StartClicked() => StartRequested?.Invoke(this, EventArgs.Empty);

    private BarHost? HostAt(int x, int y, Func<BarHost, bool> wanted) =>
        _hosts.FirstOrDefault(h => wanted(h) && h.Monitor.Bounds.Contains(x, y)) ?? _hosts.FirstOrDefault(wanted);

    /// <summary>Where the menu opens: above the start island of the monitor under the pointer.</summary>
    public MenuAnchor? AnchorAt(int x, int y)
    {
        // With a dock the Start button is between its apps or at the beginning of the slim bar.
        var onTopBar = Settings is { Dock: true, ShowStartButton: true, StartPlacement: BarStartPlacement.Beginning };
        if (HostAt(x, y, h => onTopBar ? h.HasTray : h.HasApps) is not { } host) return null;
        var button = host.StartButtonBounds();
        // Among centered apps the button moves with every opened app; the menu stays in the middle of the bar.
        var start = button is { } b && Settings.Alignment == BarAlignment.Start ? b : host.BarBounds;
        return new MenuAnchor(host.Edge, start, host.Monitor.Bounds, button is not null,
            IsSolid(host.Monitor)) { Symbol = host.BoundsOf<StartIslandView>() };
    }

    internal void Click(BarButtonViewModel vm)
    {
        if (Shell is null || !vm.IsApp) return;
        _preview.Hide();
        var windows = vm.Windows;
        switch (windows.Count)
        {
            case 0:
                Launch(vm);
                break;
            case 1:
                Shell.Click(windows[0].Handle);
                break;
            default:
            {
                // Several windows: cycle through them (like the Windows taskbar with Ctrl+click).
                var active = windows.ToList().FindIndex(w => w.IsActive);
                var next = windows[(active + 1) % windows.Count];
                Shell.Activate(next.Handle);
                break;
            }
        }
    }

    /// <summary>Symbols of the dock grow under the pointer and jump while their app starts.</summary>
    internal bool HasDockMotion => Settings is { Dock: true, DockMotion: true }
        && _services.Settings.Appearance.Animations && System.Windows.SystemParameters.ClientAreaAnimation;

    /// <summary>How far a symbol under the pointer stands out of the dock.</summary>
    internal double DockGrowth => HasDockMotion
        ? Math.Max(0, Settings.IconSize * (1 + DockWave.FullGrowth) + 4 - Settings.Size / 2.0 - Settings.IconSize / 2.0)
        : 0;

    internal void Launch(BarButtonViewModel vm)
    {
        if (!vm.IsRunning)
            foreach (var host in _hosts) host.ViewModel.ShowStarting(vm);
        var pin = vm.Pin;
        var appId = pin?.AppId ?? vm.Windows.FirstOrDefault()?.AppId;
        var path = pin?.Path ?? vm.Windows.FirstOrDefault()?.ExePath;
        if (appId is not null && _services.Catalog.Find(appId) is { } app)
        {
            Launcher.Launch(app);
            _services.Usage.RecordLaunch(app.Id);
        }
        else if (appId is not null && appId.Contains('!')) Launcher.Launch(@"shell:AppsFolder\" + appId);
        else if (path is not null) Launcher.Launch(path);
    }

    internal void TogglePin(BarButtonViewModel vm)
    {
        if (vm.IsPinned && vm.Pin is { } pin) BarItemsEditor.Remove(Settings.Items, pin.Id);
        else PinRunning(vm);
        SaveAndUpdate();
    }

    /// <summary>Pins an app from the start menu.</summary>
    public void PinApp(string appId)
    {
        BarItemsEditor.Pin(Settings.Items, ItemFor(appId));
        SaveAndUpdate();
    }

    /// <summary>Removes an app pinned from the start menu.</summary>
    public void UnpinApp(string appId)
    {
        while (BarItemsEditor.FindSame(Settings.Items, ItemFor(appId)) is { } pin) BarItemsEditor.Remove(Settings.Items, pin.Id);
        SaveAndUpdate();
    }

    public bool IsAppPinned(string appId) => BarItemsEditor.FindSame(Settings.Items, ItemFor(appId)) is not null;

    private BarItem ItemFor(string appId) => BarItem.ForApp(appId, _services.Catalog.Find(appId)?.TargetPath);

    private BarItem PinRunning(BarButtonViewModel vm)
    {
        if (vm.Pin is { } existing) return existing;
        var w = vm.Windows.FirstOrDefault();
        var appId = w?.AppId;
        var app = appId is null ? null : _services.Catalog.Find(appId);
        return BarItemsEditor.Pin(Settings.Items, BarItem.ForApp(app?.Id ?? appId, w?.ExePath ?? app?.TargetPath));
    }

    internal void NewGroup(BarButtonViewModel vm)
    {
        var name = GroupNameDialog.Ask(Loc.Get("Default_GroupName"));
        if (name is null) return;
        var pin = PinRunning(vm);
        BarItemsEditor.CreateGroup(Settings.Items, pin.Id, name, null);
        SaveAndUpdate();
    }

    internal void AddToGroup(BarButtonViewModel vm, string groupId)
    {
        var pin = PinRunning(vm);
        BarItemsEditor.MoveToGroup(Settings.Items, pin.Id, groupId);
        SaveAndUpdate();
    }

    internal void RemoveFromGroup(BarButtonViewModel vm)
    {
        if (vm.Pin is { } pin) BarItemsEditor.MoveOutOfGroup(Settings.Items, pin.Id);
        SaveAndUpdate();
    }

    internal void RenameGroup(BarButtonViewModel vm)
    {
        if (vm.Pin is not { } group) return;
        var name = GroupNameDialog.Ask(group.Title ?? Loc.Get("Default_GroupName"));
        if (name is null) return;
        group.Title = name;
        SaveAndUpdate();
    }

    internal void SetGroupColor(BarButtonViewModel vm, string? hex)
    {
        if (vm.Pin is not { } group) return;
        group.Color = hex;
        SaveAndUpdate();
    }

    internal void Ungroup(BarButtonViewModel vm)
    {
        if (vm.Pin is { } group) BarItemsEditor.Ungroup(Settings.Items, group.Id);
        SaveAndUpdate();
    }

    internal void CloseWindows(BarButtonViewModel vm)
    {
        foreach (var w in vm.Windows) Shell?.Close(w.Handle);
    }

    internal void CloseWindow(long handle) => Shell?.Close(handle);
    internal void ActivateWindow(long handle) => Shell?.Activate(handle);

    /// <summary>Drag and drop: reorder, drop onto an app = new group, drop onto/into a group = add to it.</summary>
    internal void Drop(BarButtonViewModel dragged, BarButtonViewModel? target, bool into)
    {
        var item = PinRunning(dragged);
        if (target is null)
        {
            BarItemsEditor.Move(Settings.Items, item.Id, null);
        }
        else if ((dragged.IsStart || target.IsStart) && target.Pin is { } place)
        {
            // An app out of a group is not at the top level yet: it goes before the Start button.
            if (!BarItemsEditor.MoveToPlaceOf(Settings.Items, item.Id, place.Id) && !dragged.IsStart)
                BarItemsEditor.Move(Settings.Items, item.Id, place.Id);
        }
        else if (target.IsGroup && dragged.IsApp)
        {
            BarItemsEditor.MoveToGroup(Settings.Items, item.Id, target.Pin!.Id);
        }
        else if (into && dragged.IsApp && target.IsApp && !target.InGroup)
        {
            var other = PinRunning(target);
            var group = BarItemsEditor.CreateGroup(Settings.Items, other.Id, Loc.Get("Default_GroupName"), null);
            if (group is not null) BarItemsEditor.MoveToGroup(Settings.Items, item.Id, group.Id);
        }
        else
        {
            // Before a running app that is not pinned = after all pins.
            BarItemsEditor.Move(Settings.Items, item.Id, target.Pin?.Id);
        }
        SaveAndUpdate();
    }

    /// <summary>Puts an item beside another one. Apps that are only running stand after all pins: beside them is the end.</summary>
    internal void Place(BarButtonViewModel dragged, BarButtonViewModel neighbor, bool after)
    {
        var item = PinRunning(dragged);
        if (neighbor.Pin is { } pin) BarItemsEditor.MoveBeside(Settings.Items, item.Id, pin.Id, after);
        else BarItemsEditor.Move(Settings.Items, item.Id, null);
        SaveAndUpdate();
    }

    private void SaveAndUpdate()
    {
        SettingsStore.Sanitize(_services.Settings);
        _services.SaveSettings();
        UpdateEntries();
    }

    /// <summary>Imports the Windows taskbar pins the first time the IDX bar starts.</summary>
    private void ImportWindowsPinsOnce()
    {
        if (Settings.ImportedWindowsPins) return;
        Settings.ImportedWindowsPins = true;
        try
        {
            ImportWindowsPins();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            App.LogError(ex); // the bar works without the old pins
        }
    }

    /// <summary>Adds the pins of the Windows taskbar (skips apps that are pinned already).</summary>
    public int ImportWindowsPins()
    {
        var added = 0;
        foreach (var pin in TaskbarPinImport.Read())
        {
            var app = (pin.AppUserModelId is null ? null : _services.Catalog.Find(pin.AppUserModelId))
                      ?? _services.Catalog.Apps.FirstOrDefault(a =>
                          (pin.TargetPath is not null && string.Equals(a.TargetPath, pin.TargetPath, StringComparison.OrdinalIgnoreCase))
                          || string.Equals(a.Name, pin.Title, StringComparison.CurrentCultureIgnoreCase));
            var item = BarItem.ForApp(app?.Id ?? pin.AppUserModelId, pin.TargetPath ?? app?.TargetPath ?? pin.LinkPath,
                app is null ? pin.Title : null);
            var before = Settings.Items.Count + Settings.Items.Sum(i => i.Children?.Count ?? 0);
            BarItemsEditor.Pin(Settings.Items, item);
            if (Settings.Items.Count + Settings.Items.Sum(i => i.Children?.Count ?? 0) > before) added++;
        }
        SaveAndUpdate();
        return added;
    }

    // ------------------------------------------------------------------ preview
    internal void HoverEnter(BarButtonViewModel vm, FrameworkElement element)
    {
        if (Settings.Previews && vm.Windows.Count > 0) _preview.ScheduleShow(vm, element);
    }

    internal void HidePreview() => _preview.Hide();

    internal void HoverLeave() => _preview.ScheduleHide();

    public void OpenSettings() => App.Current.ShowSettings(Core.Settings.SettingsPage.Taskbar);

    public void Dispose()
    {
        if (_running) Stop();
        _preview.Dispose();
    }
}
