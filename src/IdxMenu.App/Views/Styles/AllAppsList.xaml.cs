using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.Views.Behaviors;

namespace IdxMenu.App.Views.Styles;

public partial class AllAppsList : UserControl
{
    public static readonly DependencyProperty GridColumnsProperty = DependencyProperty.Register(
        nameof(GridColumns), typeof(int), typeof(AllAppsList), new PropertyMetadata(3));

    public static readonly DependencyProperty TileColumnsProperty = DependencyProperty.Register(
        nameof(TileColumns), typeof(int), typeof(AllAppsList), new PropertyMetadata(4));

    public AllAppsList()
    {
        InitializeComponent();
        _ = new ScrollLetter((FrameworkElement)Content);
    }

    /// <summary>Apps side by side in the grid.</summary>
    public int GridColumns { get => (int)GetValue(GridColumnsProperty); set => SetValue(GridColumnsProperty, value); }

    /// <summary>Categories side by side.</summary>
    public int TileColumns { get => (int)GetValue(TileColumnsProperty); set => SetValue(TileColumnsProperty, value); }
}
