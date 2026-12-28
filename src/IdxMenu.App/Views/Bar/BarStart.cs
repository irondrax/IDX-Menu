using System.Windows;
using System.Windows.Controls;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// What stands at the beginning of the bar, in a row. Whatever comes first at the moment gets the whole corner of the
/// screen (see <see cref="EdgeReach"/>), like the button for the desktop at the other end.
/// </summary>
public sealed class BarStart : StackPanel
{
    private readonly BarEdge _edge;
    private FrameworkElement? _first;

    public BarStart(BarEdge edge)
    {
        _edge = edge;
        Orientation = edge is BarEdge.Left or BarEdge.Right ? Orientation.Vertical : Orientation.Horizontal;
    }

    protected override Size ArrangeOverride(Size size)
    {
        var first = Children.OfType<FrameworkElement>()
            .FirstOrDefault(c => (Orientation == Orientation.Vertical ? c.DesiredSize.Height : c.DesiredSize.Width) > 0);
        if (first != _first)
        {
            _first?.Resources.Remove(KeyFor(_first));
            if (first is not null) first.Resources[KeyFor(first)] = EdgeReach.For(_edge, first: true);
            _first = first;
        }
        return base.ArrangeOverride(size);
    }

    /// <summary>Of several icons only the first reaches into the corner: the others would lie over it.</summary>
    private static string KeyFor(FrameworkElement part) => part is TrayIslandView ? "Bar.FirstReach" : "Bar.EdgeReach";
}
