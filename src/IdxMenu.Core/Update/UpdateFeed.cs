using System.Text.Json;

namespace IdxMenu.Core.Update;

/// <summary>A newer release that can be installed.</summary>
public sealed record UpdateInfo(
    AppVersion Version,
    string Tag,
    string PackageUrl,
    string PackageName,
    string? ChecksumsUrl,
    string PageUrl,
    bool IsPrerelease,
    string Notes);

/// <summary>"0.3.1" or "v0.4.0-beta.2". Pre-releases sort before the final version.</summary>
public readonly record struct AppVersion(int Major, int Minor, int Patch, string? Suffix) : IComparable<AppVersion>
{
    public static bool TryParse(string? text, out AppVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        if (t.StartsWith('v') || t.StartsWith('V')) t = t[1..];
        string? suffix = null;
        var dash = t.IndexOf('-');
        if (dash >= 0)
        {
            suffix = t[(dash + 1)..];
            t = t[..dash];
            if (suffix.Length == 0) return false;
        }
        var parts = t.Split('.');
        if (parts.Length is < 2 or > 4) return false;
        var numbers = new int[3];
        for (var i = 0; i < Math.Min(3, parts.Length); i++)
        {
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        }
        version = new AppVersion(numbers[0], numbers[1], numbers[2], suffix);
        return true;
    }

    public int CompareTo(AppVersion other)
    {
        var c = Major.CompareTo(other.Major);
        if (c == 0) c = Minor.CompareTo(other.Minor);
        if (c == 0) c = Patch.CompareTo(other.Patch);
        if (c != 0) return c;
        if (Suffix is null) return other.Suffix is null ? 0 : 1;
        if (other.Suffix is null) return -1;
        return string.Compare(Suffix, other.Suffix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool operator >(AppVersion a, AppVersion b) => a.CompareTo(b) > 0;
    public static bool operator <(AppVersion a, AppVersion b) => a.CompareTo(b) < 0;

    public override string ToString() => Suffix is null ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}.{Patch}-{Suffix}";
}

/// <summary>Reads the GitHub release list and picks the newest installable release.</summary>
public static class UpdateFeed
{
    public const string ReleasesApi = "https://api.github.com/repos/irondrax/IDX-Menu/releases?per_page=20";
    public const string ChecksumsName = "SHA256SUMS.txt";

    /// <summary>
    /// The newest release above <paramref name="current"/> that carries a single package "IDX-Menu-vX.Y.Z.zip"
    /// (older releases with one ZIP per architecture are skipped). Drafts are ignored; pre-releases only when allowed.
    /// </summary>
    public static UpdateInfo? PickUpdate(string releasesJson, AppVersion current, bool includePrereleases)
    {
        using var doc = JsonDocument.Parse(releasesJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

        UpdateInfo? best = null;
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            if (Bool(release, "draft")) continue;
            var prerelease = Bool(release, "prerelease");
            if (prerelease && !includePrereleases) continue;
            var tag = Str(release, "tag_name");
            if (!AppVersion.TryParse(tag, out var version) || !(version > current)) continue;
            if (best is not null && !(version > best.Version)) continue;

            var packageName = $"IDX-Menu-{tag}.zip";
            string? packageUrl = null, sumsUrl = null;
            if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = Str(asset, "name");
                    var url = Str(asset, "browser_download_url");
                    if (url is null || !IsTrustedUrl(url)) continue;
                    if (string.Equals(name, packageName, StringComparison.OrdinalIgnoreCase)) packageUrl = url;
                    else if (string.Equals(name, ChecksumsName, StringComparison.OrdinalIgnoreCase)) sumsUrl = url;
                }
            }
            if (packageUrl is null) continue;

            best = new UpdateInfo(version, tag!, packageUrl, packageName, sumsUrl,
                Str(release, "html_url") ?? "https://github.com/irondrax/IDX-Menu/releases",
                prerelease, Str(release, "body") ?? string.Empty);
        }
        return best;
    }

    /// <summary>Downloads only from GitHub over HTTPS.</summary>
    public static bool IsTrustedUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>The SHA-256 of <paramref name="fileName"/> in a "sha256sum" file ("hash  name" per line), lower case.</summary>
    public static string? ChecksumFor(string checksums, string fileName)
    {
        foreach (var raw in checksums.Split('\n'))
        {
            var line = raw.Trim();
            var space = line.IndexOf(' ');
            if (space != 64) continue;
            var name = line[space..].Trim().TrimStart('*');
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase))
                return line[..64].ToLowerInvariant();
        }
        return null;
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
