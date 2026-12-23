using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.Bar;

namespace IdxMenu.App.Views.Bar;

public partial class AppointmentView : UserControl
{
    /// <summary>Its click opens and closes the calendar itself.</summary>
    internal const string ButtonName = nameof(Appointment);

    public AppointmentView()
    {
        InitializeComponent();
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is BarViewModel vm) vm.Bar.AppointmentClicked();
    }
}
