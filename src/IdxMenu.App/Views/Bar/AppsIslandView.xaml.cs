using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.Bar;

namespace IdxMenu.App.Views.Bar;

public partial class AppsIslandView : UserControl
{
    public AppsIslandView()
    {
        InitializeComponent();
    }

    private BarController? Controller => (DataContext as BarViewModel)?.Bar;

    private void OnButtonEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: BarButtonViewModel vm } element) Controller?.HoverEnter(vm, element);
    }

    private void OnButtonLeave(object sender, MouseEventArgs e) => Controller?.HoverLeave();

    /// <summary>Middle click starts a new window of the app (like the Windows taskbar).</summary>
    private void OnButtonMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || sender is not FrameworkElement { DataContext: BarButtonViewModel vm }) return;
        if (vm.IsApp) vm.LaunchCommand.Execute(null);
        e.Handled = true;
    }
}

/// <summary>Chooses the app button or the group pill template.</summary>
public sealed class BarItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? App { get; set; }
    public DataTemplate? Group { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
        item is BarButtonViewModel { IsGroup: true } ? Group : App;
}
