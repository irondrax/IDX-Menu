using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.App.Bar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// Gives a small popup of the bar the material and corners of the bar: a popup cannot show frosted glass itself, so a
/// <see cref="PaneWindow"/> lies below it, like below the pills.
/// </summary>
/// <param name="panel">The visible part of the popup.</param>
internal sealed class PopupGlass(Border panel) : IDisposable
{
    /// <summary>As good as invisible, but the mouse does not go through.</summary>
    private static readonly SolidColorBrush MouseOnly = new(Color.FromArgb(1, 0, 0, 0));

    private PaneWindow? _pane;
    private bool _tried;
    private (Point, Size, Core.Taskbar.TaskbarLook, int)? _shown;

    /// <summary>Shows it below the open popup, or brings it in line with a new size or look.</summary>
    public void Update(BarViewModel bar)
    {
        if (bar.Look is not { } look || PresentationSource.FromVisual(panel) is not HwndSource source) return;
        var settings = bar.Settings;
        var scale = VisualTreeHelper.GetDpi(panel).DpiScaleX;
        var at = panel.PointToScreen(new Point());
        var size = new Size(Math.Round(panel.ActualWidth * scale), Math.Round(panel.ActualHeight * scale));
        if (size.Width < 1 || size.Height < 1 || _shown == (at, size, look, settings.PillRoundness)) return;

        var radius = settings.Form() is BarForm.Pills or BarForm.Dock
            ? BarPills.Radius(bar.Thickness, 1, settings.PillRoundness)
            : BarFloating.Gap;
        panel.CornerRadius = new CornerRadius(radius);
        if (!_tried) (_pane, _tried) = (PaneWindow.Create(), true);
        if (_pane is null)
        {
            panel.Background = new SolidColorBrush(Color.FromRgb(look.R, look.G, look.B));
            return;
        }
        panel.Background = MouseOnly;
        // Glass for a transparent bar too: the symbols lie on windows here, not on the desktop.
        _pane.Show([new Pane(0, 0, size.Width, size.Height, radius * scale)],
            (uint)look.A << 24 | (uint)look.R << 16 | (uint)look.G << 8 | look.B, glass: look.A < 255);
        if (_shown is null) WindowActivator.SetVisible(_pane.Handle, true);
        // After showing it: that puts a window on top.
        WindowActivator.PlaceBelow(_pane.Handle, source.Handle, (int)Math.Round(at.X), (int)Math.Round(at.Y), (int)size.Width, (int)size.Height);
        _shown = (at, size, look, settings.PillRoundness);
    }

    public void Hide()
    {
        if (_pane is not null) WindowActivator.SetVisible(_pane.Handle, false);
        _shown = null;
    }

    public void Dispose()
    {
        _pane?.Dispose();
        (_pane, _tried, _shown) = (null, false, null);
    }
}
