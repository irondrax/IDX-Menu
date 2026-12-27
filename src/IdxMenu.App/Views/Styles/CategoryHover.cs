using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Styles;

/// <summary>KDE behaviour: categories switch when hovered (with a short delay against diagonal moves).</summary>
internal sealed class CategoryHover
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private StartMenuViewModel? _menu;
    private CategoryViewModel? _hovered;

    public CategoryHover() => _timer.Tick += (_, _) =>
    {
        _timer.Stop();
        if (_hovered is not null && _menu is not null) _menu.SelectedCategory = _hovered;
    };

    public void Move(StartMenuViewModel? menu, MouseEventArgs e)
    {
        if (menu is null || !menu.Settings.General.SwitchCategoryOnHover) return;
        var category = (e.OriginalSource as FrameworkElement)?.DataContext as CategoryViewModel;
        if (category is null || category == menu.SelectedCategory || category == _hovered) return;
        (_menu, _hovered) = (menu, category);
        _timer.Stop();
        _timer.Start();
    }

    public void Leave()
    {
        _timer.Stop();
        _hovered = null;
    }
}
