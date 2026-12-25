using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>One window in the preview popup.</summary>
public sealed record PreviewItem(long Handle, string Title, ImageSource? Icon);

/// <summary>The windows on one monitor.</summary>
/// <param name="Divider">The line to the monitor on its left.</param>
public sealed record PreviewMonitor(IReadOnlyList<PreviewItem> Windows, Thickness Divider);

/// <summary>Monitors side by side.</summary>
/// <param name="Divider">The line to the monitors above.</param>
public sealed record PreviewRow(IReadOnlyList<PreviewMonitor> Monitors, Thickness Divider);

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

    /// <summary>Shows the windows, arranged like their monitors (see MonitorOrder); thumbnails are registered once WPF has laid out the boxes.</summary>
    public void SetItems(IEnumerable<IReadOnlyList<IReadOnlyList<PreviewItem>>> rows)
    {
        ClearThumbnails();
        DataContext = rows.Select((row, y) => new PreviewRow(
            row.Select((windows, x) => new PreviewMonitor(windows, new Thickness(x > 0 ? 1 : 0, 0, 0, 0))).ToList(),
            new Thickness(0, y > 0 ? 1 : 0, 0, 0))).ToList();
        Dispatcher.BeginInvoke(UpdateThumbnails, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>Registers / positions the DWM thumbnails over the placeholder boxes.</summary>
    public void UpdateThumbnails()
    {
        ClearThumbnails();
        if (!IsVisible) return;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var box in ThumbBoxes(Items))
        {
            if (box.ActualWidth <= 0 || box.DataContext is not PreviewItem item) continue;
            var thumb = WindowThumbnail.Create(_hwnd, new IntPtr(item.Handle));
            if (thumb is null) continue;
            var origin = box.TransformToAncestor(this).Transform(new Point(0, 0));
            thumb.Show((int)Math.Round(origin.X * scale), (int)Math.Round(origin.Y * scale),
                (int)Math.Round(box.ActualWidth * scale), (int)Math.Round(box.ActualHeight * scale));
            _thumbnails.Add(thumb);
        }
    }

    /// <summary>The boxes Windows draws the live pictures into.</summary>
    public static IEnumerable<FrameworkElement> ThumbBoxes(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Border { Tag: "Thumbnail" } b) yield return b;
            else foreach (var box in ThumbBoxes(child)) yield return box;
        }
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
