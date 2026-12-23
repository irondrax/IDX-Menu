using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;

namespace IdxMenu.App.Views.Bar;

/// <summary>Forwards mouse input on notification area icons to the apps that own them.</summary>
public partial class TrayIslandView : UserControl
{
    public TrayIslandView()
    {
        InitializeComponent();
    }

    private static void Forward(object sender, TrayMouseAction action, MouseButton button = MouseButton.Left)
    {
        if (sender is not FrameworkElement { DataContext: { } icon } element) return;
        BarShell.TrayMouse(icon, action, button, ScreenBounds(element));
    }

    private static ScreenRect ScreenBounds(FrameworkElement element)
    {
        if (PresentationSource.FromVisual(element) is null) return default;
        var topLeft = element.PointToScreen(new Point(0, 0));
        var scale = VisualTreeHelper.GetDpi(element).DpiScaleX;
        return new ScreenRect
        {
            Left = (int)topLeft.X,
            Top = (int)topLeft.Y,
            Right = (int)(topLeft.X + element.ActualWidth * scale),
            Bottom = (int)(topLeft.Y + element.ActualHeight * scale),
        };
    }

    private void OnIconEnter(object sender, MouseEventArgs e) => Forward(sender, TrayMouseAction.Enter);
    private void OnIconLeave(object sender, MouseEventArgs e) => Forward(sender, TrayMouseAction.Leave);
    private void OnIconMove(object sender, MouseEventArgs e) => Forward(sender, TrayMouseAction.Move);

    private void OnIconDown(object sender, MouseButtonEventArgs e)
    {
        Forward(sender, TrayMouseAction.Down, e.ChangedButton);
        e.Handled = true;
    }

    private void OnIconUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (Overflow.IsChecked != true || e.ChangedButton is not (MouseButton.Left or MouseButton.Right))
        {
            Forward(sender, TrayMouseAction.Up, e.ChangedButton);
            return;
        }
        // An icon in the overflow popup usually opens a menu or a window. Close the popup first: it holds the mouse
        // while it is open, and what opens now needs it.
        if (sender is not FrameworkElement { DataContext: { } icon } element) return;
        var bounds = ScreenBounds(element);
        var button = e.ChangedButton;
        Overflow.IsChecked = false;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => BarShell.TrayMouse(icon, TrayMouseAction.Up, button, bounds));
    }

    private void OnOverflowClosed(object sender, EventArgs e) => Overflow.IsChecked = false;
}
