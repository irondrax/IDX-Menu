using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Tests;

public class WallpaperWatcherTests
{
    [Fact]
    public void RefreshesDenselyFirstAndStopsLater()
    {
        Assert.True(WallpaperWatcher.NextAfter(TimeSpan.Zero) <= TimeSpan.FromMilliseconds(50));
        Assert.True(WallpaperWatcher.NextAfter(TimeSpan.FromSeconds(2)) > TimeSpan.FromMilliseconds(50));
        Assert.Null(WallpaperWatcher.NextAfter(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void CanBeDisposedTwice() => XamlLoadTests.RunSta(() =>
    {
        var watcher = new WallpaperWatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher);
        watcher.Dispose();
        watcher.Dispose();
    });
}
