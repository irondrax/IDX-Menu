using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class TokamakStyleView : UserControl, IMenuView
{
    private readonly CategoryHover _hover = new();

    public TokamakStyleView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is StartMenuViewModel old) old.PropertyChanged -= OnMenuChanged;
            if (e.NewValue is not StartMenuViewModel vm) return;
            Resources["Icon.Grid"] = (double)vm.GridIconSize;
            Side.Width = new GridLength(SideWidth(vm.Settings));
            vm.PropertyChanged += OnMenuChanged;
            UpdatePage(vm);
        };
        // A view that was replaced must not be kept by the menu.
        Unloaded += (_, _) => { if (DataContext is StartMenuViewModel vm) vm.PropertyChanged -= OnMenuChanged; };
        Loaded += (_, _) =>
        {
            if (DataContext is not StartMenuViewModel vm) return;
            vm.PropertyChanged -= OnMenuChanged;
            vm.PropertyChanged += OnMenuChanged;
            UpdatePage(vm);
            // The rows are made while there is time for it.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => Prepare(vm));
        };
    }

    public TextBox? SearchBox => Search;

    private static double SideWidth(AppSettings s) => 116 + 100 * s.Appearance.FontScale;

    /// <summary>Four large icons side by side; as high as the categories, longer lists of apps scroll.</summary>
    public Size PreferredSize(AppSettings settings)
    {
        var font = settings.Appearance.FontScale;
        var vm = DataContext as StartMenuViewModel;
        var icon = vm?.GridIconSize ?? 48;
        var height = 60 + 18 + 17 + (vm?.Categories.Count ?? 0) * (14 + 19 * font) + 52; // header, margins, line, rows, footer
        return new Size(SideWidth(settings) + 26 + 4 * (icon + 64 * font), Math.Clamp(height, 500, 700));
    }

    private void OnMenuChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StartMenuViewModel.SelectedCategory) or nameof(StartMenuViewModel.AllAppsMode)) UpdatePage((StartMenuViewModel)sender!);
    }

    /// <summary>
    /// Shows the page of the category. The others are only hidden and keep their place in the layout: showing them
    /// again costs nothing.
    /// </summary>
    private void UpdatePage(StartMenuViewModel vm)
    {
        if (vm.SelectedCategory is not { } category) return;
        var isFavorites = ReferenceEquals(category, vm.Categories.FirstOrDefault());
        if (vm.Categories.FirstOrDefault() is { } favorites && !ReferenceEquals(Favorites.ItemsSource, favorites.Items)) Favorites.ItemsSource = favorites.Items;
        FrameworkElement page = isFavorites ? Favorites : category.IsAllApps && !InRows(vm) ? AllApps : category.IsAllApps || category.Category is not null ? Apps : Recommended;
        if (page == Recommended) Recommended.ItemsSource = category.Items;
        if (page == Apps) ShowApps(vm, category);
        foreach (var other in new FrameworkElement[] { Favorites, Recommended, Apps })
            other.Visibility = other == page ? Visibility.Visible : Visibility.Hidden;
        AllApps.Visibility = page == AllApps ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowApps(StartMenuViewModel vm, CategoryViewModel category) =>
        Apps.Show(category.Name, category.Items, letters: category.IsAllApps, asList: category.IsAllApps && vm.AllAppsMode == Core.Models.AllAppsView.List);

    private static bool InRows(StartMenuViewModel vm) => vm.AllAppsMode is Core.Models.AllAppsView.Grid or Core.Models.AllAppsView.List;

    private void Prepare(StartMenuViewModel vm)
    {
        if (Apps.HasItems || !IsLoaded) return;
        if (vm.Categories.Where(c => c.Category is not null).MaxBy(c => c.Count) is { } largest) ShowApps(vm, largest);
    }

    private void OnCategoryHover(object sender, MouseEventArgs e) => _hover.Move(DataContext as StartMenuViewModel, e);
    private void OnCategoryLeave(object sender, MouseEventArgs e) => _hover.Leave();
}
