using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Behaviors;

namespace IdxMenu.App.Views.Styles;

public partial class FolderOverlay : UserControl
{
    public FolderOverlay()
    {
        InitializeComponent();
        ZoomOpen.Attach(Cover, Card, vm => vm.OpenFolder);
    }

    private void OnBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is StartMenuViewModel vm) vm.OpenFolder = null;
    }

    private void OnCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void OnTitleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        Keyboard.ClearFocus();
        e.Handled = true;
    }
}
