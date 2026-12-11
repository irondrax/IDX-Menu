using IdxMenu.Core.Localization;

namespace IdxMenu.Core.Search.Providers;

/// <summary>Always offers "Search the web for …" as the last result.</summary>
public sealed class WebSearchProvider(Func<string> urlTemplate, Func<bool> isEnabled) : ISearchProvider
{
    public string Name => "Web";
    public bool IsEnabled => isEnabled();

    public IEnumerable<SearchResult> Search(SearchQuery query)
    {
        if (query.Text.Length < 2 || query.Text.StartsWith('>') || query.Text.StartsWith('=')) yield break;
        var template = urlTemplate();
        if (!template.Contains("{0}")) yield break;
        yield return new SearchResult
        {
            Title = Loc.Format("Search_WebFor", query.Text),
            Subtitle = new Uri(template.Replace("{0}", "x")).Host,
            Kind = SearchResultKind.Web,
            Target = template.Replace("{0}", Uri.EscapeDataString(query.Text)),
            Glyph = "\uE721",
            Score = 1,
        };
    }
}
