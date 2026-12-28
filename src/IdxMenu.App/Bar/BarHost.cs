using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Bar;

/// <summary>
/// The IDX bar on one monitor: one window over the whole screen edge, positioned with <see cref="BarLayout"/>,
/// plus the reserved screen edge, auto-hide, full screen handling and its own look (see <see cref="BarAppearance"/>).
/// </summary>
internal sealed class BarHost : IDisposable
{
    private static readonly TimeSpan FloatTime = TimeSpan.FromMilliseconds(180);
    /// <summary>The pills have a longer way to go than a bar in one piece.</summary>
    private static readonly TimeSpan PillTime = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan DockTime = TimeSpan.FromMilliseconds(260);

    private readonly BarController _bar;
    private readonly Dictionary<IslandKind, IslandWindow> _windows = new();
    /// <summary>
    /// Floating bar only: paints the bar, below the window with the content. That one is transparent and reaches to
    /// the screen edge, so the gap belongs to the buttons too.
    /// </summary>
    private readonly IslandWindow? _panel;
    /// <summary>Pill design only: paints the pills instead of <see cref="_panel"/>.</summary>
    private readonly PaneWindow? _panes;
    private readonly BarPanel _content;
    /// <summary>Dock only: as good as invisible, but takes the mouse on the dock and up to the screen edge.</summary>
    private readonly Border? _mouseArea;
    private readonly DockMotion? _motion;
    private double _float; // 0 = at the screen edge, 1 = floating; dock: 0 = beyond the edge, 1 = in its place
    private readonly double _gap; // around the floating bar; pills may also stay at the screen edge
    private bool _floating;
    private double _floatFrom;
    private Stopwatch? _floatClock;
    private double _tint, _tintFrom; // strength of the color of the pills
    private WorkAreaReservation? _reservation;
    private readonly DispatcherTimer _layoutTimer;
    private readonly DispatcherTimer? _autoHideTimer;
    private TaskbarLook? _look;
    private bool? _darkText;
    private bool _rounded;
    private bool _hidden;
    private bool _covered; // dock: a window is maximized or touches it
    private bool _fullScreen;
    private DateTime? _leftAt;
    private readonly List<LayoutRect> _otherMonitors = [];
    private (int X, int Y) _pointer;
    private bool _disposed;

