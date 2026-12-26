using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.ViewModels;

/// <summary>Taskbar page: Windows taskbar effects or the IDX bar.</summary>
public sealed partial class SettingsViewModel
{
    public IReadOnlyList<TaskbarMode> TaskbarModes { get; } = Enum.GetValues<TaskbarMode>();
    public IReadOnlyList<BarFill> BarFills { get; } = Enum.GetValues<BarFill>();
    public IReadOnlyList<BarEdge> BarEdges { get; } = Enum.GetValues<BarEdge>();
    public IReadOnlyList<BarAlignment> BarAlignments { get; } = Enum.GetValues<BarAlignment>();

    private BarSettings B => S.Taskbar.Bar;

    public TaskbarMode TaskbarMode
    {
        get => S.Taskbar.Mode;
        set
        {
            Set(value, s => s.Taskbar.Mode, (s, v) => s.Taskbar.Mode = v, rebuild: false);
            OnPropertyChanged(nameof(IsIdxBar));
            OnPropertyChanged(nameof(IsWindowsTaskbar));
            OnMenuLookChanged();
            OnPropertyChanged(nameof(ShowExplorerSpaceHint));
            OnPropertyChanged(nameof(ExplorerSpaceHint));
            RebuildBarItems(); // the first start imports the Windows pins
        }
    }

    public bool IsIdxBar => S.Taskbar.Mode == TaskbarMode.IdxBar;
    public bool IsWindowsTaskbar => !IsIdxBar;

    // ------------------------------------------------------------------ appearance of the bar
    public BarFill BarFill
    {
        get => B.Fill;
        set
        {
            Set(value, s => s.Taskbar.Bar.Fill, (s, v) => s.Taskbar.Bar.Fill = v, rebuild: false);
            OnPropertyChanged(nameof(BarHasOpacity));
            OnPropertyChanged(nameof(BarIsSolid));
            OnMenuLookChanged();
        }
    }

    public string BarColor
    {
        get => B.Color;
        set
        {
            if (!ColorUtil.TryParse(value, out _)) return;
            Set(value, s => s.Taskbar.Bar.Color, (s, v) => s.Taskbar.Bar.Color = v, rebuild: false);
        }
    }

    public double BarOpacity { get => B.Opacity; set => Set(Math.Round(value, 2), s => s.Taskbar.Bar.Opacity, (s, v) => s.Taskbar.Bar.Opacity = v, rebuild: false); }
    public bool BarOpaqueWhenMaximized { get => B.OpaqueWhenMaximized; set => Set(value, s => s.Taskbar.Bar.OpaqueWhenMaximized, (s, v) => s.Taskbar.Bar.OpaqueWhenMaximized = v, rebuild: false); }

    /// <summary>A solid bar has no tint strength and is already opaque when a window is maximized.</summary>
    public bool BarHasOpacity => B.Fill != BarFill.Solid;
    public bool BarIsSolid => B.Fill == BarFill.Solid;

    public BarEdge BarEdge
    {
        get => B.Edge;
        set
        {
            Set(value, s => s.Taskbar.Bar.Edge, (s, v) => s.Taskbar.Bar.Edge = v, rebuild: false);
            OnPropertyChanged(nameof(ShowExplorerSpaceHint));
            OnPropertyChanged(nameof(ExplorerSpaceHint));
        }
    }

    /// <summary>
    /// The hidden Windows taskbar keeps its space and IDX-Menu could not free it, because another program keeps
    /// changing the work area back: maximized windows leave a strip, which the Windows setting can free.
    /// </summary>
    public bool ShowExplorerSpaceHint => IsIdxBar && ExplorerGap > 0;

    private bool ExplorerOnOtherEdge =>
        Platform.Visuals.TaskbarInfo.Saved is { AutoHide: false } t && t.Edge.ToString() != B.Edge.ToString();

    /// <summary>Same edge, but the hidden Windows taskbar is wider than the IDX bar: the difference stays empty.</summary>
    private int ExplorerGap => _app.Bar?.SpaceGap ?? 0;

