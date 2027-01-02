using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using IdxMenu.Core.Motion;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>One window in the preview popup.</summary>
public sealed partial class PreviewItem(long handle, string title, ImageSource? icon) : ObservableObject
{
    public long Handle => handle;
    public string Title => title;
    public ImageSource? Icon => icon;

    /// <summary>What a player offers; null for all other windows.</summary>
    [ObservableProperty] public partial PlayerState? Media { get; private set; }
    [ObservableProperty] public partial WindowProgress Progress { get; private set; }

    /// <param name="progress">As reported to the taskbar; it counts finer than the state of a player.</param>
    /// <returns>True when a row came or went: the window needs another size.</returns>
    public bool Update(WindowProgress progress, PlayerState? media)
    {
        var before = (Media is null, Progress.IsShown);
        Media = media;
        Progress = progress.IsShown ? progress : media?.Progress ?? default;
        return before != (Media is null, Progress.IsShown);
    }
}

/// <summary>The windows on one monitor.</summary>
/// <param name="Divider">The line to the monitor on its left.</param>
public sealed record PreviewMonitor(IReadOnlyList<PreviewItem> Windows, Thickness Divider);

/// <summary>Monitors side by side.</summary>
/// <param name="Divider">The line to the monitors above.</param>
public sealed record PreviewRow(IReadOnlyList<PreviewMonitor> Monitors, Thickness Divider);

/// <summary>Popup above a bar button with a live DWM thumbnail of each of its windows.</summary>
public partial class PreviewWindow : Window
{
    private readonly List<(WindowThumbnail Picture, long Window, Rect Box)> _thumbnails = new();
    private List<long> _shown = [];
    private IntPtr _hwnd;

    public PreviewWindow()
    {
        InitializeComponent();
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        Growth = new WindowGrowth(this, Root, () => _hwnd, () =>
        {
            Hide();
            ClearThumbnails();
        }, ShowThumbnails);
        IsVisibleChanged += (_, _) => { if (!IsVisible) Growth.End(); };
    }

    public IntPtr Handle => _hwnd;
    internal WindowGrowth Growth { get; }
    public event EventHandler<long>? ActivateRequested;
    public event EventHandler<long>? CloseRequested;
    public event EventHandler<(long Window, MediaCommand Command)>? MediaRequested;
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

    /// <param name="grows">It grows out of its symbol: the glass lies below the window then (see <see cref="WindowGrowth"/>).</param>
    public void ApplyMaterial(Core.Models.BackdropKind kind, bool dark, uint? borderRgb, bool grows) =>
        Growth.Dress(Line, kind, dark, WindowGrowth.WindowRadius, borderRgb, grows);

    /// <summary>Shows the windows, arranged like their monitors (see MonitorOrder); thumbnails are registered once WPF has laid out the boxes.</summary>
    public void SetItems(IEnumerable<IReadOnlyList<IReadOnlyList<PreviewItem>>> rows)
    {
        rows = rows.ToList();
        // Only a new title or the like: the pictures stay.
        var windows = rows.SelectMany(row => row).SelectMany(monitor => monitor).Select(item => item.Handle).ToList();
        if (!Growth.IsOn || !windows.SequenceEqual(_shown)) ClearThumbnails();
        _shown = windows;
        DataContext = rows.Select((row, y) => new PreviewRow(
            row.Select((windows, x) => new PreviewMonitor(windows, new Thickness(x > 0 ? 1 : 0, 0, 0, 0))).ToList(),
            new Thickness(0, y > 0 ? 1 : 0, 0, 0))).ToList();
        Dispatcher.BeginInvoke(UpdateThumbnails, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>Registers / positions the DWM thumbnails over the placeholder boxes.</summary>
    public void UpdateThumbnails()
    {
        if (!IsVisible)
        {
            ClearThumbnails();
            return;
        }
        var boxes = new List<(long Window, Rect Box)>();
        foreach (var box in ThumbBoxes(Items))
        {
            if (box.ActualWidth <= 0 || box.DataContext is not PreviewItem item) continue;
            boxes.Add((item.Handle, new Rect(box.TransformToAncestor(Root).Transform(new Point(0, 0)), new Size(box.ActualWidth, box.ActualHeight))));
        }
        if (!Growth.IsOn || !boxes.SequenceEqual(_thumbnails.Select(t => (t.Window, t.Box))))
        {
            ClearThumbnails();
            foreach (var (window, box) in boxes)
                if (WindowThumbnail.Create(_hwnd, new IntPtr(window)) is { } picture) _thumbnails.Add((picture, window, box));
        }
        ShowThumbnails(Growth.IsOn ? Growth.PictureOpacity : 1);
    }

    private void ShowThumbnails(double opacity)
    {
        var s = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var (picture, _, box) in _thumbnails)
            picture.Show((int)Math.Round(box.X * s), (int)Math.Round(box.Y * s), (int)Math.Round(box.Width * s), (int)Math.Round(box.Height * s), opacity);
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
        foreach (var (picture, _, _) in _thumbnails) picture.Dispose();
        _thumbnails.Clear();
        Growth.RestartPictures();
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

    private void OnMedia(object sender, RoutedEventArgs e)
    {
        e.Handled = true; // the preview around it is a button as well
        if (sender is FrameworkElement { DataContext: PreviewItem item, Tag: MediaCommand command }) MediaRequested?.Invoke(this, (item.Handle, command));
    }

    /// <summary>Beside the buttons, and on one that is not possible: not a click on the window.</summary>
    private void OnMediaRow(object sender, System.Windows.Input.MouseButtonEventArgs e) => e.Handled = true;

    protected override void OnClosed(EventArgs e)
    {
        ClearThumbnails();
        Growth.Dispose();
        base.OnClosed(e);
    }
}
