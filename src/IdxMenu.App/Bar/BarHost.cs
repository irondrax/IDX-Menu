using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
    private WorkAreaReservation? _reservation;
    private readonly DispatcherTimer _layoutTimer;
    private readonly DispatcherTimer? _autoHideTimer;
    private TaskbarLook? _look;
    private bool? _darkText;
    private bool _hidden;
    private bool _fullScreen;
    private DateTime? _leftAt;
    private bool _disposed;

    /// <param name="reservation">
    /// The reserved screen edge of the bar this one replaces. Reusing it keeps the space reserved meanwhile;
    /// releasing and reserving it again made every maximized window jump.
    /// </param>
    public BarHost(BarController bar, BarMonitor monitor, WorkAreaReservation? reservation)
    {
        _bar = bar;
        Monitor = monitor;
        ViewModel = new BarViewModel(bar, monitor);
        var s = bar.Settings;

        // Always one window over the whole edge. (Islands and dock resized themselves with their content, which
        // made them flicker; they were removed.)
        var vertical = ViewModel.IsVertical;
        Add(IslandKind.All, new BarPanel(
            new StartIslandView
            {
                DataContext = ViewModel,
                Visibility = s.ShowStartButton && s.StartPlacement == BarStartPlacement.Beginning ? Visibility.Visible : Visibility.Collapsed,
            },
            new AppsIslandView { DataContext = ViewModel },
            new TrayIslandView { DataContext = ViewModel },
            vertical, s.Alignment)
        {
            Margin = vertical ? new Thickness(0, Padding, 0, Padding) : new Thickness(Padding, 0, Padding, 0),
        });

        // Also without reserved space for the bar: the band of the hidden Windows taskbar must be freed.
        _reservation = reservation ?? new WorkAreaReservation(monitor);
        _reservation.GapChanged += OnGapChanged;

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

        ApplyAppearance();
    }

    public BarMonitor Monitor { get; }
    public BarViewModel ViewModel { get; }
    /// <summary>Screen rectangle of the whole bar (all islands).</summary>
    public ScreenRect BarBounds { get; private set; }

    private void Add(IslandKind kind, FrameworkElement content)
    {
        var window = new IslandWindow(content, ViewModel);
        window.SettingsRequested += (_, _) => _bar.OpenSettings();
        window.TaskManagerRequested += (_, _) => BarShell.StartTaskManager();
        window.DpiChanged += (_, _) => RequestLayout();
        _windows[kind] = window;
    }

    public void Show()
    {
        foreach (var w in _windows.Values) w.Show();
        ApplyAppearance(force: true); // showing a window can reset the effect set before
        Relayout();
        _autoHideTimer?.Start();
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
        var look = BarAppearance.LookFor(s, _bar.HasMaximizedWindow(Monitor));
        var dark = BarAppearance.IsDarkSurface(s);
        if (!force && _look == look && _darkText == !dark) return;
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
        var thickness = Math.Max(24, s.Size);
        var scale = Monitor.Scale;
        var b = Monitor.Bounds;
        var monitor = new LayoutRect(b.Left / scale, b.Top / scale, b.Width / scale, b.Height / scale);

        var result = BarLayout.Compute(s, monitor, 0, 0, 0); // full bar: content sizes do not matter

        var placed = new HashSet<IslandKind>();
        ScreenRect? all = null;
        foreach (var island in result.Islands)
        {
            if (!_windows.TryGetValue(island.Kind, out var window)) continue;
            placed.Add(island.Kind);
            var rect = ToPixels(island.Bounds, scale, b);
            all = all is { } u ? Union(u, rect) : rect;
            if (_hidden) rect = Offscreen(rect, s.Edge, (int)Math.Ceiling((thickness + s.Margin) * scale) + 2);
            window.Place(rect);
            WindowActivator.SetVisible(window.Handle, !_fullScreen);
        }
        foreach (var (kind, window) in _windows)
            if (!placed.Contains(kind)) WindowActivator.SetVisible(window.Handle, false);

        BarBounds = all ?? default;
        _reservation?.Reserve(s.Edge, (int)Math.Round(result.Reserve * scale));
        if (Monitor.IsPrimary && all is { } bar) _bar.Shell?.SetBarPosition(s.Edge, bar);
    }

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
        foreach (var w in _windows.Values) w.Close();
        _windows.Clear();
        DetachReservation()?.Dispose();
    }
}
