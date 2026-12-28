using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// A button of the bar. Its template has an invisible part that reaches to the screen edge ("Bar.EdgeReach"), so the
/// pointer can simply be thrown against the edge. A normal button drops the click as soon as the pointer moves
/// outside its own size; this one accepts the invisible part too.
/// </summary>
public sealed class EdgeButton : Button
{
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (EdgeReach.IsPressedInside(this, e)) IsPressed = e.Handled = true;
        else base.OnMouseMove(e);
    }
}

/// <summary>The same for the button that opens the hidden notification icons.</summary>
public sealed class EdgeToggleButton : ToggleButton
{
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (EdgeReach.IsPressedInside(this, e)) IsPressed = e.Handled = true;
        else base.OnMouseMove(e);
    }
}

public static class EdgeReach
{
    private const double Far = -200; // more than enough: the window of the bar ends at the screen edge

    /// <summary>
    /// How far a button takes clicks beyond its own size: to the screen edge, also across the gap of the floating bar.
    /// </summary>
    /// <param name="last">The last button of the bar: also to the end of the bar, so the whole corner belongs to it.</param>
    /// <param name="first">The first one: also to the beginning of the bar.</param>
    public static Thickness For(BarEdge edge, bool last = false, bool first = false)
    {
        var (before, after) = (first ? Far : 0, last ? Far : 0);
        return edge switch
        {
            BarEdge.Top => new Thickness(before, Far, after, 0),
            BarEdge.Left => new Thickness(Far, before, 0, after),
            BarEdge.Right => new Thickness(0, before, Far, after),
            _ => new Thickness(before, 0, after, Far),
        };
    }

    public static bool IsPressedInside(ButtonBase button, MouseEventArgs e) =>
        button.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed
        && VisualTreeHelper.GetDescendantBounds(button).Contains(e.GetPosition(button));
}
