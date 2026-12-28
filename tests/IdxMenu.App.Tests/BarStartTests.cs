using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Taskbar.Bar;
using Xunit;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    public sealed record TestIcon(string Title, ImageSource? Icon = null);

    /// <summary>The pointer is thrown into the corner at the beginning of the bar: what stands first there gets it.</summary>
    [Theory]
    [InlineData(BarEdge.Right)]
    [InlineData(BarEdge.Left)]
    [InlineData(BarEdge.Top)]
    [InlineData(BarEdge.Bottom)]
    public void TheFirstOfTheBarHasTheCorner(BarEdge edge) => RunSta(() =>
    {
        EnsureApplication();
        var vertical = edge is BarEdge.Left or BarEdge.Right;
        var icons = new ObservableCollection<TestIcon> { new("A"), new("B") };
        var data = new
        {
            Tray = new
            {
                Time = "07:26", Date = "24.12.", ShortDate = "24.12.", LongDate = "", ShowClock = true, ShowDate = true, ShowTrayIcons = true,
                BeginningIcons = icons,
            },
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical, ButtonSize = 34.0,
        };
        var start = new BarStart(edge)
        {
            Margin = new Thickness(12), // the gap of a floating bar
            Children = { new TrayIslandView { DataContext = data, OnlyBeginning = true }, new ClockView { DataContext = data } },
        };
        var size = vertical ? new Size(66, 600) : new Size(600, 66);
        var bar = new Border { Child = start, ClipToBounds = true };
        bar.Resources["Bar.EdgeReach"] = bar.Resources["Bar.FirstReach"] = EdgeReach.For(edge);
        bar.Resources["Bar.TrayCellWidth"] = bar.Resources["Bar.TrayCellHeight"] = 32.0;
        // Along the bar from its beginning, at the very edge of the screen.
        string? At(double along)
        {
            bar.Measure(size);
            bar.Arrange(new Rect(size));
            bar.UpdateLayout();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            var across = edge is BarEdge.Right or BarEdge.Bottom ? 65.5 : 0.5;
            for (var d = VisualTreeHelper.HitTest(bar, vertical ? new Point(across, along) : new Point(along, across))?.VisualHit; d is not null; d = VisualTreeHelper.GetParent(d))
            {
                if (d is EdgeButton button) return button.Name;
                if (d is Border { ToolTip: string title }) return title;
            }
            return null;
        }

        Assert.Equal("A", At(0.5));
        Assert.Equal("A", At(12 + 16));
        Assert.Equal("B", At(12 + 32 + 16)); // the corner of the first one ends where the next begins

        icons.RemoveAt(0);
        Assert.Equal("B", At(0.5));
        icons.Insert(0, new("C"));
        Assert.Equal("C", At(0.5));
        Assert.Equal("B", At(12 + 32 + 16));

        icons.Clear();
        Assert.Equal("Clock", At(0.5));
        icons.Add(new("D"));
        Assert.Equal("D", At(0.5));
        Assert.Equal("Clock", At(12 + 32 + 10));
    });
}
