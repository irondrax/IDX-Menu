using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Taskbar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Bar;

/// <summary>
/// The IDX bar on one monitor: one window per island (start · apps · tray) or one for dock / full width,
/// positioned with <see cref="BarLayout"/>, plus the reserved screen edge, auto-hide and full screen handling.
/// </summary>
internal sealed class BarHost : IDisposable
{
    /// <summary>Space between the island edge and its content, along the bar (DIP).</summary>
    private const double Padding = 6;

    private readonly BarController _bar;
    private readonly Dictionary<IslandKind, IslandWindow> _windows = new();
    private readonly AppBarReservation? _reservation;
    private readonly DispatcherTimer _layoutTimer;
    private readonly DispatcherTimer? _autoHideTimer;
    private readonly FrameworkElement _start;
    private readonly FrameworkElement _apps;
    private readonly FrameworkElement _tray;
    private readonly FrameworkElement? _dock;
    private INotifyCollectionChanged? _trayIcons;
    private TaskbarLook? _look;
    private bool _hidden;
    private bool _fullScreen;
    private DateTime? _leftAt;
    private bool _disposed;

    public BarHost(BarController bar, BarMonitor monitor)
    {
        _bar = bar;
        Monitor = monitor;
        ViewModel = new BarViewModel(bar, monitor);
        var s = bar.Settings;

        _start = new StartIslandView { DataContext = ViewModel };
        _apps = new AppsIslandView { DataContext = ViewModel };
        _tray = new TrayIslandView { DataContext = ViewModel };

        switch (s.Layout)
        {
            case BarLayoutKind.Dock:
            {
                var panel = new StackPanel { Orientation = ViewModel.Orientation };
                var gap = ViewModel.IsVertical ? new Thickness(0, 0, 0, s.Spacing) : new Thickness(0, 0, s.Spacing, 0);
                _start.Margin = gap;
                _apps.Margin = gap;
                panel.Children.Add(_start);
                panel.Children.Add(_apps);
                panel.Children.Add(_tray);
                _dock = panel;
                Add(IslandKind.All, panel, sizeToContent: true);
                break;
            }
            case BarLayoutKind.Full:
            {
                var grid = new Grid { Margin = ViewModel.IsVertical ? new Thickness(0, Padding, 0, Padding) : new Thickness(Padding, 0, Padding, 0) };
                var vertical = ViewModel.IsVertical;
                _start.HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                _start.VerticalAlignment = vertical ? VerticalAlignment.Top : VerticalAlignment.Center;
                _tray.HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                _tray.VerticalAlignment = vertical ? VerticalAlignment.Bottom : VerticalAlignment.Center;
                _apps.HorizontalAlignment = vertical ? HorizontalAlignment.Center
                    : s.Alignment == BarAlignment.Start ? HorizontalAlignment.Left : HorizontalAlignment.Center;
                _apps.VerticalAlignment = !vertical ? VerticalAlignment.Center
                    : s.Alignment == BarAlignment.Start ? VerticalAlignment.Top : VerticalAlignment.Center;
                grid.Children.Add(_apps);
                grid.Children.Add(_start);
                grid.Children.Add(_tray);
                Add(IslandKind.All, grid, sizeToContent: false);
                break;
            }
            default:
                Add(IslandKind.Start, _start, sizeToContent: true);
                Add(IslandKind.Apps, _apps, sizeToContent: true);
                Add(IslandKind.Tray, _tray, sizeToContent: true);
                break;
        }

        if (s.ReserveSpace && !s.AutoHide)
        {
            _reservation = new AppBarReservation(monitor);
            _reservation.GapChanged += (_, _) => _bar.OnSpaceGapChanged();
        }

        _layoutTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(30) };
        _layoutTimer.Tick += (_, _) =>
        {
            _layoutTimer.Stop();
            Relayout();
        };

        if (s.AutoHide)
        {
            _hidden = true;
            _autoHideTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
            _autoHideTimer.Tick += (_, _) => CheckAutoHide();
        }

        // Tray icons come and go without the bar noticing otherwise.
        if (bar.Shell?.PinnedTrayIcons is INotifyCollectionChanged icons)
        {
            _trayIcons = icons;
            icons.CollectionChanged += OnTrayIconsChanged;
        }

