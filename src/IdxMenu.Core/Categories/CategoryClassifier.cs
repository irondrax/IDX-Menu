using IdxMenu.Core.Models;

namespace IdxMenu.Core.Categories;

/// <summary>
/// Assigns an <see cref="AppCategory"/> to an app. Windows has no category metadata like
/// freedesktop .desktop files, so this uses keyword heuristics on the name, Start Menu folder,
/// executable name and description. Users can override the result per app.
/// </summary>
public sealed class CategoryClassifier
{
    // Ordered: the first category with a matching keyword wins. Keywords are matched against
    // whole words (or word prefixes when they end with '*') of the normalized text.
    private static readonly (AppCategory Category, string[] Keywords)[] Rules =
    [
        (AppCategory.Settings, ["settings", "einstellungen", "control panel", "systemsteuerung", "options", "configuration", "konfiguration", "personaliz*", "default apps"]),
        (AppCategory.Development, ["visual studio", "vscode", "code", "jetbrains", "intellij", "pycharm", "webstorm", "rider", "clion", "android studio", "git", "github desktop", "python", "node.js", "nodejs", "terminal", "powershell", "command prompt", "eingabeaufforderung", "cmd", "wsl", "ubuntu", "debian", "docker", "postman", "sql", "database", "notepad++", "sublime", "unity", "unreal", "godot", "developer", "entwickler*", "sdk", "debug*", "compiler", "putty", "winscp", "dbeaver"]),
        (AppCategory.Games, ["game*", "spiel*", "steam", "epic games", "gog galaxy", "ubisoft", "uplay", "battle.net", "origin", "ea app", "xbox", "minecraft", "solitaire", "minesweeper", "riot", "league of legends", "valorant", "playnite", "launcher"]),
        (AppCategory.Office, ["word", "excel", "powerpoint", "outlook", "onenote", "access", "publisher", "office", "libreoffice", "openoffice", "writer", "calc", "impress", "pdf", "acrobat", "reader", "notion", "evernote", "obsidian", "teams", "calendar", "kalender", "mail", "thunderbird", "todo", "to do", "notes", "notizen", "sticky notes", "kurznotizen", "document*", "dokument*", "wordpad", "project", "visio", "onlyoffice"]),
        (AppCategory.Graphics, ["photoshop", "illustrator", "lightroom", "gimp", "inkscape", "krita", "paint", "blender", "affinity", "figma", "photo*", "foto*", "image*", "bild*", "draw*", "zeichn*", "snipping", "snip", "screenshot", "camera", "kamera", "irfanview", "xnview", "sketch", "3d", "cad", "fusion 360", "darktable", "canva", "clipchamp"]),
        (AppCategory.Multimedia, ["media", "medien", "music", "musik", "spotify", "vlc", "player", "audio", "video", "film*", "movie*", "tv", "obs", "audacity", "itunes", "foobar", "winamp", "mpc", "potplayer", "plex", "kodi", "netflix", "sound", "recorder", "aufnahme", "handbrake", "davinci", "premiere", "after effects", "vegas", "shotcut", "kdenlive", "podcast", "radio", "groove"]),
        (AppCategory.Internet, ["browser", "edge", "chrome", "firefox", "opera", "vivaldi", "brave", "tor", "internet", "web", "discord", "slack", "zoom", "skype", "whatsapp", "telegram", "signal", "messenger", "filezilla", "torrent", "qbittorrent", "dropbox", "onedrive", "google drive", "nextcloud", "vpn", "remote desktop", "remotedesktop", "teamviewer", "anydesk", "ftp", "email", "e-mail", "chat"]),
        (AppCategory.Education, ["learn*", "lern*", "education", "bildung", "dictionary", "wörterbuch", "worterbuch", "language", "sprach*", "duolingo", "anki", "school", "schule", "tutorial", "typing"]),
        (AppCategory.Science, ["matlab", "mathematica", "octave", "rstudio", "r ", "geogebra", "science", "wissenschaft", "statistic*", "spss", "stellarium", "maple", "jupyter", "anaconda", "labview"]),
        (AppCategory.System, ["system", "task manager", "task-manager", "taskmanager", "registry", "registrierung*", "regedit", "event viewer", "ereignisanzeige", "device manager", "geräte-manager", "gerate-manager", "disk", "datenträger", "datentrager", "services", "dienste", "administrative tools", "windows tools", "verwaltung*", "computer management", "computerverwaltung", "recovery", "wiederherstell*", "backup", "sicherung", "defrag*", "cleanup", "bereinigung", "security", "sicherheit", "defender", "antivirus", "firewall", "driver*", "treiber*", "bios", "nvidia", "amd", "intel", "realtek", "explorer", "file explorer", "datei-explorer", "msconfig", "resource monitor", "ressourcenmonitor", "performance", "leistung*", "update", "store", "hyper-v", "virtualbox", "vmware", "remote assistance", "remoteunterstutzung"]),
        (AppCategory.Utilities, ["calculator", "rechner", "taschenrechner", "utilit*", "tool*", "zubehör", "zubehor", "accessories", "notepad", "editor", "editor*", "zip", "7-zip", "winrar", "archiv*", "clock", "uhr", "weather", "wetter", "maps", "karten", "everything", "powertoys", "search", "suche", "launcher", "keepass", "bitwarden", "1password", "password*", "kennwort*", "magnifier", "lupe", "narrator", "sprachausgabe", "on-screen keyboard", "bildschirmtastatur", "character map", "zeichentabelle", "quick assist", "clipboard", "font*", "schrift*", "rename*", "copy", "sync", "terminal"]),
    ];

    private readonly IReadOnlyDictionary<string, AppCategory> _overrides;

    public CategoryClassifier(IReadOnlyDictionary<string, AppCategory>? overrides = null)
    {
        _overrides = overrides ?? new Dictionary<string, AppCategory>();
    }

    public AppCategory Classify(AppEntry app)
    {
        if (_overrides.TryGetValue(app.Id, out var forced)) return forced;

        // The name is the most reliable signal, then the exe, then folder and description.
        // "obs64.exe" → "obs": architecture suffixes carry no meaning.
        var exe = string.IsNullOrEmpty(app.TargetPath)
            ? string.Empty
            : Path.GetFileNameWithoutExtension(app.TargetPath.Replace('\\', '/')).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        foreach (var text in new[] { app.Name, exe, app.Folder, app.Description })
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            var category = ClassifyText(text);
            if (category != AppCategory.Other) return category;
        }
        return AppCategory.Other;
    }

    /// <summary>Classifies a single piece of text (exposed for tests).</summary>
    public static AppCategory ClassifyText(string text)
    {
        var normalized = " " + TextNormalizer.Normalize(text)
            .Replace('_', ' ').Replace('-', ' ').Replace('.', ' ').Replace('(', ' ').Replace(')', ' ') + " ";
        foreach (var (category, keywords) in Rules)
        {
            foreach (var keyword in keywords)
            {
                if (Matches(normalized, keyword)) return category;
            }
        }
        return AppCategory.Other;
    }

    private static bool Matches(string paddedText, string keyword)
    {
        var kw = TextNormalizer.Normalize(keyword).Replace('-', ' ').Replace('.', ' ');
        if (kw.EndsWith('*'))
        {
            // Word prefix.
            return paddedText.Contains(" " + kw[..^1], StringComparison.Ordinal);
        }
        return paddedText.Contains(" " + kw.Trim() + " ", StringComparison.Ordinal);
    }
}
