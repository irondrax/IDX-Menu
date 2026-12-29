using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Visuals;
using Xunit;

namespace IdxMenu.App.Tests;

/// <summary>Not beside other tests: their windows belong to the same program.</summary>
[CollectionDefinition(nameof(LaunchPlacerTests), DisableParallelization = true)]
public class Alone;

[Collection(nameof(LaunchPlacerTests))]
public class LaunchPlacerTests
{
    private static ScreenRect Rect(int left, int top, int width, int height) =>
        new() { Left = left, Top = top, Right = left + width, Bottom = top + height };

    private static readonly BarMonitor Main = new(1, Rect(0, 0, 1920, 1080), Rect(0, 0, 1872, 1080), 1, true);
    private static readonly BarMonitor Left = new(2, Rect(-1920, 0, 1920, 1080), Rect(-1920, 0, 1872, 1080), 1, false);
    private static readonly BarMonitor Small = new(3, Rect(1920, 0, 1280, 800), Rect(1920, 0, 1280, 760), 1, false);
    private static readonly BarMonitor Fine = new(4, Rect(0, -2160, 3840, 2160), Rect(0, -2160, 3840, 2080), 2, false);

    [Theory]
    [InlineData(100, 50, 800, 600, -1820, 50, 800, 600)]     // same size of monitor: same place
    [InlineData(1072, 480, 800, 600, -848, 480, 800, 600)]   // in the corner stays in the corner
    [InlineData(-300, 900, 800, 600, -1920, 480, 800, 600)]  // half outside comes in
    public void WindowKeepsItsPlace(int left, int top, int width, int height, int x, int y, int w, int h) =>
        Assert.Equal(Rect(x, y, w, h), LaunchPlacer.PlaceOn(Rect(left, top, width, height), Main, Left));

    [Fact]
    public void WindowFitsOnTheOtherMonitor()
    {
        Assert.Equal(Small.WorkArea, LaunchPlacer.PlaceOn(Rect(100, 50, 1600, 900), Main, Small));
        Assert.Equal(Rect(1120, -1720, 1600, 1200), LaunchPlacer.PlaceOn(Rect(536, 240, 800, 600), Main, Fine)); // in the middle, twice the scale
    }

    [Fact]
    public void AppIsRecognized()
    {
        var firefox = LaunchedApp.For(@"shell:AppsFolder\308046B0AF4A39CB", @"C:\Program Files\Mozilla Firefox\firefox.exe");
        Assert.True(firefox.Owns("308046b0af4a39cb", null));
        Assert.True(firefox.Owns(null, @"c:\program files\mozilla firefox\firefox.exe"));
        Assert.False(firefox.Owns("Other", @"C:\Program Files\Other\other.exe"));
        // Through a program that starts the newest version.
        Assert.True(LaunchedApp.For(@"D:\Apps\Chat\Update.exe").Owns(null, @"D:\Apps\Chat\app-1.2\Chat.exe"));
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.False(LaunchedApp.For(windows + @"\notepad.exe").Owns(null, windows + @"\explorer.exe"));
        Assert.True(LaunchedApp.For("shell:Downloads").Owns(null, windows + @"\explorer.exe"));
        Assert.True(LaunchedApp.For(windows).Owns(null, windows + @"\explorer.exe"));
        // The file manager has no path in the list of apps.
        Assert.True(LaunchedApp.For(@"shell:AppsFolder\Microsoft.Windows.Explorer", "::{52205FD8-5DFB-447D-801A-D0B52F2E83E1}").Owns(null, windows + @"\explorer.exe"));
        Assert.True(LaunchedApp.For(@"C:\Menu\File Explorer.lnk").Owns(null, windows + @"\explorer.exe"));
        Assert.False(LaunchedApp.For("https://example.com").Owns(null, null));
    }

