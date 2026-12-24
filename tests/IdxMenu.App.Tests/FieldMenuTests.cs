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
}