    public string ExplorerSpaceHint =>
        ExplorerOnOtherEdge && Platform.Visuals.TaskbarInfo.Saved is { } t
            ? Loc.Format("Set_BarExplorerSpace", Loc.Get("BarEdge_" + t.Edge))
            : ExplorerGap > 0 ? Loc.Format("Set_BarExplorerGap", ExplorerGap) : string.Empty;

    private void OnSpaceGapChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ShowExplorerSpaceHint));
        OnPropertyChanged(nameof(ExplorerSpaceHint));
    }

    [RelayCommand]
    private void OpenWindowsTaskbarSettings() => Platform.Shell.Launcher.Launch("ms-settings:taskbar");
    public BarAlignment BarAlignment { get => B.Alignment; set => Set(value, s => s.Taskbar.Bar.Alignment, (s, v) => s.Taskbar.Bar.Alignment = v, rebuild: false, soon: true); }
    public int BarSize { get => B.Size; set => Set(value, s => s.Taskbar.Bar.Size, (s, v) => s.Taskbar.Bar.Size = v, rebuild: false); }
    public IReadOnlyList<BarMarkStyle> BarMarks { get; } = Enum.GetValues<BarMarkStyle>();
    public BarMarkStyle BarActiveMark { get => B.ActiveMark; set => Set(value, s => s.Taskbar.Bar.ActiveMark, (s, v) => s.Taskbar.Bar.ActiveMark = v, rebuild: false, soon: true); }
    public BarMarkStyle BarOpenMark { get => B.OpenMark; set => Set(value, s => s.Taskbar.Bar.OpenMark, (s, v) => s.Taskbar.Bar.OpenMark = v, rebuild: false, soon: true); }
    public BarMarkStyle BarClosedMark { get => B.ClosedMark; set => Set(value, s => s.Taskbar.Bar.ClosedMark, (s, v) => s.Taskbar.Bar.ClosedMark = v, rebuild: false, soon: true); }
    public int BarAppSpacing { get => B.AppSpacing; set => Set(value, s => s.Taskbar.Bar.AppSpacing, (s, v) => s.Taskbar.Bar.AppSpacing = v, rebuild: false); }
    public int BarTraySpacing { get => B.TraySpacing; set => Set(value, s => s.Taskbar.Bar.TraySpacing, (s, v) => s.Taskbar.Bar.TraySpacing = v, rebuild: false); }
    public int BarIconSize { get => B.IconSize; set => Set(value, s => s.Taskbar.Bar.IconSize, (s, v) => s.Taskbar.Bar.IconSize = v, rebuild: false); }
    public IReadOnlyList<BarForm> BarForms { get; } = Enum.GetValues<BarForm>();
    public BarForm BarForm
    {
        get => B.Form();
        set
        {
            Set(value, s => s.Taskbar.Bar.Form(), (s, v) => s.Taskbar.Bar.SetForm(v), rebuild: false);
            OnPropertyChanged(nameof(BarHasRoundness));
            OnPropertyChanged(nameof(BarHasDock));
        }
    }
    public bool BarHasRoundness => B.HasPills() || B.Dock;
    public bool BarHasDock => B.Form() == BarForm.Dock;
    public int BarTopSize { get => B.TopBarSize; set => Set(value, s => s.Taskbar.Bar.TopBarSize, (s, v) => s.Taskbar.Bar.TopBarSize = v, rebuild: false); }
    public int BarPillRoundness { get => B.PillRoundness; set => Set(value, s => s.Taskbar.Bar.PillRoundness, (s, v) => s.Taskbar.Bar.PillRoundness = v, rebuild: false); }
    public bool BarAutoHide { get => B.AutoHide; set => Set(value, s => s.Taskbar.Bar.AutoHide, (s, v) => s.Taskbar.Bar.AutoHide = v, rebuild: false); }
    public bool BarDockMotion { get => B.DockMotion; set => Set(value, s => s.Taskbar.Bar.DockMotion, (s, v) => s.Taskbar.Bar.DockMotion = v, rebuild: false); }
    public bool BarTitleBars { get => B.TakeTitleBars; set => Set(value, s => s.Taskbar.Bar.TakeTitleBars, (s, v) => s.Taskbar.Bar.TakeTitleBars = v, rebuild: false); }
    public bool BarReserve { get => B.ReserveSpace; set => Set(value, s => s.Taskbar.Bar.ReserveSpace, (s, v) => s.Taskbar.Bar.ReserveSpace = v, rebuild: false); }
    public bool BarAllMonitors { get => B.AllMonitors; set => Set(value, s => s.Taskbar.Bar.AllMonitors, (s, v) => s.Taskbar.Bar.AllMonitors = v, rebuild: false); }
    public bool BarOnlyMonitorWindows { get => B.OnlyWindowsOfMonitor; set => Set(value, s => s.Taskbar.Bar.OnlyWindowsOfMonitor, (s, v) => s.Taskbar.Bar.OnlyWindowsOfMonitor = v, rebuild: false); }
    public bool BarShowTitles { get => B.ShowTitles; set => Set(value, s => s.Taskbar.Bar.ShowTitles, (s, v) => s.Taskbar.Bar.ShowTitles = v, rebuild: false); }
    public bool BarGroupWindows { get => B.GroupWindows; set => Set(value, s => s.Taskbar.Bar.GroupWindows, (s, v) => s.Taskbar.Bar.GroupWindows = v, rebuild: false); }
    public bool BarPreviews { get => B.Previews; set => Set(value, s => s.Taskbar.Bar.Previews, (s, v) => s.Taskbar.Bar.Previews = v, rebuild: false); }
    public bool BarShowStart { get => B.ShowStartButton; set => Set(value, s => s.Taskbar.Bar.ShowStartButton, (s, v) => s.Taskbar.Bar.ShowStartButton = v, rebuild: false); }
    public bool BarShowTrayIcons { get => B.ShowTrayIcons; set => Set(value, s => s.Taskbar.Bar.ShowTrayIcons, (s, v) => s.Taskbar.Bar.ShowTrayIcons = v, rebuild: false); }
    public bool BarShowSystemIcons { get => B.ShowSystemIcons; set => Set(value, s => s.Taskbar.Bar.ShowSystemIcons, (s, v) => s.Taskbar.Bar.ShowSystemIcons = v, rebuild: false); }
    public bool BarOwnQuickSettings { get => B.OwnQuickSettings; set => Set(value, s => s.Taskbar.Bar.OwnQuickSettings, (s, v) => s.Taskbar.Bar.OwnQuickSettings = v, rebuild: false); }
    [RelayCommand] private void EditQuickSettings() => _app.Bar?.EditQuickSettings();
    public bool BarShowLoad { get => B.ShowLoad; set => Set(value, s => s.Taskbar.Bar.ShowLoad, (s, v) => s.Taskbar.Bar.ShowLoad = v, rebuild: false); }
    public bool BarShowClock { get => B.ShowClock; set => Set(value, s => s.Taskbar.Bar.ShowClock, (s, v) => s.Taskbar.Bar.ShowClock = v, rebuild: false); }
    public bool BarShowDate { get => B.ShowDate; set => Set(value, s => s.Taskbar.Bar.ShowDate, (s, v) => s.Taskbar.Bar.ShowDate = v, rebuild: false); }
    public bool BarShowDesktop { get => B.ShowDesktop; set => Set(value, s => s.Taskbar.Bar.ShowDesktop, (s, v) => s.Taskbar.Bar.ShowDesktop = v, rebuild: false); }

    public string BarStartLabel
    {
        get => B.StartLabel ?? string.Empty;
        set => Set(string.IsNullOrWhiteSpace(value) ? null : value.Trim(), s => s.Taskbar.Bar.StartLabel, (s, v) => s.Taskbar.Bar.StartLabel = v, rebuild: false);
    }

    public IReadOnlyList<BarStartPlacement> BarStartPlacements { get; } = Enum.GetValues<BarStartPlacement>();

    public BarStartPlacement BarStartPlacement
    {
        get => B.StartPlacement;
        set
        {
            Set(value, s => s.Taskbar.Bar.StartPlacement, (s, v) =>
            {
                s.Taskbar.Bar.StartPlacement = v;
                BarItemsEditor.PlaceStart(s.Taskbar.Bar.Items, v);
            }, rebuild: false);
            RebuildBarItems(); // the Start button is part of the list while it stands with the apps
        }
    }

    /// <summary>The icons to choose from; the own picture once there is one.</summary>
    public IReadOnlyList<BarStartIconChoice> BarStartIcons =>
        Enum.GetValues<BarStartIcon>()
            .Where(i => i != BarStartIcon.Custom || B.StartIconFile is not null)
            .Select(i => new BarStartIconChoice(i, i == BarStartIcon.Custom ? B.StartIconFile : null))
            .ToList();

    public BarStartIconChoice? SelectedBarStartIcon
    {
        get => BarStartIcons.FirstOrDefault(i => i.Icon == B.StartIcon);
        set
        {
            if (value is not null) Set(value.Icon, s => s.Taskbar.Bar.StartIcon, (s, v) => s.Taskbar.Bar.StartIcon = v, rebuild: false);
        }
    }

    [RelayCommand]
    private void ChooseStartIcon()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.Get("Set_BarStartIcon_Choose"),
            Filter = $"{Loc.Get("Set_BarStartIcon_Files")}|{Services.StartIconStore.Extensions}",
        };
        if (dialog.ShowDialog() != true) return;
        if (Services.StartIconStore.Import(dialog.FileName) is not { } name)
        {
            System.Windows.MessageBox.Show(Loc.Get("Set_BarStartIcon_Invalid"), Loc.Get("App_Name"), System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }
        SetStartPicture(name, BarStartIcon.Custom);
    }

    public bool HasStartPicture => B.StartIconFile is not null;

    [RelayCommand]
    private void RemoveStartPicture() => SetStartPicture(null, B.StartIcon == BarStartIcon.Custom ? BarStartIcon.Idx : B.StartIcon);

    private void SetStartPicture(string? name, BarStartIcon icon)
    {
        var old = B.StartIconFile;
        B.StartIconFile = name;
        B.StartIcon = icon;
        _app.OnSettingsChanged(rebuildMenu: false);
        if (old != name) Services.StartIconStore.Remove(old);
        OnPropertyChanged(nameof(BarStartIcons));
        OnPropertyChanged(nameof(SelectedBarStartIcon));
        OnPropertyChanged(nameof(HasStartPicture));
    }

    // ------------------------------------------------------------------ app icons of the notification area
    /// <summary>The icons of the running apps, and those on the bar whose app is not running.</summary>
    public ObservableCollection<TrayIconRow> TrayIcons { get; } = new();
    public bool HasTrayIcons => TrayIcons.Count > 0;

    private void OnTrayIconsChanged(object? sender, EventArgs e) => UpdateTrayIcons();

    private void UpdateTrayIcons()
    {
        var running = _app.Bar?.Shell?.AppTrayIcons() ?? [];
        var icons = running.Concat(B.TrayPins.Where(p => running.All(r => r.Pin.Key != p.Key)).Select(p => (p, (ImageSource?)null)))
            .OrderBy(i => i.Item1.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (icons.Select(i => i.Item1.Key).SequenceEqual(TrayIcons.Select(r => r.Key)))
        {
            foreach (var row in TrayIcons) row.Refresh(); // the rows stay, and with them the keyboard focus
            return;
        }
        TrayIcons.Clear();
        foreach (var (pin, icon) in icons) TrayIcons.Add(new TrayIconRow(pin, icon, this));
        OnPropertyChanged(nameof(HasTrayIcons));
    }

    internal bool IsOnBar(TrayPin icon) => TrayPins.Contains(B, icon.Key);
    internal void SetOnBar(TrayPin icon, bool onBar) => _app.Bar?.SetTrayPin(icon, onBar);

    // ------------------------------------------------------------------ pinned apps and groups
    public ObservableCollection<BarItemRow> BarItems { get; } = new();
    public bool HasBarItems => BarItems.Count > 0;

    [ObservableProperty] public partial string BarImportResult { get; set; } = string.Empty;

    private void RebuildBarItems()
    {
        BarItems.Clear();
        foreach (var item in B.Items) BarItems.Add(new BarItemRow(item, this));
        OnPropertyChanged(nameof(HasBarItems));
    }

    internal string TitleOf(BarItem item)
    {
        if (item.Kind == BarItemKind.Start) return Loc.Get("Bar_Start");
        if (item.Kind == BarItemKind.Group) return item.Title ?? Loc.Get("Default_GroupName");
        return item.Title
               ?? _app.Services.Catalog.Find(item.AppId)?.Name
               ?? (item.Path is null ? item.AppId : Path.GetFileNameWithoutExtension(item.Path))
               ?? "?";
    }

    internal void RemoveBarItem(BarItem item)
    {
        BarItemsEditor.Remove(B.Items, item.Id);
        BarItemsChanged();
    }

    internal void UngroupBarItem(BarItem group)
    {
        BarItemsEditor.Ungroup(B.Items, group.Id);
        BarItemsChanged();
    }

    internal void MoveBarItem(BarItem item, int delta)
    {
        var list = BarItemsEditor.Find(B.Items, item.Id, out var group) is null ? null : group?.Children ?? B.Items;
        if (list is null) return;
        var index = list.IndexOf(item);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= list.Count) return;
        (list[index], list[target]) = (list[target], list[index]);
        BarItemsChanged();
    }

    private void BarItemsChanged()
    {
        _app.OnSettingsChanged(rebuildMenu: false);
        RebuildBarItems();
    }

    [RelayCommand]
    private void ImportBarPins()
    {
        var added = _app.Bar?.ImportWindowsPins() ?? 0;
        BarImportResult = Loc.Format("Set_BarImported", added);
        RebuildBarItems();
    }
}

