using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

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

internal static class EdgeReach
{
    public static bool IsPressedInside(ButtonBase button, MouseEventArgs e) =>
        button.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed
        && VisualTreeHelper.GetDescendantBounds(button).Contains(e.GetPosition(button));
}
