namespace IdxMenu.Core.Calendars;

/// <summary>Picks the appointment the bar shows, and how far away it is.</summary>
public static class NextAppointment
{
    /// <summary>How far ahead the bar looks: less than a month, so the day alone tells which one is meant.</summary>
    public const int Days = 28;

    /// <summary>One that has just begun stays for this long, for those who are late.</summary>
    private static readonly TimeSpan Late = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The next one with a time; all-day ones (birthdays, holidays) only when there is none, as they would hide the
    /// others for the whole day.
    /// </summary>
    public static Appointment? Find(IEnumerable<Appointment> appointments, DateTime now)
    {
        var coming = appointments.Where(a => a.Start < now.AddDays(Days) && (a.IsAllDay ? a.End > now : now < ShownUntil(a))).ToList();
        return coming.Where(a => !a.IsAllDay).MinBy(a => a.Start) ?? coming.MinBy(a => a.Start);
    }

    private static DateTime ShownUntil(Appointment a)
    {
        var late = a.Start + Late;
        var end = a.End < late ? a.End : late;
        return end > a.Start ? end : a.Start.AddMinutes(1); // without a length
    }

    /// <summary>Minutes until it begins when that is within the hour, 0 = now; null = further away or all day.</summary>
    public static int? MinutesUntil(Appointment a, DateTime now)
    {
        if (a.IsAllDay || a.Start - now > TimeSpan.FromHours(1)) return null;
        return Math.Max(0, (int)Math.Ceiling((a.Start - now).TotalMinutes));
    }
}
