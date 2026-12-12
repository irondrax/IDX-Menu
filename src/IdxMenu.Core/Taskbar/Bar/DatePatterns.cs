using System.Text.RegularExpressions;

namespace IdxMenu.Core.Taskbar.Bar;

public static partial class DatePatterns
{
    /// <summary>
    /// A numeric date pattern without the year, e.g. "dd.MM.yyyy" → "dd.MM.", "M/d/yyyy" → "M/d",
    /// "yyyy-MM-dd" → "MM-dd". Used where the full date does not fit (vertical bar).
    /// </summary>
    public static string WithoutYear(string pattern)
    {
        // Drop the year with the separator that joins it to the rest.
        var result = YearAtEnd().Replace(pattern, string.Empty);
        result = YearAtStart().Replace(result, string.Empty);
        result = YearInside().Replace(result, "$1");
        if (result.Length == 0 || result.Contains('y')) return "d.M.";
        // German style: "dd.MM" reads better as "dd.MM."
        return result.EndsWith('.') || !result.Contains('.') ? result : result + ".";
    }

    [GeneratedRegex(@"[^dMy]*y+[^dMy]*$")] private static partial Regex YearAtEnd();
    [GeneratedRegex(@"^[^dMy]*y+[^dMy]*")] private static partial Regex YearAtStart();
    [GeneratedRegex(@"([^dMy]+)y+[^dMy]*")] private static partial Regex YearInside();
}
