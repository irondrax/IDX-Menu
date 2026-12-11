using System.Windows;
using System.Windows.Controls;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class Windows10StyleView : UserControl, IMenuView
{
    public Windows10StyleView()
    {
        InitializeComponent();
    }

    public TextBox? SearchBox => Search;
    public bool IsFullScreen => false;
    public Size PreferredSize(AppSettings settings) => new(52 + 300 + 20 + 416 + 36, 680);
}
