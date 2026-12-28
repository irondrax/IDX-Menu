using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class TrayPinsTests
{
    [Fact]
    public void KeySurvivesUpdatesOfTheApp()
    {
        Assert.Equal("claude.exe", TrayPins.Key(Guid.Empty, @"C:\Program Files\WindowsApps\Claude_1.2.0\app\Claude.exe"));
        Assert.Equal("claude.exe", TrayPins.Key(Guid.Empty, @"C:\Program Files\WindowsApps\Claude_1.3.0\app\claude.exe"));
        var id = Guid.Parse("BA82E2DC-F405-47AD-B032-CF0FAA0E3933");
        Assert.Equal("ba82e2dc-f405-47ad-b032-cf0faa0e3933", TrayPins.Key(id, @"C:\a.exe"));
        Assert.Null(TrayPins.Key(Guid.Empty, null));
        Assert.Null(TrayPins.Key(Guid.Empty, ""));
    }

    [Theory]
    [InlineData("Vantage-Symbolleiste\nAkku 57 %", "QSHelper", @"C:\QSHelper.exe", "Vantage-Symbolleiste")]
    [InlineData("  ", "Claude", @"C:\claude.exe", "Claude")]
    [InlineData(null, null, @"C:\claude.exe", "claude")]
    [InlineData(null, null, null, "?")]
    public void NameIsShort(string? title, string? description, string? path, string expected) =>
        Assert.Equal(expected, TrayPins.Name(title, description, path));

    [Fact]
    public void IconsMoveToTheBarAndBack()
    {
        var bar = new BarSettings();
        var steam = new TrayPin("steam.exe", "Steam");
        Assert.True(TrayPins.Set(bar, steam, onBar: true));
        Assert.False(TrayPins.Set(bar, steam with { Name = "Steam (2)" }, onBar: true));
        Assert.True(TrayPins.Contains(bar, "steam.exe"));
        Assert.Single(bar.TrayPins);
        Assert.False(TrayPins.Contains(bar, null));
        Assert.True(TrayPins.Set(bar, steam, onBar: false));
        Assert.False(TrayPins.Set(bar, steam, onBar: false));
        Assert.Empty(bar.TrayPins);
    }

    [Fact]
    public void AnIconCanStandAtTheBeginning()
    {
        var bar = new BarSettings();
        Assert.False(TrayPins.SetAtBeginning(bar, "a.exe", true)); // only one that is on the bar
        TrayPins.Set(bar, new("a.exe", "A"), onBar: true);
        Assert.True(TrayPins.SetAtBeginning(bar, "a.exe", true));
        Assert.False(TrayPins.SetAtBeginning(bar, "a.exe", true));
        Assert.True(TrayPins.IsAtBeginning(bar, "a.exe"));
        TrayPins.Set(bar, new("a.exe", "A"), onBar: false);
        Assert.Empty(bar.TrayPinsAtBeginning);

        bar = new BarSettings { TrayPins = [new("a.exe", "A")], TrayPinsAtBeginning = ["b.exe", "a.exe", "a.exe"] };
        TrayPins.Clean(bar);
        Assert.Equal(["a.exe"], bar.TrayPinsAtBeginning);
    }

    [Fact]
    public void CleanDropsWhatIsBrokenOrDouble()
    {
        var bar = new BarSettings { TrayPins = [new("a.exe", "A"), new("", "x"), new("a.exe", "B"), null!] };
        TrayPins.Clean(bar);
        Assert.Equal([new TrayPin("a.exe", "A")], bar.TrayPins);
        bar.TrayPins = null!;
        TrayPins.Clean(bar);
        Assert.Empty(bar.TrayPins);
    }
}
