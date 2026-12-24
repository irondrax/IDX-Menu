using IdxMenu.Core.Catalog;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Tests;

public class AppCatalogTests
{
    private sealed class FakeIndexer(IReadOnlyList<AppEntry> apps) : IAppIndexer
    {
        public IReadOnlyList<AppEntry> Index(CancellationToken cancellationToken) => apps;
    }

    private static AppEntry App(string name, string folder = "", string? target = null) =>
        new() { Id = name.ToLowerInvariant(), Name = name, LaunchTarget = name, Folder = folder, TargetPath = target };

    [Fact]
    public async Task FiltersNoiseAndHiddenAndSorts()
    {
        var settings = new AppSettings();
        settings.HiddenApps.Add("zeta");
        var catalog = new AppCatalog(new FakeIndexer(
        [
            App("Zeta"), App("beta"), App("Alpha"), App("Uninstall Foo"), App("Foo Help"),
            App("Readme", target: @"C:\x\readme.txt"), App("Helper Tool"),
        ]), null, () => settings);

        var changed = 0;
        catalog.Changed += (_, _) => changed++;
        await catalog.RefreshAsync();

        Assert.Equal(["Alpha", "beta", "Helper Tool"], catalog.Apps.Select(a => a.Name));
        Assert.Equal(1, changed);
        Assert.NotNull(catalog.Find("ZETA")); // hidden apps are still resolvable (pins)
    }

    [Fact]
    public void UnchangedAppsKeepTheirObjects()
    {
        var settings = new AppSettings();
        var catalog = new AppCatalog(new FakeIndexer([]), null, () => settings);
        var changed = 0;
        catalog.Changed += (_, _) => changed++;
        catalog.Set([App("Alpha"), App("Beta"), App("Gamma")], save: false);
        var (list, alpha) = (catalog.Apps, catalog.Find("alpha"));

        catalog.Set([App("Gamma"), App("Beta"), App("Alpha")], save: false);
        catalog.Reapply();
        Assert.Same(list, catalog.Apps);
        Assert.Equal(1, changed);

        // An update moved the program: name and folder are the same.
        catalog.Set([App("Alpha"), App("Beta", target: @"C:\new\beta.exe"), App("Gamma")], save: false);
        Assert.Equal(2, changed);
        Assert.Equal(@"C:\new\beta.exe", catalog.Find("beta")!.TargetPath);
        Assert.Same(alpha, catalog.Find("alpha"));
    }

    [Fact]
    public void HidingOneAndShowingAnother_IsAChange()
    {
        var settings = new AppSettings();
        settings.HiddenApps.Add("alpha");
        var catalog = new AppCatalog(new FakeIndexer([]), null, () => settings);
        catalog.Set([App("Alpha"), App("Beta")], save: false);
        var changed = 0;
        catalog.Changed += (_, _) => changed++;
        settings.HiddenApps.Clear();
        settings.HiddenApps.Add("beta");
        catalog.Reapply();
        Assert.Equal("Alpha", Assert.Single(catalog.Apps).Name);
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task BuildsFolderTree()
    {
        var settings = new AppSettings();
        var catalog = new AppCatalog(new FakeIndexer(
        [
            App("Word", "Microsoft Office"), App("Excel", "Microsoft Office"),
            App("Notepad", @"Accessories"), App("Paint", @"Accessories\Graphics"), App("Steam"),
        ]), null, () => settings);
        await catalog.RefreshAsync();

        var tree = catalog.BuildFolderTree();
        Assert.Equal(["Steam"], tree.Apps.Select(a => a.Name));
        Assert.Equal(["Accessories", "Microsoft Office"], tree.Folders.Select(f => f.Name));
        Assert.Equal("Paint", tree.Folders[0].Folders[0].Apps[0].Name);
    }

    [Fact]
    public async Task GroupsByCategory()
    {
        var settings = new AppSettings();
        var catalog = new AppCatalog(new FakeIndexer([App("Steam"), App("Mozilla Firefox"), App("Qwerty")]), null, () => settings);
        await catalog.RefreshAsync();
        var groups = catalog.ByCategory();
        Assert.Equal("Steam", groups[AppCategory.Games][0].Name);
        Assert.Equal("Mozilla Firefox", groups[AppCategory.Internet][0].Name);
        Assert.Equal("Qwerty", groups[AppCategory.Other][0].Name);
    }

    [Theory]
    [InlineData("Ölmühle", "O")]
    [InlineData("7-Zip", "#")]
    [InlineData("zoom", "Z")]
    public void GroupsByFirstLetter(string name, string letter)
    {
        Assert.Equal(letter, App(name).GroupLetter);
    }
}
