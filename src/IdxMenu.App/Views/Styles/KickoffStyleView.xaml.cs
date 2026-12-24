using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class KickoffStyleView : UserControl, IMenuView
{
    private readonly DispatcherTimer _hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private CategoryViewModel? _hovered;

    public KickoffStyleView()
    {
        InitializeComponent();
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            if (_hovered is not null && DataContext is StartMenuViewModel vm) vm.SelectedCategory = _hovered;
        };
    }

    public TextBox? SearchBox => Search;

    /// <summary>As high as the list of categories, and wide enough for the footer; longer lists of apps scroll.</summary>
    public Size PreferredSize(AppSettings settings)
    {
        var font = settings.Appearance.FontScale;
        var categories = (DataContext as StartMenuViewModel)?.Categories.Count ?? 0;
        var height = 66 + 16 + categories * (12 + 19 * font) + 52; // header, margins, rows, footer
        return new Size(300 + 240 * font, Math.Clamp(height, 460, 660));
    }

    /// <summary>KDE behaviour: categories switch when hovered (with a short delay against diagonal moves).</summary>
    private void OnCategoryHover(object sender, MouseEventArgs e)
    {
        if (DataContext is not StartMenuViewModel vm || !vm.Settings.General.SwitchCategoryOnHover) return;
        var category = (e.OriginalSource as FrameworkElement)?.DataContext as CategoryViewModel;
        if (category is null || category == vm.SelectedCategory || category == _hovered) return;
        _hovered = category;
        _hoverTimer.Stop();
        _hoverTimer.Start();
    }

    private void OnCategoryLeave(object sender, MouseEventArgs e)
    {
        _hoverTimer.Stop();
        _hovered = null;
    }
}
