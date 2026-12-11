using System.Windows;
using System.Windows.Controls;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class Windows7StyleView : UserControl, IMenuView
{
    public Windows7StyleView()
    {
        InitializeComponent();
    }

    public TextBox? SearchBox => Search;
    public bool IsFullScreen => false;
    public Size PreferredSize(AppSettings settings) => new(560, 640);
}
