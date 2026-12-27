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
        };
        // A view that was replaced must not be kept by the menu.
        Unloaded += (_, _) => { if (DataContext is StartMenuViewModel vm) vm.PropertyChanged -= OnMenuChanged; };
        Loaded += (_, _) =>
        {
            if (DataContext is not StartMenuViewModel vm) return;
            vm.PropertyChanged -= OnMenuChanged;
            vm.PropertyChanged += OnMenuChanged;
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

    /// <summary>Another category begins at its top.</summary>
    private void OnMenuChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StartMenuViewModel.SelectedCategory)) Page.ScrollToTop();
    }

    private void OnCategoryHover(object sender, MouseEventArgs e) => _hover.Move(DataContext as StartMenuViewModel, e);
    private void OnCategoryLeave(object sender, MouseEventArgs e) => _hover.Leave();
}
