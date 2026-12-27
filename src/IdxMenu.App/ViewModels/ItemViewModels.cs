using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Search;
using IdxMenu.Platform.Session;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.ViewModels;

/// <summary>An installed application.</summary>
public sealed partial class AppItemViewModel(StartMenuViewModel menu, AppEntry app) : IconItemViewModel(menu)
{
    public AppEntry App { get; } = app;
    public string Name => App.Name;
    public string GroupLetter => App.GroupLetter;
    public string? Subtitle => string.IsNullOrEmpty(App.Folder) ? null : App.Folder;
    public string ToolTip => string.IsNullOrEmpty(App.Description) ? App.Name : $"{App.Name}\n{App.Description}";
    protected override string? IconSource => App.LaunchTarget;

    public bool IsPinned => Menu.IsPinned(App.Id);
    /// <summary>"Pin to taskbar" is offered while the IDX bar runs.</summary>
    public bool CanPinToBar => IdxMenu.App.App.Current?.Bar is { IsRunning: true } bar && !bar.IsAppPinned(App.Id);
    public bool CanUnpinFromBar => IdxMenu.App.App.Current?.Bar is { IsRunning: true } bar && bar.IsAppPinned(App.Id);
    public bool CanRunAsAdmin => Launcher.CanRunAsAdmin(App);
    public bool CanOpenLocation => Launcher.CanOpenLocation(App);
    public bool CanUninstall => App.Kind is AppKind.Desktop or AppKind.Packaged;

    /// <summary>Submenu "Change category" (Kickoff).</summary>
    public IReadOnlyList<CategoryChoiceViewModel> CategoryChoices =>
        Enum.GetValues<AppCategory>().Select(c => new CategoryChoiceViewModel(Menu, this, c)).ToList();

    [RelayCommand] private void Launch() => Menu.Launch(App);
    [RelayCommand] private void RunAsAdmin() => Menu.Launch(App, runAsAdmin: true);
    [RelayCommand] private void OpenLocation() => Menu.Run(() => Launcher.OpenFileLocation(App));
    [RelayCommand] private void CreateShortcut() => Menu.CreateShortcut(App.LaunchTarget, App.Name, App.ShortcutPath);
    [RelayCommand] private void Uninstall() => Menu.Run(() => Launcher.OpenUninstall(App));
    [RelayCommand] private void TogglePin() { if (IsPinned) Menu.Unpin(App.Id); else Menu.Pin(App.Id); }
    [RelayCommand] private void Hide() => Menu.HideApp(App.Id);
    [RelayCommand]
    private void TogglePinToBar()
    {
        if (IdxMenu.App.App.Current?.Bar is not { IsRunning: true } bar) return;
        if (bar.IsAppPinned(App.Id)) bar.UnpinApp(App.Id); else bar.PinApp(App.Id);
        RefreshState();
    }

    /// <summary>Re-evaluates the computed flags used by context menus.</summary>
    public void RefreshState()
    {
        OnPropertyChanged(nameof(IsPinned));
        OnPropertyChanged(nameof(CanPinToBar));
        OnPropertyChanged(nameof(CanUnpinFromBar));
    }
}

public sealed partial class CategoryChoiceViewModel(StartMenuViewModel menu, AppItemViewModel app, AppCategory category) : ObservableObject
{
    public string Name => Loc.Get(AppCategories.ResourceKey(category));
    public bool IsCurrent => menu.CategoryOf(app.App) == category;

    [RelayCommand] private void Apply() => menu.SetCategory(app.App.Id, category);
}

/// <summary>A pinned item: app, location or folder of pins.</summary>
public sealed partial class PinItemViewModel : IconItemViewModel
{
    public PinItemViewModel(StartMenuViewModel menu, PinEntry entry, PinItemViewModel? parent) : base(menu)
    {
        Entry = entry;
        Parent = parent;
        App = entry.Target is null ? null : menu.FindApp(entry.Target);
        if (entry.IsFolder)
            Children = new ObservableCollection<PinItemViewModel>(entry.Children!.Select(c => new PinItemViewModel(menu, c, this)));
    }

    public PinEntry Entry { get; }
    public PinItemViewModel? Parent { get; }
    public AppItemViewModel? App { get; }
    public ObservableCollection<PinItemViewModel>? Children { get; }
    public bool IsFolder => Entry.IsFolder;
    public bool IsApp => App is not null;
    public bool IsInFolder => Parent is not null;

    /// <summary>Up to four child icons for the folder preview.</summary>
    public IReadOnlyList<PinItemViewModel> Preview => Children?.Take(4).ToList() ?? [];

    public string Title
    {
        get => Entry.Title ?? App?.Name ?? DisplayNameOf(Entry.Target);
        set
        {
            if (!IsFolder || string.IsNullOrWhiteSpace(value) || value == Entry.Title) return;
            Entry.Title = value.Trim();
            OnPropertyChanged();
            Menu.SavePins(rebuild: false);
        }
    }

    protected override string? IconSource => IsFolder ? null : App?.App.LaunchTarget ?? Entry.Target;
    public override string Glyph => IsFolder ? "" : "";

    /// <summary>Folders the item can be moved to (context menu).</summary>
    public IReadOnlyList<FolderChoiceViewModel> FolderChoices =>
        Menu.Pins.Where(p => p.IsFolder && p != Parent).Select(f => new FolderChoiceViewModel(Menu, this, f)).ToList();

    [RelayCommand]
    private void Open()
    {
        if (IsFolder) Menu.OpenFolder = this;
        else if (App is not null) Menu.Launch(App.App);
        else if (Entry.Target is not null) Menu.LaunchTarget(Entry.Target);
    }

