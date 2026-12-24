using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.App.Bar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// Gives a small popup a material and corners: a popup cannot show frosted glass itself, so a
/// <see cref="PaneWindow"/> lies below it, like below the pills.
/// </summary>
internal sealed class PopupGlass : IDisposable
{
    /// <summary>As good as invisible, but the mouse does not go through.</summary>
    private static readonly SolidColorBrush MouseOnly = new(Color.FromArgb(1, 0, 0, 0));

    private PaneWindow? _pane;
    private bool _tried;
    private (IntPtr, Point, Size, Color, double)? _shown;
    private (HwndSource Source, Border Panel)? _followed;

    /// <summary>Shows it below the open popup, or brings it in line with a new size or look.</summary>
    /// <param name="panel">The visible part of the popup.</param>
    /// <param name="color">The color on the glass; an opaque one hides it.</param>
    public void Update(Border panel, Color color, double radius)
    {
        if (PresentationSource.FromVisual(panel) is not HwndSource source) return;
        var scale = VisualTreeHelper.GetDpi(panel).DpiScaleX;
        var at = panel.PointToScreen(new Point());
        var size = new Size(Math.Round(panel.ActualWidth * scale), Math.Round(panel.ActualHeight * scale));
        if (size.Width < 1 || size.Height < 1 || _shown == (source.Handle, at, size, color, radius)) return;

        panel.CornerRadius = new CornerRadius(radius);
        if (!_tried) (_pane, _tried) = (PaneWindow.Create(), true);
        if (_pane is null)
        {
            panel.Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
            return;
        }
        panel.Background = MouseOnly;
        // Glass for a transparent bar too: the symbols lie on windows here, not on the desktop.
        _pane.Show([new Pane(0, 0, size.Width, size.Height, radius * scale)],
            (uint)color.A << 24 | (uint)color.R << 16 | (uint)color.G << 8 | color.B, glass: color.A < 255);
        if (_shown is null) WindowActivator.SetVisible(_pane.Handle, true);
        // After showing it: that puts a window on top.
        WindowActivator.PlaceBelow(_pane.Handle, source.Handle, (int)Math.Round(at.X), (int)Math.Round(at.Y), (int)size.Width, (int)size.Height);
        _shown = (source.Handle, at, size, color, radius);
        if (_followed?.Source == source && _followed?.Panel == panel) return;
        Unfollow();
        _followed = (source, panel);
        source.AddHook(OnPopupMessage);
    }

    /// <summary>
    /// A menu that opens again right away keeps its window and only moves it, without any event of WPF.
    /// </summary>
    private IntPtr OnPopupMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int windowPosChanged = 0x47;
        if (message == windowPosChanged && _shown is { } s && s.Item1 == hwnd
            && _followed is { } f && PresentationSource.FromVisual(f.Panel) == f.Source)
        {
            var at = f.Panel.PointToScreen(new Point());
            if (at != s.Item2 && _pane is not null)
                WindowActivator.PlaceBelow(_pane.Handle, hwnd, (int)Math.Round(at.X), (int)Math.Round(at.Y), (int)s.Item3.Width, (int)s.Item3.Height);
            _shown = s with { Item2 = at };
            KeepBelowPopup();
        }
        return IntPtr.Zero;
    }

    private void Unfollow()
    {
        if (_followed is { Source.IsDisposed: false } f) f.Source.RemoveHook(OnPopupMessage);
        _followed = null;
    }

    /// <summary>Puts it back directly below its popup when another window came in between.</summary>
    public void KeepBelowPopup()
    {
        if (_pane is null || _shown is not (var popup, var at, var size, _, _) || WindowActivator.IsDirectlyBelow(_pane.Handle, popup)) return;
        WindowActivator.PlaceBelow(_pane.Handle, popup, (int)Math.Round(at.X), (int)Math.Round(at.Y), (int)size.Width, (int)size.Height);
    }

    public void Hide()
    {
        Unfollow();
        if (_pane is not null) WindowActivator.SetVisible(_pane.Handle, false);
        _shown = null;
    }

    public void Dispose()
    {
        Unfollow();
        _pane?.Dispose();
        (_pane, _tried, _shown) = (null, false, null);
    }
}
