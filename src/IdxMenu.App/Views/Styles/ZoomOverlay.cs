using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Styles;

/// <summary>An opened folder or category: it grows out of the tile that was clicked and shrinks back into it.</summary>
public abstract class ZoomOverlay : UserControl
{
    private static readonly TimeSpan OpenTime = TimeSpan.FromMilliseconds(220);
    private const double BlurRadius = 24;
    private static readonly TimeSpan CloseTime = TimeSpan.FromMilliseconds(160);

    /// <summary>The item that is open in the menu, null when closed. A binding, so that the menu does not hold old views.</summary>
    public static readonly DependencyProperty OpenedProperty = DependencyProperty.Register(
        nameof(Opened), typeof(object), typeof(ZoomOverlay), new PropertyMetadata(null, (d, e) => ((ZoomOverlay)d).OnOpened(e.NewValue)));

    /// <summary>The item on the card. It stays until the card is gone; the content would vanish before it otherwise.</summary>
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(object), typeof(ZoomOverlay));

    private readonly ScaleTransform _scale = new();
    private FrameworkElement? _cover;
    private FrameworkElement? _card;
    private readonly List<UIElement> _behind = new(); // blurred while the card is open
    private int _run; // tells an outdated animation from the current one

    public object? Opened { get => GetValue(OpenedProperty); set => SetValue(OpenedProperty, value); }
    public object? Item { get => GetValue(ItemProperty); private set => SetValue(ItemProperty, value); }

    /// <summary>The card is on its way back; the menu below can be used already.</summary>
    public bool IsClosing { get; private set; }

    /// <param name="cover">Visible with the card and its direct parent.</param>
    protected void Attach(FrameworkElement cover, FrameworkElement card, string openedPath)
    {
        (_cover, _card) = (cover, card);
        card.RenderTransform = _scale;
        cover.Visibility = Visibility.Collapsed;
        IsVisibleChanged += (_, _) => { if (!IsVisible && IsClosing) Close(); };
        SetBinding(OpenedProperty, openedPath);
    }

    private bool Animated => IsVisible && SystemParameters.ClientAreaAnimation
        && DataContext is StartMenuViewModel { Settings.Appearance.Animations: true };

    private void OnOpened(object? opened)
    {
        if (_cover is null || _card is null) return;
        if (opened is null)
        {
            if (_cover.Visibility == Visibility.Visible && !IsClosing) StartClosing();
            return;
        }
        Item = opened;
        if (_cover.Visibility == Visibility.Visible && !IsClosing) return; // only its content changed

        Stop();
        _cover.Visibility = Visibility.Visible;
        BlurBehind();
        if (!Animated) return;
        // Its size is only known after the layout; until then it must not flash up in full size.
        _card.Opacity = 0;
        var run = _run;
        Dispatcher.BeginInvoke(() =>
        {
            if (run != _run) return;
            _card.Opacity = 1;
            var from = Place();
            Animate(from, 1, OpenTime, EasingMode.EaseOut);
            _card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        }, DispatcherPriority.Loaded);
    }

    private void StartClosing()
    {
        if (!Animated)
        {
            Close();
            return;
        }
        // From wherever it is: it may still be growing.
        var (scale, opacity) = (_scale.ScaleX, _card!.Opacity);
        Stop();
        IsClosing = true;
        _cover!.IsHitTestVisible = false;
        var run = _run;
        var to = Place();
        var fade = new DoubleAnimation(opacity, 0, CloseTime) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        fade.Completed += (_, _) => { if (run == _run) Close(); };
        Animate(scale, to, CloseTime, EasingMode.EaseIn);
        foreach (var element in _behind)
            (element.Effect as BlurEffect)?.BeginAnimation(BlurEffect.RadiusProperty, new DoubleAnimation(0, CloseTime));
        _card.BeginAnimation(OpacityProperty, fade);
    }

    private void Close()
    {
        _cover!.Visibility = Visibility.Collapsed;
        Stop();
        ClearBehind();
        Item = null;
    }

    /// <summary>
    /// Frosted glass: the card is see-through, so the part of the menu below it is blurred – its names would show
    /// through the names on the card otherwise. Everything in the same cell of the parent lies behind the card.
    /// </summary>
    private void BlurBehind()
    {
        ClearBehind();
        if (VisualTreeHelper.GetParent(this) is not Panel panel) return;
        foreach (UIElement element in panel.Children)
        {
            if (element is ZoomOverlay || Grid.GetRow(element) != Grid.GetRow(this) || Grid.GetColumn(element) != Grid.GetColumn(this)) continue;
            var blur = new BlurEffect { Radius = BlurRadius, RenderingBias = RenderingBias.Performance };
            element.Effect = blur;
            _behind.Add(element);
            if (Animated) blur.BeginAnimation(BlurEffect.RadiusProperty, new DoubleAnimation(0, BlurRadius, OpenTime));
        }
    }

    private void ClearBehind()
    {
        foreach (var element in _behind) element.Effect = null;
        _behind.Clear();
    }

    private void Stop()
    {
        _run++;
        IsClosing = false;
        _cover!.IsHitTestVisible = true;
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _card!.BeginAnimation(OpacityProperty, null);
        _card.Opacity = 1;
    }

    private void Animate(double from, double to, TimeSpan time, EasingMode mode)
    {
        var zoom = new DoubleAnimation(from, to, time) { EasingFunction = new CubicEase { EasingMode = mode } };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, zoom);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, zoom);
    }

    /// <summary>Sets the fixed point for the tile and returns the size of the card on it.</summary>
    private double Place()
    {
        var (scale, origin) = OnTile(new Rect((Point)VisualTreeHelper.GetOffset(_card!), _card!.RenderSize), TileOf(Item));
        _card.RenderTransformOrigin = origin;
        return scale;
    }

    /// <summary>Size and fixed point with which the card lies exactly on the tile. Without a tile it is the middle of the card.</summary>
    public static (double Scale, Point Origin) OnTile(Rect card, Rect? tile)
    {
        if (tile is not { Width: > 0, Height: > 0 } t || card.Width <= 0 || card.Height <= 0) return (0.6, new Point(0.5, 0.5));
        var scale = Math.Clamp(t.Width / card.Width, 0.15, 0.6);
        return (scale, new Point(Fixed(card.Left, card.Width, t.Left + t.Width / 2), Fixed(card.Top, card.Height, t.Top + t.Height / 2)));

        // The point that stays in place while the middle of the card moves between the tile and its own place.
        double Fixed(double start, double length, double tileMiddle) =>
            0.5 + (tileMiddle - (start + length / 2)) / ((1 - scale) * length);
    }

    private Rect? TileOf(object? item)
    {
        if (item is null) return null;
        DependencyObject top = this;
        while (VisualTreeHelper.GetParent(top) is { } parent) top = parent;
        var tile = ArrowKeys.First<ButtonBase>(top, b => ReferenceEquals(b.DataContext, item) && !IsAncestorOf(b));
        return tile?.TransformToVisual(_cover!).TransformBounds(new Rect(tile.RenderSize));
    }
}
