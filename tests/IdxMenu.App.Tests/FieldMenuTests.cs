using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Settings;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    [Fact]
    public void ListOfAFieldIsBelowOrAboveIt()
    {
        var places = FieldMenu.Places(new Size(210, 300), new Size(210, 36), 4);
        Assert.Equal([new Point(0, 40), new Point(0, -304)], places.Select(p => p.Point));
    }

    [Theory]
    [InlineData("Fluent.Dark.xaml")]
    [InlineData("Fluent.Light.xaml")]
    [InlineData("Fluent.HC.xaml")]
    public void WheelOverAClosedFieldScrollsAndKeepsTheChoice(string file) => RunSta(() =>
    {
        EnsureApplication();
        var box = new ComboBox { ItemsSource = new[] { "a", "b", "c" }, SelectedIndex = 1, Style = SettingsWindow.FieldStyle(SettingsWindow.LoadFluent(file)) };
        var scrolled = 0;
        var page = new Border { Child = box };
        page.MouseWheel += (_, _) => scrolled++;
        Assert.True(FieldMenu.GetAtField(box));
        box.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
        Assert.Equal(1, box.SelectedIndex);
        Assert.Equal(1, scrolled);
    });

    [Fact]
    public void AFieldCanBeClickedEverywhere() => RunSta(() =>
    {
        EnsureApplication();
        var theme = SettingsWindow.LoadFluent("Fluent.Dark.xaml");
        var box = new ComboBox { ItemsSource = new[] { "a" }, SelectedIndex = 0, Width = 210, Style = SettingsWindow.FieldStyle(theme) };
        var page = new Border { Child = box };
        page.Resources.MergedDictionaries.Add(theme);
        page.Measure(new Size(210, 100));
        page.Arrange(new Rect(0, 0, 210, page.DesiredSize.Height));
        var field = Descendants<System.Windows.Controls.Primitives.ToggleButton>(box).Single();
        Assert.Equal(new Size(210, box.ActualHeight), new Size(field.ActualWidth, field.ActualHeight));
        Assert.True(box.ActualHeight > 25);
    });

    /// <summary>A row feels the pointer beside its text and in the gap to the next one, too.</summary>
    [Fact]
    public void RowsOfAListCanBeClickedEverywhere() => RunSta(() =>
    {
        EnsureApplication();
        var theme = SettingsWindow.LoadFluent("Fluent.Dark.xaml");
        var row = new ComboBoxItem { Content = "a", Style = (Style)SettingsWindow.FieldStyle(theme).Setters.OfType<Setter>().Single(s => s.Property == ItemsControl.ItemContainerStyleProperty).Value };
        row.Resources.MergedDictionaries.Add(theme);
        row.Measure(new Size(210, 100));
        row.Arrange(new Rect(0, 0, 210, row.DesiredSize.Height));
        foreach (var x in new[] { 1.0, 30, 120, 208 })
            foreach (var y in new[] { 0.5, row.ActualHeight / 2, row.ActualHeight - 0.5 })
                Assert.True(System.Windows.Media.VisualTreeHelper.HitTest(row, new Point(x, y)) is not null, $"{x},{y}");
    });
}