    /// <param name="reservation">
    /// The reserved screen edge of the bar this one replaces. Reusing it keeps the space reserved meanwhile;
    /// releasing and reserving it again made every maximized window jump.
    /// </param>
    public BarHost(BarController bar, BarMonitor monitor, BarRole role, WorkAreaReservation? reservation)
    {
        _bar = bar;
        Monitor = monitor;
        ViewModel = new BarViewModel(bar, monitor, role);
        var s = bar.Settings;

        // Always one window over the whole edge. (Islands and dock resized themselves with their content, which
        // made them flicker; they were removed.)
        var vertical = ViewModel.IsVertical;
        FrameworkElement start = role == BarRole.Dock ? new Border() : new StackPanel
        {
            Orientation = ViewModel.Orientation,
            Children =
            {
                new StartIslandView
                {
                    DataContext = ViewModel,
                    Visibility = s.ShowStartButton && s.StartPlacement == BarStartPlacement.Beginning ? Visibility.Visible : Visibility.Collapsed,
                },
                new LoadView { DataContext = ViewModel },
            },
        };
        // After the Start button, which keeps the corner.
        if (role == BarRole.Whole && s.ClockAtBeginning) ((StackPanel)start).Children.Insert(1, new ClockView { DataContext = ViewModel });
        if (role == BarRole.Whole) ((StackPanel)start).Children.Insert(1, new TrayIslandView { DataContext = ViewModel, OnlyBeginning = true });
        if (role == BarRole.TopBar) ((StackPanel)start).Children.Add(new ActiveAppView { DataContext = ViewModel });
        var apps = new AppsIslandView { DataContext = ViewModel };
        _content = new BarPanel(
            start,
            role == BarRole.TopBar ? new TopClockView { DataContext = ViewModel } : apps,
            role switch
            {
                BarRole.Dock => new Border(),
                BarRole.TopBar => TrayWithWindowButtons(),
                _ => new TrayIslandView { DataContext = ViewModel, HasClock = !s.ClockAtBeginning },
            },
            vertical, role == BarRole.TopBar ? BarAlignment.Center : s.Alignment, s.Pills ? BarPills.PartGap : 0);
        if (role == BarRole.Dock)
        {
            _mouseArea = new Border { Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
            Add(IslandKind.All, new Grid { Children = { _mouseArea, _content } });
            if (bar.HasDockMotion)
            {
                _motion = new DockMotion(_windows[IslandKind.All], apps, ViewModel, RoomForDock);
                _motion.Changed += (_, _) => ShowPills();
            }
        }
        else Add(IslandKind.All, _content);
        if (role == BarRole.TopBar)
        {
            foreach (var window in _windows.Values)
            {
                window.PullOff = () => _bar.PullOffWindow(this);
                window.DoubleClicked += (_, _) => _bar.UnmaximizeWindow(this);
            }
        }
        _gap = s.Floating ? BarFloating.Gap : 0;
        if ((s.Floating || s.Pills) && role != BarRole.TopBar)
        {
            if (s.Pills || s.Dock) _panes = PaneWindow.Create();
            if (_panes is null && s.Floating) _panel = new IslandWindow(new Border(), ViewModel);
            if (_panes is not null) _content.PartsChanged += (_, _) => ShowPills();
            _floating = IsDock || !bar.HasWindowAtBar(monitor, ToPixels(FloatingRect(1), monitor.Scale, monitor.Bounds));
            _covered = IsDock && bar.HasMaximizedWindow(monitor);
            _float = _floating && !_covered ? 1 : 0;
        }
        PlaceContent(_float);

        // Also without reserved space for the bar: the band of the hidden Windows taskbar must be freed.
        // The slim bar at the top leaves that to the dock of its monitor: a monitor has only one work area.
        if (role != BarRole.TopBar)
        {
            _reservation = reservation ?? new WorkAreaReservation(monitor);
            _reservation.GapChanged += OnGapChanged;
        }

        _layoutTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(30) };
        _layoutTimer.Tick += (_, _) =>
        {
            _layoutTimer.Stop();
            Relayout();
        };

        if (IsDock || HidesItself)
        {
            _hidden = HidesItself || _covered;
            if (_hidden && IsDock) _float = 0;
            _otherMonitors.AddRange(BarMonitors.All().Where(m => m.Handle != monitor.Handle).Select(m => Rect(m.Bounds)));
            _pointer = WindowActivator.CursorPosition();
            _autoHideTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = LookTime };
            _autoHideTimer.Tick += (_, _) => CheckAutoHide();
        }

