using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>Keeps the given item of a virtualized list visible, e.g. the search result chosen with the arrow keys.</summary>
public static class ScrollToItem
{
    public static readonly DependencyProperty ItemProperty = DependencyProperty.RegisterAttached(
        "Item", typeof(object), typeof(ScrollToItem), new PropertyMetadata(null, OnChanged));

    public static object? GetItem(DependencyObject d) => d.GetValue(ItemProperty);
    public static void SetItem(DependencyObject d, object? value) => d.SetValue(ItemProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ItemsControl list || e.NewValue is not { } item) return;
        // After the layout: the results may just have been replaced.
        list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var index = list.Items.IndexOf(item);
            if (index < 0 || !list.IsVisible || Find<VirtualizingPanel>(list) is not { } panel) return;
            if (index == 0) Find<ScrollViewer>(list)?.ScrollToTop();
            else panel.BringIndexIntoViewPublic(index);
        });
    }

    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child as T is { } hit || (hit = Find<T>(child)) is not null) return hit;
        }
        return null;
    }
}
