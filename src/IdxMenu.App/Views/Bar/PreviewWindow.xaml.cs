using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>One window in the preview popup.</summary>
public sealed record PreviewItem(long Handle, string Title, ImageSource? Icon);

/// <summary>Popup above a bar button with a live DWM thumbnail of each of its windows.</summary>
public partial class PreviewWindow : Window
{
    private readonly List<WindowThumbnail> _thumbnails = new();
    private IntPtr _hwnd;

    public PreviewWindow()
    {
        InitializeComponent();
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    public IntPtr Handle => _hwnd;
    public event EventHandler<long>? ActivateRequested;
    public event EventHandler<long>? CloseRequested;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(_hwnd) is { CompositionTarget: { } target })
            target.BackgroundColor = Colors.Transparent;
        Backdrop.MakeToolWindow(_hwnd);
        Backdrop.MakeNoActivate(_hwnd);
    }

    public void ApplyMaterial(Core.Models.BackdropKind kind, bool dark, uint? borderRgb) =>
        Backdrop.Apply(_hwnd, kind, dark, 8, borderRgb);

    /// <summary>Shows the items; thumbnails are registered once WPF has laid out the boxes.</summary>
    public void SetItems(IReadOnlyList<PreviewItem> items)
    {
        ClearThumbnails();
        DataContext = items;
        Dispatcher.BeginInvoke(UpdateThumbnails, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>Registers / positions the DWM thumbnails over the placeholder boxes.</summary>
    public void UpdateThumbnails()
    {
        ClearThumbnails();
        if (!IsVisible || DataContext is not IReadOnlyList<PreviewItem> items) return;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        for (var i = 0; i < items.Count; i++)
        {
            if (Items.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container) continue;
            var box = FindThumb(container);
            if (box is null || box.ActualWidth <= 0) continue;
            var thumb = WindowThumbnail.Create(_hwnd, new IntPtr(items[i].Handle));
            if (thumb is null) continue;
            var origin = box.TransformToAncestor(this).Transform(new Point(0, 0));
            thumb.Show((int)Math.Round(origin.X * scale), (int)Math.Round(origin.Y * scale),
                (int)Math.Round(box.ActualWidth * scale), (int)Math.Round(box.ActualHeight * scale));
            _thumbnails.Add(thumb);
        }
    }

    private static FrameworkElement? FindThumb(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Border { Tag: "Thumbnail" } b) return b;
            if (FindThumb(child) is { } found) return found;
        }
        return null;
    }

    public void ClearThumbnails()
    {
        foreach (var t in _thumbnails) t.Dispose();
        _thumbnails.Clear();
    }

    private void OnActivate(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PreviewItem item }) ActivateRequested?.Invoke(this, item.Handle);
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { DataContext: PreviewItem item }) CloseRequested?.Invoke(this, item.Handle);
    }

    protected override void OnClosed(EventArgs e)
    {
        ClearThumbnails();
        base.OnClosed(e);
    }
}
