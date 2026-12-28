using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Bar;
using IdxMenu.App.Services;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>What a window beside the bar shows.</summary>
public interface IBarPopupContent : IDisposable
{
    event EventHandler? CloseRequested;

    /// <summary>Called before the window opens.</summary>
    Task OpenAsync();
    bool IsOpen { set; }
}

/// <summary>A window beside the bar in the look of the start menu: quick settings, notifications and calendar.</summary>
public partial class BarPopupWindow : Window
{
    private readonly AppServices _services;
    private readonly IBarPopupContent _vm;
    private readonly FocusGuard _focus;
    private readonly WindowGrowth _growth;
    private readonly Veil _veil;
    private IntPtr _hwnd;
    private MenuAnchor _anchor;
    private long _lostFocusAt = -1000;

    public BarPopupWindow(AppServices services, string title, FrameworkElement view, IBarPopupContent content)
    {
        InitializeComponent();
        _services = services;
        Title = title;
        _vm = content;
        Host.Content = view;
        // At once: something else follows, e.g. a screenshot.
        _vm.CloseRequested += (_, _) => Hide();
        DataContext = _vm;
        _growth = new WindowGrowth(this, Root, () => _hwnd, Hide);
        Activated += (_, _) => _growth.KeepGlassBelow();
        _veil = new Veil(() => _services.Settings);
        IsVisibleChanged += (_, _) =>
        {
            _vm.IsOpen = IsVisible;
            if (IsVisible) return;
            _growth.End();
            _veil.Hide();
        };
        _focus = new FocusGuard(this, () =>
        {
            if (IsOpen) _lostFocusAt = Environment.TickCount64;
            Leave();
        });
        SizeChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Leave();
        };
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(_hwnd) is { CompositionTarget: { } target })
            target.BackgroundColor = Colors.Transparent;
        Backdrop.MakeToolWindow(_hwnd);
    }

    /// <summary>Open for the user: a window that is closing counts as closed.</summary>
    internal bool IsOpen => IsVisible && !_growth.IsClosing;

    /// <summary>The click that is to close it took its focus away first: it closes already.</summary>
    internal bool HasJustLostFocus => Environment.TickCount64 - _lostFocusAt < 150;

    /// <summary>Closes the window with its animation.</summary>
    internal void Leave()
    {
        if (!IsOpen) return;
        _focus.Stop();
        _veil.Hide();
        if (_growth.IsOn) _growth.Close();
        else Hide();
    }

    internal void Open(MenuAnchor anchor)
    {
        _anchor = anchor;
        var settings = _services.Settings;
        var a = settings.Appearance;
        var solid = anchor.BarIsSolid && MenuAppearance.FollowsBar(settings);
        StartMenuWindow.ShowSolid(this, solid);
        _growth.Dress(Line, solid ? BackdropKind.Solid : MenuAppearance.LookFor(settings).Backdrop, _services.Theme.IsDark, a.CornerRadius,
            a.ShowBorder ? _services.Theme.AccentRgb : null, WindowGrowth.IsWanted(settings));
        var scale = WindowActivator.MonitorAt((anchor.Start.Left + anchor.Start.Right) / 2, (anchor.Start.Top + anchor.Start.Bottom) / 2).Scale;
        MaxHeight = Math.Max(200, anchor.Monitor.Height / scale - 2 * a.MenuGap);
        _ = _vm.OpenAsync();
        UpdateLayout();
        _focus.Open(() =>
        {
            Place();
            Show();
            Place(); // second pass: the DPI may have changed on another monitor
        });
    }

    /// <summary>Beside the bar, at the end where the symbols are, or where the clock is (see <see cref="MenuAnchor.CenterOnStart"/>, <see cref="MenuAnchor.AtBeginning"/>).</summary>
    private void Place()
    {
        if (WindowActivator.BoundsOf(_hwnd) is not { } own) return;
        var (bar, monitor) = (_anchor.Start, _anchor.Monitor);
        var scale = WindowActivator.MonitorAt((bar.Left + bar.Right) / 2, (bar.Top + bar.Bottom) / 2).Scale;
        var gap = (int)Math.Round(_services.Settings.Appearance.MenuGap * scale);
        var top = _anchor.AtBeginning ? bar.Top : bar.Bottom - own.Height;
        var left = _anchor.AtBeginning ? bar.Left : bar.Right - own.Width;
        var (x, y) = _anchor.Edge switch
        {
            BarEdge.Left => (bar.Right + gap, top),
            BarEdge.Right => (bar.Left - gap - own.Width, top),
            BarEdge.Top when _anchor.CenterOnStart => ((bar.Left + bar.Right - own.Width) / 2, bar.Bottom + gap),
            BarEdge.Top => (left, bar.Bottom + gap),
            _ => (left, bar.Top - gap - own.Height),
        };
        if (_anchor.Edge is BarEdge.Left or BarEdge.Right) y = Math.Min(y, monitor.Bottom - gap - own.Height);
        else x = Math.Min(x, monitor.Right - gap - own.Width);
        (x, y) = (Math.Max(monitor.Left + (_anchor.AtBeginning ? gap : 0), x), Math.Max(monitor.Top + (_anchor.AtBeginning ? gap : 0), y));
        WindowActivator.MoveTopmost(_hwnd, x, y);
        if (!IsOpen) return;
        _veil.Show(_hwnd, new ScreenRect { Left = x, Top = y, Right = x + own.Width, Bottom = y + own.Height }, _services.Settings.Appearance.CornerRadius);
        if (_growth.IsOn) _growth.Open(_anchor.GrowthOf(new ScreenRect { Left = x, Top = y, Right = x + own.Width, Bottom = y + own.Height }, scale), (x, y, scale));
    }

    protected override void OnClosed(EventArgs e)
    {
        _focus.Stop();
        _veil.Dispose();
        _growth.Dispose();
        _vm.Dispose();
        base.OnClosed(e);
    }
}
