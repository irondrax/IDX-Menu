using System.Globalization;

namespace IdxMenu.Core.Calendars;

internal enum Frequency { Daily, Weekly, Monthly, Yearly }

/// <summary>When a series takes place (RRULE of RFC 5545, as far as calendars for people use it).</summary>
internal sealed class RecurrenceRule
{
    /// <summary>A broken rule must not run forever.</summary>
    private const int MaxPeriods = 40_000;

    private Frequency _frequency;
    private int _interval = 1;
    private int? _count;
    private DateTime? _until;
    private bool _untilIsUtc;
    private DayOfWeek _weekStart = DayOfWeek.Monday;
    private readonly List<(int Nth, DayOfWeek Day)> _days = [];
    private readonly List<int> _monthDays = [];
    private readonly List<int> _months = [];
    private readonly List<int> _positions = [];

    /// <summary>Null when the rule uses something unknown: better one appointment than wrong ones.</summary>
    public static RecurrenceRule? Parse(string text)
    {
        var rule = new RecurrenceRule();
        var hasFrequency = false;
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = part.IndexOf('=');
            if (equals < 0) return null;
            var value = part[(equals + 1)..].Trim().ToUpperInvariant();
            switch (part[..equals].Trim().ToUpperInvariant())
            {
                case "FREQ":
                    if (!Enum.TryParse(value, true, out rule._frequency) || !Enum.IsDefined(rule._frequency)) return null;
                    hasFrequency = true;
                    break;
                case "INTERVAL":
                    if (!int.TryParse(value, out rule._interval) || rule._interval < 1) return null;
                    break;
                case "COUNT":
                    if (!int.TryParse(value, out var count)) return null;
                    rule._count = count;
                    break;
                case "UNTIL":
                    if (IcsText.Time(value) is not { } until) return null;
                    rule._until = value.Length == 8 ? until.AddDays(1).AddTicks(-1) : until;
                    rule._untilIsUtc = value.EndsWith('Z');
                    break;
                case "WKST":
                    if (Day(value) is not { } start) return null;
                    rule._weekStart = start;
                    break;
                case "BYDAY":
                    foreach (var day in value.Split(','))
                    {
                        if (day.Length < 2 || Day(day[^2..]) is not { } weekday) return null;
                        var nth = 0;
                        if (day.Length > 2 && !int.TryParse(day[..^2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out nth) || nth is < -53 or > 53) return null;
                        rule._days.Add((nth, weekday));
                    }
                    break;
                case "BYMONTHDAY":
                    if (!Numbers(value, rule._monthDays)) return null;
                    break;
                case "BYMONTH":
                    if (!Numbers(value, rule._months)) return null;
                    break;
                case "BYSETPOS":
                    if (!Numbers(value, rule._positions)) return null;
                    break;
                case "BYHOUR" or "BYMINUTE" or "BYSECOND" or "BYYEARDAY" or "BYWEEKNO":
                    return null;
            }
        }
        return hasFrequency ? rule : null;
    }

