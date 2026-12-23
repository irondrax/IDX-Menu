using System.Security;

namespace IdxMenu.Core.Calendars;

/// <summary>Decides which appointments the user has to be told about now.</summary>
public sealed class ReminderPlan
{
    /// <summary>Minutes before the appointment that can be chosen; -1 is never.</summary>
    public static IReadOnlyList<int> Choices { get; } = [-1, 0, 5, 10, 15, 30, 60, 120, 1440];

    private readonly HashSet<(string Id, DateTime Start)> _shown = [];

    /// <summary>
    /// Appointments whose reminder is due and that have not begun more than a moment ago (the computer may have slept).
    /// Each is returned once. All-day ones have no time to be reminded of.
    /// </summary>
    public IReadOnlyList<Appointment> Due(IEnumerable<Appointment> appointments, DateTime now, int minutesBefore)
    {
        _shown.RemoveWhere(s => s.Start < now.AddDays(-1));
        if (minutesBefore < 0) return [];
        return appointments
            .Where(a => !a.IsAllDay && a.Start.AddMinutes(-minutesBefore) <= now && a.Start > now.AddMinutes(-2) && _shown.Add((a.Id, a.Start)))
            .ToList();
    }

    /// <summary>What was shown already, as text: a restart must not remind again.</summary>
    public string Save() => string.Join("\n", _shown.Select(s => s.Start.Ticks + " " + s.Id.ReplaceLineEndings(" ")));

    public void Restore(string text)
    {
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            if (line.IndexOf(' ') is > 0 and var space && long.TryParse(line[..space], out var ticks)
                && ticks >= 0 && ticks <= DateTime.MaxValue.Ticks) _shown.Add((line[(space + 1)..], new DateTime(ticks)));
    }

    /// <summary>The notification: stays until it is dismissed, can be repeated later, and a click opens the day in the browser.</summary>
    public static string Toast(string title, string when, string? location, string link)
    {
        static string X(string text) => SecurityElement.Escape(new string(text.Where(c => c >= ' ' || c == '\n').ToArray()));
        var place = string.IsNullOrEmpty(location) ? string.Empty : $"<text>{X(location)}</text>";
        return $"""
                <toast scenario="reminder" activationType="protocol" launch="{X(link)}"><visual><binding template="ToastGeneric"><text>{X(title)}</text><text>{X(when)}</text>{place}</binding></visual><actions><action activationType="system" arguments="snooze" content=""/><action activationType="system" arguments="dismiss" content=""/></actions><audio src="ms-winsoundevent:Notification.Reminder"/></toast>
                """;
    }
}
