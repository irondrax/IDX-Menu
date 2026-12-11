using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class Windows11StyleView : UserControl, IMenuView
{
    public Windows11StyleView()
    {
        InitializeComponent();
        // Back to the top whenever the menu is reopened (the view model resets the expanded pins).
        IsVisibleChanged += (_, _) => Page.ScrollToTop();
    }

    public TextBox? SearchBox => Search;
    public bool IsFullScreen => false;

    public Size PreferredSize(AppSettings s)
    {
        var cellWidth = 64 + s.Appearance.GridIconSize;
        var cellHeight = 66 + s.Appearance.GridIconSize * s.Appearance.FontScale;
        var width = Math.Max(600, s.Layout.PinnedColumns * cellWidth + 54);
        // Search, two rows of pins, a peek at the next section; the rest scrolls.
        var height = 24 + 40 + 16 + 34 + 2 * cellHeight + 8 + 61;
        height += s.General.ShowRecentFiles && s.Layout.ShowRecommended
            ? 52 + Math.Ceiling(Math.Min(s.Layout.RecentCount, 6) / 2.0) * 50 * s.Appearance.FontScale
            : 0;
        height += 52 + cellHeight + 40;
        return new Size(width, Math.Max(height, 640));
    }

    private void OnCategoryBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is StartMenuViewModel vm) vm.OpenCategory = null;
    }

    private void OnCategoryCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;
}
