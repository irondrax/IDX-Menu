using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Views.Bar;

public partial class LoadView : UserControl
{
    public LoadView()
    {
        InitializeComponent();
        // The bar can be made anew while the pointer is on it.
        Unloaded += (_, _) => Model?.Watch(false);
    }

    private LoadViewModel? Model => (DataContext as BarViewModel)?.Tray?.Load;

    private void OnMouseEnter(object sender, MouseEventArgs e) => Model?.Watch(true);
    private void OnMouseLeave(object sender, MouseEventArgs e) => Model?.Watch(false);
    private void OnClick(object sender, RoutedEventArgs e) => BarShell.StartTaskManager();
}
