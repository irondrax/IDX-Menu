namespace IdxMenu.Core.Search;

public enum SearchResultKind
{
    App,
    Setting,
    Calculation,
    Command,
    Web,
    File,
}

/// <summary>A single search hit. The UI decides how to render and launch it based on <see cref="Kind"/>.</summary>
public sealed record SearchResult
{
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public required SearchResultKind Kind { get; init; }

    /// <summary>App id for <see cref="SearchResultKind.App"/> results.</summary>
    public string? AppId { get; init; }

    /// <summary>What to launch (ShellExecute target). For calculations the value to copy.</summary>
    public string? Target { get; init; }
    public string? Arguments { get; init; }

    /// <summary>Segoe Fluent Icons glyph used when there is no app icon.</summary>
    public string? Glyph { get; init; }

    public int Score { get; init; }
}

public sealed class SearchQuery
{
    public SearchQuery(string text)
    {
        Raw = text ?? string.Empty;
        Text = Raw.Trim();
        Normalized = Models.TextNormalizer.Normalize(Text);
    }

    public string Raw { get; }
    public string Text { get; }
    public string Normalized { get; }
    public bool IsEmpty => Text.Length == 0;
}

/// <summary>A source of search results (apps, settings, calculator, ...), inspired by KRunner's runners.</summary>
public interface ISearchProvider
{
    string Name { get; }
    bool IsEnabled { get; }
    IEnumerable<SearchResult> Search(SearchQuery query);
}
