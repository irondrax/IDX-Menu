using System.Collections.ObjectModel;
using System.Windows.Controls;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Bar;

/// <summary>The content of the IDX bar on one monitor (bound by the start, apps and tray islands).</summary>
public sealed class BarViewModel : IDragDropHost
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
