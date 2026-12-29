using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Bar;

/// <summary>One app button, a named group pill or the Start button between the apps on the IDX bar.</summary>
public sealed partial class BarButtonViewModel : ObservableObject
{
    private readonly BarController _bar;
    private string? _iconSource;
    private int _iconPixels;

    public BarButtonViewModel(BarController bar, BarEntry entry, BarButtonViewModel? group)
    {
        _bar = bar;
        Group = group;
        Entry = entry;
        Update(entry);
    }

    public BarEntry Entry { get; private set; }
    public string Key => Entry.Key;
    /// <summary>The group pill this button sits in (null at the top level).</summary>
    public BarButtonViewModel? Group { get; }

    public bool IsGroup => Entry.Kind == BarEntryKind.Group;
    public bool IsApp => Entry.Kind == BarEntryKind.App;
    public bool IsStart => Entry.Kind == BarEntryKind.Start;
    public bool IsPinned => Entry.IsPinned;
    public bool InGroup => Group is not null;
    public BarItem? Pin => Entry.Pin;
    public IReadOnlyList<RunningWindow> Windows => Entry.Windows;

    public ObservableCollection<BarButtonViewModel> Children { get; } = new();

    [ObservableProperty] public partial string Title { get; private set; } = string.Empty;
    [ObservableProperty] public partial ImageSource? Icon { get; private set; }
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial bool IsActive { get; private set; }
    [ObservableProperty] public partial bool IsFlashing { get; private set; }
    /// <summary>Of its windows.</summary>
    [ObservableProperty] public partial WindowProgress Progress { get; private set; }
    [ObservableProperty] public partial int WindowCount { get; private set; }
    [ObservableProperty] public partial Brush GroupBrush { get; private set; } = Brushes.Transparent;
    [ObservableProperty] public partial Brush GroupBackground { get; private set; } = Brushes.Transparent;

    /// <summary>Line, area or frame that shows whether the app is active, open or closed.</summary>
    [ObservableProperty] public partial BarMark Mark { get; private set; }

    public double ButtonSize => Math.Max(24, _bar.Settings.Size - 8);
    public double IconSize => _bar.Settings.IconSize;
    /// <summary>Widest a group may get on a vertical bar: one button and the border.</summary>
    public double GroupWidth => Math.Max(ButtonSize, IconSize + 12) + 2;
    public bool ShowTitle => IsApp && _bar.Settings.ShowTitles && !IsVertical; // no room beside the icon on a vertical bar
    public bool IsVertical => _bar.Settings.AppsEdge() is BarEdge.Left or BarEdge.Right;
    public bool IsLeftEdge => _bar.Settings.AppsEdge() == BarEdge.Left;
    public string ToolTip => WindowCount > 1 ? $"{Title}\n{Loc.Format("Bar_Windows", WindowCount)}" : Title;

    /// <summary>Text beside the button; the preview of an open window says it already.</summary>
    public string? HoverText => _bar.Settings.Previews && WindowCount > 0 ? null : ToolTip;

    /// <summary>Groups of the bar this app could be moved to (context menu).</summary>
    public IReadOnlyList<BarGroupChoice> GroupChoices => _bar.GroupChoices(this);
    public bool HasGroupChoices => GroupChoices.Count > 0;
    public IReadOnlyList<BarColorChoice> ColorChoices => BarColorChoice.All(this);

    // ------------------------------------------------------------------ jumping while the app starts (dock)
    private System.Diagnostics.Stopwatch? _starting;
    private double? _startedAfter;

    internal void BeginJump()
    {
        _starting = System.Diagnostics.Stopwatch.StartNew();
        _startedAfter = null;
    }

    /// <summary>How high the symbol is (0..1); null when the app is not being started.</summary>
    internal double? Jump()
    {
        if (_starting is null) return null;
        var now = _starting.Elapsed.TotalSeconds;
        if (IsRunning) _startedAfter ??= now;
        if (!DockWave.HasLanded(now, _startedAfter)) return DockWave.Jump(now, _startedAfter);
        _starting = null;
        return null;
    }

    public void Update(BarEntry entry)
    {
        Entry = entry;
        Title = entry.Kind switch
        {
            BarEntryKind.Group => entry.Pin?.Title ?? Loc.Get("Default_GroupName"),
            BarEntryKind.Start => Loc.Get("Bar_Start"),
            _ => _bar.TitleOf(entry),
        };
        IsRunning = entry.IsRunning;
        IsActive = entry.IsActive;
        IsFlashing = entry.Windows.Any(w => w.IsFlashing) || entry.Children.Any(c => c.Windows.Any(w => w.IsFlashing));
        WindowCount = entry.Windows.Count;
        Mark = BarMark.For(_bar.Settings, WindowCount, IsActive);
        UpdateProgress();

        if (IsGroup)
        {
            var color = _bar.GroupColor(entry.Pin?.Color);
            // New brushes draw the group again, and this runs on every title change of a window.
            if (GroupBrush is not SolidColorBrush { Color: var shown } || shown != color)
            {
                GroupBrush = Frozen(new SolidColorBrush(color));
                GroupBackground = Frozen(new SolidColorBrush(Color.FromArgb(0x33, color.R, color.G, color.B)));
            }
            SyncChildren(entry.Children);
        }
        else if (IsApp)
        {
            LoadIcon(entry);
        }

        OnPropertyChanged(nameof(IsPinned));
        OnPropertyChanged(nameof(ToolTip));
        OnPropertyChanged(nameof(HoverText));
        OnPropertyChanged(nameof(ShowTitle));
        OnPropertyChanged(nameof(Pin));
        OnPropertyChanged(nameof(Windows));
    }

