using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Services;
using IdxMenu.Core.Categories;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Search;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Session;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.ViewModels;

public enum KickoffTab { Applications, Places }
public enum PlacesSection { Computer, History, Frequent }

/// <summary>
/// The single view model behind every menu style. Styles only differ in XAML; they all bind to the
/// same pins, apps, categories, search results, places and power actions.
/// </summary>
public sealed partial class StartMenuViewModel : ObservableObject, IDragDropHost
{
    private readonly AppServices _services;
    private Dictionary<string, AppItemViewModel> _apps = new(StringComparer.OrdinalIgnoreCase);
    private CategoryClassifier _classifier;

    public StartMenuViewModel(AppServices services)
    {
        _services = services;
        _classifier = new CategoryClassifier(Settings.CategoryOverrides);
        PowerItems = BuildPowerItems();
        Loc.CultureChanged += (_, _) => Rebuild();
        _services.Catalog.Changed += (_, _) => Application.Current.Dispatcher.BeginInvoke(Rebuild);
        _services.Usage.Changed += (_, _) => Application.Current.Dispatcher.BeginInvoke(RebuildMostUsed);
    }

    // ------------------------------------------------------------------ services & settings
    public AppSettings Settings => _services.Settings;
    public IconCache Icons => _services.Icons;

    /// <summary>DPI scale of the monitor the menu is shown on (icons are loaded in physical pixels).</summary>
    public double DpiScale { get; set; } = 1.0;
    public int SmallIconPixels => (int)Math.Round(Settings.Appearance.IconSize * DpiScale);
    public int GridIconPixels => (int)Math.Round(Settings.Appearance.GridIconSize * DpiScale);
    public int HugeIconPixels => (int)Math.Round(Settings.Layout.DashboardIconSize * DpiScale);

    /// <summary>Asks the window to close (after launching something).</summary>
    public event EventHandler? RequestHide;

    // ------------------------------------------------------------------ user
    public string UserName { get; } = UserInfo.DisplayName;
    public string? UserPicture { get; } = UserInfo.PicturePath;
    public string UserInitial => string.IsNullOrEmpty(UserName) ? "?" : UserName[..1].ToUpperInvariant();

    // ------------------------------------------------------------------ collections
    public ObservableCollection<AppItemViewModel> AllApps { get; } = new();
    public ICollectionView AllAppsView { get; private set; } = null!;
    public ObservableCollection<PinItemViewModel> Pins { get; } = new();
    public ObservableCollection<PinItemViewModel> CurrentPinPage { get; } = new();
    public ObservableCollection<int> PinPages { get; } = new();
    public ObservableCollection<AppItemViewModel> MostUsed { get; } = new();
    public ObservableCollection<RecentFileViewModel> Recent { get; } = new();
    public ObservableCollection<QuickLinkViewModel> QuickLinks { get; } = new();
    public ObservableCollection<QuickLinkViewModel> AllPlaces { get; } = new();
    public ObservableCollection<CategoryViewModel> Categories { get; } = new();
    /// <summary>Real categories only (no favorites / all), with icon previews – "Windows 11 (current)" style.</summary>
    public ObservableCollection<CategoryViewModel> CategoryTiles { get; } = new();
    /// <summary>The first two rows of pins, or all pins when expanded ("Windows 11 (current)" style).</summary>
    public ObservableCollection<PinItemViewModel> VisiblePins { get; } = new();
    public ObservableCollection<ProgramNodeViewModel> ProgramTree { get; } = new();
    public ObservableCollection<TileGroupViewModel> TileGroups { get; } = new();
    public ObservableCollection<SearchResultViewModel> SearchResults { get; } = new();
    public IReadOnlyList<PowerItemViewModel> PowerItems { get; private set; }

    /// <summary>The first n recent files (Modern "Recommended" section).</summary>
    public IReadOnlyList<RecentFileViewModel> RecentTop => Recent.Take(Settings.Layout.RecentCount).ToList();

