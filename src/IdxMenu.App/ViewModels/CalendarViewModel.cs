using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Services;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Calendars;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Controls;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.ViewModels;

/// <summary>One of the 42 fields of the month.</summary>
public sealed partial class CalendarDay : ObservableObject
{
    public DateTime Date { get; set; }
    [ObservableProperty] public partial string Number { get; set; } = string.Empty;
    /// <summary>The whole date, for screen readers.</summary>
    [ObservableProperty] public partial string Name { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsOtherMonth { get; set; }
    [ObservableProperty] public partial bool IsToday { get; set; }
    [ObservableProperty] public partial bool IsSelected { get; set; }
    /// <summary>Colors of the calendars with an appointment on this day.</summary>
    [ObservableProperty] public partial IReadOnlyList<Brush> Marks { get; set; } = [];
}

public sealed record AppointmentItem(string Time, string Title, string? Location, bool IsPast, Brush Color);

public sealed partial class NotificationItem(WindowsNotification notification, string time) : ObservableObject
{
    public WindowsNotification Source { get; } = notification;
    public string AppName => Source.AppName;
    public string Title => Source.Title;
    public string? Text => Source.Text.Length > 0 ? Source.Text : null;
    public string Time { get; } = time;
    [ObservableProperty] public partial ImageSource? Icon { get; set; }
}

/// <summary>IDX-Menu's own notifications and calendar (see <see cref="BarSettings.OwnCalendar"/>).</summary>
public sealed partial class CalendarViewModel : ObservableObject, IBarPopupContent
{
    private readonly CalendarService _calendar;
    private readonly IconCache _icons;
    private readonly Func<BarSettings> _settings;
    private readonly Dictionary<string, Brush> _brushes = [];
    private bool _isOpen;
    private readonly Action _openSettings;
    private readonly DispatcherTimer _clock, _notificationTimer;
    private DateTime _month, _selected, _today;
    private bool _readingNotifications, _readingQuiet;

    public CalendarViewModel(Dispatcher dispatcher, CalendarService calendar, IconCache icons, Func<BarSettings> settings, Action openSettings)
    {
        _calendar = calendar;
        _icons = icons;
        _settings = settings;
        _openSettings = openSettings;
        _clock = new DispatcherTimer(DispatcherPriority.Normal, dispatcher);
        _clock.Tick += (_, _) => UpdateClock();
        _notificationTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(3) };
        _notificationTimer.Tick += (_, _) => _ = ReadNotificationsAsync();
        Days = Enumerable.Range(0, 42).Select(_ => new CalendarDay()).ToList();
        _calendar.Changed += OnCalendarChanged;
        Show(DateTime.Today);
    }

    public event EventHandler? CloseRequested;
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private DateTime? _startDay;
    private bool _atBeginning;

    /// <summary>For the next time the window opens.</summary>
    /// <param name="day">The day to show; null = today.</param>
    /// <param name="atBeginning">The window opens at the beginning of the bar.</param>
    public void StartAt(DateTime? day, bool atBeginning) => (_startDay, _atBeginning) = (day, atBeginning);

    public Task OpenAsync()
    {
        IsAdding = false;
        OnPropertyChanged(nameof(IsBarOnTop));
        OnPropertyChanged(nameof(Mark));
        OnPropertyChanged(nameof(MarkSize));
        Show(_startDay ?? DateTime.Today);
        UpdateClock();
        _ = _calendar.RefreshIfOlderAsync(TimeSpan.FromMinutes(1));
        _ = ReadQuietAsync();
        return ReadNotificationsAsync();
    }

    public bool IsOpen
    {
        set
        {
            _isOpen = value;
            _notificationTimer.IsEnabled = value;
            if (!value) _clock.Stop();
        }
    }

    /// <summary>The month is always next to the bar, so it stays in place while the lists above it grow.</summary>
    public bool IsBarOnTop => _settings().Edge is var edge && (edge == BarEdge.Top || (_atBeginning && edge is (BarEdge.Left or BarEdge.Right)));

