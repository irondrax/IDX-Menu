using System.Globalization;

namespace IdxMenu.Core.Calendars;

/// <summary>Addresses of Google Calendar.</summary>
public static class CalendarLinks
{
    public const string Settings = "https://calendar.google.com/calendar/r/settings";

    /// <summary>The private address as typed or pasted; null when it cannot be one. Only encrypted connections.</summary>
    public static Uri? Address(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) text = "https://" + text["webcal://".Length..];
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Contains('.') && uri.UserInfo.Length == 0
            ? uri : null;
    }

    public static string Day(DateTime day) => $"https://calendar.google.com/calendar/r/day/{day.Year}/{day.Month}/{day.Day}";

    /// <summary>The filled in form for a new appointment; the user saves it there.</summary>
    /// <param name="zone">IANA name of the time zone, if known.</param>
    public static string NewAppointment(string title, DateTime start, DateTime end, bool allDay, string? zone)
    {
        var culture = CultureInfo.InvariantCulture;
        // The last day of an all-day appointment is not part of it any more.
        var dates = allDay
            ? $"{start.ToString("yyyyMMdd", culture)}/{end.Date.AddDays(1).ToString("yyyyMMdd", culture)}"
            : $"{start.ToString("yyyyMMdd'T'HHmmss", culture)}/{end.ToString("yyyyMMdd'T'HHmmss", culture)}";
        var result = $"https://calendar.google.com/calendar/render?action=TEMPLATE&text={Uri.EscapeDataString(title.Trim())}&dates={dates}";
        return string.IsNullOrEmpty(zone) || allDay ? result : result + "&ctz=" + Uri.EscapeDataString(zone);
    }

    /// <summary>A time as people type it: 9, 930, 9:30, 09.30, 9 Uhr; null when it is none.</summary>
    public static TimeSpan? ParseTime(string? text)
    {
        if (text is null) return null;
        text = text.Replace("Uhr", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (text.All(char.IsAsciiDigit) && text.Length is >= 1 and <= 4)
            text = text.Length <= 2 ? text + ":00" : text[..^2] + ":" + text[^2..];
        text = text.Replace('.', ':');
        return DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out var time)
               && time.Date == DateTime.MinValue.Date
            ? time.TimeOfDay : null;
    }
}