    internal void UpdateProgress() => Progress = WindowProgress.Of(Windows.Select(w => _bar.ProgressOf(w.Handle)));

    private void SyncChildren(IReadOnlyList<BarEntry> entries) => Sync(_bar, Children, entries, this);

    /// <summary>
    /// Brings a list of buttons in line with the entries. Buttons whose key is unchanged stay in place: this runs on
    /// every window title change, and clearing the list would redraw all of them each time.
    /// </summary>
    internal static void Sync(BarController bar, ObservableCollection<BarButtonViewModel> items, IReadOnlyList<BarEntry> entries, BarButtonViewModel? group)
    {
        var old = items.ToDictionary(i => i.Key);
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (old.Remove(e.Key, out var vm)) vm.Update(e);
            else vm = new BarButtonViewModel(bar, e, group);

            var current = items.IndexOf(vm);
            if (current < 0) items.Insert(i, vm);
            else if (current != i) items.Move(current, i);
        }
        while (items.Count > entries.Count) items.RemoveAt(items.Count - 1);
    }

    private void LoadIcon(BarEntry entry)
    {
        var (source, pixels) = _bar.IconSourceOf(entry);
        if (source is null)
        {
            // Not in the app catalog: the window's own icon.
            Icon = entry.Windows.Count > 0 ? _bar.WindowIcon(entry.Windows[0].Handle) : null;
            _iconSource = null;
            return;
        }
        if (source == _iconSource && pixels == _iconPixels && Icon is not null) return;
        _iconSource = source;
        _iconPixels = pixels;
        var cached = _bar.Icons.TryGet(source, pixels);
        if (cached is not null)
        {
            Icon = cached;
            return;
        }
        var dispatcher = Application.Current.Dispatcher;
        _bar.Icons.GetAsync(source, pixels).ContinueWith(t =>
        {
            if (!t.IsCompletedSuccessfully) return;
            dispatcher.BeginInvoke(() =>
            {
                if (_iconSource != source) return;
                Icon = t.Result ?? (Entry.Windows.Count > 0 ? _bar.WindowIcon(Entry.Windows[0].Handle) : null);
            });
        }, TaskScheduler.Default);
    }

    private static Brush Frozen(Brush b)
    {
        b.Freeze();
        return b;
    }

    // ------------------------------------------------------------------ commands
    [RelayCommand] private void Click() => _bar.Click(this);
    [RelayCommand] private void Launch() => _bar.Launch(this);
    [RelayCommand] private void TogglePin() => _bar.TogglePin(this);
    [RelayCommand] private void NewGroup() => _bar.NewGroup(this);
    [RelayCommand] private void AddToGroup(BarGroupChoice choice) => _bar.AddToGroup(this, choice.GroupId);
    [RelayCommand] private void RemoveFromGroup() => _bar.RemoveFromGroup(this);
    [RelayCommand] private void RenameGroup() => _bar.RenameGroup(this);
    [RelayCommand] private void SetColor(BarColorChoice choice) => _bar.SetGroupColor(this, choice.Hex);
    [RelayCommand] private void Ungroup() => _bar.Ungroup(this);
    [RelayCommand] private void CloseWindows() => _bar.CloseWindows(this);
}

/// <summary>A target group in the "Add to group" context menu.</summary>
public sealed record BarGroupChoice(string GroupId, string Title, BarButtonViewModel Owner);

/// <summary>One color swatch in the "Group color" context menu.</summary>
public sealed record BarColorChoice(string? Hex, Brush Brush, string Name, BarButtonViewModel Owner)
{
    /// <summary>The swatches offered for groups (null = accent color); Name is a resource key.</summary>
    public static readonly (string? Hex, string Name)[] Palette =
    [
        (null, "Color_Accent"), ("#3478F6", "Color_Blue"), ("#30B0C7", "Color_Teal"), ("#34C759", "Color_Green"),
        ("#FFCC00", "Color_Yellow"), ("#FF9500", "Color_Orange"), ("#FF3B30", "Color_Red"), ("#FF2D55", "Color_Pink"),
        ("#AF52DE", "Color_Purple"), ("#8E8E93", "Color_Gray"),
    ];

    public static IReadOnlyList<BarColorChoice> All(BarButtonViewModel owner) => Palette
        .Select(p => new BarColorChoice(p.Hex, Swatch(p.Hex), Loc.Get(p.Name), owner))
        .ToList();

    private static Brush Swatch(string? hex)
    {
        if (hex is null || !ColorUtil.TryParse(hex, out var c))
            return (Application.Current.TryFindResource("Accent") as Brush) ?? Brushes.SteelBlue;
        var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        b.Freeze();
        return b;
    }
}
