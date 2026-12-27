using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// Gives the panel of a context menu, a submenu or another small menu the material, color and corners of the window it
/// belongs to: of the bar or of the Start menu. <c>bar:MenuGlass.IsPanel="True"</c> on its border.
/// </summary>
public static class MenuGlass
{
    public static readonly DependencyProperty IsPanelProperty = DependencyProperty.RegisterAttached(
        "IsPanel", typeof(bool), typeof(MenuGlass), new PropertyMetadata(false, OnIsPanelChanged));

    private static readonly DependencyProperty OpenProperty = DependencyProperty.RegisterAttached(
        "Open", typeof(PopupGlass), typeof(MenuGlass));

    /// <summary>
    /// A submenu beside its menu: right of it, or left when there is no room. Sizes in pixels; the target is the
    /// content of the entry, which lies inside its menu.
    /// </summary>
    public static CustomPopupPlacementCallback BesideMenu { get; } = (popup, entry, _) =>
    {
        var (x, y) = WindowActivator.CursorPosition();
        var scale = WindowActivator.MonitorAt(x, y).Scale;
        var (gap, up) = (Math.Round(SubmenuGap * scale), Math.Round(SubmenuRise * scale));
        return
        [
            new CustomPopupPlacement(new Point(entry.Width + gap, -up), PopupPrimaryAxis.Vertical),
            new CustomPopupPlacement(new Point(-popup.Width - gap, -up), PopupPrimaryAxis.Vertical),
        ];
    };

    /// <summary>From the content of the entry over the edge of its menu (13) and a little more; up to the same row.</summary>
    private const double SubmenuGap = 16, SubmenuRise = 12;

    /// <summary>Not in use at the moment. A menu and its submenu need two.</summary>
    private static readonly Stack<PopupGlass> Idle = new();

    /// <summary>In use, the menu before its submenus.</summary>
    private static readonly List<PopupGlass> Open = [];

    public static bool GetIsPanel(DependencyObject d) => (bool)d.GetValue(IsPanelProperty);
    public static void SetIsPanel(DependencyObject d, bool value) => d.SetValue(IsPanelProperty, value);

    private static void OnIsPanelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Border panel || e.NewValue is not true) return;
        panel.Loaded += (_, _) =>
        {
            Watch(panel);
            Show(panel);
            // Once more when the popup has found its place on the screen.
            panel.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Show(panel));
        };
        panel.SizeChanged += (_, _) => { if (panel.IsLoaded) panel.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Show(panel)); };
        panel.Unloaded += (_, _) => Hide(panel);
    }

    /// <summary>The border is only unloaded a moment after the menu is gone.</summary>
    private static void Watch(Border panel)
    {
        if (panel.TemplatedParent is ContextMenu menu)
        {
            menu.Closed -= OnToggled;
            menu.Closed += OnToggled;
            menu.Opened -= OnToggled;
            menu.Opened += OnToggled;
        }
        else if (panel.Parent is Popup popup)
        {
            popup.Closed -= OnPopupToggled;
            popup.Closed += OnPopupToggled;
            popup.Opened -= OnPopupToggled;
            popup.Opened += OnPopupToggled;
        }

        static void OnPopupToggled(object? sender, EventArgs e)
        {
            if (sender is Popup { Child: Border child }) Refresh(child);
        }
        static void OnToggled(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, e.OriginalSource) && VisualTreeHelper.GetChildrenCount((ContextMenu)sender) > 0
                && VisualTreeHelper.GetChild((ContextMenu)sender, 0) is Border child) Refresh(child);
        }
        // Opened again before the last closing was through: the border is not loaded anew then.
        static void Refresh(Border child)
        {
            if (IsOpen(child)) Show(child);
            else Hide(child);
        }
    }

    private static bool IsOpen(Border panel) =>
        panel.IsLoaded && (panel.TemplatedParent as ContextMenu)?.IsOpen != false && (panel.Parent as Popup)?.IsOpen != false;

    private static void Show(Border panel)
    {
        if (!IsOpen(panel) || Application.Current is not App app || LookOf(app, OwnerOf(panel)) is not { } look) return;
        var glass = (PopupGlass?)panel.GetValue(OpenProperty);
        if (glass is null)
        {
            panel.SetValue(OpenProperty, glass = Idle.Count > 0 ? Idle.Pop() : new PopupGlass());
            Open.Add(glass);
        }
        // Large corners would cut into the first and the last entry.
        panel.Padding = new Thickness(Math.Max(4, Math.Round(look.Radius * 0.3)));
        glass.Update(panel, look.Color, look.Radius);
        // A submenu brings the window it belongs to along to the top, over the glass of the menu.
        foreach (var other in Open) other.KeepBelowPopup();
    }

    private static void Hide(Border panel)
    {
        if (panel.GetValue(OpenProperty) is not PopupGlass glass) return;
        panel.ClearValue(OpenProperty);
        glass.Hide();
        Open.Remove(glass);
        Idle.Push(glass);
    }

    private static (Color Color, double Radius)? LookOf(App app, Window? owner)
    {
        if (owner is IslandWindow { DataContext: BarViewModel bar }) return bar.Look is null ? null : (bar.PopupColor, bar.PopupRadius);
        if (owner is null || owner.TryFindResource("Menu.Tint") is not SolidColorBrush tint) return null;
        return (tint.Color, Math.Min(app.Settings.Appearance.CornerRadius, 8)); // Windows does not round the menu further
    }

    /// <summary>The window a menu was opened from, also for the submenus.</summary>
    private static Window? OwnerOf(DependencyObject? d)
    {
        while (d is not null and not Window)
        {
            d = d switch
            {
                ContextMenu menu => menu.PlacementTarget,
                MenuItem item when ItemsControl.ItemsControlFromItemContainer(item) is { } parent => parent,
                _ => LogicalTreeHelper.GetParent(d) ?? (d as FrameworkElement)?.TemplatedParent ?? (d is Visual ? VisualTreeHelper.GetParent(d) : null),
            };
        }
        return (Window?)d;
    }
}
