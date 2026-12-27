using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class KickoffStyleView : UserControl, IMenuView
{
    private readonly CategoryHover _hover = new();

    public KickoffStyleView() => InitializeComponent();

    public TextBox? SearchBox => Search;

    /// <summary>As high as the list of categories, and wide enough for the footer; longer lists of apps scroll.</summary>
    public Size PreferredSize(AppSettings settings)
    {
        var font = settings.Appearance.FontScale;
        var categories = (DataContext as StartMenuViewModel)?.Categories.Count ?? 0;
        var height = 66 + 16 + categories * (12 + 19 * font) + 52; // header, margins, rows, footer
        return new Size(300 + 240 * font, Math.Clamp(height, 460, 660));
    }

    private void OnCategoryHover(object sender, MouseEventArgs e) => _hover.Move(DataContext as StartMenuViewModel, e);
    private void OnCategoryLeave(object sender, MouseEventArgs e) => _hover.Leave();
}
