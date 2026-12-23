using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Styles;

public partial class FolderOverlay : ZoomOverlay
{
    public FolderOverlay()
    {
        InitializeComponent();
        Attach(Cover, Card, nameof(StartMenuViewModel.OpenFolder));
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
