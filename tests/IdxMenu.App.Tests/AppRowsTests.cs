using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.Services;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Styles;
using IdxMenu.Core.Catalog;
using IdxMenu.Core.Models;
using IdxMenu.Core.Search;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Shell;
using Xunit;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    /// <summary>Changing the category in "Tokamak" keeps the cells, and only the visible ones exist.</summary>
    [Fact]
    public void TokamakKeepsItsCellsWhenTheCategoryChanges() => RunSta(() =>
    {
        EnsureApplication();
        var settings = new AppSettings { Style = MenuStyle.Tokamak, Layout = { AllAppsView = AllAppsView.Grid } };
        new ThemeManager().Apply(settings);
        using var worker = new StaWorker("test");
        var catalog = new AppCatalog(new NoApps(), null, () => settings);
        catalog.Set(Enumerable.Range(0, 200).Select(i => new AppEntry { Id = $"app{i}", Name = $"{(i % 2 == 0 ? "Steam" : "Firefox")} {i:000}", LaunchTarget = "x" }).ToList(), save: false);
        var menu = new StartMenuViewModel(new AppServices
        {
            Calendar = NoCalendar(), Settings = settings, Catalog = catalog, Usage = new UsageStore(null), Icons = new IconCache(), Search = new SearchService([]),
            Recent = new RecentFiles(worker), Theme = new ThemeManager(), SaveSettings = () => { }, OpenSettings = () => { }, ShowError = _ => { },
        });
        menu.Rebuild();
        var view = new TokamakStyleView { DataContext = menu };
        var rows = (AppRows)view.FindName("Apps");
        List<Button> Show(CategoryViewModel category)
        {
            menu.SelectedCategory = category;
            view.Measure(new Size(700, 580));
            view.Arrange(new Rect(0, 0, 700, 580));
            view.UpdateLayout();
            Assert.Equal(Visibility.Visible, rows.Visibility);
            return [.. Descendants<Button>(rows).Where(b => b.DataContext is AppItemViewModel)];
        }

        var all = Show(menu.Categories.First(c => c.IsAllApps));
        Assert.InRange(all.Count, 12, 80);
        Assert.StartsWith("Firefox", ((AppItemViewModel)all[0].DataContext).Name);

        var games = menu.Categories.First(c => c.Items.Cast<object>().Any(a => a is AppItemViewModel { Name: "Steam 000" }) && !c.IsAllApps);
        var changed = Show(games);
        Assert.Same(all[0], changed[0]);
        Assert.Equal(((AppItemViewModel)games.Items[0]).Name, ((AppItemViewModel)changed[0].DataContext).Name);
        Assert.Equal((games.Items.Count + AppRows.Columns - 1) / AppRows.Columns, rows.Items.Count);
    });
}
