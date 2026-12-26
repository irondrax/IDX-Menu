using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>
/// A click on the line of a slider also takes hold of its thumb, so one can go on dragging without letting go.
/// WPF only moves the thumb there (IsMoveToPointEnabled).
/// </summary>
public static class DragFromLine
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(DragFromLine), new PropertyMetadata(false, OnChanged));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    private static readonly MouseButtonEventHandler Down = OnDown;

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Slider slider) return;
        // The slider has already moved its thumb and marked the click as handled.
        if ((bool)e.NewValue) slider.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, Down, handledEventsToo: true);
        else slider.RemoveHandler(UIElement.PreviewMouseLeftButtonDownEvent, Down);
    }

    private static void OnDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Slider slider || (slider.Template?.FindName("PART_Track", slider) as Track)?.Thumb is not { } thumb) return;
        if (thumb.IsMouseOver || thumb.IsDragging) return; // on the thumb itself it drags anyway
        slider.UpdateLayout(); // the thumb must stand below the pointer before it remembers where it was taken
        thumb.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent, Source = thumb });
        e.Handled = true;
    }
}
