using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Behaviors;

namespace IdxMenu.App.Views.Styles;

/// <summary>One row of <see cref="AppRows"/>.</summary>
public sealed partial class AppRow : ObservableObject
{
    /// <summary>The letter the row belongs to; empty when the list has no letters.</summary>
    public string? Letter { get; set; }
    /// <summary>The letter above the first row of its apps.</summary>
    [ObservableProperty] public partial string? Header { get; set; }
    /// <summary>The apps side by side; null = free.</summary>
    [ObservableProperty] public partial AppItemViewModel?[] Cells { get; set; } = new AppItemViewModel?[AppRows.Columns];
    /// <summary>The app of a list with one app per row.</summary>
    [ObservableProperty] public partial AppItemViewModel? Line { get; set; }
}

/// <summary>
/// Apps in a grid or list that changes at once, however many there are: only the visible rows exist, and other apps
/// only change their content (making the cells anew took 50 ms for a category and a second for all apps).
/// </summary>
public sealed class AppRows : ItemsControl
{
    public const int Columns = 4;

    private readonly ObservableCollection<AppRow> _rows = [];
    private ScrollViewer? _viewer;
    private string? _name;

    public AppRows()
    {
        ItemsSource = _rows;
        Loaded += (_, _) =>
        {
            if (_viewer is null && Find<ItemsPresenter>(this) is { } rows) _ = new ScrollLetter(rows, LetterAt);
            _viewer = Find<ScrollViewer>(this);
        };
    }

    /// <param name="name">Another one begins at its top; the same one stays where it was scrolled to.</param>
    /// <param name="letters">With the letters above their apps.</param>
    /// <param name="asList">One app per row.</param>
    public void Show(string name, IReadOnlyList<object> apps, bool letters, bool asList)
    {
        var count = 0;
        for (var i = 0; i < apps.Count;)
        {
            var letter = letters ? ((AppItemViewModel)apps[i]).GroupLetter : null;
            if (count == _rows.Count) _rows.Add(new AppRow());
            var row = _rows[count];
            row.Header = count == 0 || _rows[count - 1].Letter != letter ? letter : null;
            row.Letter = letter;
            var cells = new AppItemViewModel?[Columns];
            for (var c = 0; !asList && c < Columns && i < apps.Count && apps[i] is AppItemViewModel app && (letter is null || app.GroupLetter == letter); c++, i++)
                cells[c] = app;
            row.Line = asList ? (AppItemViewModel)apps[i++] : null;
            if (!cells.AsSpan().SequenceEqual(row.Cells)) row.Cells = cells;
            count++;
        }
        while (_rows.Count > count) _rows.RemoveAt(_rows.Count - 1);
        if (_name != name) (_viewer ??= Find<ScrollViewer>(this))?.ScrollToTop();
        _name = name;
    }

    /// <summary>The letter beside the thumb of the scroll bar, see <see cref="ScrollLetter.LetterAt"/>.</summary>
    public string? LetterAt(ScrollViewer viewer)
    {
        if (viewer.ScrollableHeight <= 0) return null;
        var line = viewer.VerticalOffset / viewer.ScrollableHeight * viewer.ViewportHeight;
        string? letter = null;
        for (var i = 0; i < _rows.Count; i++)
        {
            if (ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement row) continue; // not visible
            if (letter is not null && row.TranslatePoint(default, viewer).Y > line + 1) break;
            letter = _rows[i].Letter;
        }
        return letter;
    }

    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? Find<T>(child)) is { } found) return found;
        }
        return null;
    }
}
