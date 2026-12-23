using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>An opened folder or category grows out of the tile that was clicked.</summary>
public static class ZoomOpen
{
    private static readonly Duration Time = TimeSpan.FromMilliseconds(220);

    /// <param name="cover">Becomes visible with the folder; direct parent of <paramref name="card"/>.</param>
    /// <param name="opened">The opened item, to find its tile.</param>
    public static void Attach(FrameworkElement cover, FrameworkElement card, Func<StartMenuViewModel, object?> opened)
    {
        var scale = new ScaleTransform();
        card.RenderTransform = scale;
        cover.IsVisibleChanged += (_, e) =>
        {
            Stop();
            if (e.NewValue is false || cover.DataContext is not StartMenuViewModel vm) return;
            if (!vm.Settings.Appearance.Animations || !SystemParameters.ClientAreaAnimation) return;

            // Its size is only known after the layout; until then it must not flash up in full size.
            card.Opacity = 0;
            cover.Dispatcher.BeginInvoke(() =>
            {
                card.Opacity = 1;
                if (!cover.IsVisible || card.ActualWidth <= 0) return;
                var (from, origin) = Start(new Rect((Point)VisualTreeHelper.GetOffset(card), card.RenderSize), TileOf(cover, opened(vm)));
                card.RenderTransformOrigin = origin;
                var grow = new DoubleAnimation(from, 1, Time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                card.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { FillBehavior = FillBehavior.Stop });
            }, DispatcherPriority.Loaded);
        };

        void Stop()
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            card.BeginAnimation(UIElement.OpacityProperty, null);
            card.Opacity = 1;
        }
    }

    /// <summary>First size and fixed point, so that the card starts exactly on the tile. Without a tile it grows from its middle.</summary>
    public static (double Scale, Point Origin) Start(Rect card, Rect? tile)
    {
        if (tile is not { Width: > 0, Height: > 0 } t || card.Width <= 0 || card.Height <= 0) return (0.6, new Point(0.5, 0.5));
        var scale = Math.Clamp(t.Width / card.Width, 0.15, 0.6);
        return (scale, new Point(Fixed(card.Left, card.Width, t.Left + t.Width / 2), Fixed(card.Top, card.Height, t.Top + t.Height / 2)));

        // The point that stays in place while the middle of the card moves from the tile to its own place.
        double Fixed(double start, double length, double tileMiddle) =>
            0.5 + (tileMiddle - (start + length / 2)) / ((1 - scale) * length);
    }

    private static Rect? TileOf(FrameworkElement cover, object? opened)
    {
        if (opened is null) return null;
        DependencyObject top = cover;
        while (VisualTreeHelper.GetParent(top) is { } parent) top = parent;
        var tile = ArrowKeys.First<ButtonBase>(top, b => ReferenceEquals(b.DataContext, opened) && !cover.IsAncestorOf(b));
        return tile?.TransformToVisual(cover).TransformBounds(new Rect(tile.RenderSize));
    }
}
