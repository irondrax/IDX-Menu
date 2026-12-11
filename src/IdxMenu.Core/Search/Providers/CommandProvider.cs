using System.Text.RegularExpressions;
using IdxMenu.Core.Localization;

namespace IdxMenu.Core.Search.Providers;

/// <summary>
/// KRunner-like shell runner:
///  ">command"  runs a command in a console,
///  paths ("C:\", "%TEMP%", "\\server") open in Explorer,
///  URLs ("github.com", "https://...") open in the browser.
/// </summary>
public sealed partial class CommandProvider(Func<bool> isEnabled) : ISearchProvider
{
    public string Name => "Commands";
    public bool IsEnabled => isEnabled();

    [GeneratedRegex(@"^(https?://|www\.)\S+$|^[a-z0-9-]+(\.[a-z0-9-]+)*\.(com|de|org|net|io|dev|info|eu|at|ch|app|ai|gov|edu|co|uk|me|tv)(/\S*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"^([a-zA-Z]:[\\/]|\\\\|%[^%]+%|~[\\/]|shell:)", RegexOptions.CultureInvariant)]
    private static partial Regex PathRegex();

    public IEnumerable<SearchResult> Search(SearchQuery query)
    {
        var text = query.Text;

        if (text.StartsWith('>') && text.Length > 1)
        {
            var command = text[1..].Trim();
            if (command.Length == 0) yield break;
            yield return new SearchResult
            {
                Title = command,
                Subtitle = Loc.Get("Search_RunCommand"),
                Kind = SearchResultKind.Command,
                Target = "cmd.exe",
                Arguments = "/k " + command,
                Glyph = "\uE756",
                Score = 2000,
            };
            yield break;
        }

        if (PathRegex().IsMatch(text))
        {
            yield return new SearchResult
            {
                Title = text,
                Subtitle = Loc.Get("Search_OpenPath"),
                Kind = SearchResultKind.Command,
                Target = text,
                Glyph = "\uE838",
                Score = 1500,
            };
            yield break;
        }

        if (!text.Contains(' ') && UrlRegex().IsMatch(text))
        {
            var url = text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? text : "https://" + text;
            yield return new SearchResult
            {
                Title = url,
                Subtitle = Loc.Get("Search_OpenUrl"),
                Kind = SearchResultKind.Command,
                Target = url,
                Glyph = "\uE774",
                Score = 1200,
            };
        }
    }
}
