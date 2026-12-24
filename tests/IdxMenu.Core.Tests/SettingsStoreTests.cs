using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "idx-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void MissingFileGivesDefaults()
    {
        var s = new SettingsStore(Path.Combine(_dir, "settings.json")).Load();
        Assert.Equal(MenuStyle.Modern, s.Style);
        Assert.True(s.FirstRun);
        Assert.NotEmpty(s.QuickLinks);
    }

    [Theory]
    [InlineData("Tiles", false, false)] // hidden before, hidden now
    [InlineData("Tiles", true, true)]
    [InlineData("Kickoff", false, true)] // the history showed them all the same
    public void TheTwoSwitchesForRecentFilesBecomeOne(string style, bool recommended, bool expected)
    {
        var path = Path.Combine(_dir, "settings.json");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(path, $$"""{ "style": "{{style}}", "general": { "showRecentFiles": true }, "layout": { "showRecommended": {{(recommended ? "true" : "false")}} } }""");
        var store = new SettingsStore(path);
        var s = store.Load();
        Assert.Equal(expected, s.General.ShowRecentFiles);
        s.General.ShowRecentFiles = true;
        store.Save(s);
        Assert.True(store.Load().General.ShowRecentFiles); // only once
    }

    [Fact]
    public void RoundTrips()
    {
        var store = new SettingsStore(Path.Combine(_dir, "settings.json"));
        var s = store.Load();
        s.Style = MenuStyle.Kickoff;
        s.Language = "de";
        s.Appearance.Backdrop = BackdropKind.Mica;
        s.Pins.Add(PinEntry.ForApp("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"));
        s.Pins.Add(PinEntry.Folder("Tools", [PinEntry.ForApp("notepad")]));
        s.CategoryOverrides["steam"] = AppCategory.Games;
        store.Save(s);

        var loaded = store.Load();
        Assert.Equal(MenuStyle.Kickoff, loaded.Style);
        Assert.Equal("de", loaded.Language);
        Assert.Equal(BackdropKind.Mica, loaded.Appearance.Backdrop);
        Assert.Equal(2, loaded.Pins.Count);
        Assert.True(loaded.Pins[1].IsFolder);
        Assert.Equal("notepad", loaded.Pins[1].Children![0].Target);
        Assert.Equal(AppCategory.Games, loaded.CategoryOverrides["steam"]);
    }

    /// <summary>Files from before 0.4.1 with a removed menu style and tiles keep everything else.</summary>
    [Theory]
    [InlineData("Windows10", MenuStyle.Modern)]
    [InlineData("Dashboard", MenuStyle.Kickoff)]
    [InlineData("SomethingNew", MenuStyle.Modern)]
    public void RemovedMenuStylesAreReplaced(string old, MenuStyle expected)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, $$"""
            { "style": "{{old}}", "language": "de", "pins": [ { "target": "notepad" } ],
              "tileGroups": [ { "title": "Work", "tiles": [ { "target": "x", "size": "Wide" } ] } ],
              "layout": { "dashboardIconSize": 64, "pinnedColumns": 5 } }
            """);

        var s = new SettingsStore(path).Load();

        Assert.Equal(expected, s.Style);
        Assert.Equal("de", s.Language);
        Assert.Single(s.Pins);
        Assert.Equal(5, s.Layout.PinnedColumns);
        Assert.False(File.Exists(path + ".corrupt"));
    }

    [Fact]
    public void CorruptFileIsBackedUpAndDefaultsAreUsed()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ this is not json");
        var s = new SettingsStore(path).Load();
        Assert.Equal(MenuStyle.Modern, s.Style);
        Assert.True(File.Exists(path + ".corrupt"));
    }

    [Fact]
    public void SanitizeClampsAndRepairs()
    {
        var s = new AppSettings();
        s.Appearance.TintOpacity = 7;
        s.Appearance.AccentColor = "not a color";
        s.Layout.PinnedColumns = 100;
        s.Search.WebSearchUrl = "https://example.com";
        s.QuickLinks = [new QuickLinkSetting { Kind = QuickLinkKind.Downloads }, new QuickLinkSetting { Kind = QuickLinkKind.Downloads }];
        s.Pins = [new PinEntry { Target = "" }, PinEntry.Folder("f", [PinEntry.Folder("nested"), PinEntry.ForApp("a")])];

        SettingsStore.Sanitize(s);

        Assert.Equal(1, s.Appearance.TintOpacity);
        Assert.Equal("#0078D4", s.Appearance.AccentColor);
        Assert.Equal(10, s.Layout.PinnedColumns);
        Assert.Contains("{0}", s.Search.WebSearchUrl);
        Assert.Equal(QuickLinks.Defaults().Count, s.QuickLinks.Count);
        Assert.Equal(QuickLinkKind.Downloads, s.QuickLinks[0].Kind);
        Assert.Single(s.Pins);
        Assert.Single(s.Pins[0].Children!);
    }

    [Fact]
    public void UsageStoreRanksByFrecency()
    {
        var usage = new UsageStore(Path.Combine(_dir, "usage.json"));
        var now = new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 5; i++) usage.RecordLaunch("old", now.AddDays(-60));
        usage.RecordLaunch("recent", now);
        usage.RecordLaunch("recent", now);

        var top = usage.MostUsed(5, now);
        Assert.Equal("recent", top[0]);

        var reloaded = new UsageStore(Path.Combine(_dir, "usage.json"));
        Assert.True(reloaded.Score("RECENT", now) > 1.9);
    }

    [Fact]
    public void ParsesColors()
    {
        Assert.True(ColorUtil.TryParse("#0078D4", out var c));
        Assert.Equal((byte)255, c.A);
        Assert.Equal((byte)0x78, c.G);
        Assert.True(ColorUtil.TryParse("80FF0000", out var c2));
        Assert.Equal((byte)0x80, c2.A);
        Assert.True(ColorUtil.TryParse("#fff", out var c3));
        Assert.Equal("#FFFFFF", c3.ToString());
        Assert.False(ColorUtil.TryParse("#12345", out _));
    }

    [Fact]
    public void SanitizesTheStartButton()
    {
        var s = new AppSettings();
        var bar = s.Taskbar.Bar;
        bar.StartPlacement = IdxMenu.Core.Taskbar.Bar.BarStartPlacement.WithApps;
        bar.StartIcon = IdxMenu.Core.Taskbar.Bar.BarStartIcon.Custom; // without a picture
        IdxMenu.Core.Taskbar.Bar.BarItem Start() => new() { Kind = IdxMenu.Core.Taskbar.Bar.BarItemKind.Start };
        var app = IdxMenu.Core.Taskbar.Bar.BarItem.ForApp("a", null, "A");
        bar.Items = [IdxMenu.Core.Taskbar.Bar.BarItem.Group("G", null, [Start(), app]), Start(), Start()];
        SettingsStore.Sanitize(s);
        Assert.Equal(IdxMenu.Core.Taskbar.Bar.BarStartIcon.Idx, bar.StartIcon);
        Assert.Equal(2, bar.Items.Count);
        Assert.Equal([app], bar.Items[0].Children!);
        Assert.Equal(IdxMenu.Core.Taskbar.Bar.BarItemKind.Start, bar.Items[1].Kind);

        bar.StartIconFile = @"..\..\secret.png";
        bar.StartIcon = IdxMenu.Core.Taskbar.Bar.BarStartIcon.Custom;
        SettingsStore.Sanitize(s);
        Assert.Equal("secret.png", bar.StartIconFile);
        Assert.Equal(IdxMenu.Core.Taskbar.Bar.BarStartIcon.Custom, bar.StartIcon);
    }

    [Fact]
    public void SanitizesTheBar()
    {
        var s = new AppSettings();
        var bar = s.Taskbar.Bar;
        bar.Size = 500;
        bar.IconSize = 2;
        bar.Margin = -4;
        bar.Edge = (IdxMenu.Core.Taskbar.Bar.BarEdge)42;
        var app = IdxMenu.Core.Taskbar.Bar.BarItem.ForApp("a", null, "A");
        var nested = IdxMenu.Core.Taskbar.Bar.BarItem.Group("inner", null, [IdxMenu.Core.Taskbar.Bar.BarItem.ForApp("b", null, "B")]);
        var group = IdxMenu.Core.Taskbar.Bar.BarItem.Group(" ", "#zz", [nested, new IdxMenu.Core.Taskbar.Bar.BarItem()]);
        var duplicate = IdxMenu.Core.Taskbar.Bar.BarItem.ForApp("c", null, "C");
        duplicate.Id = app.Id;
        bar.Items = [app, duplicate, group, new IdxMenu.Core.Taskbar.Bar.BarItem()];

        SettingsStore.Sanitize(s);

        Assert.Equal(80, bar.Size);
        Assert.Equal(16, bar.IconSize);
        Assert.Equal(0, bar.Margin);
        Assert.Equal(IdxMenu.Core.Taskbar.Bar.BarEdge.Bottom, bar.Edge);
        Assert.Equal(3, bar.Items.Count);
        Assert.Equal(3, bar.Items.Select(i => i.Id).Distinct().Count());
        var g = bar.Items[2];
        Assert.False(string.IsNullOrWhiteSpace(g.Title));
        Assert.Null(g.Color);
        Assert.Equal("b", Assert.Single(g.Children!).AppId);
    }
}
