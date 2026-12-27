using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.App.Views.Behaviors;
using Xunit;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    /// <summary>The floating card shows the dragged item, wherever it stands in its list.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void DragCardShowsTheItem(int place) => RunSta(() =>
    {
        var panel = new StackPanel();
        for (var i = 0; i < 3; i++)
            panel.Children.Add(new Border { Width = 40, Height = 40, Background = Brushes.Blue, RenderTransform = new TranslateTransform(0, 5),
                Child = new Border { Width = 20, Height = 20, Background = Brushes.Red } });
        using var source = new HwndSource(new HwndSourceParameters("test", 100, 200) { WindowStyle = unchecked((int)0x80000000), PositionX = -30000 }) { RootVisual = panel };
        panel.UpdateLayout();

        var picture = DragCard.Picture((FrameworkElement)panel.Children[place], new Size(40, 40), 1);

        Assert.Equal(Colors.Red, At(20, 20));
        Assert.Equal(Colors.Red, At(12, 12));
        Assert.Equal(Colors.Blue, At(2, 2));
        Assert.Equal(Colors.Blue, At(37, 37));

        Color At(int x, int y)
        {
            var pixel = new byte[4];
            picture.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
            return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        }
    });
}
