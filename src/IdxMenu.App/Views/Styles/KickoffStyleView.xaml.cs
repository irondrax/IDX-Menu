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
    public bool IsFullScreen => false;
    public Size PreferredSize(AppSettings settings) => new(660, 660);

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
