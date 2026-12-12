using IdxMenu.Core.Update;

namespace IdxMenu.Core.Tests;

public class UpdateFeedTests
{
    private static AppVersion V(string s) => AppVersion.TryParse(s, out var v) ? v : throw new ArgumentException(s);

    private const string Feed = """
    [
      { "tag_name": "v0.4.0", "prerelease": true, "draft": true, "assets": [
          { "name": "IDX-Menu-v0.4.0.zip", "browser_download_url": "https://github.com/irondrax/IDX-Menu/releases/download/v0.4.0/IDX-Menu-v0.4.0.zip" } ] },
      { "tag_name": "v0.3.2", "prerelease": true, "html_url": "https://github.com/irondrax/IDX-Menu/releases/tag/v0.3.2", "body": "Notes", "assets": [
          { "name": "IDX-Menu-v0.3.2.zip", "browser_download_url": "https://github.com/irondrax/IDX-Menu/releases/download/v0.3.2/IDX-Menu-v0.3.2.zip" },
          { "name": "SHA256SUMS.txt", "browser_download_url": "https://github.com/irondrax/IDX-Menu/releases/download/v0.3.2/SHA256SUMS.txt" } ] },
      { "tag_name": "v0.3.1", "prerelease": false, "assets": [
          { "name": "IDX-Menu-v0.3.1.zip", "browser_download_url": "https://github.com/irondrax/IDX-Menu/releases/download/v0.3.1/IDX-Menu-v0.3.1.zip" } ] },
      { "tag_name": "v0.3.0", "prerelease": true, "assets": [
          { "name": "IDX-Menu-v0.3.0-win-x64.zip", "browser_download_url": "https://github.com/irondrax/IDX-Menu/releases/download/v0.3.0/IDX-Menu-v0.3.0-win-x64.zip" } ] }
    ]
    """;

    [Theory]
    [InlineData("0.3.1", "v0.3.0", 1)]
    [InlineData("1.0.0", "1.0.0-beta.1", 1)]
    [InlineData("0.10.0", "0.9.9", 1)]
    [InlineData("0.3.1.0", "0.3.1", 0)]
    public void ComparesVersions(string a, string b, int sign) => Assert.Equal(sign, Math.Sign(V(a).CompareTo(V(b))));

    [Theory]
    [InlineData("")]
    [InlineData("v")]
    [InlineData("1")]
    [InlineData("a.b.c")]
    [InlineData("1.2.3-")]
    public void RejectsBadVersions(string text) => Assert.False(AppVersion.TryParse(text, out _));

    [Fact]
    public void PicksTheNewestPublishedRelease()
    {
        var update = UpdateFeed.PickUpdate(Feed, V("0.3.0"), includePrereleases: true);
        Assert.NotNull(update);
        Assert.Equal("v0.3.2", update.Tag); // the draft v0.4.0 is skipped
        Assert.Equal("IDX-Menu-v0.3.2.zip", update.PackageName);
        Assert.EndsWith("SHA256SUMS.txt", update.ChecksumsUrl);
        Assert.Equal("Notes", update.Notes);
    }

    [Fact]
    public void RespectsThePrereleaseChoiceAndTheCurrentVersion()
    {
        Assert.Equal("v0.3.1", UpdateFeed.PickUpdate(Feed, V("0.3.0"), includePrereleases: false)?.Tag);
        Assert.Null(UpdateFeed.PickUpdate(Feed, V("0.3.2"), includePrereleases: true));
    }

    [Fact]
    public void SkipsReleasesWithoutTheSinglePackageAndForeignHosts()
    {
        const string feed = """
        [ { "tag_name": "v0.5.0", "assets": [
              { "name": "IDX-Menu-v0.5.0.zip", "browser_download_url": "http://github.com/x.zip" } ] },
          { "tag_name": "v0.4.0", "assets": [
              { "name": "IDX-Menu-v0.4.0.zip", "browser_download_url": "https://example.com/IDX-Menu-v0.4.0.zip" } ] },
          { "tag_name": "v0.3.0", "assets": [
              { "name": "IDX-Menu-v0.3.0-win-x64.zip", "browser_download_url": "https://github.com/a.zip" } ] } ]
        """;
        Assert.Null(UpdateFeed.PickUpdate(feed, V("0.2.0"), includePrereleases: true));
    }

    [Fact]
    public void ReadsChecksums()
    {
        var hash = new string('A', 64);
        var sums = $"{new string('b', 64)}  Other.zip\n{hash}  IDX-Menu-v0.3.2.zip\n";
        Assert.Equal(hash.ToLowerInvariant(), UpdateFeed.ChecksumFor(sums, "IDX-Menu-v0.3.2.zip"));
        Assert.Null(UpdateFeed.ChecksumFor(sums, "missing.zip"));
    }
}
