namespace IdxMenu.Core.Calendars;

/// <summary>The appointments of a calendar in iCal format, e.g. the private address of a Google calendar.</summary>
public sealed class CalendarFile
{
    private readonly List<CalendarEvent> _events = [];
    private readonly TimeZoneInfo _local;

    private CalendarFile(TimeZoneInfo local) => _local = local;

    /// <summary>X-WR-CALNAME.</summary>
    public string? Name { get; private set; }
    public int Count => _events.Count;

    /// <summary>Null when this is no calendar (e.g. a web page with an error).</summary>
    /// <param name="notBefore">Single appointments that ended earlier are left out, to save memory.</param>
    public static CalendarFile? Read(TextReader reader, TimeZoneInfo local, DateTime notBefore)
    {
        var file = new CalendarFile(local);
        var fallback = local;
        var isCalendar = false;
        var ended = false;
        var depth = 0; // blocks inside an event, e.g. its alarms
        List<(string Name, Dictionary<string, string> Parameters, string Value)>? lines = null;
        var changed = new List<(string Uid, DateTime Start)>();
        foreach (var text in IcsText.Lines(reader))
        {
            if (IcsText.Split(text) is not { } line) continue;
            if (line.Name == "BEGIN")
            {
                if (line.Value.Equals("VCALENDAR", StringComparison.OrdinalIgnoreCase)) isCalendar = true;
                else if (!isCalendar) return null;
                else if (lines is not null) depth++;
                else if (line.Value.Equals("VEVENT", StringComparison.OrdinalIgnoreCase)) lines = [];
            }
            else if (line.Name == "END")
            {
                if (line.Value.Equals("VCALENDAR", StringComparison.OrdinalIgnoreCase)) ended = true;
                if (depth > 0) depth--;
                else if (lines is not null)
                {
                    file.Add(lines, fallback, notBefore, changed);
                    lines = null;
                }
            }
            else if (lines is not null)
            {
                if (depth == 0) lines.Add(line);
            }
            else if (line.Name == "X-WR-CALNAME") file.Name = IcsText.Unescape(line.Value);
            else if (line.Name == "X-WR-TIMEZONE") fallback = Zone(line.Value, local);
        }
        if (!isCalendar || !ended) return null; // cut off on the way: keep the previous state

        // Moved or cancelled appointments of a series are listed separately.
        var series = file._events.Where(e => e.Rule is not null || e.Extra.Count > 0).ToLookup(e => e.Uid);
        foreach (var (uid, start) in changed)
            foreach (var one in series[uid])
                one.Except.Add(one.IsAllDay ? start.Date : TimeZoneInfo.ConvertTimeFromUtc(start, one.Zone));
        return file;
    }

    private void Add(List<(string Name, Dictionary<string, string> Parameters, string Value)> lines, TimeZoneInfo fallback, DateTime notBefore,
        List<(string Uid, DateTime Start)> changed)
    {
        string uid = string.Empty, title = string.Empty;
        string? location = null, rule = null;
        (DateTime Time, TimeZoneInfo Zone, bool IsDate)? start = null, end = null, instead = null;
        TimeSpan? duration = null;
        var cancelled = false;
        var except = new List<(DateTime Time, TimeZoneInfo Zone, bool IsDate)>();
        var extra = new List<(DateTime Time, TimeZoneInfo Zone, bool IsDate)>();
        foreach (var (name, parameters, value) in lines)
        {
            switch (name)
            {
                case "UID": uid = value; break;
                case "SUMMARY": title = IcsText.Unescape(value); break;
                case "LOCATION": location = IcsText.Unescape(value) is { Length: > 0 } place ? place : null; break;
                case "DTSTART": start = Time(value, parameters, fallback); break;
                case "DTEND": end = Time(value, parameters, fallback); break;
                case "DURATION": duration = IcsText.Duration(value); break;
                case "RRULE": rule = value; break;
                case "STATUS": cancelled = value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase); break;
                case "RECURRENCE-ID": instead = Time(value, parameters, fallback); break;
                case "EXDATE": except.AddRange(value.Split(',').Select(v => Time(v, parameters, fallback)).OfType<(DateTime, TimeZoneInfo, bool)>()); break;
                case "RDATE": extra.AddRange(value.Split(',').Select(v => Time(v, parameters, fallback)).OfType<(DateTime, TimeZoneInfo, bool)>()); break;
            }
        }
        if (instead is { } original) changed.Add((uid, original.IsDate ? original.Time : Utc(original.Time, original.Zone)));
        if (cancelled || start is not { } begin) return;

