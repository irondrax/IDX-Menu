using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Search;
using IdxMenu.Core.Search.Providers;

namespace IdxMenu.Core.Tests;

public class SearchServiceTests
{
    private static readonly IReadOnlyList<AppEntry> Apps =
    [
        new AppEntry { Id = "notepad", Name = "Notepad", LaunchTarget = "notepad", TargetPath = @"C:\Windows\notepad.exe" },
        new AppEntry { Id = "npp", Name = "Notepad++", LaunchTarget = "npp" },
        new AppEntry { Id = "calc", Name = "Calculator", LaunchTarget = "calc", Kind = AppKind.Packaged },
        new AppEntry { Id = "code", Name = "Visual Studio Code", LaunchTarget = "code" },
        new AppEntry { Id = "cmd", Name = "Command Prompt", LaunchTarget = "cmd", TargetPath = @"C:\Windows\System32\cmd.exe" },
    ];

    private static SearchService Create() => new(
    [
        new AppSearchProvider(() => Apps, null, () => true),
        new SystemSettingsProvider(() => true),
        new CalculatorProvider(() => true),
        new CommandProvider(() => true),
        new WebSearchProvider(() => "https://example.com/?q={0}", () => true),
    ]);

    [Fact]
    public void FindsAppsFirst()
    {
        var results = Create().Search("note", 10);
        Assert.Equal("Notepad", results[0].Title);
        Assert.Equal(SearchResultKind.App, results[0].Kind);
        Assert.Contains(results, r => r.Title == "Notepad++");
        Assert.Equal(SearchResultKind.Web, results[^1].Kind);
    }

    [Fact]
    public void FindsByExecutableName()
    {
        var results = Create().Search("cmd", 10);
        Assert.Equal("Command Prompt", results[0].Title);
    }

    [Fact]
    public void CalculatesExplicitAndImplicit()
    {
        var explicitResult = Create().Search("=6*7", 5)[0];
        Assert.Equal(SearchResultKind.Calculation, explicitResult.Kind);
        Assert.Equal("42", explicitResult.Target);

        var implicitResult = Create().Search("6*7", 5)[0];
        Assert.Equal(SearchResultKind.Calculation, implicitResult.Kind);
    }

    [Fact]
    public void RunsCommandsPathsAndUrls()
    {
        var command = Create().Search(">ipconfig /all", 5)[0];
        Assert.Equal(SearchResultKind.Command, command.Kind);
        Assert.Equal("/k ipconfig /all", command.Arguments);

        var path = Create().Search(@"C:\Windows", 5)[0];
        Assert.Equal(@"C:\Windows", path.Target);

        var url = Create().Search("github.com", 5)[0];
        Assert.Equal("https://github.com", url.Target);
    }

    [Fact]
    public void FindsSettingsInBothLanguages()
    {
        Loc.SetLanguage("de");
        try
        {
            var results = Create().Search("wlan", 10);
            Assert.Contains(results, r => r.Kind == SearchResultKind.Setting && r.Target == "ms-settings:network-wifi");
            var english = Create().Search("display", 10);
            Assert.Contains(english, r => r.Target == "ms-settings:display");
        }
        finally
        {
            Loc.SetLanguage("en");
        }
    }

    [Fact]
    public void WebSearchEscapesQuery()
    {
        var web = Create().Search("hello world & more", 20).Single(r => r.Kind == SearchResultKind.Web);
        Assert.Equal("https://example.com/?q=hello%20world%20%26%20more", web.Target);
    }

    [Fact]
    public void EmptyQueryGivesNothing()
    {
        Assert.Empty(Create().Search("   ", 10));
    }

    [Fact]
    public void BrokenProviderDoesNotBreakSearch()
    {
        var service = new SearchService([new ThrowingProvider(), new AppSearchProvider(() => Apps, null, () => true)]);
        Assert.NotEmpty(service.Search("note", 5));
    }

    private sealed class ThrowingProvider : ISearchProvider
    {
        public string Name => "Throwing";
        public bool IsEnabled => true;
        public IEnumerable<SearchResult> Search(SearchQuery query) => throw new InvalidOperationException("boom");
    }
}
