using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using IdxMenu.Core.Motion;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>
/// The dragged item (setting "Making room"): it floats under the pointer on a surface of its own, above all others, and
/// glides to its place when it is dropped.
/// </summary>
public sealed class DragCard : Window
{
    /// <summary>Room for the shadow.</summary>
    private const double Room = 24;
    /// <summary>What leaves its list fades out and gets this small.</summary>
    private const double SmallerWhenGone = 0.94;
    /// <summary>Above an item that would take it in, so that the item is seen.</summary>
    private const double SmallerAbove = 0.55;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Border _surface;
    private readonly IntPtr _hwnd;
    private readonly double _scale;
    private readonly (int X, int Y) _grab; // from the corner of the window to the pointer
    private (int X, int Y) _from, _to;
    private Spring _way;
    private Spring _size = new(1);
    private bool _small;
    private double _duration;
    private bool _flying, _fades;
    private Action? _landed;

    /// <param name="item">Shown as it looks now.</param>
    /// <param name="grab">Where the pointer holds it.</param>
    private DragCard(FrameworkElement item, Point grab)
    {
        _scale = VisualTreeHelper.GetDpi(item).DpiScaleX;
        var size = item.RenderSize;
        Title = "IDX drag";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = ShowActivated = IsHitTestVisible = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Top = -32000;
        (Width, Height) = (size.Width + 2 * Room, size.Height + 2 * Room);
        _surface = new Border
        {
            Margin = new Thickness(Room),
            Background = item.TryFindResource("Overlay.Background") as Brush,
            CornerRadius = item.TryFindResource("Item.CornerRadius") is CornerRadius corner ? corner : new CornerRadius(6),
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Direction = 270, Opacity = 0.35 },
            RenderTransformOrigin = new Point(grab.X / size.Width, grab.Y / size.Height),
            Child = new Grid
            {
                Children =
                {
                    new Image { Source = Picture(item, size, _scale), Stretch = Stretch.Fill },
                    new Border
                    {
                        BorderThickness = new Thickness(1),
                        BorderBrush = item.TryFindResource("Card.Border") as Brush,
                        CornerRadius = item.TryFindResource("Item.CornerRadius") is CornerRadius same ? same : new CornerRadius(6),
                    },
                },
            },
        };
        Content = _surface;
        // Owned by the window of the list: that one comes to the front after a drop, and must not cover it.
        var window = new WindowInteropHelper(this);
        if (PresentationSource.FromVisual(item) is HwndSource list) window.Owner = list.Handle;
        _hwnd = window.EnsureHandle();
        Backdrop.MakeToolWindow(_hwnd);
        Backdrop.MakeNoActivate(_hwnd);
        Backdrop.MakeMouseTransparent(_hwnd);
        _grab = ((int)Math.Round((Room + grab.X) * _scale), (int)Math.Round((Room + grab.Y) * _scale));
    }

    /// <summary>Lifts an item off its list; null when there is nothing to be seen of it.</summary>
    public static DragCard? Lift(FrameworkElement item)
    {
        if (item.RenderSize is not { Width: > 0, Height: > 0 } || PresentationSource.FromVisual(item) is null) return null;
        var (x, y) = WindowActivator.CursorPosition();
        var card = new DragCard(item, item.PointFromScreen(new Point(x, y)));
        card.Follow();
        card.Show();
        card.Follow(); // the size may have changed with the monitor
        CompositionTarget.Rendering += card.OnFrame;
        return card;
    }

    public static RenderTargetBitmap Picture(FrameworkElement item, Size size, double scale)
    {
        // The brush counts from the parent.
        var corner = VisualTreeHelper.GetParent(item) is Visual parent ? item.TransformToAncestor(parent).Transform(new Point()) : new Point();
        var drawing = new DrawingVisual();
        using (var dc = drawing.RenderOpen())
            dc.DrawRectangle(new VisualBrush(item) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top,
                ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(corner, size) }, null, new Rect(size));
        var picture = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(drawing);
        picture.Freeze();
        return picture;
    }

    /// <summary>Makes itself small above an item that would form a folder with it.</summary>
    public void StepBack(bool small) => _small = small;

    private void Follow()
    {
        var (x, y) = WindowActivator.CursorPosition();
        MoveTo(x - _grab.X, y - _grab.Y);
    }

    private void MoveTo(int x, int y)
    {
        _from = (x, y);
        WindowActivator.MoveTopmost(_hwnd, x, y);
    }

    /// <summary>Glides to an item that is there already but not seen yet.</summary>
    /// <param name="fades">It disappears in the item, e.g. in a folder.</param>
    public void LandOn(FrameworkElement item, bool fades, Action landed)
    {
        var at = item.PointToScreen(new Point());
        var room = Room * _scale;
        _fades = fades;
        Fly(((int)Math.Round(at.X - room), (int)Math.Round(at.Y - room)), landed);
    }

    /// <summary>Its list does not hold it any more, or does not show it.</summary>
    public void Vanish()
    {
        _fades = true;
        Fly(_from, null);
    }

    private void Fly((int X, int Y) to, Action? landed)
    {
        (_to, _landed, _flying) = (to, landed, true);
        _small &= _fades;
        _way.Set(0);
        _duration = SystemParameters.ClientAreaAnimation ? Spring.Duration(Math.Max(Math.Abs(to.X - _from.X), Math.Abs(to.Y - _from.Y)) / _scale) : 0;
        _clock.Restart();
        if (_duration == 0) End();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var step = Math.Min(0.05, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        _size.Step(_small ? SmallerAbove : 1, Spring.Duration(0), step);
        if (!_flying)
        {
            Show(_size.Value, 1);
            Follow();
            return;
        }
        _way.Step(1, _duration, step);
        var part = Math.Clamp(_way.Value, 0, 1);
        WindowActivator.MoveTopmost(_hwnd, (int)Math.Round(_from.X + (_to.X - _from.X) * part), (int)Math.Round(_from.Y + (_to.Y - _from.Y) * part));
        Show(_size.Value * (_fades ? 1 - (1 - SmallerWhenGone) * part : 1), _fades ? 1 - part : 1);
        if (_way.IsAt(1, 0.01)) End();
    }

    private void Show(double size, double opacity)
    {
        _surface.Opacity = opacity;
        _surface.RenderTransform = Math.Abs(size - 1) < 0.002 ? Transform.Identity : new ScaleTransform(size, size);
    }

    private void End()
    {
        CompositionTarget.Rendering -= OnFrame;
        var landed = _landed;
        _landed = null;
        landed?.Invoke();
        Close();
    }
}
