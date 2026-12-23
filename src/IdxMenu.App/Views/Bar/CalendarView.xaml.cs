using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Bar;

public partial class CalendarView : UserControl
{
    public CalendarView()
    {
        InitializeComponent();
    }

    private void OnMonthWheel(object sender, MouseWheelEventArgs e)
    {
        (DataContext as CalendarViewModel)?.Move(e.Delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    /// <summary>The form opened: type at once.</summary>
    private void OnFormVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => NewTitle.Focus());
    }
}
