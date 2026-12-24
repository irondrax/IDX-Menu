using System.Text.Json.Serialization;

namespace IdxMenu.Core.Models;

/// <summary>Kind of a launchable entry.</summary>
public enum AppKind
{
    /// <summary>Classic Win32 application (usually a .lnk in the Start Menu folders).</summary>
    Desktop,
    /// <summary>Packaged (MSIX/UWP/Store) application identified by its AppUserModelID.</summary>
    Packaged,
    /// <summary>A folder, a file or a shell location (e.g. "shell:Downloads").</summary>
    Location,
    /// <summary>A web or settings URI (http:, ms-settings:, ...).</summary>
    Uri,
}

/// <summary>
/// An application known to IDX-Menu. Instances are produced by the platform specific indexer
/// and cached as JSON so the menu is available instantly at startup.
/// </summary>
public sealed class AppEntry
{
    /// <summary>Stable identifier: the shell parsing name inside shell:AppsFolder (AUMID or path).</summary>
    public required string Id { get; init; }

    /// <summary>Display name as shown by the shell.</summary>
    public required string Name { get; init; }

    public AppKind Kind { get; init; }

    /// <summary>What to pass to ShellExecute to start the app.</summary>
    public required string LaunchTarget { get; init; }

    /// <summary>Resolved target executable for desktop apps (used for "Open file location").</summary>
    public string? TargetPath { get; init; }

    /// <summary>Path of the .lnk file inside the Start Menu folders, if any.</summary>
    public string? ShortcutPath { get; init; }

    /// <summary>Folder relative to "Start Menu\Programs", e.g. "Microsoft Office Tools". Empty for root entries.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>Optional description (shortcut comment), used by search.</summary>
    public string? Description { get; init; }

    [JsonIgnore]
    public string SortKey => Name;

    /// <summary>First letter used to group the "All apps" list ("#" for digits/symbols).</summary>
    [JsonIgnore]
    public string GroupLetter => LetterOf(Name);

    public static string LetterOf(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "#";
        var c = char.ToUpperInvariant(TextNormalizer.RemoveDiacritics(name[0].ToString())[0]);
        return char.IsLetter(c) ? c.ToString() : "#";
    }

    public bool IsSameAs(AppEntry other) =>
        (Id, Name, Kind, LaunchTarget, TargetPath, ShortcutPath, Folder, Description)
        == (other.Id, other.Name, other.Kind, other.LaunchTarget, other.TargetPath, other.ShortcutPath, other.Folder, other.Description);

    public override string ToString() => $"{Name} ({Id})";
}
