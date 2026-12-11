using IdxMenu.Core.Models;

namespace IdxMenu.Core.Search;

/// <summary>
/// Scores how well a query matches a text. Higher is better, a negative value means "no match".
/// Rules (in order of strength): exact match, prefix, word prefix, acronym ("vsc" → "Visual Studio Code"),
/// substring, and finally an in-order subsequence with gap penalties.
/// Matching is case and accent insensitive.
/// </summary>
public static class FuzzyMatcher
{
    public const int NoMatch = -1;

    public static int Score(string query, string text)
    {
        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrEmpty(text)) return NoMatch;
        var q = TextNormalizer.Normalize(query.Trim());
        var t = TextNormalizer.Normalize(text);
        return ScoreNormalized(q, t);
    }

    /// <summary>Same as <see cref="Score"/> for already normalized input (hot path in search).</summary>
    public static int ScoreNormalized(string q, string t)
    {
        if (q.Length == 0 || t.Length == 0) return NoMatch;

        if (t == q) return 1000;
        if (t.StartsWith(q, StringComparison.Ordinal)) return 900 - Math.Min(100, t.Length - q.Length);

        // Multi word query: every word must match the start of some word in the text.
        var qWords = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var tWords = SplitWords(t);
        if (qWords.Length > 1)
        {
            var allMatch = qWords.All(qw => tWords.Any(tw => tw.StartsWith(qw, StringComparison.Ordinal)));
            if (allMatch) return 800 - Math.Min(100, t.Length - q.Length);
        }

        // Single word prefix of a later word: "code" → "Visual Studio Code".
        for (var i = 1; i < tWords.Count; i++)
        {
            if (tWords[i].StartsWith(q, StringComparison.Ordinal)) return 750 - i * 10 - Math.Min(50, t.Length - q.Length);
        }

        // Acronym: first letters of the words.
        if (q.Length >= 2 && tWords.Count >= q.Length)
        {
            var acronym = string.Concat(tWords.Select(w => w[0]));
            if (acronym.StartsWith(q, StringComparison.Ordinal)) return 700 - (acronym.Length - q.Length) * 5;
        }

        var index = t.IndexOf(q, StringComparison.Ordinal);
        if (index > 0) return 600 - Math.Min(100, index * 5);

        if (q.Length < 2) return NoMatch;
        return SubsequenceScore(q, t);
    }

    private static List<string> SplitWords(string t)
    {
        var words = new List<string>();
        var start = -1;
        for (var i = 0; i <= t.Length; i++)
        {
            var isSep = i == t.Length || !char.IsLetterOrDigit(t[i]);
            if (!isSep && start < 0) start = i;
            else if (isSep && start >= 0)
            {
                words.Add(t[start..i]);
                start = -1;
            }
        }
        return words;
    }

    /// <summary>In-order character subsequence. Consecutive characters and word starts are rewarded.</summary>
    private static int SubsequenceScore(string q, string t)
    {
        var score = 0;
        var ti = 0;
        var lastMatch = -2;
        var gaps = 0;
        foreach (var qc in q)
        {
            var found = false;
            while (ti < t.Length)
            {
                if (t[ti] == qc)
                {
                    var wordStart = ti == 0 || !char.IsLetterOrDigit(t[ti - 1]);
                    score += ti == lastMatch + 1 ? 15 : 5;
                    if (wordStart) score += 10;
                    if (lastMatch >= 0 && ti != lastMatch + 1) gaps++;
                    lastMatch = ti;
                    ti++;
                    found = true;
                    break;
                }
                ti++;
            }
            if (!found) return NoMatch;
        }

        // Too scattered matches are noise.
        if (gaps > Math.Max(3, q.Length / 2 + 1)) return NoMatch;
        return Math.Clamp(200 + score - gaps * 20 - Math.Min(100, t.Length - q.Length), 1, 500);
    }
}
