using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>A borderless, non-activating, topmost tool window that hosts one island of the IDX bar.</summary>
public partial class IslandWindow : Window
{
    private IntPtr _hwnd;

    /// <param name="sizeToContent">
    /// True: the content is measured without limits (its size decides the island length, see <see cref="Content"/>).
    /// False: the content fills the window (full width bar).
    /// </param>
    public IslandWindow(FrameworkElement content, object dataContext, bool sizeToContent)
    {
        InitializeComponent();
        DataContext = dataContext;
        IslandContent = content;
        if (sizeToContent) FreeHost.Children.Add(content);
        else Host.Content = content;
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    public IntPtr Handle => _hwnd;
    public FrameworkElement IslandContent { get; }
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
    /// The bar's own look: a window effect in the bar color (see <see cref="Core.Taskbar.Bar.BarAppearance"/>),
    /// with text and hover colors that stay readable on it. Independent of the start menu material.
    /// </summary>
    public void ApplyMaterial(TaskbarLook look, bool darkSurface)
    {
        Root.CornerRadius = new CornerRadius(0);
        Backdrop.Apply(_hwnd, BackdropKind.Solid, darkSurface, 0, null); // square corners, no border, dark frame
        Backdrop.ApplyLook(_hwnd, look);
        Root.Background = Brushes.Transparent;
        GlassBack.Visibility = Visibility.Collapsed;
        GlassEdge.Visibility = Visibility.Collapsed;

        var fg = darkSurface ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A);
        var overlay = darkSurface ? Colors.White : Colors.Black;
        Resources["Text.Primary"] = Frozen(fg);
        Resources["Text.Secondary"] = Frozen(Color.FromArgb((byte)(darkSurface ? 184 : 168), fg.R, fg.G, fg.B));
        Resources["Item.Hover"] = Frozen(Color.FromArgb((byte)(darkSurface ? 20 : 13), overlay.R, overlay.G, overlay.B));
        Resources["Item.Pressed"] = Frozen(Color.FromArgb((byte)(darkSurface ? 13 : 8), overlay.R, overlay.G, overlay.B));
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>Moves the window (physical pixels) and keeps it above normal windows.</summary>
    public void Place(ScreenRect rect) =>
        WindowActivator.PlaceTopmost(_hwnd, rect.Left, rect.Top, Math.Max(1, rect.Width), Math.Max(1, rect.Height));

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    private void OnTaskManager(object sender, RoutedEventArgs e) => TaskManagerRequested?.Invoke(this, EventArgs.Empty);
}
