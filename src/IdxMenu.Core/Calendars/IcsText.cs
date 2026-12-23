using System.Globalization;
using System.Text;

namespace IdxMenu.Core.Calendars;

/// <summary>The notation of calendar files (RFC 5545).</summary>
internal static class IcsText
{
    /// <summary>Lines, with the broken long ones put together again.</summary>
    public static IEnumerable<string> Lines(TextReader reader)
    {
        StringBuilder? current = null;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 0 && line[0] is ' ' or '\t')
            {
                current?.Append(line, 1, line.Length - 1);
                continue;
            }
            if (current is { Length: > 0 }) yield return current.ToString();
            current = new StringBuilder(line);
        }
        if (current is { Length: > 0 }) yield return current.ToString();
    }

    /// <summary>NAME;PARAMETER=x:value – a colon inside quotes does not count.</summary>
    public static (string Name, Dictionary<string, string> Parameters, string Value)? Split(string line)
    {
        var quoted = false;
        var colon = -1;
        for (var i = 0; i < line.Length && colon < 0; i++)
        {
            if (line[i] == '"') quoted = !quoted;
            else if (line[i] == ':' && !quoted) colon = i;
        }
        if (colon < 0) return null;
        var parts = line[..colon].Split(';');
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in parts.Skip(1))
            if (part.IndexOf('=') is > 0 and var equals) parameters[part[..equals]] = part[(equals + 1)..].Trim('"');
        return (parts[0].ToUpperInvariant(), parameters, line[(colon + 1)..]);
    }

    public static string Unescape(string text)
    {
        if (!text.Contains('\\')) return text.Trim();
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i + 1 >= text.Length) { result.Append(text[i]); continue; }
            i++;
            result.Append(text[i] is 'n' or 'N' ? '\n' : text[i]);
        }
        return result.ToString().Trim();
    }

    /// <summary>No appointment is longer, and far from the limits of <see cref="DateTime"/> nothing can overflow.</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromDays(36_500);
    private static readonly DateTime LastTime = new(9000, 12, 31);

    /// <summary>20261223, 20261223T163000 or the same with Z. Some programs write 99991231 for "forever".</summary>
    public static DateTime? Time(string text) =>
        DateTime.TryParseExact(text.TrimEnd('Z', 'z'), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time < LastTime ? time : LastTime : null;

    private static readonly string[] Formats = ["yyyyMMdd", "yyyyMMdd'T'HHmmss"];

    /// <summary>P1D, PT1H30M, P2W …</summary>
    public static TimeSpan? Duration(string text)
    {
        var result = TimeSpan.Zero;
        var number = 0L;
        foreach (var c in text.TrimStart('+', '-'))
        {
            if (char.IsAsciiDigit(c)) { number = Math.Min(number * 10 + (c - '0'), 1_000_000); continue; }
            switch (c)
            {
                case 'W': result += TimeSpan.FromDays(7 * number); break;
                case 'D': result += TimeSpan.FromDays(number); break;
                case 'H': result += TimeSpan.FromHours(number); break;
                case 'M': result += TimeSpan.FromMinutes(number); break;
                case 'S': result += TimeSpan.FromSeconds(number); break;
                case 'P' or 'T': break;
                default: return null;
            }
            number = 0;
            if (result > MaxLength) result = MaxLength;
        }
        return text.StartsWith('-') ? -result : result;
    }
}
