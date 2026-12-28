using System.Globalization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>
/// Checks settings from a file before they are taken over: it may come from someone else. A pin can start any program,
/// and Windows contacts the computer of a network path as soon as its icon is loaded, without a click.
/// </summary>
public sealed class SettingsImport
{
    private readonly Func<string, bool> _isInstalled;
    private readonly HashSet<string> _own = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _newPrograms = [], _rejected = [];

    private SettingsImport(AppSettings current, Func<string, bool> isInstalled)
    {
        _isInstalled = isInstalled;
        CollectPins(current.Pins);
        CollectItems(current.Taskbar.Bar.Items);
    }

    /// <summary>Programs the file pins that are neither installed apps nor pinned now.</summary>
    public IReadOnlyList<string> NewPrograms => _newPrograms;
    /// <summary>Taken out: network paths and addresses that are not known here.</summary>
    public IReadOnlyList<string> Rejected => _rejected;
    /// <summary>The server that will get what is searched on the web, if that changes.</summary>
    public string? NewSearchHost { get; private set; }
    public bool IsHarmless => _newPrograms.Count == 0 && _rejected.Count == 0 && NewSearchHost is null;

    /// <summary>Takes out of <paramref name="loaded"/> what must not come from a file, and tells what the user should know.</summary>
    /// <param name="isInstalled">Whether an app id belongs to an app of this computer.</param>
    public static SettingsImport Check(AppSettings loaded, AppSettings current, Func<string, bool> isInstalled)
    {
        var import = new SettingsImport(current, isInstalled);
        import.CheckPins(loaded.Pins);
        import.CheckItems(loaded.Taskbar.Bar.Items);
        import.CheckSearch(loaded.Search, current.Search);
        return import;
    }

    /// <summary>For a message: on one line, not endless, and without characters that turn the text around.</summary>
    public static string Display(string text)
    {
        var shown = string.Concat(text.Where(c => char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)));
        // The end is the program itself.
        return shown.Length <= 90 ? shown : shown[..30] + "…" + shown[^59..];
    }

    private void CollectPins(IEnumerable<PinEntry> pins)
    {
        foreach (var pin in pins)
        {
            if (pin.Target is { } target) _own.Add(target);
            if (pin.Children is { } children) CollectPins(children);
        }
    }

    private void CollectItems(IEnumerable<BarItem> items)
    {
        foreach (var item in items)
        {
            if (item.AppId is { } id) _own.Add(id);
            if (item.Path is { } path) _own.Add(path);
            if (item.Children is { } children) CollectItems(children);
        }
    }

    private void CheckPins(List<PinEntry> pins) =>
        pins.RemoveAll(pin =>
        {
            if (pin.Children is not { } children) return !Accept(pin.Target, isPath: false);
            var before = children.Count;
            CheckPins(children);
            return before > 0 && children.Count == 0;
        });

    private void CheckItems(List<BarItem> items) =>
        items.RemoveAll(item =>
        {
            if (item.Kind == BarItemKind.Start) return false;
            if (item.Children is { } children)
            {
                var before = children.Count;
                CheckItems(children);
                return before > 0 && children.Count == 0;
            }
            if (!Accept(item.AppId, isPath: false)) return true;
            // The path of an installed app only serves to recognize its windows; it must not lead into the network all the same.
            var known = item.AppId is { } id && _isInstalled(id);
            if (Accept(item.Path, isPath: true, quiet: known)) return false;
            item.Path = null;
            return !known;
        });

    private bool Accept(string? target, bool isPath, bool quiet = false)
    {
        if (string.IsNullOrWhiteSpace(target) || _own.Contains(target) || (!isPath && _isInstalled(target))) return true;
        var expanded = Environment.ExpandEnvironmentVariables(target).Trim();
        if (IsOnDrive(expanded))
        {
            if (!quiet) Note(_newPrograms, target);
            return true;
        }
        // An app that is not installed (yet): nothing is started or loaded by its id alone.
        if (!isPath && IsPlainId(expanded)) return true;
        Note(_rejected, target);
        return false;
    }

    private static void Note(List<string> list, string target)
    {
        if (!list.Contains(target, StringComparer.OrdinalIgnoreCase)) list.Add(target);
    }

    private static bool IsOnDrive(string target) =>
        target.Length > 3 && char.IsAsciiLetter(target[0]) && target[1] == ':' && target[2] is '\\' or '/';

    private static bool IsPlainId(string id)
    {
        const string appsFolder = @"shell:AppsFolder\";
        if (id.StartsWith(appsFolder, StringComparison.OrdinalIgnoreCase)) return id.AsSpan(appsFolder.Length).IndexOfAny('\\', '/', ':') < 0;
        // Ids of desktop programs may hold a folder ("{GUID}\App\app.exe"); those with "!" are handed to Windows as they are.
        return !id.Contains(':') && id[0] is not ('\\' or '/') && (!id.Contains('!') || id.AsSpan().IndexOfAny('\\', '/') < 0);
    }

    private void CheckSearch(SearchSettings loaded, SearchSettings current)
    {
        if (loaded.WebSearchUrl == current.WebSearchUrl) return;
        if (!Uri.TryCreate(loaded.WebSearchUrl.Replace("{0}", "x"), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            Note(_rejected, loaded.WebSearchUrl);
            loaded.WebSearchUrl = current.WebSearchUrl;
            return;
        }
        if (!Uri.TryCreate(current.WebSearchUrl.Replace("{0}", "x"), UriKind.Absolute, out var own) || own.IdnHost != uri.IdnHost) NewSearchHost = uri.IdnHost;
    }
}
