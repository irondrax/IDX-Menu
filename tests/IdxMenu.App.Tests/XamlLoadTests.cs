using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IdxMenu.App.Services;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Bar;
using IdxMenu.App.Views.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Visuals;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Search;
using IdxMenu.Core.Models;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Catalog;
using IdxMenu.App.Views.Behaviors;
using IdxMenu.App.Views.Styles;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Tests;

/// <summary>
/// XAML errors (a missing resource, a wrong property) only show up when a view is loaded – at runtime, on
/// Windows. These tests load every page and view once, with the same application resources the app has,
/// so such errors fail the build instead of silently breaking a window.
/// </summary>
public sealed partial class XamlLoadTests
{
    private static readonly Assembly AppAssembly = typeof(IdxMenu.App.App).Assembly;

    public static IEnumerable<object[]> Views() =>
        AppAssembly.GetTypes()
            .Where(t => typeof(UserControl).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(t => t.FullName)
            .Select(t => new object[] { t.FullName! });

    [Theory]
    [MemberData(nameof(Views))]
    public void ViewLoads(string typeName) => RunSta(() =>
    {
        EnsureApplication();
        var type = AppAssembly.GetType(typeName, throwOnError: true)!;
        var view = (FrameworkElement)Activator.CreateInstance(type)!;
        // Also apply templates and styles: measure inside a window-less layout pass.
        view.Measure(new Size(1000, 800));
        view.Arrange(new Rect(0, 0, 1000, 800));
    });

    [Fact]
    public void ColorPickerLoads() => RunSta(() =>
    {
        EnsureApplication();
        var picker = new ColorSwatchPicker { AllowAutomatic = true, SelectedColor = "#3478F6" };
        picker.SelectedColor = "#123456"; // not in the palette: opens the custom part
        picker.Measure(new Size(600, 400));
    });

    /// <summary>The symbols of the system have the menu of Windows, with real captions.</summary>
    [Fact]
    public void SystemSymbolsHaveTheirMenus() => RunSta(() =>
    {
        EnsureApplication();
        foreach (var symbol in Enum.GetValues<SystemSymbol>().Where(s => s != SystemSymbol.None))
        {
            var cell = new Border();
            SystemMenu.SetFor(cell, symbol);
            var items = cell.ContextMenu!.Items.OfType<MenuItem>().ToList();
            Assert.NotEmpty(items);
            Assert.All(items, i => Assert.DoesNotContain("SysMenu_", (string)i.Header));
        }
    });

    /// <summary>Every setting can be found with the search, on the page it is really on.</summary>
    [Fact]
    public void EverySettingIsInTheSearchIndex() => RunSta(() =>
    {
        EnsureApplication();
        (SettingsPage Page, UserControl View)[] pages =
        [
            (SettingsPage.Presets, new PresetsPage()),
            (SettingsPage.StartMenu, new StartMenuPage()), (SettingsPage.Appearance, new LookPage()), (SettingsPage.Search, new SearchPage()),
            (SettingsPage.Taskbar, new TaskbarPage()), (SettingsPage.BarApps, new BarAppsPage()), (SettingsPage.BarTray, new BarTrayPage()),
            (SettingsPage.Calendar, new CalendarPage()), (SettingsPage.General, new GeneralPage()),
        ];
        var shown = pages.SelectMany(p => Cards(p.View).Select(c => (p.Page, Key: c.Key!, c.IsAdvanced))).ToList();
        var indexed = SettingsIndex.All.Where(e => e.Page is not (SettingsPage.Overview or SettingsPage.About) && e.TitleKey != "Set_TaskbarStates")
            .Select(e => (e.Page, Key: e.TitleKey, e.IsAdvanced)).ToList();
        Assert.Equal(shown.Order(), indexed.Order());
        Assert.Equal(shown.Count, shown.DistinctBy(c => c.Key).Count());
        foreach (var (page, _) in pages) Assert.True(Core.Localization.Loc.Exists($"Page_{page}_Desc"));

        static IEnumerable<SettingCard> Cards(DependencyObject root) => LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()
            .SelectMany(c => c is SettingCard card ? [card] : Cards(c));
    });

    /// <summary>The settings window loads the Fluent theme itself (SettingsWindow.UseFluent): the files must exist.</summary>
    [Theory]
    [InlineData("Fluent.Light.xaml")]
    [InlineData("Fluent.Dark.xaml")]
    [InlineData("Fluent.HC.xaml")]
    public void FluentThemeLoads(string file) => RunSta(() =>
    {
        EnsureApplication();
        var theme = SettingsWindow.LoadFluent(file);
        Assert.IsType<Style>(theme[typeof(Window)]);
        Assert.NotNull(theme["TextFillColorPrimaryBrush"]);
    });

    /// <summary>Every Start icon draws something; an own picture is copied, a missing one falls back to the IDX icon.</summary>
    [Fact]
    public void StartIconsAreDrawn() => RunSta(() =>
    {
        EnsureApplication();
        var folder = Directory.CreateTempSubdirectory("idx-start-icon").FullName;
        try
        {
            var source = Path.Combine(folder, "original.png");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(600, 300, 96, 96, PixelFormats.Bgra32, null,
                Enumerable.Repeat((byte)255, 600 * 300 * 4).ToArray(), 600 * 4)));
            using (var file = File.Create(source)) encoder.Save(file);
            var name = StartIconStore.Import(source, folder);
            File.Delete(source);
            Assert.Equal(256, StartIconStore.Load(name, folder)!.PixelWidth);
            File.WriteAllText(source, "not a picture");
            Assert.Null(StartIconStore.Import(source, folder));
            StartIconStore.Remove("original.png", folder); // only its own copies
            StartIconStore.Remove(name, folder);
            Assert.Equal([source], Directory.GetFiles(folder));

            foreach (var kind in Enum.GetValues<BarStartIcon>())
            {
                var view = new StartIconView { Kind = kind, File = "missing.png", Width = 26, Height = 26, Foreground = Brushes.White };
                view.Measure(new Size(26, 26));
                view.Arrange(new Rect(0, 0, 26, 26));
                view.UpdateLayout();
                var bitmap = new RenderTargetBitmap(26, 26, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(view);
                var pixels = new byte[26 * 26 * 4];
                bitmap.CopyPixels(pixels, 26 * 4, 0);
                Assert.True(pixels.Where((_, i) => i % 4 == 3).Count(a => a > 128) > 80, kind.ToString());
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    });

    [Fact]
    public void SquareStartIconFollowsTheAccentColor() => RunSta(() =>
    {
        EnsureApplication();
        var view = new StartIconView { Kind = BarStartIcon.ShimshoSquare, Width = 26, Height = 26 };
        foreach (var color in (Color[])[Colors.Red, Colors.Green])
        {
            view.Resources["Accent"] = new SolidColorBrush(color);
            view.Measure(new Size(26, 26));
            view.Arrange(new Rect(0, 0, 26, 26));
            view.UpdateLayout();
            var bitmap = new RenderTargetBitmap(26, 26, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var pixel = new byte[4];
            bitmap.CopyPixels(new Int32Rect(21, 13, 1, 1), pixel, 4, 0);
            Assert.Equal(color, Color.FromRgb(pixel[2], pixel[1], pixel[0]));
            bitmap.CopyPixels(new Int32Rect(4, 13, 1, 1), pixel, 4, 0);
            Assert.Equal(Colors.White, Color.FromRgb(pixel[2], pixel[1], pixel[0]));
        }
    });

    [Fact]
    public void PreviewsStandLikeTheMonitorsOfTheirWindows() => RunSta(() =>
    {
        var window = new PreviewWindow();
        PreviewItem Item(string title) => new(0, title, null);
        window.SetItems([[[Item("above")]], [[Item("left"), Item("left too")], [Item("right")]]]);
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(2000, 2000));
        content.Arrange(new Rect(content.DesiredSize));
        content.UpdateLayout();
        var places = PreviewWindow.ThumbBoxes(content)
            .ToDictionary(b => ((PreviewItem)b.DataContext).Title, b => b.TransformToAncestor(content).Transform(new Point()));
        Assert.Equal(4, places.Count);
        Assert.True(places["above"].Y < places["left"].Y);
        Assert.Equal(places["left"].Y, places["right"].Y);
        Assert.True(places["left"].X < places["left too"].X && places["left too"].X < places["right"].X);
        window.Close();
    });

    /// <summary>Buttons only for a player; a window that says nothing looks as ever, and the pictures stay in line.</summary>
    [Fact]
    public void PreviewOfAPlayerHasMediaButtons() => RunSta(() =>
    {
        EnsureApplication();
        var window = new PreviewWindow();
        PreviewItem player = new(1, "player", null), plain = new(2, "plain", null);
        var content = (FrameworkElement)window.Content;
        double Height()
        {
            content.UpdateLayout(); // a row that came or went tells its parents only now
            content.Measure(new Size(2000, 2000));
            content.Arrange(new Rect(content.DesiredSize));
            content.UpdateLayout();
            return content.ActualHeight;
        }
        window.SetItems([[[player, plain]]]);
        var before = Height();
        Assert.False(plain.Update(default, null));
        Assert.True(player.Update(default, PlayerState.From(10251)));
        Assert.False(player.Update(new WindowProgress(ProgressKind.Running, 0.41), PlayerState.From(10249)));
        Assert.True(Height() > before + 30);
        var tops = PreviewWindow.ThumbBoxes(content).Select(b => b.TransformToAncestor(content).Transform(new Point()).Y).ToList();
        Assert.Equal(tops[0], tops[1]);

        var buttons = Descendants<Button>(content).Where(b => b is { Tag: MediaCommand, DataContext: PreviewItem { Media: not null } }).ToList();
        Assert.Equal([false, true, true], buttons.Select(b => b.IsEnabled));
        var asked = new List<(long, MediaCommand)>();
        var opened = 0;
        window.MediaRequested += (_, click) => asked.Add(click);
        window.ActivateRequested += (_, _) => opened++;
        foreach (var button in buttons) button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));
        Assert.Equal([(1, MediaCommand.Previous), (1, MediaCommand.PlayPause), (1, MediaCommand.Next)], asked);
        // On a button that is not possible the mouse meets the row around it.
        var row = (FrameworkElement)((FrameworkElement)buttons[0].Parent).Parent;
        var press = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent };
        row.RaiseEvent(press);
        Assert.True(press.Handled);
        Assert.Equal(0, opened);

        Assert.True(player.Update(default, null));
        Assert.Equal(before, Height());
        window.Close();
    });

    /// <summary>
    /// WPF replaces a Fluent theme it recognizes in a window on every WM_SETTINGCHANGE (flicker, "cyclic reference").
    /// The way the settings window loads it must stay unnoticed.
    /// </summary>
    [Fact]
    public void WpfLeavesTheFluentThemeOfTheSettingsWindowAlone() => RunSta(() =>
    {
        EnsureApplication();
        var window = new Window();
        try
        {
            var theme = SettingsWindow.LoadFluent("Fluent.Dark.xaml");
            window.Resources.MergedDictionaries.Add(theme);
            new WindowInteropHelper(window).EnsureHandle(); // only then does WPF look after the theme
            var style = window.FindResource(typeof(TextBox));
            var manager = typeof(Window).Assembly.GetType("System.Windows.ThemeManager", throwOnError: true)!;
            var changed = manager.GetMethod("OnSystemThemeChanged", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.NotNull(changed);
            changed.Invoke(null, null);
            Assert.Same(theme, Assert.Single(window.Resources.MergedDictionaries));
            Assert.Same(style, window.FindResource(typeof(TextBox)));
        }
        finally
        {
            window.Close();
        }
    });

    /// <summary>
    /// The bar paints the chosen color itself, at the chosen strength. (What Windows shows behind it – blur or
    /// desktop – cannot be checked here.)
    /// </summary>
    [Theory]
    [InlineData(BarFill.Solid, 255)]
    [InlineData(BarFill.Glass, 128)]
    [InlineData(BarFill.Transparent, 128)]
    public void BarPaintsTheChosenColor(BarFill fill, byte alpha) => RunSta(() =>
    {
        EnsureApplication();
        var window = new IslandWindow(new Grid(), new object());
        try
        {
            foreach (var color in new[] { "#C04020", "#2040C0" }) // the second one: a change must show as well
            {
                var settings = new BarSettings { Fill = fill, Color = color, Opacity = 0.5 };
                window.ApplyMaterial(BarAppearance.LookFor(settings, maximized: false), BarAppearance.IsDarkSurface(settings));
                var root = (Border)window.FindName("Root");
                root.Measure(new Size(48, 200));
                root.Arrange(new Rect(0, 0, 48, 200));
                var bitmap = new RenderTargetBitmap(48, 200, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(root);
                var pixel = new byte[4];
                bitmap.CopyPixels(new Int32Rect(24, 100, 1, 1), pixel, 4, 0);
                var expected = (Color)ColorConverter.ConvertFromString(color);
                Assert.Equal(alpha, pixel[3]);
                Assert.InRange(pixel[2], expected.R * alpha / 255 - 1, expected.R * alpha / 255 + 1);
                Assert.InRange(pixel[0], expected.B * alpha / 255 - 1, expected.B * alpha / 255 + 1);
            }
        }
        finally
        {
            window.Close();
        }
    });

    public static IEnumerable<object[]> Styles() => Enum.GetValues<MenuStyle>().Select(s => new object[] { s });

    /// <summary>The settings under "Behavior" must work in every menu style, not only in the one they were made for.</summary>
    [Theory]
    [MemberData(nameof(Styles))]
    public void BehaviorSettingsWorkInEveryStyle(MenuStyle style) => RunSta(() =>
    {
        EnsureApplication();
        var settings = new AppSettings { Style = style };
        using var worker = new StaWorker("test");
        var catalog = new AppCatalog(new NoApps(), null, () => settings);
        catalog.Set(Enumerable.Range(0, 12).Select(i => new AppEntry { Id = $"app{i}", Name = i == 1 ? "A2-App" : $"{(char)('A' + i)}-App", LaunchTarget = "x", Folder = "Ordner" + i % 2 }).ToList(), save: false);
        var usage = new UsageStore(null);
        usage.RecordLaunch("app3");
        var menu = new StartMenuViewModel(new AppServices
        {
            Calendar = NoCalendar(),
            Settings = settings, Catalog = catalog, Usage = usage, Icons = new IconCache(), Search = new SearchService([]),
            Recent = new RecentFiles(worker), Theme = new ThemeManager(), SaveSettings = () => { }, OpenSettings = () => { }, ShowError = _ => { },
        });

        UserControl? shown = null;
        string Shown(Action? navigate = null)
        {
            menu.Rebuild();
            navigate?.Invoke();
            UserControl view = style switch
            {
                MenuStyle.Windows11Current => new Windows11StyleView(),
                MenuStyle.Windows7 => new Windows7StyleView(),
                MenuStyle.Kickoff => new KickoffStyleView(),
                MenuStyle.Tokamak => new TokamakStyleView(),
                MenuStyle.Tiles => new TilesStyleView(),
                _ => new ModernStyleView(),
            };
            shown = view;
            view.DataContext = menu;
            view.Measure(new Size(800, 1600));
            view.Arrange(new Rect(0, 0, 800, 1600));
            view.UpdateLayout();
            return string.Join("|", Texts(view));
        }
        void Places() => menu.KickoffTab = KickoffTab.Places;
        void AllApps()
        {
            menu.KickoffTab = KickoffTab.Applications;
            menu.ShowAllApps = menu.ShowAllPrograms = true;
            menu.SelectedCategory = menu.Categories.First(c => c.IsAllApps);
        }

        var mostUsed = Loc.Get("Menu_FrequentlyUsed");
        if (style is MenuStyle.Kickoff or MenuStyle.Tokamak) Assert.Contains(mostUsed, Shown(Places));
        else Assert.Contains("D-App", Shown());
        settings.General.ShowMostUsed = false;
        if (style is MenuStyle.Kickoff or MenuStyle.Tokamak) Assert.DoesNotContain(mostUsed, Shown(Places));
        else Assert.False(menu.ShowMostUsed);
        var without = Shown(() => menu.KickoffTab = KickoffTab.Applications);
        if (style is MenuStyle.Modern or MenuStyle.Windows7 or MenuStyle.Tiles) Assert.DoesNotContain("D-App", without);

        var recommended = Loc.Get("Menu_Recommended");
        Assert.Contains(recommended, without);
        settings.General.ShowRecentFiles = false;
        Assert.DoesNotContain(recommended, Shown());

        // Grid and list both have a header for each letter, only the grid has the apps of a letter side by side.
        double Top(string text) => VisibleTexts(shown!).First(t => t.Text == text).TranslatePoint(default, shown!).Y;
        var views = new HashSet<string>();
        foreach (var mode in Enum.GetValues<AllAppsView>())
        {
            settings.Layout.AllAppsView = mode;
            var text = Shown(AllApps);
            if (mode is AllAppsView.Grid or AllAppsView.List)
            {
                Assert.Superset(new HashSet<string> { "A", "C", "L" }, text.Split('|').ToHashSet());
                Assert.Equal(mode == AllAppsView.Grid, Math.Abs(Top("A-App") - Top("A2-App")) < 1);
            }
            else Assert.True(views.Add(text), $"{mode} looks like another view");
            Assert.Equal(mode is AllAppsView.Grid or AllAppsView.List, text.Contains("L-App"));
            Assert.Equal(mode == AllAppsView.Folders, text.Contains("Ordner1"));
        }

        // The letter beside the scroll bar goes from the first to the last one; categories have no letters.
        foreach (var mode in Enum.GetValues<AllAppsView>())
        {
            settings.Layout.AllAppsView = mode;
            Shown(AllApps);
            shown!.Measure(new Size(800, 420));
            shown.Arrange(new Rect(0, 0, 800, 420));
            shown.UpdateLayout();
            // "Tokamak" has rows of its own for grid and list.
            var rows = mode is AllAppsView.Grid or AllAppsView.List ? Descendants<AppRows>(shown).SingleOrDefault() : null;
            var list = rows is null ? Descendants<AllAppsList>(shown).Single() : null;
            DependencyObject? up = list;
            while (up is not null and not ScrollViewer) up = VisualTreeHelper.GetParent(up);
            var viewer = (ScrollViewer?)up ?? Descendants<ScrollViewer>(rows!).First();
            string? At(double part)
            {
                viewer.ScrollToVerticalOffset(viewer.ScrollableHeight * part);
                shown.UpdateLayout();
                return rows is null ? ScrollLetter.LetterAt((DependencyObject)list!.Content, viewer) : rows.LetterAt(viewer);
            }
            if (mode == AllAppsView.Category) Assert.Null(At(1));
            else if (viewer.ScrollableHeight > 0) Assert.Equal(mode == AllAppsView.Folders ? "O" : "L", At(1));
            if (mode is AllAppsView.Grid or AllAppsView.List)
            {
                Assert.True(viewer.ScrollableHeight > 0);
                // "Windows 11 (current)" has the pins above the list.
                if (style != MenuStyle.Windows11Current) Assert.Equal("A", At(0));
                var letters = Enumerable.Range(0, 21).Select(i => At(i / 20.0) ?? "").ToList();
                Assert.Equal(letters.Order(StringComparer.Ordinal), letters);
            }
        }

        // Kickoff: clicking the current category, tab or place again keeps it highlighted.
        if (style is MenuStyle.Kickoff or MenuStyle.Tokamak)
        {
            foreach (var navigate in new Action[] { AllApps, Places })
            {
                Shown(navigate);
                var before = Descendants<SelectButton>(shown!).Where(b => b.IsChecked == true).ToList();
                Assert.True(before.Count >= 2);
                foreach (var button in before)
                {
                    typeof(System.Windows.Controls.Primitives.ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, null);
                    Assert.True(button.IsChecked);
                }
            }
            Shown(AllApps);
        }

        // The x empties the search box and is only there while it has text.
        var box = ((IMenuView)shown!).SearchBox!;
        var clear = Descendants<Button>(box).Single();
        Assert.Equal(Visibility.Collapsed, clear.Visibility);
        box.Text = "abc";
        Assert.Equal(Visibility.Visible, clear.Visibility);

        // Nothing found: the list says so. The button beside the results leads to the list of all apps.
        shown!.UpdateLayout();
        Assert.Empty(menu.SearchResults);
        Assert.Contains(Loc.Get("Search_NoResults"), Texts(shown));

        // A right click on an app that was found shows the menu of the app; other hits have none.
        var hit = new SearchResult { Title = "D-App", Kind = SearchResultKind.App, AppId = "app3" };
        menu.SearchResults.Add(new SearchResultViewModel(menu, hit, menu.FindApp("app3")));
        menu.SearchResults.Add(new SearchResultViewModel(menu, hit with { Title = "1+1", Kind = SearchResultKind.Calculation }, null));
        shown.UpdateLayout();
        var hits = Descendants<Button>(shown).Where(b => b.DataContext is SearchResultViewModel).ToList();
        Assert.Equal(["D-App", "1+1"], hits.Select(b => ((SearchResultViewModel)b.DataContext).Title));
        var around = hits.Select(b => (Border)VisualTreeHelper.GetParent(b)).ToList();
        Assert.Same(menu.FindApp("app3"), around[0].DataContext);
        Assert.NotNull(around[0].ContextMenu);
        Assert.Equal([true, false], around.Select(ContextMenuService.GetIsEnabled));
        menu.SearchResults.Clear();

        menu.ShowAllApps = false;
        menu.ToggleAllAppsCommand.Execute(null);
        Assert.True(menu.ShowAllApps);
        Assert.False(menu.IsSearching);
        shown.UpdateLayout();
        Assert.DoesNotContain(Loc.Get("Search_NoResults"), Texts(shown));

        // The arrow keys start at an app, a folder or a category in every style.
        Assert.NotNull(ArrowKeys.FirstItem(shown));
        box.Text = "abc";
        clear.Command.Execute(clear.CommandParameter);
        Assert.Equal("", box.Text);
        Assert.Equal("", menu.SearchText);
        Assert.Equal(Visibility.Collapsed, clear.Visibility);

        settings.QuickLinks = [new() { Kind = QuickLinkKind.Music, Visible = false }, new() { Kind = QuickLinkKind.Videos }];
        menu.Rebuild();
        Assert.Equal(QuickLinkKind.Videos, Assert.Single(menu.QuickLinks).Kind);
    });

    [Fact]
    public void AppsDroppedOnEachOtherFormFolder() => RunSta(() =>
    {
        EnsureApplication();
        var settings = new AppSettings { Pins = [.. Enumerable.Range(0, 4).Select(i => PinEntry.ForApp($"app{i}"))] };
        using var worker = new StaWorker("test");
        var catalog = new AppCatalog(new NoApps(), null, () => settings);
        catalog.Set(Enumerable.Range(0, 6).Select(i => new AppEntry { Id = $"app{i}", Name = $"App {i}", LaunchTarget = "x" }).ToList(), save: false);
        var usage = new UsageStore(null);
        var menu = new StartMenuViewModel(new AppServices
        {
            Calendar = NoCalendar(),
            Settings = settings, Catalog = catalog, Usage = usage, Icons = new IconCache(), Search = new SearchService([]),
            Recent = new RecentFiles(worker), Theme = new ThemeManager(), SaveSettings = () => { }, OpenSettings = () => { }, ShowError = _ => { },
        });
        menu.Rebuild();
        string Pins() => string.Join(" ", settings.Pins.Select(p => p.IsFolder ? $"[{string.Join(" ", p.Children!.Select(c => c.Target))}]" : p.Target));
        PinItemViewModel Pin(int i) => menu.Pins[i];
        AppItemViewModel App(int i) => menu.AllApps.First(a => a.App.Id == $"app{i}");

        // Pinned apps are not listed a second time under "Most used"; unpinned ones come back at once.
        foreach (var id in new[] { "app0", "app0", "app0", "app5" }) usage.RecordLaunch(id);
        menu.Rebuild();
        string MostUsed() => string.Join(" ", menu.MostUsed.Select(a => a.App.Id));
        Assert.Equal("app5", MostUsed());
        menu.Unpin("app0");
        Assert.Equal("app0 app5", MostUsed());
        menu.Pin("app5");
        Assert.Equal("app0", MostUsed());
        menu.Unpin("app5");
        settings.Pins.Insert(0, PinEntry.ForApp("app0"));
        menu.Rebuild();
        Assert.Equal("app5", MostUsed());

        // The middle of another app makes a folder at its place, the edge only changes the order.
        Assert.True(menu.CanMerge(Pin(0), Pin(2)));
        Assert.False(menu.CanMerge(Pin(0), Pin(0)));
        menu.Drop(Pin(0), Pin(2), intoTarget: true, null);
        Assert.Equal("app1 [app2 app0] app3", Pins());
        menu.Drop(Pin(2), Pin(0), intoTarget: false, null);
        Assert.Equal("app3 app1 [app2 app0]", Pins());

        // Into the folder: a pinned app and one out of the list of all apps. A folder does not go into another item.
        Assert.False(menu.CanMerge(Pin(2), Pin(0)));
        menu.Drop(Pin(1), Pin(2), intoTarget: true, null);
        menu.Drop(App(4), Pin(1), intoTarget: true, null);
        Assert.Equal("app3 [app2 app0 app1 app4]", Pins());

        // An app dropped onto its own pin stays as it is.
        Assert.False(menu.CanMerge(App(3), Pin(0)));
        menu.Drop(App(3), Pin(0), intoTarget: true, null);
        Assert.Equal("app3 [app2 app0 app1 app4]", Pins());

        // Dragged out of the open folder; the last app left takes the place of the folder.
        // An opened folder does not cover the list one goes to.
        menu.OpenFolder = Pin(1);
        menu.ShowAllPrograms = true;
        Assert.Null(menu.OpenFolder);
        menu.OpenFolder = Pin(1);
        menu.SelectedCategory = menu.Categories.First(c => c != menu.SelectedCategory);
        Assert.Null(menu.OpenFolder);
        menu.ShowAllPrograms = false;

        menu.OpenFolder = Pin(1);
        menu.Drop(Pin(1).Children![0], null, intoTarget: false, "outside");
        Assert.Equal("app3 [app0 app1 app4] app2", Pins());
        Assert.True(menu.IsFolderOpen);
        menu.Drop(Pin(1).Children![0], null, intoTarget: false, "folder");
        Assert.Equal("app3 [app1 app4 app0] app2", Pins());
        menu.RemovePin(Pin(1).Children![0]);
        menu.Drop(Pin(1).Children![0], null, intoTarget: false, "outside");
        Assert.Equal("app3 app0 app4 app2", Pins());
        Assert.False(menu.IsFolderOpen);

        // Out of the list of all apps into the folder of two it is in already: the folder and both apps stay.
        menu.Drop(Pin(0), Pin(1), intoTarget: true, null);
        menu.Drop(App(3), Pin(0), intoTarget: true, null);
        Assert.Equal("[app0 app3] app4 app2", Pins());
        menu.Drop(App(3), Pin(1), intoTarget: false, null);
        Assert.Equal("app0 app3 app4 app2", Pins());
    });

    /// <summary>The letters are kept for reuse; the weights of a variable font must not be mixed up.</summary>
    [Fact]
    public void SmoothTextKeepsWeightsApart() => RunSta(() =>
    {
        Rect Drawn(FontWeight weight)
        {
            var text = new SmoothText { Text = "o", FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 60, FontWeight = weight };
            text.Measure(new Size(200, 200));
            text.Arrange(new Rect(0, 0, 200, 200));
            text.UpdateLayout();
            return VisualTreeHelper.GetDrawing(text).Bounds;
        }
        var normal = Drawn(FontWeights.Normal);
        Assert.NotEqual(normal.Width, Drawn(FontWeights.Bold).Width, 0.5);
        Assert.Equal(normal, Drawn(FontWeights.Normal));
    });

    /// <summary>The computed size of the tiles style must fit what it really shows: no scrolling, no large gap.</summary>
    [Theory]
    [InlineData(16, 1.0, 32)]
    [InlineData(21, 1.0, 32)]
    [InlineData(30, 1.3, 48)]
    public void TilesMenuIsAsLargeAsItsPins(int pins, double fontScale, int iconSize) => RunSta(() =>
    {
        EnsureApplication();
        var settings = new AppSettings { Style = MenuStyle.Tiles };
        settings.Appearance.FontScale = fontScale;
        settings.Appearance.GridIconSize = iconSize;
        settings.General.ShowRecentFiles = false;
        using var worker = new StaWorker("test");
        var catalog = new AppCatalog(new NoApps(), null, () => settings);
        catalog.Set(Enumerable.Range(0, pins).Select(i => new AppEntry { Id = $"app{i}", Name = $"App {i}", LaunchTarget = "x" }).ToList(), save: false);
        settings.Pins.AddRange(Enumerable.Range(0, pins).Select(i => PinEntry.ForApp($"app{i}")));
        var usage = new UsageStore(null);
        usage.RecordLaunch("app3");
        var menu = new StartMenuViewModel(new AppServices
        {
            Calendar = NoCalendar(),
            Settings = settings, Catalog = catalog, Usage = usage, Icons = new IconCache(), Search = new SearchService([]),
            Recent = new RecentFiles(worker), Theme = new ThemeManager(), SaveSettings = () => { }, OpenSettings = () => { }, ShowError = _ => { },
        });
        Application.Current.Resources["Icon.Grid"] = (double)iconSize;
        Application.Current.Resources["Font.Small"] = 12 * fontScale;
        Application.Current.Resources["Font.Base"] = 14 * fontScale;
        try
        {
            menu.Rebuild();
            var view = new TilesStyleView { DataContext = menu };
            var size = view.PreferredSize(settings);
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
            var page = (ScrollViewer)view.FindName("Page");
            Assert.Equal(pins, menu.Pins.Count);
            Assert.InRange(page.ViewportHeight - ((FrameworkElement)page.Content).DesiredSize.Height, 0, 16);
        }
        finally
        {
            Application.Current.Resources.Remove("Icon.Grid");
            Application.Current.Resources.Remove("Font.Small");
            Application.Current.Resources.Remove("Font.Base");
        }
    });

    /// <summary>Menu and windows of the bar grow out of their own symbol, on every edge and also when it is beyond their end.</summary>
    [Theory]
    [InlineData(Core.Taskbar.Bar.BarEdge.Right, 100, 146, 400, 23)]
    [InlineData(Core.Taskbar.Bar.BarEdge.Left, 100, 146, 400, 23)]
    [InlineData(Core.Taskbar.Bar.BarEdge.Bottom, 300, 400, 400, 150)]
    [InlineData(Core.Taskbar.Bar.BarEdge.Top, 300, 400, 400, 150)]
    public void WindowsGrowOutOfTheirSymbol(Core.Taskbar.Bar.BarEdge edge, int from, int to, double width, double center)
    {
        var window = new Platform.Interop.ScreenRect { Left = 200, Top = 100, Right = 800, Bottom = 1000 };
        var symbol = new Platform.Interop.ScreenRect { Left = from, Top = from, Right = to, Bottom = to };
        var growth = new Bar.MenuAnchor(edge, default, default, false, false) { Symbol = symbol }.GrowthOf(window, 1.5);
        Assert.Equal((edge, width, 600), (growth.Edge, growth.Width, growth.Height));
        Assert.Equal(center / 1.5, growth.Center, 3);
        Assert.Equal((to - from) / 1.5, growth.Length, 3);

        var middle = new Bar.MenuAnchor(edge, default, default, false, false).GrowthOf(window, 1);
        Assert.Equal(edge is Core.Taskbar.Bar.BarEdge.Left or Core.Taskbar.Bar.BarEdge.Right ? 450 : 300, middle.Center);
    }

    /// <summary>An opened folder starts on its tile, wherever that is.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(500, 40)]
    [InlineData(300, 600)]
    public void FolderGrowsOutOfItsTile(double x, double y)
    {
        var card = new Rect(100, 200, 400, 240);
        var tile = new Rect(x, y, 100, 90);
        var (scale, origin) = ZoomOverlay.OnTile(card, tile);
        var fixedX = card.X + origin.X * card.Width;
        var fixedY = card.Y + origin.Y * card.Height;
        Assert.Equal(0.25, scale, 3);
        Assert.Equal(x + 50, fixedX + (300 - fixedX) * scale, 3);
        Assert.Equal(y + 45, fixedY + (320 - fixedY) * scale, 3);
        Assert.Equal(new Point(0.5, 0.5), ZoomOverlay.OnTile(card, null).Origin);
    }

    /// <summary>A closed folder keeps its content until it is back in its tile, and is gone then.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FolderShrinksBackBeforeItIsGone(bool animations) => RunSta(() =>
    {
        EnsureApplication();
        var settings = new AppSettings { Pins = [PinEntry.ForApp("app0"), PinEntry.ForApp("app1"), PinEntry.ForApp("app2")] };
        settings.Appearance.Animations = animations;
        using var worker = new StaWorker("test");
        var catalog = new AppCatalog(new NoApps(), null, () => settings);
        catalog.Set(Enumerable.Range(0, 3).Select(i => new AppEntry { Id = $"app{i}", Name = $"App {i}", LaunchTarget = "x" }).ToList(), save: false);
        var menu = new StartMenuViewModel(new AppServices
        {
            Calendar = NoCalendar(),
            Settings = settings, Catalog = catalog, Usage = new UsageStore(null), Icons = new IconCache(), Search = new SearchService([]),
            Recent = new RecentFiles(worker), Theme = new ThemeManager(), SaveSettings = () => { }, OpenSettings = () => { }, ShowError = _ => { },
        });
        menu.Rebuild();
        menu.Drop(menu.Pins[0], menu.Pins[1], intoTarget: true, null);
        menu.OpenFolder = null;

        var overlay = new FolderOverlay { DataContext = menu };
        using var source = new HwndSource(new HwndSourceParameters("test", 600, 600) { WindowStyle = unchecked((int)0x90000000), PositionX = -30000, PositionY = -30000 }) { RootVisual = overlay };
        var cover = (Grid)overlay.FindName("Cover");
        void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        Pump(50);
        Assert.Equal(Visibility.Collapsed, cover.Visibility);
        var folder = menu.Pins.First(p => p.IsFolder);
        menu.OpenFolder = folder;
        Pump(500);
        Assert.Equal(Visibility.Visible, cover.Visibility);
        Assert.Same(folder, overlay.Item);

        menu.OpenFolder = null;
        Assert.Equal(animations && SystemParameters.ClientAreaAnimation, overlay.IsClosing);
        if (overlay.IsClosing)
        {
            Assert.Same(folder, overlay.Item);
            // Opened again on the way back.
            menu.OpenFolder = folder;
            Assert.False(overlay.IsClosing);
            Pump(500);
            Assert.Equal(Visibility.Visible, cover.Visibility);
            menu.OpenFolder = null;
            Pump(800);
        }
        Assert.Equal(Visibility.Collapsed, cover.Visibility);
        Assert.Null(overlay.Item);
    });

    /// <summary>Every new view leaves several MB behind: only settings the menu shows may lead to one.</summary>
    [Fact]
    public void OnlyMenuSettingsBuildANewView()
    {
        var settings = new AppSettings();
        var before = StartMenuWindow.ViewKey(settings);

        settings.General.CheckForUpdates = !settings.General.CheckForUpdates;
        settings.Taskbar.Bar.Size += 4;
        settings.Pins.Add(PinEntry.ForApp("app"));
        settings.Layout.AllAppsView = settings.Layout.AllAppsView == AllAppsView.Grid ? AllAppsView.List : AllAppsView.Grid;
        Assert.Equal(before, StartMenuWindow.ViewKey(settings));

        Action<AppSettings>[] changes =
        [
            s => s.Style = s.Style == MenuStyle.Kickoff ? MenuStyle.Tiles : MenuStyle.Kickoff,
            s => s.Language = "en",
            s => s.Layout.PinnedColumns++,
            s => s.Appearance.GridIconSize += 8,
            s => s.General.ShowRecentFiles = !s.General.ShowRecentFiles,
            s => s.General.ShowMostUsed = !s.General.ShowMostUsed,
        ];
        foreach (var change in changes)
        {
            var key = StartMenuWindow.ViewKey(settings);
            change(settings);
            Assert.NotEqual(key, StartMenuWindow.ViewKey(settings));
        }
    }

    /// <summary>Plain text of context menus and tooltips is drawn smooth, too.</summary>
    [Fact]
    public void MenusAndToolTipsUseSmoothText() => RunSta(() =>
    {
        EnsureApplication();
        foreach (var control in new Control[] { new MenuItem { Header = "Name_mit_Strich", Icon = "\uE713" }, new ToolTip { Content = "Name_mit_Strich" } })
        {
            control.Style = (Style)Application.Current.FindResource(control.GetType());
            control.Measure(new Size(400, 100));
            control.Arrange(new Rect(0, 0, 400, 100));
            control.UpdateLayout();
            Assert.Contains("Name_mit_Strich", VisibleTexts(control).Select(t => t.Text));
        }
    });

    /// <summary>BarShell reaches into ManagedShell to read hidden icons correctly; an update must not break that unnoticed.</summary>
    [Fact]
    public void ManagedShellStillHasTheTrayCallback()
    {
        var field = Type.GetType("ManagedShell.WindowsTray.TrayService, ManagedShell.WindowsTray", throwOnError: true)!
            .GetField("trayDelegate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.Equal("SystrayDelegate", field?.FieldType.Name);
    }

    [Theory]
    [InlineData("WLAN", 200)]
    [InlineData("Epic Games Launcher", 70)]
    public void SmoothTextNeedsTheRoomOfTextBlock(string text, double width) => RunSta(() =>
    {
        var font = new FontFamily("Segoe UI");
        var usual = new TextBlock { Text = text, FontFamily = font, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        var smooth = new SmoothText { Text = text, FontFamily = font, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        usual.Measure(new Size(width, 500));
        smooth.Measure(new Size(width, 500));
        Assert.Equal(usual.DesiredSize.Height, smooth.DesiredSize.Height, 1.0);
        Assert.Equal(usual.DesiredSize.Width, smooth.DesiredSize.Width, 2.0);
    });

    [Theory]
    [InlineData(96, 90, 48, 45, true)]
    [InlineData(96, 90, 10, 45, false)]
    [InlineData(300, 36, 20, 18, true)]
    [InlineData(300, 36, 150, 4, false)]
    public void MiddleOfItemTakesDraggedOneIn(double width, double height, double x, double y, bool into) => RunSta(() =>
    {
        var item = new Border { Width = width, Height = height };
        item.Measure(new Size(width, height));
        item.Arrange(new Rect(0, 0, width, height));
        Assert.Equal(into, IdxMenu.App.Views.Behaviors.DragReorder.IsInto(item, new Point(x, y)));
    });

    [Fact]
    public void PinsArePutBesideEachOther() => RunSta(() =>
    {
        EnsureApplication();
        var settings = new AppSettings { Pins = [.. Enumerable.Range(0, 4).Select(i => PinEntry.ForApp($"app{i}"))] };
        using var worker = new StaWorker("test");
        var catalog = new AppCatalog(new NoApps(), null, () => settings);
        catalog.Set(Enumerable.Range(0, 12).Select(i => new AppEntry { Id = $"app{i}", Name = i == 1 ? "A2-App" : $"{(char)('A' + i)}-App", LaunchTarget = "x", Folder = "Ordner" + i % 2 }).ToList(), save: false);
        var usage = new UsageStore(null);
        usage.RecordLaunch("app3");
        var menu = new StartMenuViewModel(new AppServices
        {
            Calendar = NoCalendar(),
            Settings = settings, Catalog = catalog, Usage = usage, Icons = new IconCache(), Search = new SearchService([]),
            Recent = new RecentFiles(worker), Theme = new ThemeManager(), SaveSettings = () => { }, OpenSettings = () => { }, ShowError = _ => { },
        });

        menu.Rebuild();
        string Pins() => string.Join(" ", settings.Pins.Select(p => p.IsFolder ? $"[{string.Join(" ", p.Children!.Select(c => c.Target))}]" : p.Target));
        menu.Place(menu.Pins[0], menu.Pins[2], after: true);
        Assert.Equal("app1 app2 app0 app3", Pins());
        menu.Place(menu.Pins[3], menu.Pins[0], after: false);
        Assert.Equal("app3 app1 app2 app0", Pins());
        menu.Drop(menu.Pins[0], menu.Pins[1], intoTarget: true, null);
        Assert.Equal("[app1 app3] app2 app0", Pins());
        menu.Place(menu.Pins[0].Children![0], menu.Pins[0].Children![1], after: true); // inside a folder
        Assert.Equal("[app3 app1] app2 app0", Pins());
        menu.Place(menu.Pins[0], menu.Pins[2], after: true); // a whole folder
        Assert.Equal("app2 app0 [app3 app1]", Pins());
        menu.OpenFolder = menu.Pins[2];
        menu.SearchText = "a"; // the hits take the place of an open folder
        Assert.Null(menu.OpenFolder);
        menu.CreateFolderWith(menu.Pins[2].Children![0]); // the old folder has only one app left
        Assert.Equal("app2 app0 app1 [app3]", Pins());
    });

    [Fact]
    public void ShortcutsArePutOnTheDesktop() => RunSta(() =>
    {
        var folder = Directory.CreateTempSubdirectory("idx-desktop").FullName;
        try
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Assert.True(Platform.Shell.DesktopShortcut.Create(Path.Combine(windows, "explorer.exe"), "A: B?", null, folder));
            Assert.True(Platform.Shell.DesktopShortcut.Create("shell:Downloads", "A B", null, folder));
            Assert.True(Platform.Shell.DesktopShortcut.Create("ms-settings:display", "Page", null, folder));
            Assert.True(Platform.Shell.DesktopShortcut.Create("unused", "Copy", Path.Combine(folder, "A B.lnk"), folder));
            Assert.False(Platform.Shell.DesktopShortcut.Create(Path.Combine(folder, "missing.exe"), "None", null, folder));
            Assert.Equal(["A B (2).lnk", "A B.lnk", "Copy.lnk", "Page.url"], Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal));
        }
        finally { Directory.Delete(folder, true); }
    });

    private sealed class NoApps : IAppIndexer
    {
        public IReadOnlyList<AppEntry> Index(CancellationToken cancellationToken) => [];
    }

    /// <summary>The texts that are not hidden.</summary>
    private static IEnumerable<string> Texts(DependencyObject parent) => VisibleTexts(parent).Select(t => t.Text ?? string.Empty);

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T hit) yield return hit;
            foreach (var below in Descendants<T>(child)) yield return below;
        }
    }

    private static IEnumerable<SmoothText> VisibleTexts(DependencyObject parent)
    {
        if (parent is UIElement { Visibility: not Visibility.Visible }) yield break;
        if (parent is SmoothText text) yield return text;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (var found in VisibleTexts(VisualTreeHelper.GetChild(parent, i))) yield return found;
    }

    /// <summary>The app resources as App.xaml has them, plus the settings styles (as the settings window adds them).</summary>
    private static void EnsureApplication()
    {
        if (Application.Current is not null) return;
        Application.ResourceAssembly ??= AppAssembly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(Load("Themes/Templates.xaml"));
        app.Resources.MergedDictionaries.Add(Load("Views/Settings/SettingsStyles.xaml"));
    }

    private static ResourceDictionary Load(string path) =>
        new() { Source = new Uri($"pack://application:,,,/IDX-Menu;component/{path}", UriKind.Absolute) };

    /// <summary>
    /// WPF objects belong to the thread that made them, and all tests share one Application – so every test
    /// runs on the same STA thread, one after another (the dispatcher queues them).
    /// </summary>
    private static readonly Lazy<Dispatcher> UiThread = new(() =>
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "WPF test thread" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    });

    internal static void RunSta(Action action)
    {
        var call = UiThread.Value.InvokeAsync(action);
        if (!call.Task.Wait(TimeSpan.FromMinutes(1)))
            throw new TimeoutException("The view did not load within a minute.");
        call.Task.GetAwaiter().GetResult();
    }
}