    /// <summary>With real windows (invisible to the eye) that open on one monitor although the app was started on the other.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenedWindowComesToTheMonitorOfTheClick(bool maximized) => XamlLoadTests.RunSta(() =>
    {
        var monitors = BarMonitors.All();
        if (monitors.Count < 2) return;
        var (here, there) = (monitors[0], monitors[1]);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var old = Open(here, false);
        LaunchPlacer.Expect(new LaunchedApp(null, Environment.ProcessPath), there.Handle);
        var first = Open(here, maximized);
        Wait(900);
        var second = Open(here, false);
        Wait(400);
        var (oldAt, firstAt, secondAt) = (At(old), At(first), At(second));
        var state = first.WindowState;
        first.WindowState = WindowState.Normal;
        Wait(100);
        var restoredAt = At(first);
        foreach (var w in (Window[])[old, first, second]) w.Close();
        LaunchPlacer.Stop();
        Assert.Equal((here.Handle, there.Handle, here.Handle, there.Handle), (oldAt, firstAt, secondAt, restoredAt));
        Assert.Equal(maximized ? WindowState.Maximized : WindowState.Normal, state);

        static IntPtr At(Window w) => BarMonitors.FromWindow(new WindowInteropHelper(w).Handle);
    });

    /// <summary>Closed and started again on the other monitor at once.</summary>
    [Fact]
    public void TheLastClickCounts() => XamlLoadTests.RunSta(() =>
    {
        var monitors = BarMonitors.All();
        if (monitors.Count < 2) return;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var places = new List<IntPtr>();
        foreach (var monitor in (BarMonitor[])[monitors[0], monitors[1], monitors[0]])
        {
            LaunchPlacer.Expect(new LaunchedApp(null, Environment.ProcessPath), monitor.Handle);
            var window = Open(monitors[0], false);
            Wait(400);
            places.Add(BarMonitors.FromWindow(new WindowInteropHelper(window).Handle));
            window.Close();
        }
        LaunchPlacer.Stop();
        Assert.Equal([monitors[0].Handle, monitors[1].Handle, monitors[0].Handle], places);
    });

    [Fact]
    public void GameIsRecognized()
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\Games\Kingdom\Kingdom.exe" };
        Assert.True(Games.IsGame(@"d:\games\kingdom\kingdom.exe", known));
        Assert.True(Games.IsGame(@"D:\SteamLibrary\steamapps\common\New One\bin\new.exe", known));
        Assert.False(Games.IsGame(@"C:\Program Files (x86)\Epic Games\Launcher\Portal\Launcher.exe", known));
        Assert.False(Games.IsGame(@"C:\Program Files (x86)\Steam\steam.exe", known));
        Assert.False(Games.IsGame(@"C:\Program Files\Mozilla Firefox\firefox.exe", known));
    }

    /// <summary>Clicked on the other monitor, and with a window that fills it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GameComesToTheMainMonitor(bool fullScreen) => XamlLoadTests.RunSta(() =>
    {
        var monitors = BarMonitors.All();
        if (monitors.Count < 2) return;
        var (main, other) = (monitors[0], monitors[1]);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        LaunchPlacer.WatchGames(exe => exe == Environment.ProcessPath);
        LaunchPlacer.Expect(new LaunchedApp(null, Environment.ProcessPath), other.Handle);
        var window = Open(other, false, fullScreen);
        Wait(400);
        var handle = new WindowInteropHelper(window).Handle;
        var (at, bounds) = (BarMonitors.FromWindow(handle), WindowActivator.BoundsOf(handle));
        LaunchPlacer.Stop();
        window.Close();
        Assert.Equal(main.Handle, at);
        if (fullScreen) Assert.Equal(Numbers(main.Bounds), Numbers(bounds!.Value));

        static (int, int, int, int) Numbers(ScreenRect r) => (r.Left, r.Top, r.Width, r.Height);
    });

    [Theory]
    [InlineData("{ \"Enabled\": true, \"Gap\": 2 }", true)]
    [InlineData("{ \"Enabled\": false, \"Gap\": 2 }", false)]
    [InlineData("{}", true)]
    [InlineData("broken", true)]
    public void SwitchOfTheTilingManagerIsRead(string settings, bool on) => Assert.Equal(on, TilingManager.IsSwitchedOn(settings));

    /// <summary>Also when it is switched off between the click and the window.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchedOffNothingIsMoved(bool wasOn) => XamlLoadTests.RunSta(() =>
    {
        var monitors = BarMonitors.All();
        if (monitors.Count < 2) return;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var on = wasOn;
        LaunchPlacer.Applies = () => on;
        try
        {
            var app = new LaunchedApp(null, Environment.ProcessPath);
            LaunchPlacer.WatchGames(exe => exe == Environment.ProcessPath);
            Assert.Equal(wasOn, LaunchPlacer.MonitorFor(app) != IntPtr.Zero);
            LaunchPlacer.Expect(app, monitors[0].Handle);
            on = false;
            var window = Open(monitors[1], false);
            Wait(400);
            var at = BarMonitors.FromWindow(new WindowInteropHelper(window).Handle);
            window.Close();
            Assert.Equal(monitors[1].Handle, at);
        }
        finally
        {
            LaunchPlacer.Stop();
            LaunchPlacer.Applies = () => true;
        }
    });

    /// <summary>The main window of older programs belongs to an empty one; a dialog belongs to a real one and stays with it.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(200, false)]
    public void WindowOfAnEmptyOneIsMoved(int size, bool moves) => XamlLoadTests.RunSta(() =>
    {
        var monitors = BarMonitors.All();
        if (monitors.Count < 2) return;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        // Not a WPF window: those have a least size.
        using var owner = new HwndSource(new HwndSourceParameters("owner", size, size)
        {
            WindowStyle = unchecked((int)0x90000000) /* popup, visible */, UsesPerPixelOpacity = true,
            PositionX = monitors[0].Bounds.Left + 100, PositionY = monitors[0].Bounds.Top + 100,
        });
        var ownerHandle = owner.Handle;
        LaunchPlacer.Expect(new LaunchedApp(null, Environment.ProcessPath), monitors[1].Handle);
        var window = Open(monitors[0], false, owner: ownerHandle);
        Wait(400);
        var at = BarMonitors.FromWindow(new WindowInteropHelper(window).Handle);
        var ownerWidth = WindowActivator.BoundsOf(ownerHandle)!.Value.Width;
        LaunchPlacer.Stop();
        window.Close();
        Assert.Equal(size == 0, ownerWidth == 0);
        Assert.Equal(monitors[moves ? 1 : 0].Handle, at);
    });

    private static Window Open(BarMonitor monitor, bool maximized, bool fullScreen = false, IntPtr owner = default)
    {
        var window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = fullScreen ? ResizeMode.NoResize : ResizeMode.CanResize, AllowsTransparency = true, Opacity = 0, IsHitTestVisible = false,
            ShowActivated = false, Width = 300, Height = 200, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        if (owner != default) (window.ShowInTaskbar, new WindowInteropHelper(window).Owner) = (false, owner);
        var handle = new WindowInteropHelper(window).EnsureHandle();
        WindowActivator.PlaceBelow(handle, IntPtr.Zero, monitor.Bounds.Left + 200, monitor.Bounds.Top + 200, 300, 200);
        if (fullScreen) WindowActivator.PlaceBelow(handle, IntPtr.Zero, monitor.Bounds.Left, monitor.Bounds.Top, monitor.Bounds.Width, monitor.Bounds.Height);
        if (maximized)
        {
            window.ShowActivated = true; // WPF: a maximized window cannot be shown otherwise
            window.WindowState = WindowState.Maximized;
        }
        window.Show();
        return window;
    }

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