        ApplyAppearance();
    }

    public BarMonitor Monitor { get; }
    public BarViewModel ViewModel { get; }
    public BarRole Role => ViewModel.Role;
    public BarEdge Edge => ViewModel.Edge;
    public bool HasApps => Role != BarRole.TopBar;
    public bool HasTray => Role != BarRole.Dock;
    /// <summary>The slim bar at the top always stays: there is the clock.</summary>
    private bool HidesItself => _bar.Settings.AutoHide && Role != BarRole.TopBar;
    /// <summary>The dock never becomes a bar: it goes away while a window needs its place.</summary>
    private bool IsDock => Role == BarRole.Dock;
    /// <summary>Screen rectangle of the whole bar (all islands).</summary>
    public ScreenRect BarBounds { get; private set; }

    private StackPanel TrayWithWindowButtons()
    {
        // The buttons go into the corner of the screen, where they can be hit without aiming.
        var buttons = new WindowButtonsView { DataContext = ViewModel, Margin = new Thickness(0, 0, -Padding, 0) };
        buttons.SetBinding(UIElement.VisibilityProperty,
            new Binding(nameof(BarViewModel.HasWindow)) { Converter = new BooleanToVisibilityConverter() });
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { new TrayIslandView { DataContext = ViewModel, HasClock = false }, buttons },
        };
    }

    private void Add(IslandKind kind, FrameworkElement content)
    {
        var window = new IslandWindow(content, ViewModel, perPixel: IsDock);
        window.Resources["Bar.EdgeReach"] = EdgeReach.For(Edge);
        window.SettingsRequested += (_, _) => _bar.OpenSettings();
        window.Clicked += (_, button) => _bar.OnClicked(button);
        window.TaskManagerRequested += (_, _) => BarShell.StartTaskManager();
        window.DpiChanged += (_, _) => RequestLayout();
        _windows[kind] = window;
    }

    public void Show()
    {
        _panel?.Show();
        foreach (var w in _windows.Values) w.Show();
        ApplyAppearance(force: true); // showing a window can reset the effect set before
        Relayout();
        if (IsDock) UpdateCovered(); // only now its size is known
        if (HidesItself || _covered) _autoHideTimer?.Start();
    }

    public void RequestLayout()
    {
        if (_disposed) return;
        _layoutTimer.Stop();
        _layoutTimer.Start();
    }

    // ------------------------------------------------------------------ appearance
    /// <summary>
    /// Gives the windows the bar's own look (glass, solid or transparent in its color). Only touches DWM when the
    /// look really changed: every click in the settings calls this, and re-applying the effect makes it flicker.
    /// </summary>
    /// <param name="force">Apply again even if unchanged (Windows may have reset the effect, e.g. on a theme change).</param>
    public void ApplyAppearance(bool force = false)
    {
        var s = _bar.Settings;
        ApplySpacing(s);
        var look = BarAppearance.LookFor(s, _bar.HasMaximizedWindow(Monitor));
        var dark = BarAppearance.IsDarkSurface(s);
        var rounded = _panel is not null && _floating;
        if (!force && _look == look && _darkText == !dark && _rounded == rounded)
        {
            ShowPills(); // their corners may have changed
            return;
        }
        if (_look is null) _tint = look.A;
        _rounded = rounded;
        _look = ViewModel.Look = look;
        _darkText = !dark;
        _panel?.ApplyMaterial(look, dark, rounded);
        var content = _panel is null && _panes is null ? look : Invisible;
        foreach (var w in _windows.Values) w.ApplyMaterial(content, dark);
        if (_floatClock is null) _tint = look.A; // otherwise it fades while the pills move
        ShowPills();
    }

    /// <summary>The desktop background changed: glass shows the old one until its window moves.</summary>
    public void RefreshGlass()
    {
        if (_disposed || _hidden || _fullScreen || _floatClock is not null || _look?.Effect != TaskbarEffect.Acrylic) return;
        if (_panes is not null) WindowActivator.RefreshBlur(_panes.Handle);
        else if (_panel is not null) WindowActivator.RefreshBlur(_panel.Handle);
        else foreach (var w in _windows.Values) WindowActivator.RefreshBlur(w.Handle);
    }

    /// <summary>The distances between the symbols, as resources, so a change needs no new windows.</summary>
    private void ApplySpacing(BarSettings s)
    {
        var half = s.AppSpacing / 2.0;
        var margin = ViewModel.IsVertical ? new Thickness(0, half, 0, half) : new Thickness(half, 0, half, 0);
        // Along the bar a cell is the 16 px symbol plus the distance; on a vertical bar a little more, it looks tighter there.
        var (width, height) = ViewModel.IsVertical ? (28.0, 20.0 + s.TraySpacing) : (16.0 + s.TraySpacing, Math.Min(32.0, BarThickness));
        foreach (var w in _windows.Values)
        {
            Set(w, "Bar.AppMargin", margin);
            Set(w, "Bar.TrayCellWidth", width);
            Set(w, "Bar.TrayCellHeight", height);
        }

        static void Set(Window window, string key, object value)
        {
            if (!value.Equals(window.Resources[key])) window.Resources[key] = value;
        }
    }

    private static readonly TaskbarLook Invisible = new(TaskbarEffect.Clear, 0, 0, 0, 0, false);

    /// <summary>
    /// A window was maximized, moved or restored somewhere: the bar may switch between its look and solid, and between
    /// floating and the screen edge.
    /// </summary>
    public void UpdateLook()
    {
        UpdateFloating();
        ApplyAppearance();
    }

    // ------------------------------------------------------------------ floating
    private void UpdateFloating()
    {
        if ((_panel is null && _panes is null) || _disposed) return;
        if (IsDock)
        {
            UpdateCovered();
            return;
        }
        var floating = !_bar.HasWindowAtBar(Monitor, ToPixels(FloatingRect(1), Monitor.Scale, Monitor.Bounds));
        if (floating == _floating) return;
        _floating = floating;
        MoveFloating();
    }

    private void UpdateCovered()
    {
        var covered = _bar.HasWindowAtBar(Monitor, DockBounds);
        if (covered == _covered) return;
        _covered = covered;
        if (HidesItself) return; // hides and comes back by itself anyway
        _leftAt = null;
        if (!covered)
        {
            _autoHideTimer?.Stop();
            Hide(false);
            return;
        }
        _pointer = WindowActivator.CursorPosition();
        if (!IsBusy) Hide(true);
        _autoHideTimer?.Start();
    }

    /// <summary>The dock itself (physical pixels) at its place.</summary>
    private ScreenRect DockBounds =>
        ToPixels(BarPills.Dock(Edge, MonitorRect, BarThickness, AppsSpan(1), 1), Monitor.Scale, Monitor.Bounds);

    private void Hide(bool hidden)
    {
        if (_hidden == hidden) return;
        _hidden = hidden;
        if (!IsDock)
        {
            Relayout();
            return;
        }
        MoveFloating();
        if (_floatClock is not null) Relayout(); // shows the windows for the way
    }

    /// <summary>Where <see cref="_float"/> goes to.</summary>
    private double FloatTarget => IsDock ? _hidden ? 0 : 1 : _floating ? 1 : 0;

    private void MoveFloating()
    {
        _floatFrom = _float;
        _tintFrom = _tint;
        if (!SystemParameters.ClientAreaAnimation || !_bar.Services.Settings.Appearance.Animations)
        {
            EndFloating();
            return;
        }
        if (_floatClock is null) CompositionTarget.Rendering += OnFloatFrame;
        _floatClock = Stopwatch.StartNew();
    }

    private void OnFloatFrame(object? sender, EventArgs e)
    {
        var t = _floatClock is null ? 1 : _floatClock.Elapsed / (IsDock ? DockTime : _panes is null ? FloatTime : PillTime);
        if (t >= 1)
        {
            EndFloating();
            return;
        }
        // The pills change their shape on the way: they start and end gently.
        var eased = _panes is not null && t < 0.5 ? 4 * t * t * t
            : (_panes is null ? 1 : 4) * -Math.Pow(1 - t, 3) + 1;
        _float = _floatFrom + (FloatTarget - _floatFrom) * eased;
        _tint = _tintFrom + ((_look?.A ?? 0) - _tintFrom) * eased;
        PlaceWindows();
    }

    private void EndFloating()
    {
        if (_floatClock is not null) CompositionTarget.Rendering -= OnFloatFrame;
        _floatClock = null;
        _float = FloatTarget;
        _tint = _look?.A ?? 0;
        Relayout();
    }

    /// <summary>
    /// Draws the pills behind the three parts of the bar. Their window never moves or changes its size for that, so
    /// neither new symbols nor the way to the screen edge and back can flicker.
    /// </summary>
    private void ShowPills()
    {
        if (_panes is null || _disposed || _look is not { } look) return;
        var edge = Edge;
        var scale = Monitor.Scale;
        var window = PillWindowRect;
        // At rest on whole pixels, so the straight sides are sharp.
        double Pixel(double v, int origin) => (_floatClock is null ? Math.Round(v * scale) : v * scale) - origin;
        var roundness = _bar.Settings.PillRoundness;
        var radius = (IsDock ? BarPills.DockRadius(BarThickness, roundness) : BarPills.Radius(BarThickness, _float, roundness)) * scale;
        var areas = IsDock
            ? [BarPills.Dock(edge, MonitorRect, BarThickness, GrownSpan, _float)]
            : BarPills.Compute(edge, MonitorRect, BarThickness, _content.Parts.Select(p => OnMonitor(p, _float)).ToList(), _float, _gap);
        var panes = areas
            .Select(r => new Pane(Pixel(r.X, window.Left), Pixel(r.Y, window.Top), Pixel(r.Right, window.Left), Pixel(r.Bottom, window.Top), radius))
            .ToList();
        var alpha = (uint)Math.Clamp(Math.Round(_tint), 0, 255);
        var glass = _bar.Settings.Fill == BarFill.Glass && alpha < 255;
        PlaceMouseArea(areas.FirstOrDefault());
        _panes.Show(panes, alpha << 24 | (uint)look.R << 16 | (uint)look.G << 8 | look.B, glass);
    }

    /// <summary>The apps, together with the length the dock has got under the pointer.</summary>
    private BarSpan GrownSpan
    {
        get
        {
            var span = AppsSpan(1);
            return _motion is { Longer: var (before, after) } ? new BarSpan(span.From - before, span.To + after) : span;
        }
    }

    /// <summary>How much longer the dock may get before it touches the ends of the screen edge.</summary>
    private double RoomForDock()
    {
        var apps = AppsSpan(1);
        var length = ViewModel.IsVertical ? MonitorRect.Height : MonitorRect.Width;
        return Math.Max(0, 2 * Math.Min(apps.From, length - apps.To) - 2 * (BarFloating.Gap + BarPills.Padding));
    }

    /// <summary>How far the window of the dock reaches beyond it, for the symbols that stand out.</summary>
    private double StandOut => _motion is null ? 0 : DockMotion.StandOut(ViewModel.IconSize);

    private void PlaceMouseArea(LayoutRect dock)
    {
        if (_mouseArea is null) return;
        var monitor = MonitorRect;
        var (left, top) = (dock.X - monitor.X, dock.Y - monitor.Y);
        var (right, bottom) = (monitor.Width - left - dock.Width, monitor.Height - top - dock.Height);
        _mouseArea.Margin = Edge switch
        {
            BarEdge.Left => new Thickness(0, top, StandOut, bottom),
            BarEdge.Right => new Thickness(StandOut, top, 0, bottom),
            _ => new Thickness(left, StandOut, right, 0),
        };
    }

    /// <summary>A part of the content, measured from the beginning of the monitor.</summary>
    private BarSpan OnMonitor(BarSpan part, double floating)
    {
        var begin = Padding + _gap * floating;
        return new BarSpan(begin + part.From, begin + part.To);
    }

    private BarSpan AppsSpan(double floating) => OnMonitor(_content.Parts[1], floating);

    /// <summary>The window of the pills: the bar with the gap, whether it floats or not.</summary>
    private ScreenRect PillWindowRect =>
        ToPixels(BarFloating.MouseArea(Edge, MonitorRect, BarThickness, 1, _gap), Monitor.Scale, Monitor.Bounds);

    /// <summary>Space between the island edge and its content, along the bar (DIP).</summary>
    private double Padding => _panes is null ? 6 : BarPills.Padding;

    private double BarThickness => ViewModel.Thickness;

    /// <summary>The monitor in device independent pixels; for the dock without the slim bar at the top.</summary>
    private LayoutRect MonitorRect
    {
        get
        {
            var (scale, b) = (Monitor.Scale, Monitor.Bounds);
            var top = Role == BarRole.Dock ? _bar.Settings.TopBarSize : 0;
            return new LayoutRect(b.Left / scale, b.Top / scale + top, b.Width / scale, b.Height / scale - top);
        }
    }

    private LayoutRect FloatingRect(double amount) => BarFloating.Panel(Edge, MonitorRect, BarThickness, amount, _gap);

    /// <summary>Keeps the content on the visible bar, inside a window that is <paramref name="window"/> · gap wider.</summary>
    private void PlaceContent(double window)
    {
        var outside = _gap * _float;
        var inside = _gap * (window - _float);
        var along = Padding + outside;
        if (IsDock)
        {
            along = Padding + _gap;
            outside -= BarThickness * (1 - _float);
            inside = _gap - outside + StandOut;
        }
        _content.Margin = Edge switch
        {
            BarEdge.Top => new Thickness(along, outside, along, inside),
            BarEdge.Left => new Thickness(outside, along, inside, along),
            BarEdge.Right => new Thickness(inside, along, outside, along),
            _ => new Thickness(along, inside, along, outside),
        };
    }

    public bool IsFullScreen => _fullScreen;

    public void SetFullScreen(bool fullScreen)
    {
        if (_fullScreen == fullScreen) return;
        _fullScreen = fullScreen;
        Relayout();
    }

    // ------------------------------------------------------------------ layout
    private void Relayout()
    {
        if (_disposed) return;
        var s = _bar.Settings;
        PlaceWindows();
        // Not moved beyond the edge to hide it: another monitor may be there.
        var shown = !_fullScreen && (!_hidden || _floatClock is not null);
        if (_panel is not null) WindowActivator.SetVisible(_panel.Handle, shown);
        if (_panes is not null) WindowActivator.SetVisible(_panes.Handle, shown);
        foreach (var window in _windows.Values) WindowActivator.SetVisible(window.Handle, shown);

        int Pixels(double size) => s.ReserveSpace ? (int)Math.Round(size * Monitor.Scale) : 0;
        _reservation?.Reserve(default(EdgeInsets)
            .With(BarEdge.Top, Role == BarRole.Dock ? Pixels(s.TopBarSize) : 0)
            .With(Edge, HidesItself || IsDock ? 0 : Pixels(BarThickness)));
        if (_bar.IsMain(Monitor) && HasTray) _bar.Shell?.SetBarPosition(Edge, BarBounds);
    }

    private void PlaceWindows()
    {
        var edge = Edge;
        var (scale, b) = (Monitor.Scale, Monitor.Bounds);
        // While it moves, the window keeps the larger size; the transparent rest does no harm for that moment.
        var amount = _floatClock is null && !IsDock ? _float : 1;
        var window = ToPixels(BarFloating.MouseArea(edge, MonitorRect, BarThickness, amount, _gap), scale, b);
        var visible = ToPixels(FloatingRect(IsDock ? 1 : _float), scale, b);
        var pills = PillWindowRect;
        if (IsDock)
        {
            var more = (int)Math.Round(StandOut * scale);
            switch (edge)
            {
                case BarEdge.Left: window.Right += more; break;
                case BarEdge.Right: window.Left -= more; break;
                default: window.Top -= more; break;
            }
        }
        BarBounds = ViewModel.Bounds = visible;
        PlaceContent(amount);
        foreach (var w in _windows.Values)
        {
            w.Place(window);
            _panel?.PlaceBelow(visible, w.Handle);
            if (_panes is not null && _floatClock is null)
                WindowActivator.PlaceBelow(_panes.Handle, w.Handle, pills.Left, pills.Top, pills.Width, pills.Height);
        }
        if (_panes is null) return;
        _content.UpdateLayout(); // the symbols and their pills move in the same frame
        ShowPills();
    }

    /// <summary>The windows the bar is shown with now.</summary>
    internal IEnumerable<IntPtr> Handles =>
        _disposed || _fullScreen || _hidden ? [] : [.. _windows.Values.Select(w => w.Handle), .. _panel is null ? [] : (IntPtr[])[_panel.Handle], .. _panes is null ? [] : (IntPtr[])[_panes.Handle]];

    /// <summary>
    /// The part of the bar (physical pixels) with the Start button between the apps; null when it is not there.
    /// </summary>
    public ScreenRect? StartButtonBounds()
    {
        var button = _windows.Values.Select(FindStart).FirstOrDefault(b => b is not null);
        if (button is null) return null;
        var from = button.PointToScreen(new Point(0, 0));
        var to = button.PointToScreen(new Point(button.ActualWidth, button.ActualHeight));
        var bounds = BarBounds;
        if (ViewModel.IsVertical) (bounds.Top, bounds.Bottom) = ((int)from.Y, (int)to.Y);
        else (bounds.Left, bounds.Right) = ((int)from.X, (int)to.X);
        return bounds;
    }

    /// <summary>Where something of the bar is on the screen (physical pixels); null when it is not shown.</summary>
    public ScreenRect? BoundsOf<T>(Func<T, bool>? wanted = null) where T : FrameworkElement
    {
        if (_windows.Values.Select(w => Find(w, wanted)).FirstOrDefault(e => e is not null) is not { } element) return null;
        var from = element.PointToScreen(new Point(0, 0));
        var to = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        return new ScreenRect { Left = (int)from.X, Top = (int)from.Y, Right = (int)to.X, Bottom = (int)to.Y };

        static T? Find(DependencyObject parent, Func<T, bool>? wanted)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T { IsVisible: true } found && (wanted is null || wanted(found))) return found;
                if (Find(child, wanted) is { } inside) return inside;
            }
            return null;
        }
    }

    private static StartIslandView? FindStart(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is StartIslandView start)
            {
                if (start.IsVisible && start.InApps) return start;
                continue;
            }
            if (FindStart(child) is { } found) return found;
        }
        return null;
    }

    /// <summary>Pixels between maximized windows and this bar that only Windows can free (see WorkAreaReservation.Gap).</summary>
    public int SpaceGap => _reservation?.Gap ?? 0;

    private static ScreenRect ToPixels(LayoutRect r, double scale, ScreenRect monitor)
    {
        // Rounded from the monitor origin so islands line up exactly with the screen edge.
        int X(double v) => (int)Math.Round(v * scale);
        var left = X(r.X);
        var top = X(r.Y);
        return new ScreenRect { Left = left, Top = top, Right = Math.Min(monitor.Right, X(r.Right)), Bottom = Math.Min(monitor.Bottom, X(r.Bottom)) };
    }

    // ------------------------------------------------------------------ auto-hide
    private static readonly TimeSpan LookTime = TimeSpan.FromMilliseconds(150);
    /// <summary>The pointer does not stop at a border to another monitor: look more often there.</summary>
    private static readonly TimeSpan BorderLookTime = TimeSpan.FromMilliseconds(30);

    private static LayoutRect Rect(ScreenRect r) => new(r.Left, r.Top, r.Width, r.Height);

    /// <summary>Keep it open while the pointer is on it or a menu / popup of the bar is open.</summary>
    private bool IsBusy => (IsDock && Contains(DockReach, _pointer)) || _windows.Values.Any(w => w.IsMouseOver)
        || Mouse.Captured is not null || _bar.IsPreviewOpen || (IsDock && ViewModel.IsStartOpen);

    /// <summary>The dock with the gap to the screen edge: its window is as long as the edge.</summary>
    private ScreenRect DockReach
    {
        get
        {
            var (r, m) = (DockBounds, Monitor.Bounds);
            switch (Edge)
            {
                case BarEdge.Left: r.Left = m.Left; break;
                case BarEdge.Right: r.Right = m.Right; break;
                default: r.Bottom = m.Bottom; break;
            }
            return r;
        }
    }

    private static bool Contains(ScreenRect r, (int X, int Y) p) => p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;

    private void CheckAutoHide()
    {
        var before = _pointer;
        _pointer = WindowActivator.CursorPosition();
        var (edge, monitor) = (Edge, Rect(Monitor.Bounds));

        if (_hidden)
        {
            // The dock only where it is: at the rest of the edge there are scroll bars.
            if ((!IsDock || BarAutoHide.IsAlong(edge, Rect(DockBounds), _pointer))
                && BarAutoHide.ShouldShow(edge, monitor, _otherMonitors, Monitor.Scale, before, _pointer))
            {
                _leftAt = null;
                Hide(false);
            }
        }
        else if (IsBusy || (BarAutoHide.IsAtEdge(edge, monitor, _pointer) && (!IsDock || BarAutoHide.IsAlong(edge, Rect(DockBounds), _pointer))))
        {
            _leftAt = null;
        }
        else
        {
            _leftAt ??= DateTime.UtcNow;
            if ((DateTime.UtcNow - _leftAt.Value).TotalMilliseconds < (IsDock ? 250 : 800)) return;
            Hide(true);
        }
        // Only while the pointer comes near, so that nothing runs often without need.
        var near = _hidden && BarAutoHide.IsNearBorder(edge, monitor, _otherMonitors, Monitor.Scale, _pointer);
        var interval = near ? BorderLookTime : LookTime;
        if (_autoHideTimer is { } timer && timer.Interval != interval) timer.Interval = interval;
    }

    private void OnGapChanged(object? sender, EventArgs e) => _bar.OnSpaceGapChanged();

    /// <summary>Hands the reserved screen edge over to the bar that replaces this one (call before <see cref="Dispose"/>).</summary>
    public WorkAreaReservation? DetachReservation()
    {
        var reservation = _reservation;
        if (reservation is not null) reservation.GapChanged -= OnGapChanged;
        _reservation = null;
        return reservation;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _layoutTimer.Stop();
        _autoHideTimer?.Stop();
        if (_floatClock is not null) CompositionTarget.Rendering -= OnFloatFrame;
        _floatClock = null;
        _motion?.Dispose();
        foreach (var w in _windows.Values) w.Close();
        _panel?.Close();
        _panes?.Dispose();
        _windows.Clear();
        DetachReservation()?.Dispose();
    }
}
