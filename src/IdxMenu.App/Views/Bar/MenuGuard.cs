using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Bar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// Puts a context menu of the bar beside the bar, and closes it on a click elsewhere. The bar never gets the focus, so nobody tells the menu about
/// clicks in the windows of other programs. Runs only while a menu is open.
/// </summary>
internal static class MenuGuard
{
    /// <summary>As between the bar and the small window with the tray icons.</summary>
    private const double Gap = 8;

    private static DispatcherTimer? s_watch;
    private static ContextMenu? s_menu;
    private static IntPtr? s_foreground;

    /// <summary>A menu is open, or was just now: a right click closes the old one first and then opens the next.</summary>
    private static bool IsMenuNear => s_menu is not null || Environment.TickCount64 - s_closedAt < 400;

    private static long s_closedAt = -1000;

    /// <summary>For all context menus of the bar, also those of its buttons.</summary>
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(OnOpened));
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.ClosedEvent, new RoutedEventHandler(OnClosed));
        // The name of a symbol would lie on the menu. The event does not bubble, so it is caught at the symbols.
        EventManager.RegisterClassHandler(typeof(FrameworkElement), ToolTipService.ToolTipOpeningEvent, new ToolTipEventHandler((sender, e) =>
        {
            if (IsMenuNear && Window.GetWindow((DependencyObject)sender) is IslandWindow) e.Handled = true;
        }));
    }

    /// <summary>
    /// Beside the visible bar, never on it: at the middle of a symbol, otherwise at the pointer. Sizes and places are
    /// in pixels, the result counts from the corner of the target.
    /// </summary>
    public static void Place(IslandWindow window, object? source)
    {
        var target = source as DependencyObject;
        while (target is not null and not FrameworkElement { ContextMenu: not null })
            target = target is Visual ? VisualTreeHelper.GetParent(target) : LogicalTreeHelper.GetParent(target);
        if (target is not FrameworkElement { ContextMenu: { } menu } element || window.DataContext is not BarViewModel bar) return;
        var pointer = WindowActivator.CursorPosition();
        ContextMenuService.SetPlacement(element, PlacementMode.Custom); // what the menu itself says is ignored
        menu.CustomPopupPlacementCallback = (popup, size, _) =>
        {
            if (PresentationSource.FromVisual(element) is null) return [];
            var origin = element.PointToScreen(new Point());
            var onSymbol = element is not Window;
            var (b, all) = (bar.Bounds, bar.Monitor.Bounds);
            var gap = Math.Round((Gap + (bar.Role == BarRole.Dock ? bar.Bar.DockGrowth : 0)) * VisualTreeHelper.GetDpi(element).DpiScaleX);
            var x = Math.Clamp((onSymbol ? origin.X + size.Width / 2 : pointer.X) - popup.Width / 2, all.Left, Math.Max(all.Left, all.Right - popup.Width));
            var y = Math.Clamp((onSymbol ? origin.Y + size.Height / 2 : pointer.Y) - popup.Height / 2, all.Top, Math.Max(all.Top, all.Bottom - popup.Height));
            switch (bar.Edge)
            {
                case BarEdge.Left: x = b.Right + gap; break;
                case BarEdge.Right: x = b.Left - gap - popup.Width; break;
                case BarEdge.Top: y = b.Bottom + gap; break;
                default: y = b.Top - gap - popup.Height; break;
            }
            return [new CustomPopupPlacement(new Point(x - origin.X, y - origin.Y), PopupPrimaryAxis.None)];
        };
    }

    /// <summary>Opens the menu of a symbol that was not hit itself.</summary>
    public static void Open(IslandWindow window, FrameworkElement symbol)
    {
        if (symbol.ContextMenu is not { } menu) return;
        Place(window, symbol);
        (menu.PlacementTarget, menu.Placement) = (symbol, PlacementMode.Custom);
        menu.IsOpen = true;
    }

    private static void OnOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu { PlacementTarget: { } target } menu || Window.GetWindow(target) is not IslandWindow) return;
        _ = WindowActivator.MouseWasPressed(); // the click that opened it
        (s_menu, s_foreground) = (menu, null);
        if (s_watch is null)
        {
            s_watch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
            s_watch.Tick += (_, _) => Check();
        }
        s_watch.Start();
    }

    private static void OnClosed(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, s_menu)) return;
        s_watch?.Stop();
        s_menu = null;
        s_closedAt = Environment.TickCount64;
    }

    private static void Check()
    {
        var foreground = WindowActivator.Foreground;
        s_foreground ??= foreground;
        // In our own windows, the menu among them, WPF sees the click itself. The keyboard can switch windows too.
        if ((WindowActivator.MouseWasPressed() && !WindowActivator.IsOwnWindowAtCursor()) || foreground != s_foreground)
            s_menu!.IsOpen = false;
    }
}
