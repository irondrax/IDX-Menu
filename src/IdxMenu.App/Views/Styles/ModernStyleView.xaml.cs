using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class ModernStyleView : UserControl, IMenuView
{
    public ModernStyleView()
    {
        InitializeComponent();
    }

    public TextBox? SearchBox => Search;

    public Size PreferredSize(AppSettings s)
    {
        var cellWidth = 64 + s.Appearance.GridIconSize;
        var cellHeight = 66 + s.Appearance.GridIconSize * s.Appearance.FontScale;
        var width = Math.Max(560, s.Layout.PinnedColumns * cellWidth + 56);
        var height = 24 + 40 + 20 + 34 + s.Layout.PinnedRows * cellHeight + 22 + 12 + 61;
        if (DataContext is StartMenuViewModel { ShowMostUsed: true } vm)
            height += 44 + Math.Ceiling(vm.MostUsed.Count / (double)s.Layout.PinnedColumns) * cellHeight;
        if (s.General.ShowRecentFiles && s.Layout.ShowRecommended && s.Layout.RecentCount > 0)
            height += 44 + Math.Ceiling(s.Layout.RecentCount / 2.0) * 50 * s.Appearance.FontScale;
        return new Size(width, height);
    }

    private void OnPinsMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DataContext is not StartMenuViewModel vm || !vm.HasMultiplePinPages) return;
        vm.ChangePinPage(e.Delta < 0 ? 1 : -1);
        e.Handled = true;
    }
}

/// <summary>True when the page dot (value 0) equals the current page (value 1).</summary>
public sealed class PageDotConverter : IMultiValueConverter
{
    public static PageDotConverter Instance { get; } = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length == 2 && values[0] is int a && values[1] is int b && a == b;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
