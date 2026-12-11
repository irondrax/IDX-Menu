using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Styles;

public partial class DashboardStyleView : UserControl, IMenuView
{
    public static readonly DependencyProperty CellWidthProperty =
        DependencyProperty.Register(nameof(CellWidth), typeof(double), typeof(DashboardStyleView), new PropertyMetadata(140.0));

    private StartMenuViewModel? _vm;
    private int _columns = 6;

    public DashboardStyleView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach(DataContext as StartMenuViewModel);
    }

    public TextBox? SearchBox => Search;
    public bool IsFullScreen => true;
    public Size PreferredSize(AppSettings settings) => default;

    public double CellWidth
    {
        get => (double)GetValue(CellWidthProperty);
        set => SetValue(CellWidthProperty, value);
    }

    private void Attach(StartMenuViewModel? vm)
    {
        if (_vm is not null) _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = vm;
        if (_vm is null) return;
        _vm.PropertyChanged += OnVmPropertyChanged;
        CellWidth = _vm.Settings.Layout.DashboardIconSize + 76;
        BuildRows();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StartMenuViewModel.SelectedCategory)) BuildRows();
    }

    private void OnCellsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var columns = Math.Max(1, (int)((e.NewSize.Width - 16) / (CellWidth + 8)));
        if (columns == _columns) return;
        _columns = columns;
        BuildRows();
    }

    /// <summary>Splits the selected category into rows so the list can be virtualized row by row.</summary>
    private void BuildRows()
    {
        var items = _vm?.SelectedCategory?.Items ?? [];
        var rows = new List<object[]>();
        for (var i = 0; i < items.Count; i += _columns)
            rows.Add(items.Skip(i).Take(_columns).ToArray());
        Cells.ItemsSource = rows;
    }

    private void OnBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == sender) _vm?.CloseCommand.Execute(null);
    }

    private void OnPanelClick(object sender, MouseButtonEventArgs e) => e.Handled = true;
}
