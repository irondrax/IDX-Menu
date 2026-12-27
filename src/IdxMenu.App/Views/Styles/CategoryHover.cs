using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Styles;

/// <summary>
/// KDE behaviour: categories switch when hovered. At once when the pointer goes up or down the list, only after a
/// moment when it is on its way to the apps at the right and crosses other categories.
/// </summary>
internal sealed class CategoryHover
{
    private static readonly TimeSpan OnTheWay = TimeSpan.FromMilliseconds(150);

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = OnTheWay };
    private StartMenuViewModel? _menu;
    private CategoryViewModel? _hovered;
    private Point? _last;

    public CategoryHover() => _timer.Tick += (_, _) =>
    {
        _timer.Stop();
        if (_hovered is not null && _menu is not null) _menu.SelectedCategory = _hovered;
    };

    public void Move(StartMenuViewModel? menu, MouseEventArgs e)
    {
        if (menu is null || !menu.Settings.General.SwitchCategoryOnHover) return;
        var at = e.GetPosition(null);
        var way = _last is { } last ? at - last : default;
        _last = at;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is not CategoryViewModel category) return;
        if (category == menu.SelectedCategory)
        {
            // Back again before the other one had its turn.
            _timer.Stop();
            _hovered = null;
            return;
        }
        if (category == _hovered && _timer.IsEnabled) return;
        _timer.Stop();
        if (way.X <= Math.Abs(way.Y) * 0.5)
        {
            _hovered = null;
            menu.SelectedCategory = category;
            return;
        }
        (_menu, _hovered) = (menu, category);
        _timer.Start();
    }

    public void Leave()
    {
        _timer.Stop();
        (_hovered, _last) = (null, null);
    }
}
