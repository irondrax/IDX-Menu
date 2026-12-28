using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Bar;
using IdxMenu.Core.Motion;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>Forwards mouse input on notification area icons to the apps that own them.</summary>
public partial class TrayIslandView : UserControl
{
    internal const string StatusButtonName = "StatusSymbols";
    internal const string ClockButtonName = "Clock";

    private const string DragFormat = "IDX-Menu.TrayIcon";

    /// <summary>The icon that is being dragged; shared, because it may be dropped on the bar of another monitor.</summary>
    private static object? s_dragged;

    private readonly DispatcherTimer _overflowWatch;
    private readonly PopupGlass _overflowGlass;
    private readonly WindowGrowth _overflowGrowth;
    /// <summary>What the growing window was last drawn for.</summary>
    private (Point, Size, Color)? _overflowShown;
    private bool _closeOverflowAtOnce;
    private (object Icon, Point At)? _pressed;

    public TrayIslandView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is BarViewModel bar) Desktop.Resources["Bar.EdgeReach"] = EdgeReach.For(bar.Edge, last: true);
        };
        _overflowWatch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
        _overflowGlass = new PopupGlass();
        _overflowGrowth = new WindowGrowth(OverflowPopup.Child, OverflowPanel,
            () => (PresentationSource.FromVisual(OverflowPanel) as System.Windows.Interop.HwndSource)?.Handle ?? IntPtr.Zero, () => OverflowPopup.IsOpen = false);
        _overflowWatch.Tick += (_, _) =>
        {
            CloseOverflowOnClickElsewhere();
            if (Overflow.IsChecked == true) ShowOverflowGlass(); // an icon came or went
        };
        Unloaded += (_, _) =>
        {
            _overflowWatch.Stop();
            _overflowGlass.Dispose();
            _overflowGrowth.Dispose();
        };
    }

    /// <summary>False when the clock has its place elsewhere: at the beginning, or in the middle of the slim bar at the top.</summary>
    public bool HasClock { init { if (!value) ClockPart.Visibility = Visibility.Collapsed; } }

    /// <summary>True for the icons at the beginning of the bar: nothing else is shown then.</summary>
    public bool OnlyBeginning
    {
        init
        {
            if (!value) return;
            // Taken out, not hidden: the bar looks for its symbols and the clock by name.
            Panel.Children.Clear();
            Panel.Children.Add(Pinned);
            Panel.AllowDrop = false;
            Pinned.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("Tray.BeginningIcons"));
        }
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
    private void OnIconMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) _pressed = null;
        if (_pressed is { } pressed && sender is FrameworkElement { DataContext: { } icon } element && ReferenceEquals(icon, pressed.Icon))
        {
            var way = e.GetPosition(this) - pressed.At;
            if (Math.Abs(way.X) >= SystemParameters.MinimumHorizontalDragDistance * 2 ||
                Math.Abs(way.Y) >= SystemParameters.MinimumVerticalDragDistance * 2)
            {
                _pressed = null;
                Drag(element, icon);
                return;
            }
        }
        Forward(sender, TrayMouseAction.Move);
    }

    // ------------------------------------------------------------------ moving icons between the bar and the small window
    private void Drag(FrameworkElement element, object icon)
    {
        if (BarShell.PinOf(icon) is null) return;
        _overflowWatch.Stop(); // it would close the popup as soon as the pressed mouse leaves it
        s_dragged = icon;
        try
        {
            DragDrop.DoDragDrop(element, new DataObject(DragFormat, string.Empty), DragDropEffects.Move);
        }
        finally
        {
            s_dragged = null;
            if (Overflow.IsChecked == true) WatchOverflow();
        }
    }

    private static bool Accept(DragEventArgs e)
    {
        if (s_dragged is null || !e.Data.GetDataPresent(DragFormat)) return false;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        return true;
    }

    private void OnDragOverBar(object sender, DragEventArgs e) => Accept(e);

    private void OnDragOverHidden(object sender, DragEventArgs e)
    {
        if (Accept(e)) Overflow.IsChecked = true; // over the arrow: show where it goes
    }

    private void OnDropOnBar(object sender, DragEventArgs e) => Place(e, onBar: true);
    private void OnDropOnHidden(object sender, DragEventArgs e) => Place(e, onBar: false);

    private void Place(DragEventArgs e, bool onBar)
    {
        if (!Accept(e) || DataContext is not BarViewModel { Tray: { } tray }) return;
        var icon = s_dragged;
        // After the drag has ended: moving removes the element it started from.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => tray.Move(icon, onBar));
    }

    private void OnIconDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && sender is FrameworkElement { DataContext: { } icon }) _pressed = (icon, e.GetPosition(this));
        Forward(sender, TrayMouseAction.Down, e.ChangedButton);
        e.Handled = true;
    }

    private void OnIconUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _pressed = null;
        if (Overflow.IsChecked != true || e.ChangedButton is not (MouseButton.Left or MouseButton.Right))
        {
            if (sender is FrameworkElement { DataContext: { } own } on) Release(own, e.ChangedButton, ScreenBounds(on));
            return;
        }
        // An icon in the overflow popup usually opens a menu or a window. Close the popup first: it holds the mouse
        // while it is open, and what opens now needs it.
        if (sender is not FrameworkElement { DataContext: { } icon } element) return;
        var bounds = ScreenBounds(element);
        var button = e.ChangedButton;
        _closeOverflowAtOnce = true;
        Overflow.IsChecked = false;
        _closeOverflowAtOnce = false;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Release(icon, button, bounds));
    }

    /// <summary>The click that makes the app open its window; see <see cref="TrayWindowPlacer"/>.</summary>
    private void Release(object icon, MouseButton button, ScreenRect bounds)
    {
        if (button == MouseButton.Left && DataContext is BarViewModel bar)
            BarShell.WatchWindowOf(icon, bar.Edge, (int)bar.Thickness, bounds);
        BarShell.TrayMouse(icon, TrayMouseAction.Up, button, bounds);
    }

    /// <summary>
    /// Beside the bar, centered at the arrow. The sizes are in pixels. The popup has a transparent margin of 8 for its
    /// shadow, which is also the distance to the bar.
    /// </summary>
    private CustomPopupPlacement[] PlaceOverflow(Size popup, Size target, Point offset)
    {
        if (DataContext is not BarViewModel bar) return [];
        var thickness = bar.Thickness * VisualTreeHelper.GetDpi(this).DpiScaleX;
        var across = Math.Max(0, (thickness - (bar.IsVertical ? target.Width : target.Height)) / 2); // arrow to edge of the bar
        var x = (target.Width - popup.Width) / 2;
        var y = (target.Height - popup.Height) / 2;
        return
        [
            bar.Edge switch
            {
                BarEdge.Left => new CustomPopupPlacement(new Point(target.Width + across, y), PopupPrimaryAxis.Vertical),
                BarEdge.Right => new CustomPopupPlacement(new Point(-popup.Width - across, y), PopupPrimaryAxis.Vertical),
                BarEdge.Top => new CustomPopupPlacement(new Point(x, target.Height + across), PopupPrimaryAxis.Horizontal),
                _ => new CustomPopupPlacement(new Point(x, -popup.Height - across), PopupPrimaryAxis.Horizontal),
            },
        ];
    }

    /// <summary>Beside a symbol, but still on the button: the menu of the nearest one.</summary>
    private void OnStatusMenuOpening(object sender, ContextMenuEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d is Visual && d != sender; d = VisualTreeHelper.GetParent(d))
            if (SystemMenu.GetFor(d) != SystemSymbol.None) return; // on a symbol, it opens by itself
        if (Window.GetWindow(this) is not IslandWindow window) return;
        var nearest = StatusCells.Children.OfType<FrameworkElement>().Where(c => c.IsVisible)
            .MinBy(c => (Mouse.GetPosition(c) - new Point(c.ActualWidth / 2, c.ActualHeight / 2)).LengthSquared);
        if (nearest is null) return;
        e.Handled = true;
        MenuGuard.Open(window, nearest);
    }

    private void OnOverflowChecked(object sender, RoutedEventArgs e)
    {
        if (DataContext is BarViewModel { Look: not null } bar && WindowGrowth.IsWanted(bar.Bar.Services.Settings))
        {
            _overflowGrowth.Prepare(bar.PopupColor.A < 255, bar.PopupRadius);
            _overflowShown = null;
        }
        if (OverflowPopup.IsOpen) OnOverflowOpened(sender, e); // it was closing
        else OverflowPopup.IsOpen = true;
    }

    private void OnOverflowUnchecked(object sender, RoutedEventArgs e)
    {
        _overflowWatch.Stop();
        if (_overflowGrowth.IsOn && !_closeOverflowAtOnce) _overflowGrowth.Close();
        else OverflowPopup.IsOpen = false;
    }

    private void ShowOverflowGlass()
    {
        if (DataContext is not BarViewModel { Look: not null } bar) return;
        if (!_overflowGrowth.IsOn)
        {
            _overflowGlass.Update(OverflowPanel, bar.PopupColor, bar.PopupRadius);
            return;
        }
        // Seen from the part around it: the panel itself is scaled while it grows.
        if (OverflowPanel.Parent is not UIElement around || PresentationSource.FromVisual(around) is null) return;
        var at = around.PointToScreen(new Point(OverflowPanel.Margin.Left, OverflowPanel.Margin.Top));
        var size = OverflowPanel.RenderSize;
        var color = bar.PopupColor;
        if (size.Width < 1 || size.Height < 1 || _overflowShown == (at, size, color)) return;
        _overflowShown = (at, size, color);
        // As good as invisible is still enough to take the mouse.
        OverflowPanel.Background = new SolidColorBrush(Color.FromArgb(Math.Max((byte)1, color.A), color.R, color.G, color.B));
        OverflowPanel.CornerRadius = new CornerRadius(bar.PopupRadius);
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var button = Overflow.PointToScreen(new Point());
        var (center, length) = bar.IsVertical
            ? ((button.Y - at.Y) / scale + Overflow.ActualHeight / 2, Overflow.ActualHeight)
            : ((button.X - at.X) / scale + Overflow.ActualWidth / 2, Overflow.ActualWidth);
        _overflowGrowth.Open(new PopupGrowth(bar.Edge, size.Width, size.Height, center, length), ((int)Math.Round(at.X), (int)Math.Round(at.Y), scale));
    }

    private void OnOverflowOpened(object sender, EventArgs e)
    {
        ShowOverflowGlass();
        if (s_dragged is null) WatchOverflow();
    }

    private void WatchOverflow()
    {
        _ = WindowActivator.MouseWasPressed(); // the click that opened it
        _overflowWatch.Start();
    }

    private void OnOverflowClosed(object sender, EventArgs e)
    {
        _overflowWatch.Stop();
        _overflowGlass.Hide();
        _overflowGrowth.End();
        Overflow.IsChecked = false;
    }

    /// <summary>The arrow itself is left out: its own click closes the popup.</summary>
    private void CloseOverflowOnClickElsewhere()
    {
        if (!WindowActivator.MouseWasPressed() || Overflow.IsMouseOver) return;
        if (OverflowPopup.Child is FrameworkElement child && PresentationSource.FromVisual(child) is not null)
        {
            var bounds = ScreenBounds(child);
            var (x, y) = WindowActivator.CursorPosition();
            if (bounds.Contains(x, y)) return;
        }
        Overflow.IsChecked = false;
    }
}
