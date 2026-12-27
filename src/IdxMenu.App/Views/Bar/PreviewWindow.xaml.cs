using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.Core.Motion;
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
    private readonly List<(WindowThumbnail Picture, Rect Box)> _thumbnails = new();
    private IntPtr _hwnd;

    public PreviewWindow()
    {
        InitializeComponent();
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        Growth = new PreviewGrowth(this, Root, PlaceThumbnails, () =>
        {
            Hide();
            ClearThumbnails();
        });
        IsVisibleChanged += (_, _) => { if (!IsVisible) Growth.End(); };
    }

    public IntPtr Handle => _hwnd;
    internal PreviewGrowth Growth { get; }
    public event EventHandler<long>? ActivateRequested;
    public event EventHandler<long>? CloseRequested;
    /// <summary>The pointer rests on the picture of this window; null = on none any more.</summary>
    public event EventHandler<long?>? HoverChanged;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(_hwnd) is { CompositionTarget: { } target })
            target.BackgroundColor = Colors.Transparent;
        Backdrop.MakeToolWindow(_hwnd);
        Backdrop.MakeNoActivate(_hwnd);
    }

    /// <param name="grows">It grows out of its symbol: the glass lies below the window then (see <see cref="PreviewGrowth"/>).</param>
    public void ApplyMaterial(Core.Models.BackdropKind kind, bool dark, uint? borderRgb, bool grows)
    {
        if (grows) Backdrop.Apply(_hwnd, Core.Models.BackdropKind.Transparent, dark, 0, null);
        else Backdrop.Apply(_hwnd, kind, dark, 8, borderRgb);
        Root.CornerRadius = Line.CornerRadius = new CornerRadius(grows ? PreviewGrowth.Radius : 0);
        // Windows draws the border of the other one.
        Line.Visibility = grows ? Visibility.Visible : Visibility.Collapsed;
        if (grows) Growth.Prepare(kind is not (Core.Models.BackdropKind.Solid or Core.Models.BackdropKind.Transparent));
        else Growth.End();
    }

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
            var at = new Rect(box.TransformToAncestor(Root).Transform(new Point(0, 0)), new Size(box.ActualWidth, box.ActualHeight));
            _thumbnails.Add((thumb, at));
            if (!Growth.IsOn)
                thumb.Show((int)Math.Round(at.X * scale), (int)Math.Round(at.Y * scale), (int)Math.Round(at.Width * scale), (int)Math.Round(at.Height * scale));
        }
        if (Growth.IsOn) PlaceThumbnails(Growth.Frame);
    }

    /// <summary>The pictures in a window that is growing, and in one that has grown.</summary>
    private void PlaceThumbnails(GrowthFrame f)
    {
        var s = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var (picture, box) in _thumbnails)
            picture.Show(box.X * s, box.Y * s, box.Width * s, box.Height * s, (f.ScaleX, f.ScaleY), (f.ContentX * s, f.ContentY * s),
                (f.Area.X * s, f.Area.Y * s, f.Area.Right * s, f.Area.Bottom * s), f.Opacity);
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
        foreach (var (picture, _) in _thumbnails) picture.Dispose();
        _thumbnails.Clear();
    }

    private void OnActivate(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PreviewItem item }) ActivateRequested?.Invoke(this, item.Handle);
    }

    private void OnItemEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PreviewItem item }) HoverChanged?.Invoke(this, item.Handle);
    }

    private void OnItemLeave(object sender, System.Windows.Input.MouseEventArgs e) => HoverChanged?.Invoke(this, null);

    private void OnClose(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { DataContext: PreviewItem item }) CloseRequested?.Invoke(this, item.Handle);
    }

    protected override void OnClosed(EventArgs e)
    {
        ClearThumbnails();
        Growth.Dispose();
        base.OnClosed(e);
    }
}
