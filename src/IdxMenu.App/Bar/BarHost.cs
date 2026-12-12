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
/// The IDX bar on one monitor: one window over the whole screen edge, positioned with <see cref="BarLayout"/>,
/// plus the reserved screen edge, auto-hide, full screen handling and its own look (see <see cref="BarAppearance"/>).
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
    private INotifyCollectionChanged? _trayIcons;
    private TaskbarLook? _look;
    private bool? _darkText;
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

        // Always one window over the whole edge. (Islands and dock resized themselves with their content, which
        // made them flicker; they were removed.)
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
        Add(IslandKind.All, grid);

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

    private void Add(IslandKind kind, FrameworkElement content)
    {
        var window = new IslandWindow(content, ViewModel, sizeToContent: false);
        window.SettingsRequested += (_, _) => _bar.OpenSettings();
        window.TaskManagerRequested += (_, _) => BarShell.StartTaskManager();
        window.DpiChanged += (_, _) => RequestLayout();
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
    /// <summary>
    /// Gives the windows the bar's own look (glass, solid or transparent in its color). Only touches DWM when the
    /// look really changed: every click in the settings calls this, and re-applying the effect makes it flicker.
    /// </summary>
    public void ApplyAppearance()
    {
        var s = _bar.Settings;
        var look = BarAppearance.LookFor(s, _bar.HasMaximizedWindow(Monitor));
        var dark = BarAppearance.IsDarkSurface(s);
        if (_look == look && _darkText == !dark) return;
        _look = look;
        _darkText = !dark;
        foreach (var w in _windows.Values) w.ApplyMaterial(look, darkSurface: dark);
    }

    /// <summary>A window was maximized or restored somewhere: the bar may switch between its look and solid.</summary>
    public void UpdateLook() => ApplyAppearance();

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

        var result = BarLayout.Compute(s, monitor, 0, 0, 0); // full bar: content sizes do not matter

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
