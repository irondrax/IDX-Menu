using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class Windows7StyleView : UserControl, IMenuView
{
    public Windows7StyleView()
    {
        InitializeComponent();
    }

    public TextBox? SearchBox => Search;

    /// <summary>As high as the programs and places need, up to a limit: then the lists scroll.</summary>
    public Size PreferredSize(AppSettings s)
    {
        var font = s.Appearance.FontScale;
        var vm = DataContext as StartMenuViewModel;
        var row = 12 + Math.Max(s.Appearance.IconSize, 19 * font);
        var programs = (vm?.Pins.Count ?? 0) * row;
        if (vm is { ShowMostUsed: true }) programs += 13 + vm.MostUsed.Count * row;
        if (vm is { ShowRecommended: true }) programs += 13 + 6 + 16 * font + s.Layout.RecentCount * (12 + 35 * font);
        var places = (vm?.QuickLinks.Count ?? 0) * (12 + 19 * font);
        // Besides the lists: "All programs", the search box and the margins; picture, name and buttons on the right.
        var height = Math.Max(programs + 34 + 30 + 19 * font + 42, places + 20 + 74 + 19 * font + 48);
        return new Size(290 + 180 * font, Math.Clamp(height, 400, 500));
    }
}
