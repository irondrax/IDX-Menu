using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Bar;

/// <summary>Shows the live preview popup after hovering a bar button and hides it when the pointer leaves.</summary>
internal sealed class PreviewController : IDisposable
{
    private readonly BarController _bar;
    private readonly DispatcherTimer _showTimer;
    private readonly DispatcherTimer _hideTimer;
    private PreviewWindow? _window;
    private BarButtonViewModel? _pending;
    private FrameworkElement? _pendingElement;
    private BarButtonViewModel? _shown;
    private FrameworkElement? _shownElement;

    public PreviewController(BarController bar, Dispatcher dispatcher)
    {
        _bar = bar;
        _showTimer = new DispatcherTimer(DispatcherPriority.Input, dispatcher) { Interval = TimeSpan.FromMilliseconds(400) };
        _showTimer.Tick += (_, _) =>
        {
            _showTimer.Stop();
            if (_pending is not null && _pendingElement is { IsMouseOver: true }) Show(_pending, _pendingElement);
        };
        _hideTimer = new DispatcherTimer(DispatcherPriority.Input, dispatcher) { Interval = TimeSpan.FromMilliseconds(350) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            if (_window is { IsMouseOver: true } || _shownElement is { IsMouseOver: true }) return;
            Hide();
        };
    }

    public bool IsOpen => _window is { IsVisible: true };

    public void ScheduleShow(BarButtonViewModel vm, FrameworkElement element)
    {
        _hideTimer.Stop();
        _pending = vm;
        _pendingElement = element;
        if (_window is { IsVisible: true })
        {
            // Moving along the bar while a preview is open: switch right away.
            Show(vm, element);
            return;
        }
        _showTimer.Stop();
        _showTimer.Start();
    }

    public void ScheduleHide()
    {
        _showTimer.Stop();
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    public void Hide()
    {
        _showTimer.Stop();
        _hideTimer.Stop();
        _shown = null;
        _shownElement = null;
        if (_window is null) return;
        _window.ClearThumbnails();
        _window.Hide();
    }

    /// <summary>The windows changed: update or close an open preview.</summary>
    public void Refresh()
    {
        if (_shown is null || _shownElement is null || _window is not { IsVisible: true }) return;
        if (_shown.Windows.Count == 0) Hide();
        else Show(_shown, _shownElement);
    }

    private void Show(BarButtonViewModel vm, FrameworkElement element)
    {
        if (vm.Windows.Count == 0 || PresentationSource.FromVisual(element) is null)
        {
            Hide();
            return;
        }
        var window = EnsureWindow();
        var rows = MonitorOrder.Arrange(vm.Windows, w => MonitorOf(w.Handle))
            .Select(row => row.Select(monitor => (IReadOnlyList<PreviewItem>)monitor
                .Select(w => new PreviewItem(w.Handle, w.Title, _bar.WindowIcon(w.Handle) ?? vm.Icon)).ToList()).ToList())
            .ToList();
        var settings = _bar.Services.Settings;
        window.ApplyMaterial(MenuAppearance.LookFor(settings).Backdrop, _bar.Services.Theme.IsDark,
            settings.Appearance.ShowBorder ? _bar.Services.Theme.AccentRgb : null);
        window.SetItems(rows);
        if (!window.IsVisible) window.Show();
        _shown = vm;
        _shownElement = element;
        window.Dispatcher.BeginInvoke(() => Position(window, element), DispatcherPriority.Loaded);
    }

    private static LayoutRect MonitorOf(long window)
    {
        var r = BarMonitors.BoundsAt(new IntPtr(window));
        return new LayoutRect(r.Left, r.Top, r.Width, r.Height);
    }

    /// <summary>Places the popup next to the button, on the screen side of the bar.</summary>
    private void Position(PreviewWindow window, FrameworkElement element)
    {
        if (PresentationSource.FromVisual(element) is null) return;
        var scale = VisualTreeHelper.GetDpi(element).DpiScaleX;
        var topLeft = element.PointToScreen(new Point(0, 0));
        var bw = element.ActualWidth * scale;
        var bh = element.ActualHeight * scale;
        var ww = window.ActualWidth * scale;
        var wh = window.ActualHeight * scale;
        var gap = (10 + _bar.DockGrowth) * scale;
        var (work, _, _) = WindowActivator.MonitorAt((int)(topLeft.X + bw / 2), (int)(topLeft.Y + bh / 2));

        double x, y;
        switch (_bar.Settings.AppsEdge())
        {
            case BarEdge.Top:
                x = topLeft.X + bw / 2 - ww / 2;
                y = topLeft.Y + bh + gap;
                break;
            case BarEdge.Left:
                x = topLeft.X + bw + gap;
                y = topLeft.Y + bh / 2 - wh / 2;
                break;
            case BarEdge.Right:
                x = topLeft.X - ww - gap;
                y = topLeft.Y + bh / 2 - wh / 2;
                break;
            default:
                x = topLeft.X + bw / 2 - ww / 2;
                y = topLeft.Y - wh - gap;
                break;
        }
        x = Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - ww));
        y = Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - wh));
        WindowActivator.MoveTopmost(window.Handle, (int)x, (int)y);
        window.UpdateThumbnails();
    }

    private PreviewWindow EnsureWindow()
    {
        if (_window is not null) return _window;
        _window = new PreviewWindow();
        _window.MouseEnter += (_, _) => _hideTimer.Stop();
        _window.MouseLeave += (_, _) => ScheduleHide();
        _window.ActivateRequested += (_, handle) =>
        {
            Hide();
            _bar.ActivateWindow(handle);
        };
        _window.CloseRequested += (_, handle) => _bar.CloseWindow(handle);
        return _window;
    }

    public void Dispose()
    {
        Hide();
        _window?.Close();
        _window = null;
    }
}
