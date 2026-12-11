using System.Windows;
using System.Windows.Controls;

namespace IdxMenu.App.Views.Styles;

public partial class UserBadge : UserControl
{
    public static readonly DependencyProperty SizeProperty =
        DependencyProperty.Register(nameof(Size), typeof(double), typeof(UserBadge), new PropertyMetadata(32.0));

    public UserBadge()
    {
        InitializeComponent();
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }
}
