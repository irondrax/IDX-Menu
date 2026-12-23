using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

/// <summary>
/// The content of the start menu and of the quick settings slides in from the edge with the taskbar or the bar and
/// back to it when they close.
/// </summary>
public sealed class EdgeSlide
{
    private const double Distance = 64;
    private static readonly TimeSpan OutTime = TimeSpan.FromMilliseconds(150);

    private readonly FrameworkElement _content;
    private readonly Func<bool> _wanted;
    private readonly TranslateTransform _place = new();
    private readonly DispatcherTimer _leaving;

    /// <param name="wanted">The setting "Animations"; the one of Windows counts as well.</param>
    /// <param name="gone">Hides the window after <see cref="Out"/>.</param>
    public EdgeSlide(FrameworkElement content, Func<bool> wanted, Action gone)
    {
        _content = content;
        _wanted = wanted;
        content.RenderTransform = _place;
        // Not the end of the animation: it may never come, e.g. when the computer is being locked.
        _leaving = new DispatcherTimer(DispatcherPriority.Normal) { Interval = OutTime };
        _leaving.Tick += (_, _) => { _leaving.Stop(); gone(); };
    }

    /// <summary>On the way out: for the user the window is closed already.</summary>
    public bool IsLeaving => _leaving.IsEnabled;

    private bool Animated => _wanted() && SystemParameters.ClientAreaAnimation;

    /// <summary>Where the content comes from.</summary>
    public static Vector From(TaskbarEdge edge) => edge switch
    {
        TaskbarEdge.Left => new(-Distance, 0),
        TaskbarEdge.Top => new(0, -Distance),
        TaskbarEdge.Right => new(Distance, 0),
        _ => new(0, Distance),
    };

    public static TaskbarEdge EdgeOf(BarEdge edge) => edge switch
    {
        BarEdge.Top => TaskbarEdge.Top,
        BarEdge.Left => TaskbarEdge.Left,
        BarEdge.Right => TaskbarEdge.Right,
        _ => TaskbarEdge.Bottom,
    };

    public void In(TaskbarEdge edge)
    {
        Stop(); // the edge may have changed since the last time
        if (!Animated) return;
        var from = From(edge);
        _content.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase() });
        _place.BeginAnimation(TranslateTransform.XProperty, Move(from.X));
        _place.BeginAnimation(TranslateTransform.YProperty, Move(from.Y));

        static DoubleAnimation Move(double start) =>
            new(start, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } };
    }

    /// <summary>The same way back, from wherever the content is: it may still be sliding in.</summary>
    /// <returns>False without animations: the window has to be hidden right away.</returns>
    public bool Out(TaskbarEdge edge)
    {
        if (!Animated) return false;
        var to = From(edge);
        _content.IsHitTestVisible = false;
        _content.BeginAnimation(UIElement.OpacityProperty, Back(0));
        _place.BeginAnimation(TranslateTransform.XProperty, Back(to.X));
        _place.BeginAnimation(TranslateTransform.YProperty, Back(to.Y));
        _leaving.Start();
        return true;

        static DoubleAnimation Back(double end) =>
            new(end, OutTime) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
    }

    /// <summary>Everything at its place, as without an animation.</summary>
    public void Stop()
    {
        _leaving.Stop();
        _content.IsHitTestVisible = true;
        _content.BeginAnimation(UIElement.OpacityProperty, null);
        _place.BeginAnimation(TranslateTransform.XProperty, null);
        _place.BeginAnimation(TranslateTransform.YProperty, null);
    }
}
