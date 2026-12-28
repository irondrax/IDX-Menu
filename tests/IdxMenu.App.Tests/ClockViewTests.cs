using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Bar;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    [Theory]
    [InlineData(true, 42, "07:26", "24.12.", true)]
    [InlineData(true, 48, "20:48", "28.08.", true)]
    [InlineData(true, 42, "10:28 PM", "12/24", false)]
    [InlineData(true, 30, "07:26", "24.12.", false)]
    [InlineData(false, 48, "07:26", "24.12.2026", true)]
    [InlineData(false, 32, "07:26", "24.12.2026", false)]
    public void ClockIsLargeAndFitsOnTheBar(bool vertical, int bar, string time, string date, bool fullSize) => RunSta(() =>
    {
        EnsureApplication();
        var view = new TrayIslandView
        {
            DataContext = new
            {
                Tray = new { Time = time, Date = date, ShortDate = date, LongDate = date, ShowClock = true, ShowDate = true },
                Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical, ButtonSize = bar - 8.0,
            },
        };
        view.Measure(vertical ? new Size(bar, 600) : new Size(600, bar));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();

        var clock = Descendants<EdgeButton>(view).Single(b => b.Name == "Clock");
        var texts = Descendants<SmoothText>(clock).ToList();
        Assert.Equal([time, date], texts.Select(t => t.Text));
        foreach (var text in texts)
        {
            var place = text.TransformToAncestor(clock).TransformBounds(new Rect(text.RenderSize));
            Assert.True(new Rect(-0.1, -0.1, clock.ActualWidth + 0.2, clock.ActualHeight + 0.2).Contains(place), $"{place} in {clock.RenderSize}");
            if (vertical) Assert.Equal(clock.ActualWidth / 2, place.X + place.Width / 2, 0.6);
            if (fullSize) Assert.Equal(text.ActualHeight, place.Height, 0.01);
        }
        Assert.All(texts, t => Assert.True(t.FontSize > 13 && t.FontWeight == FontWeights.SemiBold));
        Shot($"uhr-{vertical}-{bar}-{time.Length}", clock);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClockCanStandAtTheBeginningInstead(bool vertical) => RunSta(() =>
    {
        EnsureApplication();
        var data = new
        {
            Tray = new { Time = "07:26", Date = "24.12.", ShortDate = "24.12.", LongDate = "", ShowClock = true, ShowDate = true, ShowDesktopButton = true, ShowSystemIcons = false, ShowTrayIcons = false },
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical, ButtonSize = 34.0,
        };
        var panel = new BarPanel(new ClockView { DataContext = data }, new Border { Width = 40, Height = 40 },
            new TrayIslandView { DataContext = data, HasClock = false }, vertical, Core.Taskbar.Bar.BarAlignment.Center);
        panel.Measure(vertical ? new Size(42, 600) : new Size(600, 42));
        panel.Arrange(new Rect(vertical ? new Size(42, 600) : new Size(600, 42)));
        panel.UpdateLayout();

        var clock = Descendants<EdgeButton>(panel).Single(b => b.Name == "Clock" && b.ActualHeight > 0);
        var place = clock.TransformToAncestor(panel).TransformBounds(new Rect(clock.RenderSize));
        Assert.True((vertical ? place.Bottom : place.Right) < 120, place.ToString());
        Assert.True(panel.Parts[0].Length > 20 && panel.Parts[2].Length is > 20 and < 60, $"{panel.Parts[0]} {panel.Parts[2]}");
        Shot($"uhr-anfang-{vertical}", panel);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IconsAtTheBeginningStandBeforeTheClock(bool vertical) => RunSta(() =>
    {
        EnsureApplication();
        var data = new
        {
            Tray = new
            {
                Time = "07:26", Date = "24.12.", ShortDate = "24.12.", LongDate = "", ShowClock = true, ShowDate = true, ShowTrayIcons = true,
                BeginningIcons = new[] { new { Icon = (ImageSource?)null, Title = "A" } }, PinnedIcons = new[] { new { Icon = (ImageSource?)null, Title = "B" } },
            },
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical, ButtonSize = 34.0,
        };
        var icons = new TrayIslandView { DataContext = data, OnlyBeginning = true };
        var panel = new StackPanel { Orientation = data.Orientation, Children = { icons, new ClockView { DataContext = data } } };
        panel.Resources["Bar.TrayCellWidth"] = panel.Resources["Bar.TrayCellHeight"] = 32.0;
        panel.Measure(vertical ? new Size(42, 600) : new Size(600, 42));
        panel.Arrange(new Rect(vertical ? new Size(42, 600) : new Size(600, 42)));
        panel.UpdateLayout();

        Assert.Equal("A", Assert.Single(Descendants<Border>(icons), b => b.ToolTip is string).ToolTip);
        Assert.Empty(Descendants<EdgeButton>(icons)); // the bar finds its symbols by name, so there must be only one of each
        var clock = Descendants<EdgeButton>(panel).Single(b => b.Name == "Clock").TransformToAncestor(panel).Transform(new Point());
        Assert.True((vertical ? clock.Y : clock.X) >= 32, clock.ToString());
        Shot($"symbol-anfang-{vertical}", panel);
    });

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ShowDesktopStandsAtTheEndOfTheBar(bool vertical, bool shown) => RunSta(() =>
    {
        EnsureApplication();
        var view = new TrayIslandView
        {
            DataContext = new
            {
                Tray = new { Time = "07:26", Date = "24.12.", ShortDate = "24.12.", LongDate = "", ShowClock = true, ShowDate = true, ShowDesktopButton = shown },
                Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical, ButtonSize = 34.0,
            },
        };
        view.Measure(vertical ? new Size(42, 600) : new Size(600, 42));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();

        var button = (EdgeButton)view.FindName("Desktop");
        Assert.Equal(shown, button.Visibility == Visibility.Visible);
        if (!shown) return;
        var place = button.TransformToAncestor(view).TransformBounds(new Rect(button.RenderSize));
        var clock = Descendants<EdgeButton>(view).Single(b => b.Name == "Clock");
        var before = clock.TransformToAncestor(view).TransformBounds(new Rect(clock.RenderSize));
        Assert.True(vertical ? place.Top >= before.Bottom : place.Left >= before.Right);
        if (vertical) Assert.Equal(view.ActualWidth / 2, place.X + place.Width / 2, 0.6);
        Assert.True(place.Width >= 24 && place.Height >= 24);
        Shot($"desktop-{vertical}", view);

        // The corner of the screen belongs to it: beside, beyond the end and both. Not towards the clock.
        button.Resources["Bar.EdgeReach"] = EdgeReach.For(vertical ? Core.Taskbar.Bar.BarEdge.Right : Core.Taskbar.Bar.BarEdge.Bottom, last: true);
        view.UpdateLayout();
        bool Hits(double x, double y) => VisualTreeHelper.HitTest(button, new Point(x, y)) is not null;
        var (w, h) = (button.ActualWidth, button.ActualHeight);
        Assert.True(Hits(w / 2, h / 2) && Hits(w + 12, h + 12));
        Assert.True(Hits(w / 2, h + 12) && Hits(w + 12, h / 2));
        Assert.False(vertical ? Hits(w / 2, -4) : Hits(-4, h / 2));
    });

    [Fact]
    public void DesktopButtonTellsWhatTheNextClickDoes() => RunSta(() =>
    {
        EnsureApplication();
        (string? Text, int Ink) Look(bool shown)
        {
            var view = new TrayIslandView
            {
                DataContext = new
                {
                    Tray = new { ShowDesktopButton = true, IsDesktopShown = shown }, Orientation = Orientation.Vertical, IsVertical = true, ButtonSize = 34.0,
                },
            };
            view.Measure(new Size(42, 600));
            view.Arrange(new Rect(view.DesiredSize));
            view.UpdateLayout();
            var symbol = Descendants<DesktopSymbol>(view).Single();
            Assert.Equal((shown, new Size(16, 16)), (symbol.IsDesktopShown, symbol.RenderSize));
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
            symbol.Arrange(new Rect(0, 0, 16, 16));
            picture.Render(symbol);
            var pixels = new byte[16 * 16 * 4];
            picture.CopyPixels(pixels, 64, 0);
            Shot($"desktopsymbol-{shown}", symbol);
            return (((EdgeButton)view.FindName("Desktop")).ToolTip as string, pixels.Chunk(4).Count(p => p[3] > 0));
        }
        var (open, away) = (Look(false), Look(true));
        Assert.Equal((Core.Localization.Loc.Get("Bar_ShowDesktop"), Core.Localization.Loc.Get("Bar_RestoreWindows")), (open.Text, away.Text));
        Assert.True(open.Ink > 100 && away.Ink > 80 && open.Ink != away.Ink, $"{open.Ink} {away.Ink}");
    });

    [Theory]
    [InlineData(28)]
    [InlineData(33)]
    [InlineData(37)]
    [InlineData(42)]
    public void SymbolsStayInTheMiddleWhateverTheWidthOfTheClock(double clock) => RunSta(() =>
    {
        EnsureApplication();
        var symbol = new Border { Width = 28, Height = 20 };
        var tray = new StackPanel { Children = { symbol, new Border { Width = clock, Height = 30 } } };
        var panel = new BarPanel(new Border(), new Border(), tray, vertical: true, Core.Taskbar.Bar.BarAlignment.Center) { UseLayoutRounding = true };
        panel.Measure(new Size(42, 600));
        panel.Arrange(new Rect(0, 0, 42, 600));
        panel.UpdateLayout();
        Assert.Equal(21, symbol.TransformToAncestor(panel).Transform(new Point(14, 0)).X, 0.01);
    });
}
