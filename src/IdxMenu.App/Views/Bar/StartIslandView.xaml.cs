using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.Bar;

namespace IdxMenu.App.Views.Bar;

public partial class StartIslandView : UserControl
{
    public StartIslandView()
    {
        InitializeComponent();
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is BarViewModel vm) vm.Bar.StartClicked();
    }
}
