using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Styles;

public partial class CategoryOverlay : ZoomOverlay
{
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(CategoryOverlay), new PropertyMetadata(3));

    public CategoryOverlay()
    {
        InitializeComponent();
        Attach(Cover, Card, nameof(StartMenuViewModel.OpenCategory));
    }

    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }

    private void OnCategoryBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is StartMenuViewModel vm) vm.OpenCategory = null;
    }

    private void OnCategoryCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;
}
