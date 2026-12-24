using IdxMenu.Core.Categories;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Catalog;

/// <summary>Produces the list of installed apps (implemented by the Windows platform layer).</summary>
public interface IAppIndexer
{
    IReadOnlyList<AppEntry> Index(CancellationToken cancellationToken);
}

/// <summary>A folder of the Start Menu "Programs" tree (Windows 7 style "All programs").</summary>
public sealed class FolderNode
{
    public required string Name { get; init; }
    public List<FolderNode> Folders { get; } = new();
    public List<AppEntry> Apps { get; } = new();
}

/// <summary>
/// Holds the current set of apps. Starts from a JSON cache (instant menu at boot) and is refreshed
/// in the background by an <see cref="IAppIndexer"/>.
/// </summary>
public sealed class AppCatalog
{
    private readonly IAppIndexer _indexer;
    private readonly string? _cachePath;
    private readonly Func<AppSettings> _settings;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private IReadOnlyList<AppEntry> _all = Array.Empty<AppEntry>();
    private IReadOnlyList<AppEntry> _visible = Array.Empty<AppEntry>();
    private Dictionary<string, AppEntry> _byId = new(StringComparer.OrdinalIgnoreCase);

    public AppCatalog(IAppIndexer indexer, string? cachePath, Func<AppSettings> settings)
    {
        _indexer = indexer;
        _cachePath = cachePath;
        _settings = settings;
    }

    /// <summary>Raised (on a background thread) whenever the app list changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Visible apps (hidden/uninstallers removed), sorted by name.</summary>
    public IReadOnlyList<AppEntry> Apps => _visible;

    public DateTime LastRefreshUtc { get; private set; }

    public AppEntry? Find(string? id) =>
        id is not null && _byId.TryGetValue(id, out var app) ? app : null;

    public void LoadCache()
    {
        if (_cachePath is null) return;
        var cached = JsonStore.Load<List<AppEntry>>(_cachePath);
        if (cached is { Count: > 0 }) Set(cached, save: false);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (!await _refreshGate.WaitAsync(0, cancellationToken)) return; // a refresh is already running
        try
        {
            var apps = await Task.Run(() => _indexer.Index(cancellationToken), cancellationToken);
            if (apps.Count > 0) Set(apps, save: true);
            LastRefreshUtc = DateTime.UtcNow;
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    /// <summary>Re-applies filters after settings changed (hidden apps, uninstaller filter).</summary>
    public void Reapply()
    {
        if (Filter()) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Takes out what the user does not want to see. The list stays the same object when nothing changed.</summary>
    private bool Filter()
    {
        var settings = _settings();
        var visible = _all
            .Where(a => !settings.HiddenApps.Contains(a.Id))
            .Where(a => !settings.General.HideUninstallers || !IsNoise(a))
            .ToList();
        if (visible.SequenceEqual(_visible)) return false;
        _visible = visible;
        return true;
    }

    public void Set(IReadOnlyList<AppEntry> apps, bool save)
    {
        var before = _byId;
        var all = apps
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) && !string.IsNullOrWhiteSpace(a.Id))
            .GroupBy(a => a.Id, StringComparer.OrdinalIgnoreCase)
            // An app that stayed the same keeps its object, and with it what the menu made of it.
            .Select(g => before.TryGetValue(g.Key, out var known) && known.IsSameAs(g.First()) ? known : g.First())
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var listChanged = !all.SequenceEqual(_all);
        if (listChanged)
        {
            _all = all;
            _byId = all.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        }
        var changed = Filter() || listChanged;

        if (save && _cachePath is not null && (listChanged || !File.Exists(_cachePath)))
        {
            try { JsonStore.Save(_cachePath, all); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Uninstallers, readme files, help links and similar entries that clutter the menu.</summary>
    public static bool IsNoise(AppEntry app)
    {
        var n = " " + TextNormalizer.Normalize(app.Name).Replace('-', ' ').Replace('_', ' ').Replace('.', ' ') + " ";
        // Prefix words ("uninstall" also catches "uninstaller") and whole words.
        string[] prefixes = [" uninstall", " deinstall", " readme", " liesmich"];
        string[] words = [" read me ", " release notes ", " help ", " hilfe ", " documentation ", " dokumentation ", " license ", " lizenz ", " website ", " homepage ", " faq ", " entfernen "];
        if (prefixes.Any(p => n.Contains(p, StringComparison.Ordinal))) return true;
        if (words.Any(w => n.Contains(w, StringComparison.Ordinal))) return true;
        var target = app.TargetPath?.ToLowerInvariant() ?? string.Empty;
        return target.EndsWith(".url", StringComparison.Ordinal) || target.EndsWith(".txt", StringComparison.Ordinal) || target.EndsWith(".chm", StringComparison.Ordinal)
               || target.EndsWith(".html", StringComparison.Ordinal) || target.EndsWith(".htm", StringComparison.Ordinal) || target.EndsWith(".pdf", StringComparison.Ordinal)
               || Path.GetFileName(target.Replace('\\', '/')).StartsWith("unins", StringComparison.Ordinal);
    }

    /// <summary>Builds the Start Menu folder tree ("All programs").</summary>
    public FolderNode BuildFolderTree()
    {
        var root = new FolderNode { Name = string.Empty };
        foreach (var app in _visible)
        {
            var node = root;
            if (!string.IsNullOrEmpty(app.Folder))
            {
                foreach (var part in app.Folder.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
                {
                    var child = node.Folders.FirstOrDefault(f => string.Equals(f.Name, part, StringComparison.OrdinalIgnoreCase));
                    if (child is null)
                    {
                        child = new FolderNode { Name = part };
                        node.Folders.Add(child);
                    }
                    node = child;
                }
            }
            node.Apps.Add(app);
        }
        SortTree(root);
        return root;
    }

    private static void SortTree(FolderNode node)
    {
        node.Folders.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        foreach (var f in node.Folders) SortTree(f);
    }

    /// <summary>Groups the visible apps by category.</summary>
    public IReadOnlyDictionary<AppCategory, List<AppEntry>> ByCategory()
    {
        var classifier = new CategoryClassifier(_settings().CategoryOverrides);
        var result = new Dictionary<AppCategory, List<AppEntry>>();
        foreach (var app in _visible)
        {
            var c = classifier.Classify(app);
            if (!result.TryGetValue(c, out var list)) result[c] = list = new List<AppEntry>();
            list.Add(app);
        }
        return result;
    }
}
