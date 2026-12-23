using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>
/// Attached behavior that makes the items of an ItemsControl draggable and the control a drop target.
/// Usage: <c>b:DragReorder.Host="{Binding}"</c> (an <see cref="IDragDropHost"/>), optional
/// <c>b:DragReorder.Zone="folder"</c> and <c>b:DragReorder.IsSource="False"</c>.
/// </summary>
public static class DragReorder
{
    private const string Format = "IDX-Menu.Item";

    public static readonly DependencyProperty HostProperty = DependencyProperty.RegisterAttached(
        "Host", typeof(IDragDropHost), typeof(DragReorder), new PropertyMetadata(null, OnHostChanged));

    public static readonly DependencyProperty ZoneProperty = DependencyProperty.RegisterAttached(
        "Zone", typeof(string), typeof(DragReorder), new PropertyMetadata(null));

    public static readonly DependencyProperty IsSourceProperty = DependencyProperty.RegisterAttached(
        "IsSource", typeof(bool), typeof(DragReorder), new PropertyMetadata(true));

    public static readonly DependencyProperty IsTargetProperty = DependencyProperty.RegisterAttached(
        "IsTarget", typeof(bool), typeof(DragReorder), new PropertyMetadata(true));

    private static readonly DependencyProperty StartPointProperty = DependencyProperty.RegisterAttached(
        "StartPoint", typeof(Point?), typeof(DragReorder), new PropertyMetadata(null));

    private static readonly DependencyProperty StartItemProperty = DependencyProperty.RegisterAttached(
        "StartItem", typeof(object), typeof(DragReorder), new PropertyMetadata(null));

    public static IDragDropHost? GetHost(DependencyObject d) => (IDragDropHost?)d.GetValue(HostProperty);
    public static void SetHost(DependencyObject d, IDragDropHost? value) => d.SetValue(HostProperty, value);
    public static string? GetZone(DependencyObject d) => (string?)d.GetValue(ZoneProperty);
    public static void SetZone(DependencyObject d, string? value) => d.SetValue(ZoneProperty, value);
    public static bool GetIsSource(DependencyObject d) => (bool)d.GetValue(IsSourceProperty);
    public static void SetIsSource(DependencyObject d, bool value) => d.SetValue(IsSourceProperty, value);
    public static bool GetIsTarget(DependencyObject d) => (bool)d.GetValue(IsTargetProperty);
    public static void SetIsTarget(DependencyObject d, bool value) => d.SetValue(IsTargetProperty, value);

    private static void OnHostChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;
        element.PreviewMouseLeftButtonDown -= OnMouseDown;
        element.PreviewMouseMove -= OnMouseMove;
        element.PreviewMouseLeftButtonUp -= OnMouseUp;
        element.DragOver -= OnDragOver;
        element.Drop -= OnDrop;
        if (e.NewValue is null) return;
        element.PreviewMouseLeftButtonDown += OnMouseDown;
        element.PreviewMouseMove += OnMouseMove;
        element.PreviewMouseLeftButtonUp += OnMouseUp;
        element.DragOver += OnDragOver;
        element.Drop += OnDrop;
        element.AllowDrop = true;
    }

    private static void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (!GetIsSource(element)) return;
        var item = ItemAt(element, e.OriginalSource as DependencyObject);
        element.SetValue(StartItemProperty, item);
        element.SetValue(StartPointProperty, item is null ? null : e.GetPosition(element));
    }

    private static void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.SetValue(StartPointProperty, null);
        element.SetValue(StartItemProperty, null);
    }

    private static void OnMouseMove(object sender, MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (e.LeftButton != MouseButtonState.Pressed || element.GetValue(StartPointProperty) is not Point start) return;
        var item = element.GetValue(StartItemProperty);
        if (item is null) return;

        var delta = e.GetPosition(element) - start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance * 2)
            return;

        element.SetValue(StartPointProperty, null);
        element.SetValue(StartItemProperty, null);
        // Release the button's capture so it does not stay "pressed" or click after the drop.
        Mouse.Capture(null);
        DragDrop.DoDragDrop(element, new DataObject(Format, item), DragDropEffects.Move);
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var host = GetHost(element);
        var dragged = e.Data.GetData(Format);
        var target = ItemAt(element, e.OriginalSource as DependencyObject) ?? OwnContext(element, host);
        e.Effects = GetIsTarget(element) && host is not null && dragged is not null && host.CanDrop(dragged, target)
            ? DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;
    }

    private static void OnDrop(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var host = GetHost(element);
        var dragged = e.Data.GetData(Format);
        if (host is null || dragged is null || !GetIsTarget(element)) return;

        var container = ContainerAt(element, e.OriginalSource as DependencyObject);
        var target = container?.DataContext ?? OwnContext(element, host);
        if (!host.CanDrop(dragged, target)) return;

        var into = false;
        if (container is not null)
        {
            var p = e.GetPosition(container);
            into = p.X > container.ActualWidth * 0.25 && p.X < container.ActualWidth * 0.75
                   && p.Y > container.ActualHeight * 0.2 && p.Y < container.ActualHeight * 0.8;
        }
        e.Handled = true;
        // Let the drag loop finish before the collections are rebuilt.
        element.Dispatcher.BeginInvoke(() => host.Drop(dragged, target, into, GetZone(element)));
    }

    /// <summary>
    /// Dropping on the empty area of a nested list (e.g. an open folder) targets that list's own data context.
    /// </summary>
    private static object? OwnContext(FrameworkElement element, IDragDropHost? host) =>
        element.DataContext is { } dc && !ReferenceEquals(dc, host) ? dc : null;

    private static object? ItemAt(FrameworkElement root, DependencyObject? source) =>
        ContainerAt(root, source)?.DataContext;

    /// <summary>The item container (direct child generated by the ItemsControl) under the pointer.</summary>
    private static FrameworkElement? ContainerAt(FrameworkElement root, DependencyObject? source)
    {
        if (root is not ItemsControl items) return null;
        var current = source;
        while (current is not null && current != root)
        {
            if (current is FrameworkElement fe && items.ItemContainerGenerator.ItemFromContainer(fe) != DependencyProperty.UnsetValue)
                return fe;
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return null;
    }
}
