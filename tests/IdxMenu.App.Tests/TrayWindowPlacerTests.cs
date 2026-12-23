using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using Xunit;

namespace IdxMenu.App.Tests;

public class TrayWindowPlacerTests
{
    private static ScreenRect Rect(int left, int top, int width, int height) =>
        new() { Left = left, Top = top, Right = left + width, Bottom = top + height };

    private static readonly BarMonitor Main = new(1, Rect(0, 0, 1920, 1080), Rect(0, 0, 1872, 1080), 1, true);
    private static readonly BarMonitor Second = new(2, Rect(-1920, 0, 1920, 1080), Rect(-1920, 0, 1872, 1080), 1, false);
    private static readonly ScreenRect Icon = Rect(1880, 900, 32, 32);

    [Theory]
    [InlineData(BarEdge.Right, 0, 610, 1439, 602)]     // Lenovo Vantage: at the left, down in the corner
    [InlineData(BarEdge.Left, 1495, 610, 56, 602)]
    [InlineData(BarEdge.Bottom, 1495, 0, 1487, 554)]
    [InlineData(BarEdge.Top, 1495, 610, 1487, 56)]
    public void WindowAtTheOppositeEdgeComesToTheBar(BarEdge edge, int left, int top, int x, int y)
    {
        var place = TrayWindowPlacer.Correct(edge, 48, Rect(left, top, 425, 470), Main, Main, Icon);
        Assert.Equal((x, y, 425, 470), (place!.Value.Left, place.Value.Top, place.Value.Width, place.Value.Height));
        // Once there it stays.
        Assert.Null(TrayWindowPlacer.Correct(edge, 48, place.Value, Main, Main, Icon));
    }

    [Theory]
    [InlineData(1440, 600, 425, 470)] // beside the bar
    [InlineData(700, 300, 425, 470)]  // in the middle
    [InlineData(0, 0, 1920, 1080)]    // full screen
    [InlineData(0, 0, 40, 40)]        // helper window
    public void OtherWindowsStay(int left, int top, int width, int height) =>
        Assert.Null(TrayWindowPlacer.Correct(BarEdge.Right, 48, Rect(left, top, width, height), Main, Main, Icon));

    [Fact]
    public void WindowComesToTheMonitorOfTheIcon()
    {
        var place = TrayWindowPlacer.Correct(BarEdge.Right, 48, Rect(0, 610, 425, 470), Main, Second, Rect(-40, 900, 32, 32));
        Assert.Equal((-481, 602), (place!.Value.Left, place.Value.Top));
    }

    /// <summary>With a real window (invisible to the eye) that opens at the left edge after the click.</summary>
    [Fact]
    public void AppearingWindowIsMoved() => XamlLoadTests.RunSta(() =>
    {
        var monitor = BarMonitors.All()[0];
        var icon = Rect(monitor.Bounds.Right - 40, monitor.Bounds.Top + 300, 32, 32);
        var window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Opacity = 0, IsHitTestVisible = false,
            ShowActivated = false, ShowInTaskbar = false, Width = 200, Height = 200, Left = 0, Top = 100,
        };
        TrayWindowPlacer.Watch(new WindowInteropHelper(window).EnsureHandle(), BarEdge.Right, 48, icon);
        window.Show();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        var right = window.PointToScreen(new Point(window.ActualWidth, 0)).X;
        window.Close();
        Assert.InRange(right, monitor.Bounds.Right - 60 * monitor.Scale, monitor.Bounds.Right - 52 * monitor.Scale);
    });
}
