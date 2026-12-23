using System.Collections;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Services;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Calendars;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Bar;

/// <summary>What the bar shows of the next appointment, or today when there is none.</summary>
/// <param name="Day">Day of the month.</param>
/// <param name="Text">Time, minutes until it begins, or the weekday of an all-day one.</param>
/// <param name="Weekday">Above the time unless it is today, or the time would be taken for one of today.</param>
/// <param name="Details">Title, time and place: only in the tooltip, where nobody else reads them by chance.</param>
public sealed record BarAppointment(string Day, string? Weekday, string Text, string Details, Brush Color, DateTime Date);

/// <summary>Clock, system status and notification area icons – shared by the tray islands of all monitors.</summary>
public sealed partial class TrayViewModel : ObservableObject, IDisposable
{
    private readonly BarController _bar;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _status;
    private readonly Dispatcher _dispatcher;
    private readonly AudioVolume _volume = new();
    private bool _readingNetwork;
    private bool _networkChanged;
    private bool _disposed;

    public TrayViewModel(BarController bar, Dispatcher dispatcher)
    {
        _bar = bar;
        _dispatcher = dispatcher;
        _clock = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        _clock.Tick += (_, _) => UpdateClock();
        _status = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(5) };
        _status.Tick += (_, _) => UpdateStatus();
        _volume.Changed += OnVolumeChanged;
        UpdateClock();
        UpdateStatus();
        bar.Services.Calendar.Changed += OnCalendarChanged;
        _status.Start();
        // Plugging in a cable or losing the Wi-Fi shows right away; whether there is internet Windows finds out a bit later.
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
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

    /// <summary>The next appointment; null when it is not wanted or no calendar is connected.</summary>
    [ObservableProperty] public partial BarAppointment? Appointment { get; private set; }

    /// <summary>The volume glyph (Volume0..Volume2) shows fewer sound waves than the full one.</summary>
    public bool IsVolumePartial => VolumeSymbol.IsPartial(VolumeGlyph);
    [ObservableProperty] public partial string? VolumeText { get; private set; }
    /// <summary>The connection in words, for the tooltip.</summary>
    [ObservableProperty] public partial string? NetworkText { get; private set; }
    public bool HasBattery => BatteryGlyph is not null;
    public IEnumerable? PinnedIcons => _bar.Shell?.PinnedTrayIcons;
    public IEnumerable? HiddenIcons => _bar.Shell?.HiddenTrayIcons;
    public bool ShowTrayIcons => _bar.Settings.ShowTrayIcons;
    public bool ShowSystemIcons => _bar.Settings.ShowSystemIcons;
    public bool ShowClock => _bar.Settings.ShowClock;
    public bool ShowDate => _bar.Settings.ShowDate && _bar.Settings.ShowClock;

    /// <summary>An icon was dragged onto the bar or into the small window.</summary>
    public void Move(object? icon, bool onBar)
    {
        if (BarShell.PinOf(icon) is { } pin) _bar.SetTrayPin(pin, onBar);
    }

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
        ShortDate = now.ToString(DatePatterns.WithoutYear(culture.DateTimeFormat.ShortDatePattern), culture);
        UpdateAppointment();
        // Next tick right after the minute changes.
        _clock.Stop();
        _clock.Interval = TimeSpan.FromMilliseconds(60_000 - now.Second * 1000 - now.Millisecond + 50);
        _clock.Start();
    }

    private void OnCalendarChanged(object? sender, EventArgs e) => UpdateAppointment();

    /// <summary>Every minute, and when a calendar or the setting changed.</summary>
    internal void UpdateAppointment()
    {
        var calendar = _bar.Services.Calendar;
        var now = DateTime.Now;
        Appointment = !_bar.Settings.ShowNextAppointment || !calendar.IsConnected ? null
            : NextAppointment.Find(calendar.Between(now.AddMinutes(-15), now.AddDays(NextAppointment.Days)), now) is { } next ? Describe(next, now)
            : Today(now);
    }

    /// <summary>Nothing is coming up: a gray sheet of today.</summary>
    public static BarAppointment Today(DateTime now) => new(now.Day.ToString(CultureInfo.CurrentCulture), null, now.ToString("ddd", CultureInfo.CurrentCulture),
        Loc.Format("Cal_NoneSoon", NextAppointment.Days), CalendarViewModel.BrushOf(null), now.Date);

    public static BarAppointment Describe(Appointment a, DateTime now)
    {
        var culture = CultureInfo.CurrentCulture;
        var date = a.Start < now.Date ? now.Date : a.Start.Date; // an all-day one that began earlier
        var weekday = date.ToString("ddd", culture);
        var text = NextAppointment.MinutesUntil(a, now) switch
        {
            0 => Loc.Get("Cal_Now"),
            { } minutes => Loc.Format("Cal_InMinutes", minutes),
            _ when date == now.Date => a.IsAllDay ? Loc.Get("Cal_Today") : a.Start.ToString("t", culture),
            _ => a.IsAllDay ? weekday : a.Start.ToString("t", culture),
        };
        var lines = new[] { CalendarService.TitleOf(a).ReplaceLineEndings(" "), CalendarService.When(a.IsAllDay ? a with { Start = date } : a, now), a.Location?.ReplaceLineEndings(", ") };
        return new BarAppointment(date.Day.ToString(culture), date == now.Date || a.IsAllDay ? null : weekday, text, string.Join("\n", lines.Where(l => !string.IsNullOrEmpty(l))), CalendarViewModel.BrushOf(a.Color), date);
    }

    private void UpdateStatus()
    {
        var s = SystemStatus.Read();
        UpdateNetwork();
        UpdateVolume(); // also finds a new playback device
        BatteryGlyph = s.BatteryGlyph;
        BatteryText = s.BatteryGlyph is null ? null : Loc.Format(s.Charging ? "Bar_BatteryCharging" : "Bar_Battery", s.BatteryPercent);
        OnPropertyChanged(nameof(HasBattery));
    }

    private void OnVolumeChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(UpdateVolume);

    private void UpdateVolume()
    {
        if (_disposed) return;
        var (percent, muted) = _volume.Read();
        VolumeGlyph = VolumeSymbol.Glyph(percent, muted);
        VolumeText = percent is null ? Loc.Get("Bar_VolumeNone") : muted ? Loc.Get("Bar_VolumeMuted") : Loc.Format("Bar_Volume", percent);
        OnPropertyChanged(nameof(IsVolumePartial));
    }

    private void OnNetworkChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(UpdateNetwork);

    private async void UpdateNetwork()
    {
        if (_disposed) return;
        if (_readingNetwork)
        {
            _networkChanged = true;
            return;
        }
        _readingNetwork = true;
        try
        {
            do
            {
                _networkChanged = false;
                var state = await Task.Run(NetworkStatus.Read);
                NetworkGlyph = NetworkSymbol.Glyph(state.Link, state.Internet);
                var name = Loc.Get("Bar_Network_" + state.Link);
                NetworkText = state.Internet || state.Link == NetworkLink.None ? name : Loc.Format("Bar_Network_NoInternet", name);
            }
            while (_networkChanged && !_disposed);
        }
        finally
        {
            _readingNetwork = false;
        }
    }

    [RelayCommand] private void OpenQuickSettings() => _bar.ToggleQuickSettings();
    [RelayCommand] private void OpenNotifications() => _bar.ToggleCalendar();

    public void Dispose()
    {
        _disposed = true;
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        _bar.Services.Calendar.Changed -= OnCalendarChanged;
        _volume.Changed -= OnVolumeChanged;
        _volume.Dispose();
        _clock.Stop();
        _status.Stop();
    }
}
