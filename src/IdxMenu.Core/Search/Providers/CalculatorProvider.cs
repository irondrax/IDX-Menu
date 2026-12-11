using IdxMenu.Core.Localization;

namespace IdxMenu.Core.Search.Providers;

/// <summary>Evaluates "=expression" or plain arithmetic like "12*7+1".</summary>
public sealed class CalculatorProvider(Func<bool> isEnabled) : ISearchProvider
{
    public string Name => "Calculator";
    public bool IsEnabled => isEnabled();

    public IEnumerable<SearchResult> Search(SearchQuery query)
    {
        var text = query.Text;
        var explicitCalc = text.StartsWith('=');
        if (explicitCalc) text = text[1..];
        else if (!ExpressionEvaluator.LooksLikeMath(text)) yield break;

        if (!ExpressionEvaluator.TryEvaluate(text, out var value)) yield break;

        var formatted = ExpressionEvaluator.Format(value, Loc.Culture);
        yield return new SearchResult
        {
            Title = "= " + formatted,
            Subtitle = Loc.Get("Search_CopyResult"),
            Kind = SearchResultKind.Calculation,
            Target = formatted,
            Glyph = "\uE8EF",
            Score = explicitCalc ? 2000 : 1100,
        };
    }
}
