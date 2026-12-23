using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Behaviors;

namespace IdxMenu.App.Views.Styles;

public partial class CategoryOverlay : UserControl
{
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(CategoryOverlay), new PropertyMetadata(3));

    public CategoryOverlay()
    {
        InitializeComponent();
        ZoomOpen.Attach(Cover, Card, vm => vm.OpenCategory);
    }

    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }

    private void OnCategoryBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is StartMenuViewModel vm) vm.OpenCategory = null;
    }

    private void OnCategoryCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;
}
