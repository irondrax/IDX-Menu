using IdxMenu.Core.Calendars;

namespace IdxMenu.Core.Tests;

public class CalendarTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static CalendarFile? Read(string events, string head = "") => CalendarFile.Read(
        new StringReader($"BEGIN:VCALENDAR\r\nVERSION:2.0\r\n{head}{events.ReplaceLineEndings("\r\n")}\r\nEND:VCALENDAR\r\n"), Berlin, new DateTime(2024, 1, 1));

    private static string Event(string lines) => $"BEGIN:VEVENT\nUID:a@google.com\nSUMMARY:Test\n{lines}\nEND:VEVENT\n";

    private static string Starts(CalendarFile? file, string from, string to) =>
        string.Join(" ", file!.Between(DateTime.Parse(from), DateTime.Parse(to)).Select(a => a.Start.ToString(a.IsAllDay ? "MM-dd" : "MM-dd'T'HH:mm")));

    [Fact]
    public void SingleAppointment_IsShownInLocalTime()
    {
        var file = Read(Event("DTSTART:20261223T153000Z\nDTEND:20261223T163000Z\nLOCATION:Raum 1\\, Hof"), "X-WR-CALNAME:Privat\r\n");
        var a = Assert.Single(file!.Between(new DateTime(2026, 12, 23), new DateTime(2026, 12, 24)));
        Assert.Equal(new DateTime(2026, 12, 23, 16, 30, 0), a.Start);
        Assert.Equal(new DateTime(2026, 12, 23, 17, 30, 0), a.End);
        Assert.Equal("Raum 1, Hof", a.Location);
        Assert.Equal("Privat", file.Name);
        Assert.Empty(file.Between(new DateTime(2026, 12, 24), new DateTime(2026, 12, 25)));
    }

    [Fact]
    public void AllDay_EndsBeforeTheNamedDay()
    {
        var a = Assert.Single(Read(Event("DTSTART;VALUE=DATE:20261224\nDTEND;VALUE=DATE:20261227"))!.Between(new DateTime(2026, 12, 1), new DateTime(2027, 1, 1)));
        Assert.True(a.IsAllDay);
        Assert.False(a.IsOn(new DateTime(2026, 12, 23)));
        Assert.True(a.IsOn(new DateTime(2026, 12, 24)));
        Assert.True(a.IsOn(new DateTime(2026, 12, 26)));
        Assert.False(a.IsOn(new DateTime(2026, 12, 27)));
    }

    [Fact]
    public void WeeklySeries_KeepsItsClockTimeOverTheChangeToSummerTime() =>
        Assert.Equal("03-22T09:00 03-29T09:00 04-05T09:00",
            Starts(Read(Event("DTSTART;TZID=Europe/Berlin:20260322T090000\nDTEND;TZID=Europe/Berlin:20260322T100000\nRRULE:FREQ=WEEKLY")), "2026-03-20", "2026-04-07"));

    [Fact]
    public void SeriesOfAnotherTimeZone_IsConverted() =>
        // New York changes to summer time three weeks earlier.
        Assert.Equal("03-02T15:00 03-09T14:00", Starts(Read(Event("DTSTART;TZID=America/New_York:20260302T090000\nRRULE:FREQ=WEEKLY;COUNT=2")), "2026-03-01", "2026-04-01"));

    [Theory]
    [InlineData("FREQ=DAILY;INTERVAL=2;COUNT=3", "01-05 01-07 01-09")]
    [InlineData("FREQ=DAILY;BYDAY=MO,TU", "01-05 01-06 01-12 01-13 01-19 01-20 01-26 01-27")]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,WE;UNTIL=20260114T080000Z", "01-05 01-07 01-12 01-14")]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,WE;UNTIL=20260114T075959Z", "01-05 01-07 01-12")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;BYDAY=SU;WKST=SU", "01-05 01-18")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;BYDAY=SU;WKST=MO", "01-05 01-11 01-25")]
    [InlineData("FREQ=SECONDLY", "01-05")]
    public void Rules_InJanuary(string rule, string expected) =>
        Assert.Equal(expected, Starts(Read(Event($"DTSTART;TZID=Europe/Berlin:20260105T090000\nRRULE:{rule}")), "2026-01-01", "2026-02-01").Replace("T09:00", ""));

    [Theory]
    [InlineData("20260131", "FREQ=MONTHLY", "01-31 03-31 05-31 07-31 08-31 10-31 12-31")]
    [InlineData("20260130", "FREQ=MONTHLY;BYDAY=-1FR;COUNT=3", "01-30 02-27 03-27")]
    [InlineData("20260113", "FREQ=MONTHLY;BYDAY=2TU;COUNT=3", "01-13 02-10 03-10")]
    [InlineData("20260131", "FREQ=MONTHLY;BYMONTHDAY=-1;COUNT=3", "01-31 02-28 03-31")]
    [InlineData("20260130", "FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-1;COUNT=3", "01-30 02-27 03-31")]
    [InlineData("20260510", "FREQ=YEARLY;BYMONTH=5;BYDAY=2SU", "05-10")]
    public void Rules_InTheYear(string first, string rule, string expected) =>
        Assert.Equal(expected, Starts(Read(Event($"DTSTART;VALUE=DATE:{first}\nRRULE:{rule}")), "2026-01-01", "2027-01-01"));

    /// <summary>With a (never reached) number every appointment is counted from the beginning; without, the old ones are skipped.</summary>
    [Theory]
    [InlineData("FREQ=DAILY;INTERVAL=3")]
    [InlineData("FREQ=DAILY;BYDAY=MO,FR")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;BYDAY=SU,WE;WKST=SU")]
    [InlineData("FREQ=WEEKLY;INTERVAL=3;BYDAY=SU,MO")]
    [InlineData("FREQ=MONTHLY;INTERVAL=5;BYDAY=-1FR")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=1,-1")]
    [InlineData("FREQ=YEARLY;INTERVAL=2;BYMONTH=1,12;BYMONTHDAY=1,31")]
    [InlineData("FREQ=YEARLY")]
    public void OldSeries_StartsInTheMiddle_WithTheSameResult(string rule)
    {
        var lines = $"DTSTART;TZID=Europe/Berlin:19981231T230000\nDURATION:P2D\nRRULE:{rule}";
        var (skipping, counting) = (Read(Event(lines)), Read(Event(lines + ";COUNT=1000000")));
        for (var month = new DateTime(1998, 12, 1); month.Year < 2030; month = month.AddMonths(1).AddDays(month.Month % 3))
        {
            var expected = counting!.Between(month, month.AddDays(9));
            Assert.Equal(expected, skipping!.Between(month, month.AddDays(9)));
        }
    }

    [Theory]
    [InlineData("DTSTART;VALUE=DATE:20260105\nRRULE:FREQ=DAILY;UNTIL=99991231")]
    [InlineData("DTSTART;VALUE=DATE:20260105\nDTEND;VALUE=DATE:99991231\nRRULE:FREQ=DAILY")]
    [InlineData("DTSTART:20260105T080000Z\nDTEND:99991231T235959Z")]
    [InlineData("DTSTART:20260105T080000Z\nDURATION:P9999999W9999999W")]
    [InlineData("DTSTART;TZID=Europe/Berlin:20260105T080000\nRRULE:FREQ=WEEKLY;UNTIL=99991231T235959Z")]
    [InlineData("DTSTART;VALUE=DATE:20260105\nRRULE:FREQ=MONTHLY;BYDAY=-2147483648MO")]
    [InlineData("DTSTART;VALUE=DATE:00010101\nRRULE:FREQ=WEEKLY")]
    public void TimesAtTheLimits_DoNotStopTheCalendar(string lines) =>
        Assert.NotNull(Read(Event(lines))!.Between(new DateTime(2026, 1, 1), new DateTime(2026, 2, 1)));

    [Fact]
    public void SeriesUntilForever_IsShown() =>
        Assert.Equal("02-01 02-02", Starts(Read(Event("DTSTART;VALUE=DATE:20260105\nRRULE:FREQ=DAILY;UNTIL=99991231")), "2026-02-01", "2026-02-03"));

    [Fact]
    public void Birthday_ComesBackEveryYear_AndLeapDayOnlyInLeapYears()
    {
        Assert.Equal("12-24", Starts(Read(Event("DTSTART;VALUE=DATE:19800024\nRRULE:FREQ=YEARLY".Replace("19800024", "19801224"))), "2026-01-01", "2027-01-01"));
        var leap = Read(Event("DTSTART;VALUE=DATE:20240229\nRRULE:FREQ=YEARLY"));
        Assert.Equal("", Starts(leap, "2026-01-01", "2027-01-01"));
        Assert.Equal("02-29", Starts(leap, "2028-01-01", "2029-01-01"));
    }

    [Fact]
    public void Exceptions_MovedAndCancelledAppointmentsOfASeries()
    {
        var file = Read(
            Event("DTSTART;TZID=Europe/Berlin:20260105T090000\nDTEND;TZID=Europe/Berlin:20260105T100000\nRRULE:FREQ=WEEKLY;COUNT=5\nEXDATE;TZID=Europe/Berlin:20260112T090000")
            + Event("DTSTART;TZID=Europe/Berlin:20260120T140000\nDTEND;TZID=Europe/Berlin:20260120T150000\nRECURRENCE-ID;TZID=Europe/Berlin:20260119T090000")
            + Event("DTSTART;TZID=Europe/Berlin:20260126T090000\nRECURRENCE-ID:20260126T080000Z\nSTATUS:CANCELLED"));
        Assert.Equal("01-05T09:00 01-20T14:00 02-02T09:00", Starts(file, "2026-01-01", "2026-03-01"));
    }

    [Fact]
    public void FoldedLines_AndAlarms_DoNotDisturb()
    {
        var file = Read("BEGIN:VEVENT\nUID:b\nSUMMARY:Ein langer\n  Titel\\; mit\\nZeile\nDTSTART:20260105T080000Z\nBEGIN:VALARM\nSUMMARY:Alarm\nTRIGGER:-PT10M\nEND:VALARM\nDURATION:PT1H30M\nEND:VEVENT");
        var a = Assert.Single(file!.Between(new DateTime(2026, 1, 5), new DateTime(2026, 1, 6)));
        Assert.Equal("Ein langer Titel; mit\nZeile", a.Title);
        Assert.Equal(TimeSpan.FromMinutes(90), a.End - a.Start);
    }

    [Theory]
    [InlineData("<html>Not found</html>")]
    [InlineData("")]
    [InlineData("BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:a")]
    public void AnythingElse_IsNoCalendar(string text) => Assert.Null(CalendarFile.Read(new StringReader(text), Berlin, DateTime.MinValue));

    [Theory]
    [InlineData("https://calendar.google.com/calendar/ical/a/private-1/basic.ics", true)]
    [InlineData(" webcal://calendar.example.com/a.ics ", true)]
    [InlineData("http://calendar.google.com/a.ics", false)]
    [InlineData("file:///c:/a.ics", false)]
    [InlineData("hallo", false)]
    [InlineData(null, false)]
    public void Address_OnlyEncrypted(string? text, bool valid) => Assert.Equal(valid, CalendarLinks.Address(text) is { Scheme: "https" });

    [Fact]
    public void NewAppointment_FillsInTheForm()
    {
        var day = new DateTime(2026, 12, 24);
        Assert.Equal("https://calendar.google.com/calendar/render?action=TEMPLATE&text=Essen%20%26%20Trinken&dates=20261224T180000/20261224T193000&ctz=Europe%2FBerlin",
            CalendarLinks.NewAppointment(" Essen & Trinken ", day.AddHours(18), day.AddHours(19.5), false, "Europe/Berlin"));
        Assert.EndsWith("&dates=20261224/20261225", CalendarLinks.NewAppointment("a", day, day, true, "Europe/Berlin"));
    }

    [Theory]
    [InlineData("9", 540)]
    [InlineData("930", 570)]
    [InlineData("1815", 1095)]
    [InlineData("9:30", 570)]
    [InlineData("18.15 Uhr", 1095)]
    [InlineData("25", null)]
    [InlineData("abc", null)]
    [InlineData("", null)]
    public void Times_AsPeopleTypeThem(string text, int? minutes) => Assert.Equal(minutes, CalendarLinks.ParseTime(text)?.TotalMinutes);

    [Fact]
    public void Reminder_ComesOnceAndInTime()
    {
        var plan = new ReminderPlan();
        var start = new DateTime(2026, 12, 23, 18, 0, 0);
        Appointment[] all = [new("a", "A", null, start, start.AddHours(1), false), new("b", "B", null, start.Date, start.Date.AddDays(1), true)];
        Assert.Empty(plan.Due(all, start.AddMinutes(-11), 10));
        Assert.Equal("a", Assert.Single(plan.Due(all, start.AddMinutes(-10), 10)).Id);
        Assert.Empty(plan.Due(all, start.AddMinutes(-9), 10));
        Assert.Empty(new ReminderPlan().Due(all, start.AddMinutes(-5), -1));
        Assert.Empty(new ReminderPlan().Due(all, start.AddMinutes(3), 10));
        var restarted = new ReminderPlan();
        restarted.Restore(plan.Save());
        Assert.Empty(restarted.Due(all, start.AddMinutes(-9), 10));
        // Moved: a new reminder for the new time.
        Assert.Single(plan.Due([all[0] with { Start = start.AddMinutes(5) }], start, 10));
    }

    [Fact]
    public void Toast_IsValidXml()
    {
        var xml = System.Xml.Linq.XDocument.Parse(ReminderPlan.Toast("A & <B>\u0001", "18:00", "\"Hof\"", "https://a.b/?c=1&d=2"));
        Assert.Equal("https://a.b/?c=1&d=2", xml.Root!.Attribute("launch")!.Value);
        Assert.Equal(["A & <B>", "18:00", "\"Hof\""], xml.Descendants("text").Select(t => t.Value));
    }
}
