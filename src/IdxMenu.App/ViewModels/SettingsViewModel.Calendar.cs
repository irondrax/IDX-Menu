using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Services;
using IdxMenu.Core.Calendars;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.ViewModels;

public sealed record ReminderChoice(int Minutes)
{
    public string Text => Minutes switch
    {
        < 0 => Loc.Get("Cal_Remind_Never"),
        0 => Loc.Get("Cal_Remind_Start"),
        60 => Loc.Get("Cal_Remind_Hour"),
        1440 => Loc.Get("Cal_Remind_Day"),
        >= 120 => Loc.Format("Cal_Remind_Hours", Minutes / 60),
        _ => Loc.Format("Cal_Remind_Minutes", Minutes),
    };
}

public sealed partial class ConnectedCalendar(CalendarSource source, bool hasFailed, Action<string, string> setColor) : ObservableObject
{
    public CalendarSource Source => source;
    public string Name => source.Name;
    public bool HasFailed => hasFailed;
    public string ColorText => Loc.Format("Cal_Color", Name);

    /// <summary>The color choice below the calendar is open.</summary>
    [ObservableProperty] public partial bool IsChoosing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Brush))]
    public partial string? Color { get; set; } = source.Color;
    public Brush Brush => CalendarViewModel.BrushOf(Color);

    partial void OnColorChanged(string? value)
    {
        if (value is not null) setColor(source.Id, value);
    }
}

/// <summary>A day in the preview of the marks.</summary>
public sealed record MarkSample(string Number, IReadOnlyList<Brush> Marks);

/// <summary>Own calendar of the bar: connected calendars and reminders.</summary>
public sealed partial class SettingsViewModel
{
    private CalendarService Calendar => _app.Services.Calendar;

    public bool BarOwnCalendar { get => B.OwnCalendar; set => Set(value, s => s.Taskbar.Bar.OwnCalendar, (s, v) => s.Taskbar.Bar.OwnCalendar = v, rebuild: false); }

    public IReadOnlyList<ReminderChoice> ReminderChoices { get; } = ReminderPlan.Choices.Select(m => new ReminderChoice(m)).ToList();

    public ReminderChoice Reminder
    {
        get => new(B.ReminderMinutes);
        set { if (value is not null) Set(value.Minutes, s => s.Taskbar.Bar.ReminderMinutes, (s, v) => s.Taskbar.Bar.ReminderMinutes = v, rebuild: false); }
    }

    /// <summary>The same objects as long as the calendars are the same: a color choice stays open while it is used.</summary>
    public IReadOnlyList<ConnectedCalendar> Calendars
    {
        get
        {
            var now = Calendar.Sources;
            if (field is null || !field.Select(c => (c.Source.Id, c.HasFailed)).SequenceEqual(now.Select(s => (s.Id, Calendar.HasFailed(s)))))
                field = now.Select(s => new ConnectedCalendar(s, Calendar.HasFailed(s), Calendar.SetColor)).ToList();
            return field;
        }
    }

    public IReadOnlyList<CalendarMark> CalendarMarks { get; } = Enum.GetValues<CalendarMark>();

    public CalendarMark CalendarMark
    {
        get => B.CalendarMark;
        set
        {
            Set(value, s => s.Taskbar.Bar.CalendarMark, (s, v) => s.Taskbar.Bar.CalendarMark = v, rebuild: false);
            OnPropertyChanged(nameof(CalendarMarkHasSize));
            OnPropertyChanged(nameof(CalendarNumberMargin));
        }
    }

    public int CalendarMarkSize
    {
        get => B.CalendarMarkSize;
        set
        {
            Set(value, s => s.Taskbar.Bar.CalendarMarkSize, (s, v) => s.Taskbar.Bar.CalendarMarkSize = v, rebuild: false);
            OnPropertyChanged(nameof(CalendarNumberMargin));
        }
    }

    public bool CalendarMarkHasSize => CalendarMark != CalendarMark.Area;
    public System.Windows.Thickness CalendarNumberMargin => CalendarViewModel.NumberMarginFor(B);

    /// <summary>Three days with one, two and three calendars, in the colors of the user.</summary>
    public IReadOnlyList<MarkSample> MarkSamples
    {
        get
        {
            var colors = Calendar.Sources.Select(s => s.Color).Concat(["#3478F6", "#34C759", "#FF9500"]).Distinct().Take(3).Select(CalendarViewModel.BrushOf).ToList();
            return [new("14", colors[..1]), new("15", colors[..2]), new("16", colors)];
        }
    }

    /// <summary>The private address while it is typed; forgotten as soon as the calendar is connected.</summary>
    [ObservableProperty] public partial string CalendarAddress { get; set; } = string.Empty;
    [ObservableProperty] public partial string? CalendarResult { get; private set; }

    [RelayCommand]
    private async Task ConnectCalendarAsync()
    {
        CalendarResult = Loc.Get("Cal_Connecting");
        var problem = await Calendar.ConnectAsync(CalendarAddress);
        if (problem == CalendarProblem.None) CalendarAddress = string.Empty;
        CalendarResult = Loc.Get("Cal_Result_" + problem);
    }

    [RelayCommand]
    private void DisconnectCalendar(ConnectedCalendar? calendar)
    {
        if (calendar is null) return;
        Calendar.Disconnect(calendar.Source);
        CalendarResult = null;
    }

    [RelayCommand] private static void OpenGoogleSettings() => Launcher.Launch(CalendarLinks.Settings);

    private void OnCalendarsChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(Calendars));
        OnPropertyChanged(nameof(MarkSamples));
    }
}