    public bool HasPins => Pins.Count > 0;
    public bool HasRecent => Recent.Count > 0;
    public bool HasTiles => TileGroups.Any(g => g.Tiles.Count > 0);
    public bool ShowRecent => Settings.General.ShowRecentFiles;
    public bool ShowRecommended => Settings.General.ShowRecentFiles && Settings.Layout.ShowRecommended;
    public bool CanExpandPins => Pins.Count > PinsInTwoRows;
    private int PinsInTwoRows => Math.Max(1, Settings.Layout.PinnedColumns * 2);
    public bool ShowMostUsed => Settings.General.ShowMostUsed && MostUsed.Count > 0;
    public bool IsLoading => AllApps.Count == 0;

    // ------------------------------------------------------------------ view state
    [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;
    [ObservableProperty] public partial bool ShowAllApps { get; set; }
    [ObservableProperty] public partial bool ShowAllPrograms { get; set; }
    [ObservableProperty] public partial int PinPageIndex { get; set; }
    [ObservableProperty] public partial PinItemViewModel? OpenFolder { get; set; }
    [ObservableProperty] public partial CategoryViewModel? SelectedCategory { get; set; }
    [ObservableProperty] public partial KickoffTab KickoffTab { get; set; }
    [ObservableProperty] public partial PlacesSection PlacesSection { get; set; }
    [ObservableProperty] public partial SearchResultViewModel? SelectedResult { get; set; }
    [ObservableProperty] public partial bool IsPowerMenuOpen { get; set; }
    [ObservableProperty] public partial bool PinsExpanded { get; set; }
    [ObservableProperty] public partial CategoryViewModel? OpenCategory { get; set; }

    public bool IsCategoryOpen => OpenCategory is not null;

    /// <summary>How "All apps" is shown in the "Windows 11 (current)" style; remembered in the settings.</summary>
    public AllAppsView AllAppsMode
    {
        get => Settings.Layout.AllAppsView;
        set
        {
            if (Settings.Layout.AllAppsView == value) return;
            Settings.Layout.AllAppsView = value;
            _services.SaveSettings();
            OnPropertyChanged();
        }
    }

    partial void OnPinsExpandedChanged(bool value) => FillVisiblePins();
    partial void OnOpenCategoryChanged(CategoryViewModel? value) => OnPropertyChanged(nameof(IsCategoryOpen));

    private void FillVisiblePins()
    {
        VisiblePins.Clear();
        foreach (var p in PinsExpanded ? Pins : Pins.Take(PinsInTwoRows)) VisiblePins.Add(p);
    }

    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);
    public bool IsFolderOpen => OpenFolder is not null;
    public int PinPageCount => Math.Max(1, (int)Math.Ceiling(Pins.Count / (double)PinsPerPage));
    public bool HasMultiplePinPages => PinPageCount > 1;
    private int PinsPerPage => Math.Max(1, Settings.Layout.PinnedColumns * Settings.Layout.PinnedRows);

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(IsSearching));
        RunSearch();
    }

    partial void OnPinPageIndexChanged(int value) => FillPinPage();
    partial void OnOpenFolderChanged(PinItemViewModel? value) => OnPropertyChanged(nameof(IsFolderOpen));

    partial void OnSelectedCategoryChanged(CategoryViewModel? oldValue, CategoryViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    partial void OnSelectedResultChanged(SearchResultViewModel? oldValue, SearchResultViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    // ------------------------------------------------------------------ building
    /// <summary>Rebuilds all collections from catalog + settings (cheap: a few hundred objects).</summary>
    public void Rebuild()
    {
        _classifier = new CategoryClassifier(Settings.CategoryOverrides);

        var old = _apps;
        _apps = new Dictionary<string, AppItemViewModel>(StringComparer.OrdinalIgnoreCase);
        AllApps.Clear();
        foreach (var app in _services.Catalog.Apps)
        {
            // Reuse view models (and their loaded icons) when the app did not change.
            var vm = old.TryGetValue(app.Id, out var existing) && ReferenceEquals(existing.App, app)
                ? existing
                : new AppItemViewModel(this, app);
            _apps[app.Id] = vm;
            AllApps.Add(vm);
        }
        if (AllAppsView is null)
        {
            AllAppsView = CollectionViewSource.GetDefaultView(AllApps);
            AllAppsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AppItemViewModel.GroupLetter)));
            OnPropertyChanged(nameof(AllAppsView));
        }

        RebuildPins();
        RebuildTiles();
        RebuildMostUsed();
        RebuildQuickLinks();
        RebuildCategories();
        RebuildProgramTree();
        PowerItems = BuildPowerItems();
        OnPropertyChanged(nameof(PowerItems));
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(ShowRecent));
        OnPropertyChanged(nameof(ShowRecommended));
        OnPropertyChanged(nameof(AllAppsMode));
        if (IsSearching) RunSearch();
    }

    private void RebuildPins()
    {
        var openFolderEntry = OpenFolder?.Entry;
        Pins.Clear();
        foreach (var pin in Settings.Pins)
        {
            var vm = new PinItemViewModel(this, pin, null);
            if (!vm.IsFolder && vm.App is null && !LooksLaunchable(pin.Target)) continue; // uninstalled app
            Pins.Add(vm);
        }
        OpenFolder = openFolderEntry is null ? null : Pins.FirstOrDefault(p => ReferenceEquals(p.Entry, openFolderEntry));
        if (PinPageIndex >= PinPageCount) PinPageIndex = PinPageCount - 1;
        PinPages.Clear();
        for (var i = 0; i < PinPageCount; i++) PinPages.Add(i);
        FillPinPage();
        FillVisiblePins();
        OnPropertyChanged(nameof(CanExpandPins));
        OnPropertyChanged(nameof(HasPins));
        OnPropertyChanged(nameof(PinPageCount));
        OnPropertyChanged(nameof(HasMultiplePinPages));
        foreach (var app in AllApps) app.RefreshState();
    }

    private static bool LooksLaunchable(string? target) =>
        target is not null && (target.Contains(':') || target.StartsWith(@"\\", StringComparison.Ordinal));

    private void FillPinPage()
    {
        CurrentPinPage.Clear();
        foreach (var p in Pins.Skip(PinPageIndex * PinsPerPage).Take(PinsPerPage)) CurrentPinPage.Add(p);
    }

    private void RebuildTiles()
    {
        TileGroups.Clear();
        foreach (var group in Settings.TileGroups) TileGroups.Add(new TileGroupViewModel(this, group));
        OnPropertyChanged(nameof(HasTiles));
    }

    private void RebuildMostUsed()
    {
        MostUsed.Clear();
        foreach (var id in _services.Usage.MostUsed(Settings.Layout.MostUsedCount * 2))
        {
            if (_apps.TryGetValue(id, out var app)) MostUsed.Add(app);
            if (MostUsed.Count >= Settings.Layout.MostUsedCount) break;
        }
        OnPropertyChanged(nameof(ShowMostUsed));
    }

    private void RebuildQuickLinks()
    {
        QuickLinks.Clear();
        AllPlaces.Clear();
        foreach (var q in Settings.QuickLinks)
        {
            var vm = new QuickLinkViewModel(this, q.Kind);
            if (q.Visible) QuickLinks.Add(vm);
            if (q.Kind is not (QuickLinkKind.TaskManager or QuickLinkKind.Run or QuickLinkKind.Settings or QuickLinkKind.ControlPanel))
                AllPlaces.Add(vm);
        }
    }

    private void RebuildCategories()
    {
        var selectedKey = SelectedCategory?.Category?.ToString() ?? SelectedCategory?.Name;
        Categories.Clear();

        var favorites = Pins.SelectMany(p => p.IsFolder ? p.Children! : [p]).Cast<object>().ToList();
        Categories.Add(new CategoryViewModel(Loc.Get("Menu_Favorites"), "", favorites, null));
        Categories.Add(new CategoryViewModel(Loc.Get("Menu_AllApplications"), "", AllApps.Cast<object>().ToList(), null));

        var groups = new Dictionary<AppCategory, List<object>>();
        foreach (var app in AllApps)
        {
            var c = _classifier.Classify(app.App);
            if (!groups.TryGetValue(c, out var list)) groups[c] = list = new List<object>();
            list.Add(app);
        }
        var openCategory = OpenCategory?.Category;
        CategoryTiles.Clear();
        var now = DateTime.UtcNow;
        foreach (var c in Enum.GetValues<AppCategory>())
        {
            if (!groups.TryGetValue(c, out var items)) continue;
            Categories.Add(new CategoryViewModel(Loc.Get(AppCategories.ResourceKey(c)), AppCategories.Glyph(c), items, c));
            var preview = items.Cast<AppItemViewModel>()
                .OrderByDescending(a => _services.Usage.Score(a.App.Id, now))
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(4)
                .Cast<object>()
                .ToList();
            CategoryTiles.Add(new CategoryViewModel(Loc.Get(AppCategories.ResourceKey(c)), AppCategories.Glyph(c), items, c) { Preview = preview });
        }
        OpenCategory = openCategory is null ? null : CategoryTiles.FirstOrDefault(t => t.Category == openCategory);

        SelectedCategory = Categories.FirstOrDefault(c => (c.Category?.ToString() ?? c.Name) == selectedKey) ?? DefaultCategory();
    }

    private CategoryViewModel? DefaultCategory() =>
        Categories.Count == 0 ? null : (Categories[0].Items.Count > 0 ? Categories[0] : Categories.ElementAtOrDefault(1));

    private void RebuildProgramTree()
    {
        ProgramTree.Clear();
        var root = _services.Catalog.BuildFolderTree();
        foreach (var node in Convert(root)) ProgramTree.Add(node);

        IEnumerable<ProgramNodeViewModel> Convert(Core.Catalog.FolderNode node)
        {
            foreach (var folder in node.Folders)
                yield return new ProgramNodeViewModel(folder.Name, null, Convert(folder).ToList());
            foreach (var app in node.Apps)
                if (_apps.TryGetValue(app.Id, out var vm))
                    yield return new ProgramNodeViewModel(app.Name, vm, null);
        }
    }

    private List<PowerItemViewModel> BuildPowerItems()
    {
        var items = new List<PowerItemViewModel>
        {
            new(this, PowerAction.Lock),
            new(this, PowerAction.SignOut),
            new(this, PowerAction.Sleep),
        };
        if (PowerActions.IsHibernateAvailable) items.Add(new(this, PowerAction.Hibernate));
        items.Add(new(this, PowerAction.Restart));
        items.Add(new(this, PowerAction.ShutDown));
        return items;
    }

    public async Task RefreshRecentAsync()
    {
        if (!Settings.General.ShowRecentFiles || Settings.Layout.RecentCount == 0)
        {
            Recent.Clear();
            OnPropertyChanged(nameof(HasRecent));
            OnPropertyChanged(nameof(RecentTop));
            return;
        }
        var files = await _services.Recent.GetAsync(Math.Max(Settings.Layout.RecentCount, 12));
        Recent.Clear();
        foreach (var f in files) Recent.Add(new RecentFileViewModel(this, f));
        OnPropertyChanged(nameof(HasRecent));
        OnPropertyChanged(nameof(RecentTop));
    }

    /// <summary>Called whenever the menu is hidden: back to the start page.</summary>
    public void ResetView()
    {
        SearchText = string.Empty;
        ShowAllApps = false;
        ShowAllPrograms = false;
        OpenFolder = null;
        OpenCategory = null;
        PinsExpanded = false;
        PinPageIndex = 0;
        KickoffTab = KickoffTab.Applications;
        IsPowerMenuOpen = false;
        SelectedCategory = DefaultCategory();
        // The bar pins may have changed from the bar itself.
        if (IdxMenu.App.App.Current?.Bar?.IsRunning == true)
            foreach (var app in AllApps) app.RefreshState();
    }

    /// <summary>Forget all icons (memory trim). They reload lazily on the next show.</summary>
    public void ReleaseIcons()
    {
        foreach (var app in AllApps) app.ResetIcons();
        foreach (var pin in Pins)
        {
            pin.ResetIcons();
            if (pin.Children is not null) foreach (var c in pin.Children) c.ResetIcons();
        }
        foreach (var r in Recent) r.ResetIcons();
        foreach (var g in TileGroups) foreach (var t in g.Tiles) t.ResetIcons();
    }

    // ------------------------------------------------------------------ lookups
    public AppItemViewModel? FindApp(string? id) => id is not null && _apps.TryGetValue(id, out var vm) ? vm : null;
    public bool IsPinned(string id) => Settings.Pins.Any(p => p.Target == id || (p.Children?.Any(c => c.Target == id) ?? false));
    public bool IsTile(string id) => Settings.TileGroups.Any(g => g.Tiles.Any(t => t.Target == id));
    public AppCategory CategoryOf(AppEntry app) => _classifier.Classify(app);

    // ------------------------------------------------------------------ search
    private void RunSearch()
    {
        SearchResults.Clear();
        if (!IsSearching)
        {
            SelectedResult = null;
            return;
        }
        foreach (var r in _services.Search.Search(SearchText, Settings.Search.MaxResults))
            SearchResults.Add(new SearchResultViewModel(this, r, FindApp(r.AppId)));
        SelectedResult = SearchResults.FirstOrDefault();
    }

    public void MoveSelection(int delta)
    {
        if (SearchResults.Count == 0) return;
        var index = SelectedResult is null ? -1 : SearchResults.IndexOf(SelectedResult);
        index = Math.Clamp(index + delta, 0, SearchResults.Count - 1);
        SelectedResult = SearchResults[index];
    }

    [RelayCommand]
    private void ExecuteSelected()
    {
        if (SelectedResult is not null) Execute(SelectedResult);
    }

    public void Execute(SearchResultViewModel item)
    {
        var r = item.Result;
        switch (r.Kind)
        {
            case SearchResultKind.App when item.App is not null:
                Launch(item.App.App);
                break;
            case SearchResultKind.Calculation:
                try { Clipboard.SetText(r.Target ?? string.Empty); }
                catch (System.Runtime.InteropServices.COMException) { }
                RequestHide?.Invoke(this, EventArgs.Empty);
                break;
            default:
                if (r.Target is not null) LaunchTarget(r.Target, r.Arguments);
                break;
        }
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    // ------------------------------------------------------------------ launching
    public void Launch(AppEntry app, bool runAsAdmin = false)
    {
        if (Launcher.Launch(app, runAsAdmin))
        {
            _services.Usage.RecordLaunch(app.Id);
            RequestHide?.Invoke(this, EventArgs.Empty);
        }
        else if (!runAsAdmin)
        {
            _services.ShowError(Loc.Format("Error_Launch", app.Name));
        }
    }

    public void LaunchTarget(string target, string? arguments = null)
    {
        if (Launcher.Launch(target, arguments)) RequestHide?.Invoke(this, EventArgs.Empty);
        else _services.ShowError(Loc.Format("Error_Launch", target));
    }

    /// <summary>Runs a shell action and hides the menu on success.</summary>
    public void Run(Func<bool> action)
    {
        if (action()) RequestHide?.Invoke(this, EventArgs.Empty);
    }

    public void Power(PowerAction action)
    {
        RequestHide?.Invoke(this, EventArgs.Empty);
        PowerActions.Execute(action);
    }

    [RelayCommand]
    private void OpenSettings()
    {
        RequestHide?.Invoke(this, EventArgs.Empty);
        _services.OpenSettings();
    }

    [RelayCommand] private void Close() => RequestHide?.Invoke(this, EventArgs.Empty);
    [RelayCommand] private void ToggleAllApps() => ShowAllApps = !ShowAllApps;
    [RelayCommand] private void ToggleAllPrograms() => ShowAllPrograms = !ShowAllPrograms;
    [RelayCommand] private void TogglePowerMenu() => IsPowerMenuOpen = !IsPowerMenuOpen;
    [RelayCommand] private void CloseFolder() => OpenFolder = null;
    [RelayCommand] private void TogglePinsExpanded() => PinsExpanded = !PinsExpanded;
    [RelayCommand] private void OpenCategoryTile(CategoryViewModel category) => OpenCategory = category;
    [RelayCommand] private void CloseCategory() => OpenCategory = null;
    [RelayCommand] private void SetAllAppsMode(AllAppsView mode) => AllAppsMode = mode;
    [RelayCommand] private void SelectCategory(CategoryViewModel category) => SelectedCategory = category;
    [RelayCommand] private void SelectKickoffTab(KickoffTab tab) => KickoffTab = tab;
    [RelayCommand] private void SelectPlacesSection(PlacesSection section) => PlacesSection = section;
    [RelayCommand] private void GoToPinPage(int page) => PinPageIndex = Math.Clamp(page, 0, PinPageCount - 1);
    public void ChangePinPage(int delta) => PinPageIndex = Math.Clamp(PinPageIndex + delta, 0, PinPageCount - 1);

    [RelayCommand]
    private void OpenUserAccount()
    {
        LaunchTarget("ms-settings:yourinfo");
    }

    // ------------------------------------------------------------------ pins
    public void Pin(string appId)
    {
        if (IsPinned(appId)) return;
        Settings.Pins.Add(PinEntry.ForApp(appId));
        SavePins(rebuild: true);
    }

    public void Unpin(string appId)
    {
        Settings.Pins.RemoveAll(p => p.Target == appId);
        foreach (var f in Settings.Pins.Where(p => p.IsFolder)) f.Children!.RemoveAll(c => c.Target == appId);
        SavePins(rebuild: true);
    }

    public void RemovePin(PinItemViewModel pin)
    {
        if (pin.Parent is not null) pin.Parent.Entry.Children!.Remove(pin.Entry);
        else Settings.Pins.Remove(pin.Entry);
        SavePins(rebuild: true);
    }

    public void CreateFolderWith(PinItemViewModel pin)
    {
        if (pin.IsFolder) return;
        var folder = PinEntry.Folder(Loc.Get("Default_FolderName"));
        var list = pin.Parent?.Entry.Children ?? Settings.Pins;
        var index = list.IndexOf(pin.Entry);
        list.Remove(pin.Entry);
        folder.Children!.Add(pin.Entry);
        Settings.Pins.Insert(pin.Parent is null ? Math.Max(0, index) : Settings.Pins.Count, folder);
        SavePins(rebuild: true);
        OpenFolder = Pins.FirstOrDefault(p => ReferenceEquals(p.Entry, folder));
    }

    public void MovePinToFolder(PinItemViewModel pin, PinItemViewModel folder)
    {
        if (pin.IsFolder || !folder.IsFolder) return;
        (pin.Parent?.Entry.Children ?? Settings.Pins).Remove(pin.Entry);
        folder.Entry.Children!.Add(pin.Entry);
        SavePins(rebuild: true);
    }

    public void MovePinOutOfFolder(PinItemViewModel pin)
    {
        if (pin.Parent is null) return;
        var parentIndex = Settings.Pins.IndexOf(pin.Parent.Entry);
        pin.Parent.Entry.Children!.Remove(pin.Entry);
        Settings.Pins.Insert(parentIndex + 1, pin.Entry);
        if (pin.Parent.Entry.Children!.Count == 0) Settings.Pins.Remove(pin.Parent.Entry);
        SavePins(rebuild: true);
    }

    public void DissolveFolder(PinItemViewModel folder)
    {
        if (!folder.IsFolder) return;
        var index = Settings.Pins.IndexOf(folder.Entry);
        Settings.Pins.Remove(folder.Entry);
        Settings.Pins.InsertRange(Math.Max(0, index), folder.Entry.Children!);
        if (ReferenceEquals(OpenFolder?.Entry, folder.Entry)) OpenFolder = null;
        SavePins(rebuild: true);
    }

    public void SavePins(bool rebuild)
    {
        _services.SaveSettings();
        if (!rebuild) return;
        RebuildPins();
        RebuildCategories();
    }

    // ------------------------------------------------------------------ tiles
    public void AddTile(string appId)
    {
        if (Settings.TileGroups.Count == 0) Settings.TileGroups.Add(new TileGroup { Title = Loc.Get("Default_GroupName") });
        Settings.TileGroups[^1].Tiles.Add(new TileEntry { Target = appId });
        SaveTiles(rebuild: true);
    }

    public void RemoveTile(string appId)
    {
        foreach (var g in Settings.TileGroups) g.Tiles.RemoveAll(t => t.Target == appId);
        SaveTiles(rebuild: true);
    }

    public void RemoveTile(TileViewModel tile)
    {
        tile.Group.Group.Tiles.Remove(tile.Entry);
        SaveTiles(rebuild: true);
    }

    [RelayCommand]
    private void AddTileGroup()
    {
        Settings.TileGroups.Add(new TileGroup { Title = Loc.Get("Default_GroupName") });
        SaveTiles(rebuild: true);
    }

    public void RemoveTileGroup(TileGroupViewModel group)
    {
        Settings.TileGroups.Remove(group.Group);
        SaveTiles(rebuild: true);
    }

    public void SaveTiles(bool rebuild = false)
    {
        _services.SaveSettings();
        if (rebuild) RebuildTiles();
        foreach (var app in AllApps) app.RefreshState();
    }

    // ------------------------------------------------------------------ other app actions
    public void HideApp(string appId)
    {
        Settings.HiddenApps.Add(appId);
        _services.SaveSettings();
        _services.Catalog.Reapply();
        Rebuild();
    }

    public void SetCategory(string appId, AppCategory category)
    {
        Settings.CategoryOverrides[appId] = category;
        _services.SaveSettings();
        _classifier = new CategoryClassifier(Settings.CategoryOverrides);
        RebuildCategories();
    }

    // ------------------------------------------------------------------ drag & drop
    public bool CanDrop(object dragged, object? target) => (dragged, target) switch
    {
        (PinItemViewModel, PinItemViewModel or null) => true,
        (AppItemViewModel, PinItemViewModel or null) => true,
        (TileViewModel or AppItemViewModel, TileViewModel or TileGroupViewModel) => true,
        _ => false,
    };

    public void Drop(object dragged, object? target, bool intoTarget, string? zone)
    {
        switch (zone)
        {
            case "tiles":
                DropTile(dragged, target);
                return;
            case "folder" when OpenFolder is not null && target is not PinItemViewModel { Parent: not null }:
                // Empty area of the open folder: append to it.
                DropPin(dragged, OpenFolder, intoTarget: true);
                return;
            default:
                DropPin(dragged, target, intoTarget);
                return;
        }
    }

    private void DropPin(object dragged, object? target, bool intoTarget)
    {
        var targetPin = target as PinItemViewModel;

        PinEntry entry;
        if (dragged is PinItemViewModel pin)
        {
            if (ReferenceEquals(pin, targetPin)) return;
            entry = pin.Entry;
            (pin.Parent?.Entry.Children ?? Settings.Pins).Remove(entry);
        }
        else if (dragged is AppItemViewModel app)
        {
            if (IsPinned(app.App.Id)) Unpin(app.App.Id); // move existing pin
            entry = PinEntry.ForApp(app.App.Id);
        }
        else return;

        if (targetPin is { IsFolder: true } folder && intoTarget && !entry.IsFolder)
        {
            folder.Entry.Children!.Add(entry);
        }
        else if (targetPin is { IsFolder: false } other && intoTarget && !entry.IsFolder && targetPin.Parent is null)
        {
            // Dropping an app onto another app creates a folder (Windows 11 / mobile style).
            var index = Settings.Pins.IndexOf(other.Entry);
            Settings.Pins.Remove(other.Entry);
            Settings.Pins.Insert(Math.Max(0, index), PinEntry.Folder(Loc.Get("Default_FolderName"), [other.Entry, entry]));
        }
        else
        {
            var list = targetPin?.Parent?.Entry.Children ?? Settings.Pins;
            var index = targetPin is null ? list.Count : list.IndexOf(targetPin.Entry);
            list.Insert(index < 0 ? list.Count : index, entry);
        }

        // Folders that became empty disappear.
        Settings.Pins.RemoveAll(p => p.IsFolder && p.Children!.Count == 0);
        SavePins(rebuild: true);
    }

    private void DropTile(object dragged, object? target)
    {
        var targetGroup = target switch
        {
            TileViewModel t => t.Group.Group,
            TileGroupViewModel g => g.Group,
            _ => Settings.TileGroups.LastOrDefault(),
        };
        if (targetGroup is null)
        {
            targetGroup = new TileGroup { Title = Loc.Get("Default_GroupName") };
            Settings.TileGroups.Add(targetGroup);
        }

        TileEntry entry;
        if (dragged is TileViewModel tile)
        {
            if (ReferenceEquals(tile, target)) return;
            entry = tile.Entry;
            tile.Group.Group.Tiles.Remove(entry);
        }
        else if (dragged is AppItemViewModel app)
        {
            foreach (var g in Settings.TileGroups) g.Tiles.RemoveAll(t => t.Target == app.App.Id);
            entry = new TileEntry { Target = app.App.Id };
        }
        else return;

        var index = target is TileViewModel tv ? targetGroup.Tiles.IndexOf(tv.Entry) : -1;
        targetGroup.Tiles.Insert(index < 0 ? targetGroup.Tiles.Count : index, entry);
        SaveTiles(rebuild: true);
    }
}
