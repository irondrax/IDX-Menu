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

    /// <summary>Stands between the apps instead of at the beginning of the bar.</summary>
    public bool InApps { get; set; }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is BarViewModel vm) vm.Bar.StartClicked();
    }
}
