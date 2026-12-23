using IdxMenu.Core.Calendars;

namespace IdxMenu.Core.Tests;

public class NextAppointmentTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 14, 0, 0);

    private static Appointment At(string title, double hours, double length = 1) =>
        new(title, title, null, Now.AddHours(hours), Now.AddHours(hours + length), false);

    private static Appointment Day(string title, int days, int length = 1) =>
        new(title, title, null, Now.Date.AddDays(days), Now.Date.AddDays(days + length), true);

    private static string? Next(params Appointment[] all) => NextAppointment.Find(all, Now)?.Title;

    [Fact]
    public void TheEarliestThatIsStillToComeIsShown()
    {
        Assert.Null(Next());
        Assert.Equal("a", Next(At("b", 5), At("a", 2), At("past", -3)));
        Assert.Equal("a", Next(At("a", 24 * 27), At("too far", 24 * 29)));
        Assert.Null(Next(At("too far", 24 * 29)));
    }

    [Fact]
    public void OneThatHasBegunStaysForAMoment()
    {
        Assert.Equal("begun", Next(At("begun", -0.1), At("later", 1)));
        Assert.Equal("later", Next(At("begun", -0.2), At("later", 1)));
        Assert.Equal("later", Next(At("over", -0.1, 0.05), At("later", 1)));
        Assert.Equal("no length", Next(At("no length", 0, 0)));
    }

    [Fact]
    public void AllDayOnesDoNotHideThoseWithATime()
    {
        Assert.Equal("meeting", Next(Day("holiday", 0), At("meeting", 24)));
        Assert.Equal("holiday", Next(Day("later", 3), Day("holiday", -1, 3)));
        Assert.Null(Next(Day("yesterday", -1)));
    }

    [Theory]
    [InlineData(61, null)]
    [InlineData(60, 60)]
    [InlineData(19.5, 20)]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    public void MinutesAreCountedWithinTheHour(double minutes, int? expected) =>
        Assert.Equal(expected, NextAppointment.MinutesUntil(At("a", minutes / 60), Now));

    [Fact]
    public void AllDayHasNoMinutes() => Assert.Null(NextAppointment.MinutesUntil(Day("a", 0), Now));
}
