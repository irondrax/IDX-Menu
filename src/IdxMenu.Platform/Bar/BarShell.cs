using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using ManagedShell;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using ManagedShell.WindowsTasks;
using ManagedShell.WindowsTray;
using MsNative = ManagedShell.Interop.NativeMethods;
using MsNotifyIcon = ManagedShell.WindowsTray.NotifyIcon;

namespace IdxMenu.Platform.Bar;

public enum TrayMouseAction { Enter, Leave, Move, Down, Up }

/// <summary>
/// The shell services of the IDX bar: running windows, notification area icons and hiding the Explorer taskbar.
/// Wraps ManagedShell (Apache-2.0) – the only place that talks to it, so it is only loaded while the IDX bar is on.
/// Create and use on the UI thread.
/// </summary>
public sealed class BarShell : IDisposable
{
    private readonly ShellManager _shell;
    private readonly ICollectionView _windows;
    private readonly HashSet<ApplicationWindow> _observed = new();
    private readonly Dictionary<long, ApplicationWindow> _byHandle = new();
    private readonly DesktopToggle _desktop = new();
    private readonly DispatcherTimer _debounce;
    private readonly Dispatcher _dispatcher;
    private bool _changedNow;
    private readonly SecondaryTaskbarHider _secondaryTaskbars = new();
    private bool _disposed;

    /// <summary>
    /// Raised (UI thread) when windows open, close, change title, state or monitor. What the marks show comes at once;
    /// titles and icons, which some apps change all the time, are collected for a moment.
    /// </summary>
    public event EventHandler? WindowsChanged;

    /// <summary>The progress of a window (its handle); apart from the rest because it changes all the time.</summary>
    public event EventHandler<long>? ProgressChanged;

    /// <summary>
    /// ManagedShell works only once per process: its TasksService registers the WPF property "Windows" for every
    /// instance, so a second ShellManager throws ("already registered by 'TasksService'"). Once this is set, starting
    /// the bar again needs a new IDX-Menu process.
    /// </summary>
    public static bool CreatedInThisProcess { get; private set; }

    public BarShell(Dispatcher dispatcher, IEnumerable<string>? pinnedTrayIcons, bool largeIcons)
    {
        _dispatcher = dispatcher;
        // Set first: even a constructor that fails later may have registered the property already.
        CreatedInThisProcess = true;
        EnvironmentHelper.IsAppRunningAsShell = false;

        var config = ShellManager.DefaultShellConfig;
        config.EnableTasksService = true;
        config.AutoStartTasksService = true;
        config.MultiMonAwareTasksService = true;
        config.TaskIconSize = largeIcons ? IconSize.Large : IconSize.Small;
        config.EnableTrayService = true;
        config.AutoStartTrayService = true;
        if (pinnedTrayIcons is not null) config.PinnedNotifyIcons = pinnedTrayIcons.ToArray();
        _shell = new ShellManager(config);
        CorrectHiddenState(_shell.TrayService);
        FilterIcons(_shell.NotificationArea.PinnedIcons, TrayPlace.End);
        FilterIcons(_shell.NotificationArea.UnpinnedIcons, TrayPlace.Hidden);
        _beginningIcons = new ListCollectionView(_shell.NotificationArea.TrayIcons)
        {
            IsLiveFiltering = true,
            LiveFilteringProperties = { nameof(MsNotifyIcon.IsHidden) },
        };
        FilterIcons(_beginningIcons, TrayPlace.Beginning);

        _debounce = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(50) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            if (!_disposed) WindowsChanged?.Invoke(this, EventArgs.Empty);
        };