        ApplyAppearance();
    }

    public BarMonitor Monitor { get; }
    public BarViewModel ViewModel { get; }
    /// <summary>Screen rectangle (physical pixels) of the start island, or null without one.</summary>
    public ScreenRect? StartBounds { get; private set; }
    /// <summary>Screen rectangle of the whole bar (all islands).</summary>
    public ScreenRect BarBounds { get; private set; }

    private void Add(IslandKind kind, FrameworkElement content, bool sizeToContent)
    {
        var window = new IslandWindow(content, ViewModel, sizeToContent);
        window.SettingsRequested += (_, _) => _bar.OpenSettings();
        window.TaskManagerRequested += (_, _) => BarShell.StartTaskManager();
        window.DpiChanged += (_, _) => RequestLayout();
        if (sizeToContent) content.SizeChanged += (_, _) => RequestLayout();
        _windows[kind] = window;
    }

    public void Show()
    {
        foreach (var w in _windows.Values) w.Show();
        Relayout();
        _autoHideTimer?.Start();
    }

    public void RequestLayout()
    {
        if (_disposed) return;
        _layoutTimer.Stop();
        _layoutTimer.Start();
    }

    private void OnTrayIconsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RequestLayout();

    // ------------------------------------------------------------------ appearance
    public void ApplyAppearance()
    {
        var settings = _bar.Services.Settings;
        var s = settings.Taskbar.Bar;
        var corner = s.Layout == BarLayoutKind.Full || !s.Rounded ? 0 : 8;
        var border = settings.Appearance.ShowBorder ? _bar.Services.Theme.AccentRgb : (uint?)null;
        _look = settings.Taskbar.Enabled ? _bar.LookFor(Monitor) : null;
        foreach (var w in _windows.Values)
            w.ApplyMaterial(settings.Appearance.Backdrop, _bar.Services.Theme.IsDark, corner, border, _look);
    }

    /// <summary>Re-applies the material only when the situation look of this monitor changed.</summary>
    public void UpdateLook()
    {
        var look = _bar.Services.Settings.Taskbar.Enabled ? _bar.LookFor(Monitor) : (TaskbarLook?)null;
        if (look == _look) return;
        ApplyAppearance();
    }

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
        var horizontal = !ViewModel.IsVertical;
        var thickness = Math.Max(24, s.Size);
        var scale = Monitor.Scale;
        var b = Monitor.Bounds;
        var monitor = new LayoutRect(b.Left / scale, b.Top / scale, b.Width / scale, b.Height / scale);

        BarLayoutResult result = s.Layout switch
        {
            BarLayoutKind.Full => BarLayout.Compute(s, monitor, 0, 0, 0),
            BarLayoutKind.Dock => BarLayout.Compute(s, monitor, 0, Length(_dock), 0),
            _ => BarLayout.Compute(s, monitor,
                s.ShowStartButton ? Length(_start) : 0,
                ViewModel.Items.Count > 0 ? Length(_apps) : 0,
                Length(_tray)),
        };

        var placed = new HashSet<IslandKind>();
        ScreenRect? start = null, all = null;
        foreach (var island in result.Islands)
        {
            if (!_windows.TryGetValue(island.Kind, out var window)) continue;
            placed.Add(island.Kind);
            var rect = ToPixels(island.Bounds, scale, b);
            all = all is { } u ? Union(u, rect) : rect;
            if (island.Kind == IslandKind.Start || (island.Kind == IslandKind.All && s.ShowStartButton)) start = rect;
            if (_hidden) rect = Offscreen(rect, s.Edge, (int)Math.Ceiling((thickness + s.Margin) * scale) + 2);
            CenterContent(window, island.Bounds, horizontal);
            window.Place(rect);
            WindowActivator.SetVisible(window.Handle, !_fullScreen);
        }
        foreach (var (kind, window) in _windows)
            if (!placed.Contains(kind)) WindowActivator.SetVisible(window.Handle, false);

        StartBounds = start;
        BarBounds = all ?? default;
        _reservation?.Reserve(s.Edge, (int)Math.Round(result.Reserve * scale));
        if (Monitor.IsPrimary && all is { } bar) _bar.Shell?.SetBarPosition(s.Edge, bar);
    }

    /// <summary>Pixels between maximized windows and this bar that only Windows can free (see AppBarReservation.Gap).</summary>
    public int SpaceGap => _reservation?.Gap ?? 0;

    /// <summary>Unconstrained length of island content along the bar, plus padding (DIP).</summary>
    private double Length(FrameworkElement? element)
    {
        if (element is null || element.Visibility != Visibility.Visible) return 0;
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = element.DesiredSize;
        return (ViewModel.IsVertical ? size.Height : size.Width) + 2 * Padding;
    }

    /// <summary>Content in the canvas: padding along the bar, centered across it.</summary>
    private static void CenterContent(IslandWindow window, LayoutRect bounds, bool horizontal)
    {
        var content = window.IslandContent;
        if (content.Parent is not Canvas) return;
        var size = content.DesiredSize;
        if (horizontal)
        {
            Canvas.SetLeft(content, Padding);
            Canvas.SetTop(content, Math.Max(0, (bounds.Height - size.Height) / 2));
        }
        else
        {
            Canvas.SetTop(content, Padding);
            Canvas.SetLeft(content, Math.Max(0, (bounds.Width - size.Width) / 2));
        }
    }

    private static ScreenRect ToPixels(LayoutRect r, double scale, ScreenRect monitor)
    {
        // Rounded from the monitor origin so islands line up exactly with the screen edge.
        int X(double v) => (int)Math.Round(v * scale);
        var left = X(r.X);
        var top = X(r.Y);
        return new ScreenRect { Left = left, Top = top, Right = Math.Min(monitor.Right, X(r.Right)), Bottom = Math.Min(monitor.Bottom, X(r.Bottom)) };
    }

    private static ScreenRect Union(ScreenRect a, ScreenRect b) => new()
    {
        Left = Math.Min(a.Left, b.Left),
        Top = Math.Min(a.Top, b.Top),
        Right = Math.Max(a.Right, b.Right),
        Bottom = Math.Max(a.Bottom, b.Bottom),
    };

    private static ScreenRect Offscreen(ScreenRect r, BarEdge edge, int distance)
    {
        switch (edge)
        {
            case BarEdge.Top: r.Top -= distance; r.Bottom -= distance; break;
            case BarEdge.Left: r.Left -= distance; r.Right -= distance; break;
            case BarEdge.Right: r.Left += distance; r.Right += distance; break;
            default: r.Top += distance; r.Bottom += distance; break;
        }
        return r;
    }

    // ------------------------------------------------------------------ auto-hide
    private void CheckAutoHide()
    {
        var (x, y) = WindowActivator.CursorPosition();
        var b = Monitor.Bounds;
        var onMonitor = x >= b.Left && x < b.Right && y >= b.Top && y < b.Bottom;
        var atEdge = onMonitor && _bar.Settings.Edge switch
        {
            BarEdge.Top => y <= b.Top + 1,
            BarEdge.Left => x <= b.Left + 1,
            BarEdge.Right => x >= b.Right - 2,
            _ => y >= b.Bottom - 2,
        };
        // Keep it open while the pointer is on it or a menu / popup of the bar is open.
        var busy = _windows.Values.Any(w => w.IsMouseOver) || Mouse.Captured is not null || _bar.IsPreviewOpen;

        if (_hidden)
        {
            if (!atEdge) return;
            _hidden = false;
            _leftAt = null;
            Relayout();
        }
        else if (atEdge || busy)
        {
            _leftAt = null;
        }
        else
        {
            _leftAt ??= DateTime.UtcNow;
            if ((DateTime.UtcNow - _leftAt.Value).TotalMilliseconds < 800) return;
            _hidden = true;
            Relayout();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _layoutTimer.Stop();
        _autoHideTimer?.Stop();
        if (_trayIcons is not null) _trayIcons.CollectionChanged -= OnTrayIconsChanged;
        foreach (var w in _windows.Values) w.Close();
        _windows.Clear();
        _reservation?.Dispose();
    }
}
