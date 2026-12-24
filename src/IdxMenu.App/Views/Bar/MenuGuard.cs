using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// Closes a context menu of the bar on a click elsewhere. The bar never gets the focus, so nobody tells the menu about
/// clicks in the windows of other programs. Runs only while a menu is open.
/// </summary>
internal static class MenuGuard
{
    private static DispatcherTimer? s_watch;
    private static ContextMenu? s_menu;
    private static IntPtr? s_foreground;

    /// <summary>For all context menus of the bar, also those of its buttons.</summary>
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(OnOpened));
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.ClosedEvent, new RoutedEventHandler(OnClosed));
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
