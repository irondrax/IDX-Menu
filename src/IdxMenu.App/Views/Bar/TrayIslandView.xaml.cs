using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
        Forward(sender, TrayMouseAction.Up, e.ChangedButton);
        e.Handled = true;
        // An icon in the overflow popup usually opens a menu: close the popup.
        if (Overflow.IsChecked == true && e.ChangedButton is MouseButton.Left or MouseButton.Right) Overflow.IsChecked = false;
    }

    private void OnOverflowClosed(object sender, EventArgs e) => Overflow.IsChecked = false;
}
