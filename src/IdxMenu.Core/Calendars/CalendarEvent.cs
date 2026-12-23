namespace IdxMenu.Core.Calendars;

/// <summary>One appointment as it takes place, in local time. All-day ones end at the midnight after the last day.</summary>
public sealed record Appointment(string Id, string Title, string? Location, DateTime Start, DateTime End, bool IsAllDay)
{
    /// <summary>Color of its calendar (#RRGGBB).</summary>
    public string? Color { get; init; }

    /// <summary>Takes place (also) on this day.</summary>
    public bool IsOn(DateTime day) => Start < day.Date.AddDays(1) && (End > day.Date || Start >= day.Date);
}

/// <summary>An entry of the calendar file; a series has a <see cref="Rule"/>.</summary>
internal sealed class CalendarEvent
{
    public required string Uid { get; init; }
    public required string Title { get; init; }
    public string? Location { get; init; }

    /// <summary>Wall clock time in <see cref="Zone"/>.</summary>
    public required DateTime Start { get; init; }
    public required TimeSpan Length { get; init; }
    public required TimeZoneInfo Zone { get; init; }
    public bool IsAllDay { get; init; }
    public RecurrenceRule? Rule { get; init; }
    public List<DateTime> Extra { get; init; } = [];

    /// <summary>Start times (wall clock) at which the series does not take place, or takes place differently.</summary>
    public HashSet<DateTime> Except { get; init; } = [];

    public DateTime ToLocal(DateTime wall, TimeZoneInfo local)
    {
        if (IsAllDay || Zone.Equals(local)) return DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        // In the hour that is skipped in spring the clock already shows the later time.
        if (Zone.IsInvalidTime(wall)) wall = wall.AddHours(1);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(wall, Zone, local), DateTimeKind.Unspecified);
    }
}
