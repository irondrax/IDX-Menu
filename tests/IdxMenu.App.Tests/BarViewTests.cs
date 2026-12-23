using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using IdxMenu.App.Views.Bar;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    // Same property names as the view models, without a running bar.
    private sealed record App(string Title, bool IsRunning, bool IsActive, bool IsFlashing, int Windows, bool IsVertical)
    {
        public Core.Taskbar.Bar.BarMark Mark => Core.Taskbar.Bar.BarMark.For(new Core.Taskbar.Bar.BarSettings(), Windows, IsActive);
        public string? HoverText => null;
        public string ToolTip => Title;
        public double ButtonSize => 40;
        public double IconSize => 24;
        public bool IsLeftEdge => false;
    }

    [Theory]
    [InlineData(false, PlacementMode.Top)]
    [InlineData(true, PlacementMode.Left)]
    public void BarShowsActiveAppAndSeveralWindows(bool vertical, PlacementMode side) => RunSta(() =>
    {
        EnsureApplication();
        var view = new AppsIslandView
        {
            DataContext = new
            {
                Items = new[]
                {
                    new App("Off", false, false, false, 0, vertical), new App("One", true, false, false, 1, vertical),
                    new App("Active", true, true, false, 2, vertical), new App("Calls", true, false, true, 1, vertical),
                },
                Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
                IsVertical = vertical,
                ToolTipSide = side,
            },
        };
        view.Measure(new Size(600, 600));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();

        var buttons = Descendants<EdgeButton>(view).ToList();
        Assert.Equal(["Off", "One", "Active", "Calls"], buttons.Select(System.Windows.Automation.AutomationProperties.GetName));
        Assert.All(buttons, b => Assert.Equal(side, ToolTipService.GetPlacement(b)));
        Assert.All(buttons, b => Assert.Equal(40, b.ActualHeight));

        static byte Alpha(Control c) => ((SolidColorBrush)c.Background).Color.A;
        Assert.Equal(0, Alpha(buttons[0]));
        Assert.Equal(0, Alpha(buttons[1]));
        Assert.True(Alpha(buttons[2]) > 0);
        Assert.NotEqual(((SolidColorBrush)buttons[2].Background).Color, ((SolidColorBrush)buttons[3].Background).Color);

        // Line and dot: length along the bar, none for an app that does not run.
        double Length(EdgeButton b) => Descendants<StackPanel>(b).Single(p => p.Name == "Line") is { Visibility: Visibility.Visible } line
            ? vertical ? line.ActualHeight : line.ActualWidth : 0;
        Assert.Equal([0, 6, 21, 6], buttons.Select(Length));
    });

    [Fact]
    public void QuickSettingsSlidersAreAligned() => RunSta(() =>
    {
        EnsureApplication();
        var view = new QuickSettingsView { Width = 400, DataContext = new Sliders() };
        view.Measure(new Size(400, 1000));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        var sliders = Descendants<Slider>(view).ToList();
        Assert.Equal(2, sliders.Count);
        Assert.Equal(sliders[0].ActualWidth, sliders[1].ActualWidth);
        Assert.Equal(sliders[0].TranslatePoint(default, view).X, sliders[1].TranslatePoint(default, view).X);
        Assert.Contains("30 %", Texts(view));
        Assert.Contains("70 %", Texts(view));
    });

    private sealed class Sliders
    {
        public bool HasVolume => true;
        public int Volume { get; set; } = 30;
        public bool HasBrightness => true;
        public int Brightness { get; set; } = 70;
        public bool ShowAudioDevices { get; set; }
        public bool IsEditing { get; set; }
    }
}
