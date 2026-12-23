using System.Collections;
using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.Core.Localization;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Bar;

/// <summary>Clock, system status and notification area icons – shared by the tray islands of all monitors.</summary>
public sealed partial class TrayViewModel : ObservableObject, IDisposable
{
    private readonly BarController _bar;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _status;

    public TrayViewModel(BarController bar, Dispatcher dispatcher)
    {
        _bar = bar;
        _clock = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        _clock.Tick += (_, _) => UpdateClock();
        _status = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(5) };
        _status.Tick += (_, _) => UpdateStatus();
        UpdateClock();
        UpdateStatus();
        _status.Start();
    }

    [ObservableProperty] public partial string Time { get; private set; } = string.Empty;
    [ObservableProperty] public partial string Date { get; private set; } = string.Empty;
    [ObservableProperty] public partial string LongDate { get; private set; } = string.Empty;
    /// <summary>Day and month only, for the narrow clock of a bar on the left or right.</summary>
    [ObservableProperty] public partial string ShortDate { get; private set; } = string.Empty;
    [ObservableProperty] public partial string NetworkGlyph { get; private set; } = "";
    [ObservableProperty] public partial string VolumeGlyph { get; private set; } = "";
    [ObservableProperty] public partial string? BatteryGlyph { get; private set; }
    [ObservableProperty] public partial string? BatteryText { get; private set; }

    /// <summary>The volume glyph (Volume0..Volume2) shows fewer sound waves than the full one.</summary>
    public bool IsVolumePartial => VolumeGlyph is "\uE992" or "\uE993" or "\uE994";
    public bool HasBattery => BatteryGlyph is not null;
    public IEnumerable? PinnedIcons => _bar.Shell?.PinnedTrayIcons;
    public IEnumerable? HiddenIcons => _bar.Shell?.HiddenTrayIcons;
    public bool ShowTrayIcons => _bar.Settings.ShowTrayIcons;
    public bool ShowSystemIcons => _bar.Settings.ShowSystemIcons;
    public bool ShowClock => _bar.Settings.ShowClock;
    public bool ShowDate => _bar.Settings.ShowDate && _bar.Settings.ShowClock;

    /// <summary>Settings or the shell changed.</summary>
    public void Refresh()
    {
        if (_bar.Shell is { } shell) shell.HideStatusIcons = ShowSystemIcons; // never the same symbol twice
        OnPropertyChanged(nameof(PinnedIcons));
        OnPropertyChanged(nameof(HiddenIcons));
        OnPropertyChanged(nameof(ShowTrayIcons));
        OnPropertyChanged(nameof(ShowSystemIcons));
        OnPropertyChanged(nameof(ShowClock));
        OnPropertyChanged(nameof(ShowDate));
        UpdateClock();
        UpdateStatus();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        var culture = CultureInfo.CurrentCulture;
        Time = now.ToString(culture.DateTimeFormat.ShortTimePattern, culture);
        Date = now.ToString(culture.DateTimeFormat.ShortDatePattern, culture);
        LongDate = now.ToString(culture.DateTimeFormat.LongDatePattern, culture);
        ShortDate = now.ToString(Core.Taskbar.Bar.DatePatterns.WithoutYear(culture.DateTimeFormat.ShortDatePattern), culture);
        // Next tick right after the minute changes.
        _clock.Stop();
        _clock.Interval = TimeSpan.FromMilliseconds(60_000 - now.Second * 1000 - now.Millisecond + 50);
        _clock.Start();
    }

    private void UpdateStatus()
    {
        var s = SystemStatus.Read();
        NetworkGlyph = s.NetworkGlyph;
        VolumeGlyph = s.VolumeGlyph;
        BatteryGlyph = s.BatteryGlyph;
        BatteryText = s.BatteryGlyph is null ? null : Loc.Format(s.Charging ? "Bar_BatteryCharging" : "Bar_Battery", s.BatteryPercent);
        OnPropertyChanged(nameof(HasBattery));
        OnPropertyChanged(nameof(IsVolumePartial));
    }

    [RelayCommand] private static void OpenQuickSettings() => BarShell.ShowQuickSettings();
    [RelayCommand] private static void OpenNotifications() => BarShell.ShowNotifications();

    public void Dispose()
    {
        _clock.Stop();
        _status.Stop();
    }
}
