using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Search.Providers;

/// <summary>Searches installed applications by name (and description), boosted by usage.</summary>
public sealed class AppSearchProvider(
    Func<IReadOnlyList<AppEntry>> apps,
    UsageStore? usage,
    Func<bool> isEnabled) : ISearchProvider
{
    public string Name => "Apps";
    public bool IsEnabled => isEnabled();

    public IEnumerable<SearchResult> Search(SearchQuery query)
    {
        if (query.Normalized.Length == 0) yield break;
        foreach (var app in apps())
        {
            var score = FuzzyMatcher.ScoreNormalized(query.Normalized, TextNormalizer.Normalize(app.Name));
            if (score < 0 && !string.IsNullOrEmpty(app.Description))
            {
                var d = FuzzyMatcher.ScoreNormalized(query.Normalized, TextNormalizer.Normalize(app.Description));
                if (d >= 600) score = d / 2; // only clear description hits
            }
            if (score < 0 && !string.IsNullOrEmpty(app.TargetPath))
            {
                // Allow searching by executable name, e.g. "cmd", "mspaint".
                var exe = Path.GetFileNameWithoutExtension(app.TargetPath.Replace('\\', '/'));
                var e = FuzzyMatcher.ScoreNormalized(query.Normalized, TextNormalizer.Normalize(exe));
                if (e >= 800) score = e - 150;
            }
            if (score < 0) continue;

            // Frecency boost: frequently used apps rise to the top, capped so a good text
            // match still beats a heavily used poor match.
            var boost = usage is null ? 0 : (int)Math.Min(150, usage.Score(app.Id) * 15);
            yield return new SearchResult
            {
                Title = app.Name,
                Subtitle = app.Kind == AppKind.Packaged ? null : app.Folder,
                Kind = SearchResultKind.App,
                AppId = app.Id,
                Target = app.LaunchTarget,
                Score = score + boost + 20, // apps win ties against other providers
            };
        }
    }
}
