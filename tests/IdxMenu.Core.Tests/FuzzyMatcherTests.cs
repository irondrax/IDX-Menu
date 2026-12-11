using IdxMenu.Core.Search;

namespace IdxMenu.Core.Tests;

public class FuzzyMatcherTests
{
    [Theory]
    [InlineData("note", "Notepad")]
    [InlineData("NOTE", "notepad")]
    [InlineData("code", "Visual Studio Code")]
    [InlineData("vsc", "Visual Studio Code")]
    [InlineData("vis cod", "Visual Studio Code")]
    [InlineData("grosse", "Größe ändern")]
    [InlineData("ntpd", "Notepad")]
    [InlineData("pad", "Notepad")]
    public void Matches(string query, string text)
    {
        Assert.True(FuzzyMatcher.Score(query, text) > 0);
    }

    [Theory]
    [InlineData("xyz", "Notepad")]
    [InlineData("", "Notepad")]
    [InlineData("z", "Notepad")]
    [InlineData("npadxx", "Notepad")]
    public void DoesNotMatch(string query, string text)
    {
        Assert.Equal(FuzzyMatcher.NoMatch, FuzzyMatcher.Score(query, text));
    }

    [Fact]
    public void RanksExactOverPrefixOverWordOverAcronymOverSubstringOverFuzzy()
    {
        var exact = FuzzyMatcher.Score("paint", "Paint");
        var prefix = FuzzyMatcher.Score("paint", "Paint 3D");
        var word = FuzzyMatcher.Score("paint", "Corel Paint Shop");
        var acronym = FuzzyMatcher.Score("cps", "Corel Paint Shop");
        var substring = FuzzyMatcher.Score("aint", "Paint");
        var fuzzy = FuzzyMatcher.Score("pnt", "Paint");

        Assert.True(exact > prefix, $"{exact} > {prefix}");
        Assert.True(prefix > word, $"{prefix} > {word}");
        Assert.True(word > acronym, $"{word} > {acronym}");
        Assert.True(acronym > substring, $"{acronym} > {substring}");
        Assert.True(substring > fuzzy, $"{substring} > {fuzzy}");
    }

    [Fact]
    public void ShorterTextWinsForSamePrefix()
    {
        Assert.True(FuzzyMatcher.Score("word", "Word") > FuzzyMatcher.Score("word", "WordPad"));
        Assert.True(FuzzyMatcher.Score("word", "WordPad") > FuzzyMatcher.Score("word", "Wordpress Desktop Client"));
    }
}
