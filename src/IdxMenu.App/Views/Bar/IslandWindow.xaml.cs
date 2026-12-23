using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>A borderless, non-activating, topmost tool window that hosts one island of the IDX bar.</summary>
public partial class IslandWindow : Window
{
    private IntPtr _hwnd;

    /// <param name="content">Fills the window.</param>
    public IslandWindow(FrameworkElement content, object dataContext)
    {
        InitializeComponent();
        DataContext = dataContext;
        Host.Content = content;
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    public IntPtr Handle => _hwnd;
    public event EventHandler? SettingsRequested;
    public event EventHandler? TaskManagerRequested;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(_hwnd) is { CompositionTarget: { } target })
            target.BackgroundColor = Colors.Transparent;
        Backdrop.MakeToolWindow(_hwnd);
        Backdrop.MakeNoActivate(_hwnd);
    }

    /// <summary>
    /// The bar's own look (see <see cref="BarAppearance"/>): the color is painted here, the window effect only adds
    /// blur or transparency behind it. Text, hover and menu colors stay readable on it. Independent of the start menu.
    /// </summary>
    public void ApplyMaterial(TaskbarLook look, bool darkSurface)
    {
        Backdrop.Apply(_hwnd, BackdropKind.Solid, darkSurface, 0, null); // square corners, no border, dark frame
        Backdrop.ApplyLook(_hwnd, BarAppearance.Underlay(look));
        Root.Background = Frozen(Color.FromArgb(look.A, look.R, look.G, look.B));

        var fg = darkSurface ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A);
        var overlay = darkSurface ? Colors.White : Colors.Black;
        Resources["Text.Primary"] = Frozen(fg);
        Resources["Text.Secondary"] = Frozen(Color.FromArgb((byte)(darkSurface ? 184 : 168), fg.R, fg.G, fg.B));
        Resources["Item.Hover"] = Frozen(Color.FromArgb((byte)(darkSurface ? 20 : 13), overlay.R, overlay.G, overlay.B));
        Resources["Item.Pressed"] = Frozen(Color.FromArgb((byte)(darkSurface ? 13 : 8), overlay.R, overlay.G, overlay.B));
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

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    private void OnTaskManager(object sender, RoutedEventArgs e) => TaskManagerRequested?.Invoke(this, EventArgs.Empty);
}
