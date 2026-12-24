using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace IdxMenu.App.Views.Settings;

/// <summary>
/// The list of a combo box of the settings: exactly as wide as its field and always right at it, below or, without
/// room there, above. The mouse wheel over a closed field scrolls the page instead of choosing something unseen.
/// </summary>
public static class FieldMenu
{
    private const double Gap = 4;

    public static readonly DependencyProperty AtFieldProperty = DependencyProperty.RegisterAttached(
        "AtField", typeof(bool), typeof(FieldMenu), new PropertyMetadata(false, OnAtFieldChanged));

    public static bool GetAtField(DependencyObject d) => (bool)d.GetValue(AtFieldProperty);
    public static void SetAtField(DependencyObject d, bool value) => d.SetValue(AtFieldProperty, value);

    private static void OnAtFieldChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ComboBox box) return;
        box.Loaded -= OnLoaded;
        box.DropDownOpened -= OnOpened;
        box.PreviewMouseWheel -= OnWheel;
        if (e.NewValue is not true) return;
        box.Loaded += OnLoaded;
        box.DropDownOpened += OnOpened;
        box.PreviewMouseWheel += OnWheel;
        if (box.IsLoaded) Place(box);
    }

    private static void OnLoaded(object sender, RoutedEventArgs e) => Place((ComboBox)sender);

    // Again: another theme brings another template.
    private static void OnOpened(object? sender, EventArgs e) => Place((ComboBox)sender!);

    private static void Place(ComboBox box)
    {
        box.ApplyTemplate();
        if (box.Template?.FindName("PART_Popup", box) is not Popup popup) return;
        popup.Width = box.ActualWidth;
        if (popup.Placement == PlacementMode.Custom) return;
        popup.PlacementTarget = box;
        popup.HorizontalOffset = popup.VerticalOffset = 0;
        popup.CustomPopupPlacementCallback = (list, field, _) => Places(list, field, Gap * VisualTreeHelper.GetDpi(box).DpiScaleY);
        popup.Placement = PlacementMode.Custom;
    }

    /// <summary>In the order of preference; WPF takes the first with enough room.</summary>
    public static CustomPopupPlacement[] Places(Size list, Size field, double gap) =>
    [
        new(new Point(0, field.Height + gap), PopupPrimaryAxis.Horizontal),
        new(new Point(0, -list.Height - gap), PopupPrimaryAxis.Horizontal),
    ];

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ComboBox { IsDropDownOpen: false } box) return;
        e.Handled = true;
        (VisualTreeHelper.GetParent(box) as UIElement)?.RaiseEvent(
            new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = box });
    }
}
