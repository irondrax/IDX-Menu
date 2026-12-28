namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>A notification area icon that stands on the bar itself, not in the small window behind the arrow.</summary>
/// <param name="Key">See <see cref="TrayPins.Key"/>.</param>
/// <param name="Name">For the list in the settings while the app is not running.</param>
public sealed record TrayPin(string Key, string Name);

/// <summary>Which notification area icons stand on the bar.</summary>
public static class TrayPins
{
    /// <summary>
    /// Recognizes the icon of an app again: its fixed id, or else the file name of the program. Not the whole path,
    /// number or text of the icon: these change with updates and while the app runs. Icons of one program without
    /// a fixed id therefore belong together. Null when neither is known.
    /// </summary>
    public static string? Key(Guid id, string? path)
    {
        if (id != Guid.Empty) return id.ToString("D");
        var name = path?[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        return string.IsNullOrWhiteSpace(name) ? null : name.ToLowerInvariant();
    }

    /// <summary>A short name: the first line of the icon's text, else the program's own name, else its file name.</summary>
    public static string Name(string? title, string? description, string? path)
    {
        var line = title?.Split('\r', '\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (line is not null) return line;
        if (!string.IsNullOrWhiteSpace(description)) return description.Trim();
        var file = path?[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        return string.IsNullOrWhiteSpace(file) ? "?" : Path.GetFileNameWithoutExtension(file);
    }

    public static bool Contains(BarSettings bar, string? key) => key is not null && bar.TrayPins.Exists(p => p.Key == key);

    /// <summary>Puts an icon on the bar or into the small window. False when it was there already.</summary>
    public static bool Set(BarSettings bar, TrayPin icon, bool onBar)
    {
        if (Contains(bar, icon.Key) == onBar) return false;
        // A new list: the bar compares and shows it from another place.
        bar.TrayPins = onBar ? [.. bar.TrayPins, icon] : bar.TrayPins.Where(p => p.Key != icon.Key).ToList();
        if (!onBar) bar.TrayPinsAtBeginning = bar.TrayPinsAtBeginning.Where(k => k != icon.Key).ToList();
        return true;
    }

    public static bool IsAtBeginning(BarSettings bar, string? key) => Contains(bar, key) && bar.TrayPinsAtBeginning.Contains(key!);

    /// <summary>Moves an icon on the bar to its beginning or back to the others. False when nothing changes.</summary>
    public static bool SetAtBeginning(BarSettings bar, string key, bool atBeginning)
    {
        if (!Contains(bar, key) || IsAtBeginning(bar, key) == atBeginning) return false;
        bar.TrayPinsAtBeginning = atBeginning ? [.. bar.TrayPinsAtBeginning, key] : bar.TrayPinsAtBeginning.Where(k => k != key).ToList();
        return true;
    }

    /// <summary>Makes a list from a settings file usable.</summary>
    public static void Clean(BarSettings bar)
    {
        bar.TrayPins = (bar.TrayPins ?? []).Where(p => !string.IsNullOrWhiteSpace(p?.Key)).DistinctBy(p => p.Key).ToList();
        bar.TrayPinsAtBeginning = (bar.TrayPinsAtBeginning ?? []).Where(k => Contains(bar, k)).Distinct().ToList();
    }
}
