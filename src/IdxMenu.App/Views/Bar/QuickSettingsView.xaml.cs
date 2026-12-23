using System.Windows.Controls;
using System.Windows.Input;

namespace IdxMenu.App.Views.Bar;

public partial class QuickSettingsView : UserControl
{
    public QuickSettingsView()
    {
        InitializeComponent();
    }

    /// <summary>The mouse wheel anywhere in the row moves its slider.</summary>
    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not Panel row || row.Children.OfType<Slider>().FirstOrDefault() is not { } slider) return;
        slider.Value += e.Delta > 0 ? slider.SmallChange : -slider.SmallChange;
        e.Handled = true;
    }
}
