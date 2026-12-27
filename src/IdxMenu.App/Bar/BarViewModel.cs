using System.Collections.ObjectModel;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Bar;

/// <summary>The content of the IDX bar on one monitor (bound by the start, apps and tray islands).</summary>
public sealed partial class BarViewModel : ObservableObject, IDragDropHost
{
    public BarViewModel(BarController bar, BarMonitor monitor, BarRole role)
    {
        Role = role;
        Bar = bar;
        Monitor = monitor;
    }

    public BarController Bar { get; }
    public BarMonitor Monitor { get; }
    public TrayViewModel? Tray => Bar.Tray;
    public ObservableCollection<BarButtonViewModel> Items { get; } = new();

    public BarSettings Settings => Bar.Settings;
    public BarRole Role { get; }
    public BarEdge Edge => Role == BarRole.TopBar ? BarEdge.Top : Settings.AppsEdge();
    /// <summary>Of the visible bar (DIP).</summary>
    public double Thickness => Math.Max(24, Role == BarRole.TopBar ? Settings.TopBarSize : Settings.Size);
    /// <summary>An app of the dock is being started: its symbol jumps.</summary>
    internal event EventHandler? StartingApp;

    internal void ShowStarting(BarButtonViewModel app)
    {
        if (StartingApp is null || (!Items.Contains(app) && !Items.Any(i => i.Children.Contains(app)))) return;
        app.BeginJump();
        StartingApp.Invoke(this, EventArgs.Empty);
    }

    /// <summary>What the bar looks like at the moment, for its small popups.</summary>
    internal Core.Taskbar.TaskbarLook? Look { get; set; }
    internal System.Windows.Media.Color PopupColor => Look is { } l ? System.Windows.Media.Color.FromArgb(l.A, l.R, l.G, l.B) : default;
    internal double PopupRadius => Settings.Dock
        ? BarPills.DockRadius(Thickness, Settings.PillRoundness)
        : Settings.HasPills() ? BarPills.Radius(Thickness, 1, Settings.PillRoundness)
        : BarFloating.Gap;

    /// <summary>The visible bar on the screen, in pixels.</summary>
    internal Platform.Interop.ScreenRect Bounds { get; set; }

    /// <summary>Name of the program in use, for the slim bar at the top.</summary>
    [ObservableProperty] public partial string? ActiveApp { get; set; }
    /// <summary>The maximized window whose title bar is on the slim bar at the top; zero = none.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasWindow))] public partial IntPtr Window { get; set; }
    public bool HasWindow => Window != IntPtr.Zero;
    [RelayCommand] private void MinimizeWindow() => TitleBars.Minimize(Window);
    [RelayCommand] private void RestoreWindow() => Bar.UnmaximizeWindow(Window);
    [RelayCommand] private void CloseWindow() => TitleBars.Close(Window);
    public Orientation Orientation => Edge is BarEdge.Left or BarEdge.Right ? Orientation.Vertical : Orientation.Horizontal;
    public bool IsVertical => Orientation == Orientation.Vertical;
    /// <summary>The start menu is open on this monitor: its button stays highlighted.</summary>
    [ObservableProperty] public partial bool IsStartOpen { get; set; }
    /// <summary>The own quick settings are open on this monitor.</summary>
    [ObservableProperty] public partial bool IsQuickSettingsOpen { get; set; }
    [ObservableProperty] public partial bool IsCalendarOpen { get; set; }
    /// <summary>Tooltips open towards the middle of the screen, so they never cover the bar.</summary>
    public PlacementMode ToolTipSide => Edge switch
    {
        BarEdge.Top => PlacementMode.Bottom,
        BarEdge.Left => PlacementMode.Right,
        BarEdge.Right => PlacementMode.Left,
        _ => PlacementMode.Top,
    };
    /// <summary>Arrow of the hidden icons, pointing to where they open.</summary>
    public string OverflowGlyph => Edge switch
    {
        BarEdge.Top => "\uE70D",
        BarEdge.Left => "\uE76C",
        BarEdge.Right => "\uE76B",
        _ => "\uE70E",
    };
    /// <summary>Square button size in DIP (bar thickness minus a little air).</summary>
    public double ButtonSize => Math.Max(24, Thickness - 8);
    public double IconSize => Role == BarRole.TopBar ? Math.Min(18, Settings.IconSize) : Settings.IconSize;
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

    public bool AnimatesDrag => Bar.Services.Settings.Appearance.Animations;
    public bool FloatsDrag => Bar.Services.Settings.Appearance.MakingRoom;

    public void DragStarts() => Bar.HidePreview();

    public void Place(object dragged, object neighbor, bool after)
    {
        if (dragged is BarButtonViewModel d && neighbor is BarButtonViewModel n) Bar.Place(d, n, after);
    }

    public void Drop(object dragged, object? target, bool intoTarget, string? zone)
    {
        if (dragged is BarButtonViewModel d) Bar.Drop(d, target as BarButtonViewModel, intoTarget);
    }
}
