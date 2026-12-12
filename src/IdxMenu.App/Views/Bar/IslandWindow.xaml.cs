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

    /// <summary>The menu material, or – for "appearance by situation" – a taskbar look that replaces it.</summary>
    public void ApplyMaterial(BackdropKind kind, bool dark, double cornerRadius, uint? borderRgb, TaskbarLook? look)
    {
        var radius = new CornerRadius(cornerRadius);
        Root.CornerRadius = radius;
        GlassBack.CornerRadius = radius;
        GlassEdge.CornerRadius = radius;
        if (look is { IsDefault: false } l)
        {
            Backdrop.Apply(_hwnd, BackdropKind.Solid, dark, cornerRadius, borderRgb);
            Backdrop.ApplyLook(_hwnd, l);
            Root.Background = Brushes.Transparent;
            GlassBack.Visibility = Visibility.Collapsed;
            GlassEdge.Visibility = Visibility.Collapsed;
        }
        else
        {
            Backdrop.Apply(_hwnd, kind, dark, cornerRadius, borderRgb);
            Root.SetResourceReference(Border.BackgroundProperty, "Menu.Tint");
            GlassBack.ClearValue(VisibilityProperty);
            GlassEdge.ClearValue(VisibilityProperty);
        }
    }

    /// <summary>Moves the window (physical pixels) and keeps it above normal windows.</summary>
    public void Place(ScreenRect rect) =>
        WindowActivator.PlaceTopmost(_hwnd, rect.Left, rect.Top, Math.Max(1, rect.Width), Math.Max(1, rect.Height));

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    private void OnTaskManager(object sender, RoutedEventArgs e) => TaskManagerRequested?.Invoke(this, EventArgs.Empty);
}