    public CalendarMark Mark => _settings().CalendarMark;
    public int MarkSize => _settings().CalendarMarkSize;

    public static Brush BrushOf(string? hex)
    {
        var brush = new SolidColorBrush(ColorUtil.TryParse(hex, out var c) ? Color.FromRgb(c.R, c.G, c.B) : Colors.Gray);
        brush.Freeze();
        return brush;
    }

    private Brush BrushFor(Appointment a)
    {
        var hex = a.Color ?? string.Empty;
        if (!_brushes.TryGetValue(hex, out var brush)) _brushes[hex] = brush = BrushOf(hex);
        return brush;
    }

    // ------------------------------------------------------------------ clock and month
    [ObservableProperty] public partial string Time { get; private set; } = string.Empty;
    [ObservableProperty] public partial string LongDate { get; private set; } = string.Empty;
    [ObservableProperty] public partial string MonthTitle { get; private set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<string> WeekDays { get; private set; } = [];
    public IReadOnlyList<CalendarDay> Days { get; }
    /// <summary>Another month or day than today is shown.</summary>
    [ObservableProperty] public partial bool IsElsewhere { get; private set; }

    private static CultureInfo Culture => CultureInfo.CurrentCulture;

    private void UpdateClock()
    {
        var now = DateTime.Now;
        Time = now.ToString("T", Culture);
        LongDate = now.ToString("dddd, " + Culture.DateTimeFormat.MonthDayPattern, Culture);
        if (_today != now.Date) Show(now.Date);
        _clock.Interval = TimeSpan.FromMilliseconds(1005 - now.Millisecond);
        _clock.Start();
    }

    private void Show(DateTime day)
    {
        _today = DateTime.Today;
        _selected = day.Date;
        _month = new DateTime(day.Year, day.Month, 1);
        Update();
    }

    private void Update()
    {
        var firstDay = Culture.DateTimeFormat.FirstDayOfWeek;
        var first = _month.AddDays(-(((int)_month.DayOfWeek - (int)firstDay + 7) % 7));
        MonthTitle = _month.ToString("Y", Culture);
        var weekDays = Enumerable.Range(0, 7).Select(i => Culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)(((int)firstDay + i) % 7))).ToList();
        if (!WeekDays.SequenceEqual(weekDays)) WeekDays = weekDays;
        var appointments = _calendar.IsConnected ? _calendar.Between(first, first.AddDays(42)) : [];
        for (var i = 0; i < Days.Count; i++)
        {
            var (day, date) = (Days[i], first.AddDays(i));
            day.Date = date;
            day.Number = date.Day.ToString(Culture);
            day.Name = date.ToString("D", Culture);
            day.IsOtherMonth = date.Month != _month.Month;
            day.IsToday = date == _today;
            day.IsSelected = date == _selected;
            var marks = appointments.Where(a => a.IsOn(date)).Select(BrushFor).Distinct().Take(DayMarks.MaxColors).ToList();
            if (!day.Marks.SequenceEqual(marks)) day.Marks = marks;
        }
        ShowElsewhere();
        ShowDay();
    }

    private void ShowElsewhere() => IsElsewhere = _selected != _today || _month.Month != _today.Month || _month.Year != _today.Year;

    [RelayCommand] private void PreviousMonth() => Move(-1);
    [RelayCommand] private void NextMonth() => Move(1);

    internal void Move(int months)
    {
        var month = _month.AddMonths(months);
        if (month.Year is < 1900 or > 2200) return;
        _month = month;
        Update();
    }

    [RelayCommand] private void Today() => Show(DateTime.Today);

    [RelayCommand]
    private void Select(CalendarDay? day)
    {
        if (day is null) return;
        _selected = day.Date;
        // A day of the next month at the edge: the month does not jump away under the pointer.
        foreach (var d in Days) d.IsSelected = d.Date == _selected;
        ShowElsewhere();
        ShowDay();
    }

    // ------------------------------------------------------------------ appointments
    [ObservableProperty] public partial string DayTitle { get; private set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<AppointmentItem> Appointments { get; private set; } = [];
    public bool IsConnected => _calendar.IsConnected;
    public bool HasNoAppointments => IsConnected && Appointments.Count == 0;
    public bool HasFailed => _calendar.AnyFailed;

    private void ShowDay()
    {
        var name = _selected == _today ? Loc.Get("Cal_Today")
            : _selected == _today.AddDays(1) ? Loc.Get("Cal_Tomorrow")
            : _selected.ToString("dddd", Culture);
        DayTitle = $"{name}, {_selected.ToString(Culture.DateTimeFormat.MonthDayPattern, Culture)}";
        var now = DateTime.Now;
        Appointments = _calendar.IsConnected
            ? _calendar.Between(_selected, _selected.AddDays(1))
                .Select(a => new AppointmentItem(TimeOn(a, _selected), CalendarService.TitleOf(a).ReplaceLineEndings(" "), a.Location?.ReplaceLineEndings(", "), a.End < now, BrushFor(a)))
                .ToList()
            : [];
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(HasNoAppointments));
        OnPropertyChanged(nameof(HasFailed));
    }

    /// <summary>The part of the appointment on this day, in words.</summary>
    internal static string TimeOn(Appointment a, DateTime day)
    {
        var next = day.AddDays(1);
        if (a.IsAllDay || (a.Start < day && a.End >= next)) return Loc.Get("Cal_AllDay");
        if (a.Start < day) return Loc.Format("Cal_Until", a.End.ToString("t", Culture));
        return a.End == a.Start || a.End > next ? a.Start.ToString("t", Culture) : $"{a.Start.ToString("t", Culture)} – {a.End.ToString("t", Culture)}";
    }

    private void OnCalendarChanged(object? sender, EventArgs e)
    {
        if (_isOpen) Update(); // otherwise read when it opens
    }

    [RelayCommand]
    private void OpenDay()
    {
        Close();
        Launcher.Launch(CalendarLinks.Day(_selected));
    }

    [RelayCommand]
    private void OpenSettings()
    {
        Close();
        _openSettings();
    }

    // ------------------------------------------------------------------ new appointment
    [ObservableProperty] public partial bool IsAdding { get; set; }
    [ObservableProperty] public partial string NewTitle { get; set; } = string.Empty;
    [ObservableProperty] public partial bool NewIsAllDay { get; set; }
    [ObservableProperty] public partial string NewFrom { get; set; } = string.Empty;
    [ObservableProperty] public partial string NewTo { get; set; } = string.Empty;
    [ObservableProperty] public partial string? NewProblem { get; private set; }

    partial void OnIsAddingChanged(bool value)
    {
        if (!value) return;
        // The next full hour, for one hour.
        var hour = _selected == _today ? Math.Min(DateTime.Now.Hour + 1, 22) : 9;
        NewTitle = string.Empty;
        NewIsAllDay = false;
        NewProblem = null;
        NewFrom = _selected.AddHours(hour).ToString("t", Culture);
        NewTo = _selected.AddHours(hour + 1).ToString("t", Culture);
    }

    /// <summary>The iCal address only allows reading: the form of Google opens filled in, and the user saves it there.</summary>
    [RelayCommand]
    private void Create()
    {
        var (from, to) = (_selected, _selected);
        if (!NewIsAllDay)
        {
            if (CalendarLinks.ParseTime(NewFrom) is not { } start || CalendarLinks.ParseTime(NewTo) is not { } end)
            {
                NewProblem = Loc.Get("Cal_BadTime");
                return;
            }
            from += start;
            to += end;
            if (to <= from) to = to.AddDays(1); // past midnight
        }
        TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, out var zone);
        Close();
        Launcher.Launch(CalendarLinks.NewAppointment(NewTitle, from, to, NewIsAllDay, zone));
    }

    // ------------------------------------------------------------------ notifications
    public ObservableCollection<NotificationItem> Notifications { get; } = [];
    public bool HasNotifications => Notifications.Count > 0;
    /// <summary>Windows does not let us read them.</summary>
    [ObservableProperty] public partial bool IsLocked { get; private set; }
    public bool IsEmpty => !HasNotifications && !IsLocked;
    [ObservableProperty] public partial bool IsQuiet { get; set; }

    private readonly HashSet<uint> _removed = [];

    private async Task ReadNotificationsAsync()
    {
        if (_readingNotifications) return;
        _readingNotifications = true;
        try
        {
            var read = await Task.Run(WindowsNotifications.Read);
            IsLocked = read is null;
            // One that was just removed here may still be in what was read before.
            _removed.RemoveWhere(id => read is not null && read.All(n => n.Id != id));
            var list = (read ?? []).Where(n => !_removed.Contains(n.Id)).ToList();
            // Only touch what changed: the pointer may be on one of them.
            for (var i = Notifications.Count - 1; i >= 0; i--)
                if (!list.Contains(Notifications[i].Source)) Notifications.RemoveAt(i);
            for (var i = 0; i < list.Count; i++)
            {
                if (i < Notifications.Count && Notifications[i].Source == list[i]) continue;
                var time = list[i].Time;
                var item = new NotificationItem(list[i], time.ToString(time.Date == DateTime.Today ? "t" : "g", Culture));
                Notifications.Insert(i, item);
                _ = LoadIconAsync(item);
            }
            NotificationsChanged();
        }
        finally
        {
            _readingNotifications = false;
        }
    }

    private void NotificationsChanged()
    {
        OnPropertyChanged(nameof(HasNotifications));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private async Task LoadIconAsync(NotificationItem item)
    {
        if (item.Source.AppId.Length > 0) item.Icon = await _icons.GetAsync(@"shell:AppsFolder\" + item.Source.AppId, 32);
    }

    [RelayCommand]
    private void OpenNotification(NotificationItem? item)
    {
        if (item is null) return;
        Close();
        // Only the app that sent it can jump to the right place; from outside it can just be opened.
        if (item.Source.AppId == WindowsToast.AppId) Launcher.Launch(CalendarLinks.Day(DateTime.Today));
        else if (item.Source.AppId.Length == 0 || !Launcher.Launch(@"shell:AppsFolder\" + item.Source.AppId)) return;
        Remove(item);
    }

    [RelayCommand]
    private void RemoveNotification(NotificationItem? item)
    {
        if (item is not null) Remove(item);
    }

    /// <summary>Only those that are shown: one that arrives in this moment has not been seen yet.</summary>
    [RelayCommand]
    private void ClearNotifications() => Remove([.. Notifications]);

    private void Remove(params NotificationItem[] items)
    {
        foreach (var item in items) Notifications.Remove(item);
        NotificationsChanged();
        var ids = items.Select(i => i.Source.Id).ToList();
        _removed.UnionWith(ids);
        Task.Run(() => ids.ForEach(WindowsNotifications.Remove));
    }

    /// <summary>The window of Windows, e.g. for its focus timer.</summary>
    [RelayCommand]
    private void OpenWindows()
    {
        Close();
        BarShell.ShowNotifications();
    }

    [RelayCommand]
    private void AllowNotifications()
    {
        Close();
        Launcher.Launch("ms-settings:privacy-notifications");
    }

    private async Task ReadQuietAsync()
    {
        var quiet = await Task.Run(() => DoNotDisturb.IsOn);
        _readingQuiet = true;
        IsQuiet = quiet == true;
        _readingQuiet = false;
    }

    async partial void OnIsQuietChanged(bool value)
    {
        if (_readingQuiet) return;
        await Task.Run(() => DoNotDisturb.Set(value));
        await ReadQuietAsync();
    }

    public void Dispose()
    {
        _calendar.Changed -= OnCalendarChanged;
        _clock.Stop();
        _notificationTimer.Stop();
    }
}
