using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>A borderless, non-activating, topmost tool window that hosts one island of the IDX bar.</summary>
public partial class IslandWindow : Window
{
    private IntPtr _hwnd;

    private readonly bool _perPixel;

    static IslandWindow() => MenuGuard.Register();

    /// <param name="content">Fills the window.</param>
    /// <param name="perPixel">
    /// The mouse goes through where nothing is drawn (dock: its symbols stand out of it). Such a window has no material.
    /// </param>
    public IslandWindow(FrameworkElement content, object dataContext, bool perPixel = false)
    {
        InitializeComponent();
        _perPixel = perPixel;
        if (perPixel)
        {
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, null);
            AllowsTransparency = true;
        }
        DataContext = dataContext;
        Host.Content = content;
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    public IntPtr Handle => _hwnd;
    public event EventHandler? SettingsRequested;
    public event EventHandler? TaskManagerRequested;
    /// <summary>A click anywhere but on the Start button, raised after the button under it did its work. The name of the button that opens a window itself, or null.</summary>
    public event EventHandler<string?>? Clicked;

    /// <summary>An empty part of the bar is pulled: gives the window that comes off with it. Only the slim bar at the top has it.</summary>
    public Func<PulledWindow?>? PullOff { get; set; }
    /// <summary>An empty part of the bar was double-clicked.</summary>
    public event EventHandler? DoubleClicked;

    private (int X, int Y)? _pressed;
    private PulledWindow? _pulled;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (PullOff is null || e.Handled || IsOnControl(e.OriginalSource)) return;
        if (e.ClickCount == 2) DoubleClicked?.Invoke(this, EventArgs.Empty);
        else if (CaptureMouse()) _pressed = WindowActivator.CursorPosition(); // the pointer leaves the slim bar at once
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pulled is not null)
        {
            _pulled.Follow();
            return;
        }
        if (_pressed is not { } from) return;
        var (x, y) = WindowActivator.CursorPosition();
        if (Math.Max(Math.Abs(x - from.X), Math.Abs(y - from.Y)) < 10) return;
        _pressed = null;
        _pulled = PullOff?.Invoke();
        if (_pulled is null) ReleaseMouseCapture();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var pulled = _pulled;
        if (IsMouseCaptured) ReleaseMouseCapture();
        pulled?.Drop();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (e.OriginalSource != this) return; // a button of the bar
        _pressed = null;
        _pulled = null;
    }

    private static bool IsOnControl(object source)
    {
        for (var d = source as DependencyObject; d is Visual; d = VisualTreeHelper.GetParent(d))
            if (d is System.Windows.Controls.Primitives.ButtonBase or TrayIslandView or LoadView) return true;
        return false;
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        if (!e.Handled) MenuGuard.Place(this, e.OriginalSource);
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseUp(e);
        string? button = null;
        for (var d = e.OriginalSource as DependencyObject; d is Visual; d = VisualTreeHelper.GetParent(d))
        {
            if (d is StartIslandView) return;
            if (d is FrameworkElement { Name: TrayIslandView.StatusButtonName or TrayIslandView.ClockButtonName } own) button = own.Name;
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Clicked?.Invoke(this, button));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(_hwnd) is { } source)
        {
            if (source.CompositionTarget is { } target) target.BackgroundColor = Colors.Transparent;
            source.AddHook(WndProc);
        }
        Backdrop.MakeToolWindow(_hwnd);
        Backdrop.MakeNoActivate(_hwnd);
    }

    /// <summary>
    /// The bar's own look (see <see cref="BarAppearance"/>): the color is painted here, the window effect only adds
    /// blur or transparency behind it. Text, hover and menu colors stay readable on it. Independent of the start menu.
    /// </summary>
    /// <param name="rounded">Rounded corners (floating bar).</param>
    public void ApplyMaterial(TaskbarLook look, bool darkSurface, bool rounded = false)
    {
        if (!_perPixel)
        {
            Backdrop.Apply(_hwnd, BackdropKind.Solid, darkSurface, rounded ? BarFloating.Gap : 0, null); // no border, dark frame
            Backdrop.ApplyLook(_hwnd, BarAppearance.Underlay(look));
        }
        Root.Background = Frozen(Color.FromArgb(look.A, look.R, look.G, look.B));

        var fg = darkSurface ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A);
        var overlay = darkSurface ? Colors.White : Colors.Black;
        Resources["Text.Primary"] = Frozen(fg);
        Resources["Text.Secondary"] = Frozen(Color.FromArgb((byte)(darkSurface ? 184 : 168), fg.R, fg.G, fg.B));
        Resources["Item.Hover"] = Frozen(Color.FromArgb((byte)(darkSurface ? 20 : 13), overlay.R, overlay.G, overlay.B));
        Resources["Item.Pressed"] = Frozen(Color.FromArgb((byte)(darkSurface ? 13 : 8), overlay.R, overlay.G, overlay.B));
        Resources["Bar.Active"] = Frozen(Color.FromArgb((byte)(darkSurface ? 30 : 22), overlay.R, overlay.G, overlay.B));
        // Context menus and popups of the bar inherit the text colors above, so they need the matching background.
        var popup = darkSurface ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xF9, 0xF9, 0xF9);
        Resources["Overlay.Background"] = Frozen(Color.FromArgb(247, popup.R, popup.G, popup.B));
        Resources["Card.Border"] = Frozen(Color.FromArgb(20, overlay.R, overlay.G, overlay.B));
        Resources["Divider"] = Frozen(Color.FromArgb(26, overlay.R, overlay.G, overlay.B));
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>Moves the window (physical pixels) and keeps it above normal windows. Does nothing if it is there already.</summary>
    public void Place(ScreenRect rect)
    {
        var width = Math.Max(1, rect.Width);
        var height = Math.Max(1, rect.Height);
        if (WindowActivator.IsAt(_hwnd, rect.Left, rect.Top, width, height)) return;
        WindowActivator.PlaceTopmost(_hwnd, rect.Left, rect.Top, width, height);
    }

    /// <summary>Moves the window directly below another one of the bar.</summary>
    public void PlaceBelow(ScreenRect rect, IntPtr above) =>
        WindowActivator.PlaceBelow(_hwnd, above, rect.Left, rect.Top, Math.Max(1, rect.Width), Math.Max(1, rect.Height));

    /// <summary>
    /// WS_EX_NOACTIVATE does not hold against windows of the same program: a click on the bar took the activation from
    /// the settings window, which was then activated again instead of minimized.
    /// </summary>
    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3;
        if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
        WindowsFlyout.OnBarPressed(hwnd);
        handled = true;
        return MA_NOACTIVATE;
    }

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    private void OnTaskManager(object sender, RoutedEventArgs e) => TaskManagerRequested?.Invoke(this, EventArgs.Empty);
}
