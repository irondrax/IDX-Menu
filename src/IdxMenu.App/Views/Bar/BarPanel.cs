using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// The content of the IDX bar: start button, apps and tray along the bar, centered across it, never overlapping
/// (see <see cref="BarContentLayout"/>). Apps that do not fit between the other two are scaled down.
/// </summary>
public sealed class BarPanel : Panel
{
    private readonly UIElement _start;
    private readonly Viewbox _apps;
    private readonly UIElement _tray;
    private readonly bool _vertical;
    private readonly BarAlignment _alignment;

    public BarPanel(UIElement start, UIElement apps, UIElement tray, bool vertical, BarAlignment alignment)
    {
        _start = start;
        _apps = new Viewbox { Child = apps, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        _tray = tray;
        _vertical = vertical;
        _alignment = alignment;
        Children.Add(_apps);
        Children.Add(_start);
        Children.Add(_tray);
    }

    private double Along(Size s) => _vertical ? s.Height : s.Width;
    private double Across(Size s) => _vertical ? s.Width : s.Height;
    private Size Make(double along, double across) => _vertical ? new Size(across, along) : new Size(along, across);

    protected override Size MeasureOverride(Size available)
    {
        var across = Across(available);
        var free = Make(double.PositiveInfinity, across);
        _start.Measure(free);
        _tray.Measure(free);
        var space = BarContentLayout.AppsSpace(Along(available), Along(_start.DesiredSize), Along(_tray.DesiredSize));
        _apps.Measure(Make(space, across));

        // Fills the bar window; without a limit (never the case in the window) the content decides.
        var length = Along(available);
        if (double.IsInfinity(length))
            length = Along(_start.DesiredSize) + Along(_apps.DesiredSize) + Along(_tray.DesiredSize);
        if (double.IsInfinity(across))
            across = Math.Max(Across(_start.DesiredSize), Math.Max(Across(_apps.DesiredSize), Across(_tray.DesiredSize)));
        return Make(length, across);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var start = Along(_start.DesiredSize);
        var tray = Along(_tray.DesiredSize);
        var p = BarContentLayout.Compute(Along(size), start, Along(_apps.DesiredSize), tray, _alignment);
        Place(_start, 0, start, size);
        Place(_apps, p.AppsOffset, p.AppsLength, size);
        Place(_tray, p.TrayOffset, tray, size);
        return size;
    }

    private void Place(UIElement child, double offset, double length, Size size)
    {
        // An odd rest cannot be halved in whole pixels and would push everything off the center: one pixel wider then.
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var rest = Math.Max(0, Math.Round((Across(size) - Across(child.DesiredSize)) * scale));
        var across = Across(size) - (rest - rest % 2) / scale;
        var side = (Across(size) - across) / 2;
        child.Arrange(new Rect(_vertical ? new Point(side, offset) : new Point(offset, side), Make(length, across)));
    }
}
