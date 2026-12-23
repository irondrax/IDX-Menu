using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class TilesStyleView : UserControl, IMenuView
{
    public TilesStyleView()
    {
        InitializeComponent();
        // Back to the top whenever the menu is reopened.
        IsVisibleChanged += (_, _) => Page.ScrollToTop();
    }

    public TextBox? SearchBox => Search;

    /// <summary>As large as the pins need, but with room for search results and all apps.</summary>
    public Size PreferredSize(AppSettings s)
    {
        var vm = DataContext as StartMenuViewModel;
        var pins = vm?.Pins.Count ?? 0;
        var columns = TileGrid.Columns(pins, s.Layout.PinnedColumns);
        var tileWidth = 84 + s.Appearance.GridIconSize;
        var tileHeight = 33 + s.Appearance.GridIconSize + 16 * s.Appearance.FontScale; // see the tile templates
        var height = 16 + TileGrid.Rows(pins, columns) * tileHeight + 48 + 46 + 16;
        if (vm is { ShowMostUsed: true })
            height += HeaderHeight(s) + Math.Ceiling(vm.MostUsed.Count / (double)columns) * tileHeight;
        if (s.General.ShowRecentFiles && s.Layout.ShowRecommended && s.Layout.RecentCount > 0)
            height += HeaderHeight(s) + Math.Ceiling(s.Layout.RecentCount / 2.0) * (22 + 38 * s.Appearance.FontScale);
        return new Size(Math.Max(480, columns * tileWidth + 32), Math.Max(400, height));
    }

    private static double HeaderHeight(AppSettings s) => 20 + 20 * s.Appearance.FontScale;
}
