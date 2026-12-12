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
    /// <summary>Square button size in DIP (bar thickness minus a little air).</summary>
    public double ButtonSize => Math.Max(24, Settings.Size - 8);
    public double IconSize => Settings.IconSize;
    public bool ShowStart => Settings.ShowStartButton;
    public string? StartLabel => Settings.StartLabel;
    public bool HasStartLabel => !string.IsNullOrWhiteSpace(Settings.StartLabel) && !IsVertical;

    /// <summary>Replaces the buttons, keeping view models whose key did not change.</summary>
    public void Update(IReadOnlyList<BarEntry> entries)
    {
        var old = Items.ToDictionary(i => i.Key);
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (old.Remove(e.Key, out var vm)) vm.Update(e);
            else vm = new BarButtonViewModel(Bar, e, null);

            var current = Items.IndexOf(vm);
            if (current < 0) Items.Insert(i, vm);
            else if (current != i) Items.Move(current, i);
        }
        while (Items.Count > entries.Count) Items.RemoveAt(Items.Count - 1);
    }

    public bool CanDrop(object dragged, object? target) =>
        dragged is BarButtonViewModel d && !ReferenceEquals(d, target)
        && !(d.IsGroup && target is BarButtonViewModel { InGroup: true } t && ReferenceEquals(t.Group, d));

    public void Drop(object dragged, object? target, bool intoTarget, string? zone)
    {
        if (dragged is BarButtonViewModel d) Bar.Drop(d, target as BarButtonViewModel, intoTarget);
    }
}