/// <summary>A Start icon to choose from.</summary>
public sealed record BarStartIconChoice(BarStartIcon Icon, string? File)
{
    public string Name => Loc.Get("BarStartIcon_" + Icon);
    public override string ToString() => Name; // read by screen readers
}

/// <summary>An app icon of the notification area: on the bar or in the small window.</summary>
public sealed class TrayIconRow(TrayPin pin, ImageSource? icon, SettingsViewModel owner) : ObservableObject
{
    internal string Key => pin.Key;
    public string Name => pin.Name;
    public ImageSource? Icon => icon;
    public bool IsOnBar { get => owner.IsOnBar(pin); set => owner.SetOnBar(pin, value); }
    internal void Refresh() => OnPropertyChanged(nameof(IsOnBar));
}

/// <summary>A pinned app or group in the list on the taskbar page.</summary>
public sealed partial class BarItemRow(BarItem item, SettingsViewModel owner) : ObservableObject
{
    public string Title => owner.TitleOf(item);
    public bool IsGroup => item.Kind == BarItemKind.Group;
    /// <summary>The Start button is only moved here; its own switch hides it.</summary>
    public bool CanRemove => item.Kind != BarItemKind.Start;
    public string Glyph => IsGroup ? "" : "";
    public string? Color => item.Color;
    public IReadOnlyList<BarItemRow> Children { get; } =
        item.Children?.Select(c => new BarItemRow(c, owner)).ToList() ?? (IReadOnlyList<BarItemRow>)Array.Empty<BarItemRow>();

    [RelayCommand] private void Remove() => owner.RemoveBarItem(item);
    [RelayCommand] private void Ungroup() => owner.UngroupBarItem(item);
    [RelayCommand] private void MoveUp() => owner.MoveBarItem(item, -1);
    [RelayCommand] private void MoveDown() => owner.MoveBarItem(item, 1);
}
