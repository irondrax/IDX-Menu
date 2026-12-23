using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Styles;

namespace IdxMenu.App.Views;

/// <summary>The arrow keys lead from the empty search box to the apps and from app to app, in every menu style.</summary>
public static class ArrowKeys
{
    /// <returns>True when the key was used.</returns>
    public static bool Move(Key key, DependencyObject menu, TextBox? search, StartMenuViewModel vm)
    {
        FocusNavigationDirection? direction = key switch
        {
            Key.Up => FocusNavigationDirection.Up,
            Key.Down => FocusNavigationDirection.Down,
            Key.Left => FocusNavigationDirection.Left,
            Key.Right => FocusNavigationDirection.Right,
            _ => null,
        };
        if (direction is null || vm.IsSearching || Keyboard.FocusedElement is not UIElement focused || focused is MenuItem) return false;

        // Left and right belong to the text cursor, and all keys while a name is edited.
        if (focused is TextBox && (!ReferenceEquals(focused, search) || key is Key.Left or Key.Right)) return false;

        // An opened folder or category covers the rest.
        DependencyObject? scope = vm.IsFolderOpen ? First<FolderOverlay>(menu, _ => true) : vm.IsCategoryOpen ? First<CategoryOverlay>(menu, _ => true) : null;
        if (focused is TextBox || (scope is Visual cover && !cover.IsAncestorOf(focused)))
            return FirstItem(scope ?? menu)?.Focus() == true;
        return focused.MoveFocus(new TraversalRequest(direction.Value));
    }

    /// <summary>The first app, folder or category to be seen.</summary>
    public static ButtonBase? FirstItem(DependencyObject parent) => First<ButtonBase>(parent, b =>
        b.Focusable && b.IsEnabled && b.DataContext is PinItemViewModel or AppItemViewModel or CategoryViewModel or ProgramNodeViewModel);

    internal static T? First<T>(DependencyObject parent, Predicate<T> wanted) where T : UIElement
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T hit && wanted(hit)) return hit;
            if (First(child, wanted) is { } below) return below;
        }
        return null;
    }
}