    /// <summary>
    /// The start times up to <paramref name="end"/>, in order (wall clock of the series). Those before
    /// <paramref name="from"/> may be left out: a daily series of many years is not gone through from its beginning.
    /// </summary>
    public IEnumerable<DateTime> Starts(DateTime first, DateTime from, DateTime end, TimeZoneInfo zone)
    {
        var until = _until;
        if (until is { } u && _untilIsUtc) until = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(u, DateTimeKind.Utc), zone);
        var found = 0;
        // The first appointment always counts, also when the rule would not name it.
        if (first < end && _count is not <= 0) { found++; yield return first; }
        var skipped = _count is null ? PeriodsBefore(first, from) : 0; // with a number, each one has to be counted
        for (var i = skipped; i < skipped + MaxPeriods; i++)
        {
            if (PeriodStart(first, i) is not { } period || period >= end || period > until) yield break;
            foreach (var day in Pick(DaysIn(period, first).Where(MonthFits).Distinct().Order().ToList()))
            {
                var start = day + first.TimeOfDay;
                if (start <= first) continue;
                if (start >= end || start > until || found >= _count) yield break;
                found++;
                yield return start;
            }
        }
    }

    /// <summary>Whole periods that end before <paramref name="from"/>, one less to be on the safe side.</summary>
    private int PeriodsBefore(DateTime first, DateTime from)
    {
        if (from <= first) return 0;
        var units = _frequency switch
        {
            Frequency.Daily => (from.Date - first.Date).Days,
            Frequency.Weekly => (from.Date - first.Date).Days / 7,
            Frequency.Monthly => (from.Year - first.Year) * 12 + from.Month - first.Month,
            _ => from.Year - first.Year,
        };
        return Math.Max(0, units / _interval - 1);
    }

    private DateTime? PeriodStart(DateTime first, int index)
    {
        try
        {
            var steps = checked(index * _interval);
            return _frequency switch
            {
                Frequency.Daily => first.Date.AddDays(steps),
                Frequency.Weekly => first.Date.AddDays(-Offset(first.DayOfWeek)).AddDays(7L * steps),
                Frequency.Monthly => new DateTime(first.Year, first.Month, 1).AddMonths(steps),
                _ => new DateTime(first.Year, 1, 1).AddYears(steps),
            };
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or OverflowException) { return null; }
    }

    private int Offset(DayOfWeek day) => ((int)day - (int)_weekStart + 7) % 7;
    private bool MonthFits(DateTime day) => _months.Count == 0 || _months.Contains(day.Month);

    private IEnumerable<DateTime> DaysIn(DateTime period, DateTime first)
    {
        switch (_frequency)
        {
            case Frequency.Daily:
                return (_days.Count == 0 || _days.Any(d => d.Day == period.DayOfWeek)) && MonthDayFits(period) ? [period] : [];
            case Frequency.Weekly:
                return _days.Count == 0
                    ? [period.AddDays(Offset(first.DayOfWeek))]
                    : _days.Select(d => period.AddDays(Offset(d.Day)));
            case Frequency.Monthly:
                return InMonth(period, first.Day);
            default:
                if (_months.Count > 0) return _months.Where(m => m is >= 1 and <= 12).SelectMany(m => InMonth(new DateTime(period.Year, m, 1), first.Day));
                if (_monthDays.Count > 0) return Enumerable.Range(1, 12).SelectMany(m => InMonth(new DateTime(period.Year, m, 1), first.Day));
                return _days.Count > 0
                    ? Weekdays(period, period.AddYears(1))
                    : InMonth(new DateTime(period.Year, first.Month, 1), first.Day);
        }
    }

    private bool MonthDayFits(DateTime day) =>
        _monthDays.Count == 0 || _monthDays.Any(d => d == day.Day || d == day.Day - DateTime.DaysInMonth(day.Year, day.Month) - 1);

    private IEnumerable<DateTime> InMonth(DateTime month, int defaultDay)
    {
        if (_days.Count > 0) return Weekdays(month, month.AddMonths(1)).Where(MonthDayFits);
        var length = DateTime.DaysInMonth(month.Year, month.Month);
        // The 31st simply does not take place in shorter months.
        return (_monthDays.Count > 0 ? _monthDays : [defaultDay])
            .Select(d => d < 0 ? length + d + 1 : d)
            .Where(d => d >= 1 && d <= length)
            .Select(d => month.AddDays(d - 1));
    }

    private IEnumerable<DateTime> Weekdays(DateTime from, DateTime to)
    {
        foreach (var (nth, weekday) in _days)
        {
            var all = new List<DateTime>();
            for (var day = from.AddDays(((int)weekday - (int)from.DayOfWeek + 7) % 7); day < to; day = day.AddDays(7)) all.Add(day);
            if (nth == 0) foreach (var day in all) yield return day;
            else if (Math.Abs(nth) <= all.Count) yield return nth > 0 ? all[nth - 1] : all[^-nth];
        }
    }

    private IEnumerable<DateTime> Pick(List<DateTime> days) =>
        _positions.Count == 0
            ? days
            : _positions.Where(p => p != 0 && Math.Abs(p) <= days.Count).Select(p => p > 0 ? days[p - 1] : days[^-p]).Distinct().Order();

    private static bool Numbers(string value, List<int> into)
    {
        foreach (var part in value.Split(','))
        {
            if (!int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) || number is < -366 or > 366) return false;
            into.Add(number);
        }
        return true;
    }

    private static DayOfWeek? Day(string text) => text switch
    {
        "MO" => DayOfWeek.Monday, "TU" => DayOfWeek.Tuesday, "WE" => DayOfWeek.Wednesday, "TH" => DayOfWeek.Thursday,
        "FR" => DayOfWeek.Friday, "SA" => DayOfWeek.Saturday, "SU" => DayOfWeek.Sunday, _ => null,
    };
}