        _shell.FullScreenHelper.FullScreenApps.CollectionChanged += OnFullScreenAppsChanged;
        _windows = _shell.Tasks.GroupedWindows;
        if (_windows is INotifyCollectionChanged changes) changes.CollectionChanged += OnWindowsCollectionChanged;
        SyncObserved();
    }

    // ------------------------------------------------------------------ windows
    /// <summary>The windows that belong on a taskbar, in the order they were opened.</summary>
    public IReadOnlyList<RunningWindow> Windows()
    {
        var result = new List<RunningWindow>();
        foreach (var item in _windows)
        {
            if (item is not ApplicationWindow w || !w.ShowInTaskbar) continue;
            result.Add(new RunningWindow(
                w.Handle.ToInt64(),
                w.Title ?? string.Empty,
                RunningWindow.AppIdOf(w.AppUserModelID, w.WinFileName),
                string.IsNullOrEmpty(w.WinFileName) ? null : w.WinFileName,
                w.HMonitor.ToInt64(),
                w.State == ApplicationWindow.WindowState.Active,
                w.IsMinimized,
                w.State == ApplicationWindow.WindowState.Flashing));
        }
        return result;
    }

    /// <summary>The window icon (loaded by ManagedShell in the configured size).</summary>
    public ImageSource? IconOf(long handle) => _byHandle.TryGetValue(handle, out var w) ? w.Icon : null;

    public WindowProgress ProgressOf(long handle) =>
        _byHandle.TryGetValue(handle, out var w) ? WindowProgress.From((int)w.ProgressState, w.ProgressValue) : default;

    /// <summary>Taskbar click: minimizes the active window, otherwise restores and activates it.</summary>
    public void Click(long handle)
    {
        if (!_byHandle.TryGetValue(handle, out var w)) return;
        if (w.State == ApplicationWindow.WindowState.Active && !w.IsMinimized && w.CanMinimize) w.Minimize();
        else w.BringToFront();
    }

    public void Activate(long handle)
    {
        if (_byHandle.TryGetValue(handle, out var w)) w.BringToFront();
    }

    public void Minimize(long handle)
    {
        if (_byHandle.TryGetValue(handle, out var w) && w.CanMinimize) w.Minimize();
    }

    public void Close(long handle)
    {
        if (_byHandle.TryGetValue(handle, out var w)) _shell.TasksService.CloseWindow(w);
    }

    private void OnWindowsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SyncObserved();
        ChangedNow();
    }

    private void SyncObserved()
    {
        var current = new HashSet<ApplicationWindow>(_windows.Cast<object>().OfType<ApplicationWindow>());
        foreach (var gone in _observed.Where(w => !current.Contains(w)).ToList())
        {
            gone.PropertyChanged -= OnWindowPropertyChanged;
            _observed.Remove(gone);
        }
        foreach (var added in current.Where(w => !_observed.Contains(w)))
        {
            added.PropertyChanged += OnWindowPropertyChanged;
            _observed.Add(added);
        }
        _byHandle.Clear();
        foreach (var w in current) _byHandle[w.Handle.ToInt64()] = w;
    }

    private void OnWindowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ApplicationWindow.State):
            case nameof(ApplicationWindow.IsMinimized):
            case nameof(ApplicationWindow.HMonitor):
            case nameof(ApplicationWindow.ShowInTaskbar):
                ChangedNow();
                break;
            case nameof(ApplicationWindow.Title):
            case nameof(ApplicationWindow.Icon):
            case nameof(ApplicationWindow.AppUserModelID):
            case null:
                Changed();
                break;
            case nameof(ApplicationWindow.ProgressState):
            case nameof(ApplicationWindow.ProgressValue):
                if (!_disposed && sender is ApplicationWindow w) ProgressChanged?.Invoke(this, w.Handle.ToInt64());
                break;
        }
    }

    /// <summary>One update for all that changes together: a switch of windows changes the old and the new one.</summary>
    private void ChangedNow()
    {
        if (_changedNow) return;
        _changedNow = true;
        _dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            _changedNow = false;
            _debounce.Stop(); // this update covers it
            if (!_disposed) WindowsChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private void Changed()
    {
        if (!_debounce.IsEnabled) _debounce.Start();
    }

    // ------------------------------------------------------------------ notification area
    /// <summary>Icons always shown in the tray (bind Icon / Title).</summary>
    public IEnumerable PinnedTrayIcons => _shell.NotificationArea.PinnedIcons;

    /// <summary>Icons at the beginning of the bar, before the clock there.</summary>
    public IEnumerable BeginningTrayIcons => _beginningIcons;

    /// <summary>Icons behind the "show hidden icons" arrow.</summary>
    public IEnumerable HiddenTrayIcons => _shell.NotificationArea.UnpinnedIcons;

    /// <summary>Leaves out the volume, network and battery icon of Windows, because the bar shows its own.</summary>
    public bool HideStatusIcons
    {
        get => _hideStatusIcons;
        set
        {
            if (_hideStatusIcons == value) return;
            _hideStatusIcons = value;
            _shell.NotificationArea.PinnedIcons?.Refresh();
            _shell.NotificationArea.UnpinnedIcons?.Refresh();
        }
    }

    private bool _hideStatusIcons;

    private enum TrayPlace { Hidden, Beginning, End }

    private readonly ListCollectionView _beginningIcons;
    private HashSet<string> _pinnedKeys = [], _beginningKeys = [];

    /// <summary>The icons that stand on the bar (<see cref="TrayPins.Key"/>); the others are behind the arrow.</summary>
    /// <param name="beginning">Which of them stand at the beginning of the bar.</param>
    public void SetTrayPins(IEnumerable<TrayPin> pins, IEnumerable<string> beginning)
    {
        var keys = pins.Select(p => p.Key).ToHashSet();
        var first = beginning.Where(keys.Contains).ToHashSet();
        if (keys.SetEquals(_pinnedKeys) && first.SetEquals(_beginningKeys)) return;
        (_pinnedKeys, _beginningKeys) = (keys, first);
        _beginningIcons.Refresh();
        _shell.NotificationArea.PinnedIcons?.Refresh();
        _shell.NotificationArea.UnpinnedIcons?.Refresh();
    }

    /// <summary>App icons came or went, or moved between the bar and the small window.</summary>
    public event EventHandler? TrayIconsChanged;

    /// <summary>
    /// The filter of ManagedShell is replaced: it recognizes icons by path and text, which change with every update of
    /// the app. The status icons of Windows always belong on the bar, unless it shows its own symbols for them.
    /// </summary>
    private void FilterIcons(ICollectionView? icons, TrayPlace place)
    {
        if (icons is null) return;
        icons.Filter = item => item is MsNotifyIcon { IsHidden: false } icon
                               && (SystemTrayIcons.IsStatusIcon(icon.GUID)
                                   ? place == TrayPlace.End && !_hideStatusIcons
                                   : place == PlaceOf(KeyOf(icon)));
        if (icons is INotifyCollectionChanged changes) changes.CollectionChanged += (_, _) => TrayIconsChanged?.Invoke(this, EventArgs.Empty);
    }

    private TrayPlace PlaceOf(string? key) =>
        key is null || !_pinnedKeys.Contains(key) ? TrayPlace.Hidden
        : _beginningKeys.Contains(key) ? TrayPlace.Beginning : TrayPlace.End;

    private static string? KeyOf(MsNotifyIcon icon) => TrayPins.Key(icon.GUID, icon.Path);

    /// <summary>The app icons to choose from, one per <see cref="TrayPins.Key"/>, without the status icons of Windows.</summary>
    public IReadOnlyList<(TrayPin Pin, ImageSource? Icon)> AppTrayIcons() =>
        _shell.NotificationArea.TrayIcons
            .Where(i => !i.IsHidden && !SystemTrayIcons.IsStatusIcon(i.GUID))
            .Select(i => (Pin: PinOf(i), i.Icon))
            .Where(i => i.Pin is not null)
            .DistinctBy(i => i.Pin!.Key)
            .Select(i => (i.Pin!, (ImageSource?)i.Icon))
            .ToList();

    /// <summary>How to remember a tray icon (an item of <see cref="PinnedTrayIcons"/>); null for those that cannot be moved.</summary>
    public static TrayPin? PinOf(object? item)
    {
        if (item is not MsNotifyIcon icon || SystemTrayIcons.IsStatusIcon(icon.GUID) || KeyOf(icon) is not { } key) return null;
        return new TrayPin(key, TrayPins.Name(icon.Title, Description(icon.Path), icon.Path));
    }

    private static string? Description(string? path)
    {
        try
        {
            return string.IsNullOrEmpty(path) ? null : System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription;
        }
        catch (Exception ex) when (ex is System.IO.IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null; // the app was removed or updated meanwhile
        }
    }

    /// <summary>
    /// ManagedShell ignores the mask of the icon state and so hides icons that Windows shows. Each message is put right
    /// before ManagedShell reads it. Apps are only heard once the UI thread is free again, so none is missed.
    /// </summary>
    private static void CorrectHiddenState(TrayService tray)
    {
        var field = typeof(TrayService).GetField("trayDelegate", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(tray) is not SystrayDelegate original)
        {
            ErrorSink.Log(new MissingFieldException(nameof(TrayService), "trayDelegate"));
            return;
        }
        field.SetValue(tray, new SystrayDelegate((message, data) =>
        {
            if ((data.uFlags & MsNative.NIF.STATE) != 0)
            {
                if (SystemTrayIcons.HiddenState(data.dwState, data.dwStateMask) is { } hidden) data.dwState = hidden ? 1 : 0;
                else data.uFlags &= ~MsNative.NIF.STATE;
            }
            return original(message, data);
        }));
    }

    public bool TrayFailed => _shell.NotificationArea.IsFailed;

    /// <summary>Forwards mouse input on a tray icon (an item of <see cref="PinnedTrayIcons"/>) to its app.</summary>
    /// <param name="placement">Icon rectangle in physical screen pixels (used by apps to place their menus).</param>
    public static void TrayMouse(object icon, TrayMouseAction action, MouseButton button, ScreenRect placement)
    {
        if (icon is not MsNotifyIcon n) return;
        var position = MouseHelper.GetCursorPositionParam();
        var doubleClick = (int)NativeMethods.GetDoubleClickTime();
        switch (action)
        {
            case TrayMouseAction.Enter:
                n.Placement = new MsNative.Rect { Left = placement.Left, Top = placement.Top, Right = placement.Width, Bottom = placement.Height };
                n.IconMouseEnter(position);
                break;
            case TrayMouseAction.Leave: n.IconMouseLeave(position); break;
            case TrayMouseAction.Move: n.IconMouseMove(position); break;
            case TrayMouseAction.Down: n.IconMouseDown(button, position, doubleClick); break;
            case TrayMouseAction.Up: n.IconMouseUp(button, position, doubleClick); break;
        }
    }

    /// <summary>Brings the window the app of this icon opens next beside the bar, if it opens at the wrong edge.</summary>
    public static void WatchWindowOf(object icon, BarEdge edge, double thickness, ScreenRect placement)
    {
        if (icon is MsNotifyIcon n) TrayWindowPlacer.Watch(n.HWnd, edge, thickness, placement);
    }

    /// <summary>Tells apps where the bar is (answers ABM_GETTASKBARPOS for menus and toasts).</summary>
    public void SetBarPosition(BarEdge edge, ScreenRect rect)
    {
        _shell.NotificationArea.SetTrayHostSizeData(new ManagedShell.WindowsTray.TrayHostSizeData
        {
            edge = edge switch
            {
                BarEdge.Top => MsNative.ABEdge.ABE_TOP,
                BarEdge.Left => MsNative.ABEdge.ABE_LEFT,
                BarEdge.Right => MsNative.ABEdge.ABE_RIGHT,
                _ => MsNative.ABEdge.ABE_BOTTOM,
            },
            rc = new MsNative.Rect { Left = rect.Left, Top = rect.Top, Right = rect.Right, Bottom = rect.Bottom },
        });
    }

    // ------------------------------------------------------------------ full screen apps
    /// <summary>Raised when a full screen app (game, video) appears or goes away.</summary>
    public event EventHandler? FullScreenChanged;

    /// <summary>True when a full screen app covers the monitor: the bar hides there.</summary>
    public bool HasFullScreenApp(IntPtr monitor) =>
        _shell.FullScreenHelper.FullScreenApps.Any(a => BarMonitors.FromWindow(a.hWnd) == monitor);

    private void OnFullScreenAppsChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        FullScreenChanged?.Invoke(this, EventArgs.Empty);

    // ------------------------------------------------------------------ Explorer taskbar
    /// <summary>Hides the Windows taskbar (and frees its screen space) while the IDX bar is shown.</summary>
    public bool HideExplorerTaskbar
    {
        get => _shell.ExplorerHelper.HideExplorerTaskbar;
        set
        {
            if (!value) _secondaryTaskbars.Stop(); // before they are shown again
            _shell.ExplorerHelper.HideExplorerTaskbar = value;
            if (value) _secondaryTaskbars.Start();
        }
    }

    /// <summary>ABS_* state (auto-hide / always on top) of the Explorer taskbar, read before hiding it.</summary>
    public static int ReadExplorerTaskbarState()
    {
        var data = new NativeMethods.APPBARDATA
        {
            cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.APPBARDATA>(),
            hWnd = Taskbar.WindowInfo.FindExplorerTray(),
        };
        return (int)NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref data).ToInt64();
    }

    /// <summary>
    /// Sets the ABS_* state of the Explorer taskbar directly. Call it only while no <see cref="BarShell"/> exists:
    /// ManagedShell's own Shell_TrayWnd receives app bar messages while it runs and does not pass this one on to
    /// Explorer in a way it accepts – the taskbar then never switches to auto-hide and keeps its space reserved.
    /// </summary>
    public static void SetExplorerTaskbarState(int state)
    {
        var explorer = Taskbar.WindowInfo.FindExplorerTray();
        if (explorer == IntPtr.Zero) return;
        var data = new NativeMethods.APPBARDATA
        {
            cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.APPBARDATA>(),
            hWnd = explorer,
            lParam = (IntPtr)state,
        };
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETSTATE, ref data);
        BarDiagnostics.Write($"Explorer taskbar state set to {state}; now {ReadExplorerTaskbarState()}; {BarDiagnostics.TaskbarState()}");
    }

    /// <summary>Auto-hide keeps the always-on-top flag of the original state.</summary>
    public static int AutoHideState(int original) => NativeMethods.ABS_AUTOHIDE | (original & NativeMethods.ABS_ALWAYSONTOP);

    // ------------------------------------------------------------------ system flyouts
    public static void ShowQuickSettings()
    {
        if (!WindowsFlyout.WasClosed(WindowsFlyoutKind.QuickSettings)) ShellHelper.ShowActionCenter();
    }

    public static void ShowNotifications()
    {
        if (!WindowsFlyout.WasClosed(WindowsFlyoutKind.Notifications)) ShellHelper.ShowNotificationCenter();
    }

    /// <summary>Shows the desktop; asked again, the windows come back as they were.</summary>
    public Task ToggleDesktop() => _desktop.Toggle(AppWindows());

    /// <summary>True when <see cref="ToggleDesktop"/> would bring windows back.</summary>
    public bool IsDesktopShown() => _desktop.HasHidden && _desktop.IsShown(AppWindows());

    private HashSet<IntPtr> AppWindows() => Windows().Select(w => (IntPtr)w.Handle).ToHashSet();

    public static void StartTaskManager() => ShellHelper.StartTaskManager();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _debounce.Stop();
        _shell.FullScreenHelper.FullScreenApps.CollectionChanged -= OnFullScreenAppsChanged;
        if (_windows is INotifyCollectionChanged changes) changes.CollectionChanged -= OnWindowsCollectionChanged;
        foreach (var w in _observed) w.PropertyChanged -= OnWindowPropertyChanged;
        _observed.Clear();
        try
        {
            HideExplorerTaskbar = false;
        }
        finally
        {
            _shell.Dispose();
        }
    }
}
