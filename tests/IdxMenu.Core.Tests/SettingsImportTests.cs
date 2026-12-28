using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

/// <summary>Settings files made by someone else.</summary>
public sealed class SettingsImportTests
{
    private const string Installed = "Vendor.App_1!App";

    private static AppSettings With(string? pin = null, BarItem? item = null, string? search = null)
    {
        var s = new AppSettings();
        if (pin is not null) s.Pins.Add(PinEntry.ForApp(pin));
        if (item is not null) s.Taskbar.Bar.Items.Add(item);
        if (search is not null) s.Search.WebSearchUrl = search;
        return s;
    }

    private static SettingsImport Check(AppSettings loaded, AppSettings? current = null) =>
        SettingsImport.Check(loaded, current ?? new AppSettings(), id => id is Installed or "https://known.example/");

    [Theory]
    [InlineData(@"\\evil.example\share\a.exe")]
    [InlineData(@"  \\evil.example\share\a.exe")]
    [InlineData("//evil.example/share/a.exe")]
    [InlineData(@"\\?\UNC\evil.example\share\a.exe")]
    [InlineData("file://evil.example/share/a.exe")]
    [InlineData("https://evil.example/")]
    [InlineData("search-ms:query=a&crumb=location:\\\\evil.example")]
    [InlineData(@"shell:AppsFolder\\\evil.example\share\a!b")]
    [InlineData(@"\\evil.example\share\a!b")]
    [InlineData(@"x\..\..\a!b")]
    [InlineData("%IDX_TEST_SERVER%\\share\\a.exe")]
    public void NetworkPathsAndUnknownAddressesAreTakenOut(string target)
    {
        Environment.SetEnvironmentVariable("IDX_TEST_SERVER", @"\\evil.example");
        var pins = With(pin: target);
        Assert.Equal([target], Check(pins).Rejected);
        Assert.Empty(pins.Pins);

        foreach (var item in new[] { BarItem.ForApp(target, null), BarItem.ForApp(null, target) })
        {
            var bar = With(item: item);
            Assert.Equal([target], Check(bar).Rejected);
            Assert.DoesNotContain(item, bar.Taskbar.Bar.Items);
        }
    }

    [Fact]
    public void AlsoInFoldersAndGroups()
    {
        var s = new AppSettings { Pins = [PinEntry.Folder("A", [PinEntry.ForApp(@"\\evil\a")]), PinEntry.Folder("B", [PinEntry.ForApp(@"\\evil\b"), PinEntry.ForApp(Installed)])] };
        s.Taskbar.Bar.Items = [BarItem.Group("G", null, [BarItem.ForApp(null, @"\\evil\c")])];
        Assert.Equal([@"\\evil\a", @"\\evil\b", @"\\evil\c"], Check(s).Rejected);
        Assert.Equal(Installed, Assert.Single(Assert.Single(s.Pins).Children!).Target);
        Assert.Empty(s.Taskbar.Bar.Items);
    }

    [Fact]
    public void AnInstalledAppStaysButItsNetworkPathGoes()
    {
        var s = With(item: BarItem.ForApp(Installed, @"\\evil\a.exe"));
        Assert.Equal([@"\\evil\a.exe"], Check(s).Rejected);
        Assert.Null(Assert.Single(s.Taskbar.Bar.Items).Path);
    }

    [Fact]
    public void NewProgramsAreNamed()
    {
        var s = With(pin: @"C:\Windows\System32\cmd.exe", item: BarItem.ForApp("other", @"D:\a.exe", "Browser"));
        var import = Check(s);
        Assert.Equal([@"C:\Windows\System32\cmd.exe", @"D:\a.exe"], import.NewPrograms);
        Assert.Empty(import.Rejected);
        Assert.Single(s.Pins);
        Assert.False(import.IsHarmless);
    }

    [Fact]
    public void AnOwnBackupComesBackWithoutQuestions()
    {
        AppSettings Own()
        {
            var s = With(@"\\nas\tools\a.exe", BarItem.ForApp(Installed, @"C:\App\a.exe"), "http://localhost/?q={0}");
            s.Pins.Add(PinEntry.ForApp("https://known.example/"));
            s.Pins.Add(PinEntry.ForApp(@"{6D809377-6AF0-444B-8957-A3773F02200E}\Gone\gone.exe"));
            return s;
        }
        var loaded = Own();
        Assert.True(Check(loaded, Own()).IsHarmless);
        Assert.Equal(3, loaded.Pins.Count);
        Assert.Equal("http://localhost/?q={0}", loaded.Search.WebSearchUrl);
    }

    [Theory]
    [InlineData("http://evil.example/?q={0}")]
    [InlineData(@"\\evil.example\{0}")]
    [InlineData("file:///C:/a?{0}")]
    [InlineData("{0}")]
    public void TheWebSearchOnlyGoesToEncryptedAddresses(string url)
    {
        var s = With(search: url);
        Assert.Equal([url], Check(s).Rejected);
        Assert.Equal(new SearchSettings().WebSearchUrl, s.Search.WebSearchUrl);
    }

    [Fact]
    public void AnotherSearchServerIsNamed()
    {
        Assert.Equal("evil.example", Check(With(search: "https://www.google.com@evil.example/?q={0}")).NewSearchHost);
        Assert.Null(Check(With(search: "https://www.google.com/search?hl=de&q={0}")).NewSearchHost);
    }

    [Fact]
    public void TheMessageCannotBeFaked()
    {
        Assert.Equal("ab", SettingsImport.Display("a\r\n\u202E\u2028b"));
        var shown = SettingsImport.Display(@"C:\" + new string('a', 300) + @"\cmd.exe");
        Assert.True(shown.Length <= 90);
        Assert.EndsWith(@"\cmd.exe", shown);
    }
}