        var length = duration
                     ?? (end is not { } last ? (begin.IsDate ? TimeSpan.FromDays(1) : TimeSpan.Zero)
                         : begin.IsDate || last.Zone.Equals(begin.Zone) ? last.Time - begin.Time
                         : Utc(last.Time, last.Zone) - Utc(begin.Time, begin.Zone));
        if (length < TimeSpan.Zero) length = TimeSpan.Zero;
        if (length > IcsText.MaxLength) length = IcsText.MaxLength;
        if (begin.IsDate && length < TimeSpan.FromDays(1)) length = TimeSpan.FromDays(1);
        if (rule is null && extra.Count == 0 && begin.Time + length < notBefore) return;

        DateTime Wall((DateTime Time, TimeZoneInfo Zone, bool IsDate) t) =>
            begin.IsDate ? t.Time.Date
            : t.IsDate ? t.Time.Date + begin.Time.TimeOfDay
            : t.Zone.Equals(begin.Zone) ? t.Time : TimeZoneInfo.ConvertTimeFromUtc(Utc(t.Time, t.Zone), begin.Zone);

        _events.Add(new CalendarEvent
        {
            Uid = uid, Title = title, Location = location, Start = begin.Time, Length = length, Zone = begin.Zone, IsAllDay = begin.IsDate,
            Rule = rule is null || instead is not null ? null : RecurrenceRule.Parse(rule),
            Extra = extra.Select(Wall).ToList(),
            Except = except.Select(Wall).ToHashSet(),
        });
    }

    /// <summary>What takes place in this time, in order; all-day appointments first on their day.</summary>
    public IReadOnlyList<Appointment> Between(DateTime from, DateTime to)
    {
        var result = new List<Appointment>();
        // Time zones shift by less than a day.
        var (earliest, end) = (from.AddDays(-1), to.AddDays(1));
        foreach (var e in _events)
        {
            IEnumerable<DateTime> starts = e.Rule?.Starts(e.Start, earliest - e.Length, end, e.Zone) ?? [e.Start];
            if (e.Extra.Count > 0) starts = starts.Concat(e.Extra).Distinct();
            foreach (var wall in starts)
            {
                if (wall >= end || wall + e.Length < earliest || e.Except.Contains(wall)) continue;
                var start = e.ToLocal(wall, _local);
                var finish = start + e.Length;
                if (start < to && (finish > from || start >= from))
                    result.Add(new Appointment($"{e.Uid}|{wall:yyyyMMddHHmm}", e.Title, e.Location, start, finish, e.IsAllDay));
            }
        }
        return result.OrderBy(a => a.IsAllDay ? a.Start.Date.AddTicks(-1) : a.Start).ThenBy(a => a.Title, StringComparer.CurrentCulture).ToList();
    }

    private static (DateTime Time, TimeZoneInfo Zone, bool IsDate)? Time(string value, Dictionary<string, string> parameters, TimeZoneInfo fallback)
    {
        value = value.Trim();
        if (value.IndexOf('/') is > 0 and var slash) value = value[..slash]; // a period: its start
        if (IcsText.Time(value) is not { } time) return null;
        if (value.Length == 8) return (time, TimeZoneInfo.Utc, true);
        if (value.EndsWith('Z') || value.EndsWith('z')) return (time, TimeZoneInfo.Utc, false);
        return (time, parameters.TryGetValue("TZID", out var id) ? Zone(id, fallback) : fallback, false);
    }

    private static DateTime Utc(DateTime wall, TimeZoneInfo zone)
    {
        wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wall)) wall = wall.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(wall, zone);
    }

    private static TimeZoneInfo Zone(string id, TimeZoneInfo fallback) => TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zone) ? zone : fallback;
}
