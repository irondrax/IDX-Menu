using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Services;
using IdxMenu.Core.Calendars;
using IdxMenu.Core.Localization;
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

public sealed record ConnectedCalendar(CalendarSource Source, bool HasFailed)
{
    public string Name => Source.Name;
}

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

    public IReadOnlyList<ConnectedCalendar> Calendars => Calendar.Sources.Select(s => new ConnectedCalendar(s, Calendar.HasFailed(s))).ToList();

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

    private void OnCalendarsChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(Calendars));
}