    public bool CanCreateShortcut => App is not null || !IsFolder && Entry.Target is not null;

    [RelayCommand]
    private void CreateShortcut()
    {
        if (App is not null) App.CreateShortcutCommand.Execute(null);
        else if (Entry.Target is not null) Menu.CreateShortcut(Entry.Target, Title);
    }

    [RelayCommand] private void Unpin() => Menu.RemovePin(this);
    [RelayCommand] private void NewFolder() => Menu.CreateFolderWith(this);
    [RelayCommand] private void RemoveFromFolder() => Menu.MovePinOutOfFolder(this);
    [RelayCommand] private void Dissolve() => Menu.DissolveFolder(this);

    private static string DisplayNameOf(string? target)
    {
        if (string.IsNullOrEmpty(target)) return string.Empty;
        try { return Path.GetFileNameWithoutExtension(target.TrimEnd('\\')) is { Length: > 0 } n ? n : target; }
        catch (ArgumentException) { return target; }
    }
}

public sealed partial class FolderChoiceViewModel(StartMenuViewModel menu, PinItemViewModel item, PinItemViewModel folder) : ObservableObject
{
    public string Name => folder.Title;

    [RelayCommand] private void Apply() => menu.MovePinToFolder(item, folder);
}

/// <summary>A recently opened file.</summary>
public sealed partial class RecentFileViewModel(StartMenuViewModel menu, RecentFile file) : IconItemViewModel(menu)
{
    public string Name => file.Name;
    public string Path => file.Path;
    protected override string? IconSource => file.Path;
    public override string Glyph => file.IsFolder ? "" : "";

    public string TimeText
    {
        get
        {
            var culture = Loc.Culture;
            var t = file.LastUsed;
            if (t.Date == DateTime.Today) return t.ToString("t", culture);
            if (t.Date == DateTime.Today.AddDays(-1)) return culture.TwoLetterISOLanguageName == "de" ? "Gestern" : "Yesterday";
            return t.ToString("d", culture);
        }
    }

    [RelayCommand] private void Open() => Menu.LaunchTarget(file.Path);
    [RelayCommand] private void OpenLocation() => Menu.Run(() => Launcher.OpenFileLocation(file.Path));
    [RelayCommand] private void CreateShortcut() => Menu.CreateShortcut(file.Path, file.Name);
}

/// <summary>A place / system link (Documents, Settings, ...).</summary>
public sealed partial class QuickLinkViewModel(StartMenuViewModel menu, QuickLinkKind kind) : ObservableObject
{
    public QuickLinkKind Kind { get; } = kind;
    public string Name => Loc.Get("QuickLink_" + Kind);
    public string Glyph => QuickLinks.Glyph(Kind);

    [RelayCommand] private void Open() => menu.LaunchTarget(QuickLinks.Target(Kind));
}

/// <summary>A category (Kickoff) or a special list (favorites, all apps).</summary>
public sealed partial class CategoryViewModel(string name, string glyph, IReadOnlyList<object> items, AppCategory? category) : ObservableObject
{
    public string Name { get; } = name;
    public string Glyph { get; } = glyph;
    /// <summary>AppItemViewModel or PinItemViewModel entries.</summary>
    public IReadOnlyList<object> Items { get; } = items;
    public AppCategory? Category { get; } = category;
    /// <summary>Up to four apps for the 2x2 icon preview of a category tile (most used first).</summary>
    public IReadOnlyList<object> Preview { get; init; } = Array.Empty<object>();
    public int Count => Items.Count;
    /// <summary>"All applications": shown as chosen in the settings (categories, grid, list, folders).</summary>
    public bool IsAllApps { get; init; }
    /// <summary>The first real category, below favorites and all applications.</summary>
    public bool StartsGroup { get; init; }

    [ObservableProperty] public partial bool IsSelected { get; set; }
}

/// <summary>One search hit.</summary>
public sealed partial class SearchResultViewModel(StartMenuViewModel menu, SearchResult result, AppItemViewModel? app) : ObservableObject
{
    public SearchResult Result { get; } = result;
    public AppItemViewModel? App { get; } = app;
    public string Title => Result.Title;
    public string? Subtitle => Result.Subtitle ?? (App is null ? null : Loc.Get("Search_App"));
    public string Glyph => Result.Glyph ?? "";
    public bool HasAppIcon => App is not null;

    [ObservableProperty] public partial bool IsSelected { get; set; }

    [RelayCommand] private void Execute() => menu.Execute(this);
}

public sealed partial class PowerItemViewModel(StartMenuViewModel menu, PowerAction action) : ObservableObject
{
    public PowerAction Action { get; } = action;
    public string Name => Loc.Get("Power_" + Action);
    public string Glyph => PowerActions.Glyph(Action);

    [RelayCommand] private void Execute() => menu.Power(Action);
}

/// <summary>Node of the folder view of all apps.</summary>
public sealed partial class ProgramNodeViewModel : ObservableObject
{
    public ProgramNodeViewModel(string name, AppItemViewModel? app, IReadOnlyList<ProgramNodeViewModel>? children)
    {
        Name = name;
        App = app;
        Children = children ?? [];
    }

    public string Name { get; }
    public AppItemViewModel? App { get; }
    public IReadOnlyList<ProgramNodeViewModel> Children { get; }
    public bool IsFolder => App is null;

    [ObservableProperty] public partial bool IsExpanded { get; set; }

    [RelayCommand]
    private void Activate()
    {
        if (App is null) IsExpanded = !IsExpanded;
        else App.LaunchCommand.Execute(null);
    }
}
