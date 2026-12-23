using IdxMenu.Core.Models;

namespace IdxMenu.Core.Settings;

/// <summary>
/// What is pinned in the start menu, also inside folders. Pinned items are left out of "Most used" and "Recommended":
/// they would be in the menu twice.
/// </summary>
public sealed class PinnedItems
{
    private readonly HashSet<string> _targets = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(string Name, string Path)> _programs = [];

    public PinnedItems(IEnumerable<PinEntry> pins, Func<string, AppEntry?> find)
    {
        foreach (var pin in pins.SelectMany(p => p.Children is { } children ? children : [p]))
        {
            if (pin.Target is not { Length: > 0 } target) continue;
            _targets.Add(target);
            if (find(target) is not { } app) continue;
            _targets.Add(app.Id);
            foreach (var path in new[] { app.TargetPath, app.ShortcutPath })
                if (!string.IsNullOrEmpty(path)) _targets.Add(path);
            if (Program(app) is { } program) _programs.Add(program);
        }
    }

    /// <summary>The app itself or a second entry of the same program.</summary>
    public bool Contains(AppEntry app) => _targets.Contains(app.Id) || (Program(app) is { } program && _programs.Contains(program));

    public bool Contains(string path) => _targets.Contains(path);

    /// <summary>The name counts as well: the web apps of a browser all start the same file.</summary>
    private static (string, string)? Program(AppEntry app) =>
        string.IsNullOrEmpty(app.TargetPath) ? null : (app.Name.ToUpperInvariant(), app.TargetPath.ToUpperInvariant());
}
