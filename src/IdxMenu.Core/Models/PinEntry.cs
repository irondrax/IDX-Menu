namespace IdxMenu.Core.Models;

/// <summary>
/// A pinned item (favorite). Either references an app/location (<see cref="Target"/>) or is a folder
/// containing other pins (<see cref="Children"/> != null).
/// </summary>
public sealed class PinEntry
{
    /// <summary>App id (see <see cref="AppEntry.Id"/>) or a path/URI for non-app pins.</summary>
    public string? Target { get; set; }

    /// <summary>Custom title; for folders the folder name.</summary>
    public string? Title { get; set; }

    /// <summary>Non-null for folders.</summary>
    public List<PinEntry>? Children { get; set; }

    public bool IsFolder => Children is not null;

    public static PinEntry ForApp(string appId) => new() { Target = appId };

    public static PinEntry Folder(string title, IEnumerable<PinEntry>? children = null) =>
        new() { Title = title, Children = children?.ToList() ?? new List<PinEntry>() };
}

/// <summary>A tile inside a Windows 10 style tile group.</summary>
public sealed class TileEntry
{
    public required string Target { get; set; }
    public TileSize Size { get; set; } = TileSize.Medium;
    /// <summary>Optional custom background color (#AARRGGBB). Null = accent color.</summary>
    public string? Color { get; set; }
}

/// <summary>A named group of tiles (Windows 10 style).</summary>
public sealed class TileGroup
{
    public string Title { get; set; } = string.Empty;
    public List<TileEntry> Tiles { get; set; } = new();
}
