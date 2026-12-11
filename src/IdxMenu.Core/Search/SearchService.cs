namespace IdxMenu.Core.Search;

/// <summary>Runs all enabled providers and merges their results by score.</summary>
public sealed class SearchService
{
    private readonly List<ISearchProvider> _providers = new();

    public SearchService(IEnumerable<ISearchProvider> providers)
    {
        _providers.AddRange(providers);
    }

    public IReadOnlyList<ISearchProvider> Providers => _providers;

    public IReadOnlyList<SearchResult> Search(string text, int maxResults)
    {
        var query = new SearchQuery(text);
        if (query.IsEmpty) return Array.Empty<SearchResult>();

        var results = new List<SearchResult>();
        foreach (var provider in _providers)
        {
            if (!provider.IsEnabled) continue;
            try
            {
                results.AddRange(provider.Search(query));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A broken provider must never break the menu.
                System.Diagnostics.Debug.WriteLine($"Search provider {provider.Name} failed: {ex}");
            }
        }

        // Stable ordering: score, then kind (apps first), then title.
        return results
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Kind)
            .ThenBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)
            .Take(maxResults)
            .ToList();
    }
}
