using System.Collections.ObjectModel;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CommunityToolkit.Mvvm.ComponentModel;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Bar;

/// <summary>The content of the IDX bar on one monitor (bound by the start, apps and tray islands).</summary>
public sealed partial class BarViewModel : ObservableObject, IDragDropHost
{
    public BarViewModel(BarController bar, BarMonitor monitor)
    {
        Bar = bar;
        Monitor = monitor;
    }

    public BarController Bar { get; }
    public BarMonitor Monitor { get; }
    public TrayViewModel? Tray => Bar.Tray;
    public ObservableCollection<BarButtonViewModel> Items { get; } = new();

    public BarSettings Settings => Bar.Settings;
    public Orientation Orientation => Settings.Edge is BarEdge.Left or BarEdge.Right ? Orientation.Vertical : Orientation.Horizontal;
    public bool IsVertical => Orientation == Orientation.Vertical;
    /// <summary>The start menu is open on this monitor: its button stays highlighted.</summary>
    [ObservableProperty] public partial bool IsStartOpen { get; set; }
    /// <summary>The own quick settings are open on this monitor.</summary>
    [ObservableProperty] public partial bool IsQuickSettingsOpen { get; set; }
    /// <summary>The own calendar was opened with the clock, or with the appointment at the beginning of the bar.</summary>
    [ObservableProperty] public partial bool IsCalendarOpen { get; set; }
    [ObservableProperty] public partial bool IsAppointmentOpen { get; set; }
    /// <summary>Tooltips open towards the middle of the screen, so they never cover the bar.</summary>
    public PlacementMode ToolTipSide => Settings.Edge switch
    {
        BarEdge.Top => PlacementMode.Bottom,
        BarEdge.Left => PlacementMode.Right,
        BarEdge.Right => PlacementMode.Left,
        _ => PlacementMode.Top,
    };
    /// <summary>Arrow of the hidden icons, pointing to where they open.</summary>
    public string OverflowGlyph => Settings.Edge switch
    {
        BarEdge.Top => "\uE70D",
        BarEdge.Left => "\uE76C",
        BarEdge.Right => "\uE76B",
        _ => "\uE70E",
    };
    /// <summary>Square button size in DIP (bar thickness minus a little air).</summary>
    public double ButtonSize => Math.Max(24, Settings.Size - 8);
    public double IconSize => Settings.IconSize;
    public BarStartIcon StartIcon => Settings.StartIcon;
    public string? StartIconFile => Settings.StartIconFile;
    public string? StartLabel => Settings.StartLabel;
    public bool HasStartLabel => !string.IsNullOrWhiteSpace(Settings.StartLabel) && !IsVertical;

    /// <summary>Replaces the buttons, keeping view models whose key did not change.</summary>
    public void Update(IReadOnlyList<BarEntry> entries) => BarButtonViewModel.Sync(Bar, Items, entries, group: null);

    public bool CanDrop(object dragged, object? target) =>
        dragged is BarButtonViewModel d && !ReferenceEquals(d, target)
        && !(d.IsGroup && target is BarButtonViewModel { InGroup: true } t && ReferenceEquals(t.Group, d));

    public bool CanMerge(object dragged, object? target) =>
        dragged is BarButtonViewModel { IsApp: true } d && !ReferenceEquals(d, target)
        && target is BarButtonViewModel t && (t.IsGroup ? !ReferenceEquals(d.Group, t) : t.IsApp && !t.InGroup);

    public void Drop(object dragged, object? target, bool intoTarget, string? zone)
    {
        if (dragged is BarButtonViewModel d) Bar.Drop(d, target as BarButtonViewModel, intoTarget);
    }
}
