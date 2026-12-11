using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;

namespace IdxMenu.Core.Search.Providers;

/// <summary>Finds Windows settings pages and classic control panel tools (DE + EN keywords).</summary>
public sealed class SystemSettingsProvider(Func<bool> isEnabled) : ISearchProvider
{
    private sealed record Entry(string Target, string English, string German, string Keywords, string Glyph = "");

    private static readonly Entry[] Entries =
    [
        new("ms-settings:display", "Display", "Bildschirm", "monitor resolution auflösung brightness helligkeit scale skalierung hdr night light nachtmodus", ""),
        new("ms-settings:sound", "Sound", "Sound", "audio volume lautstärke speaker lautsprecher microphone mikrofon", ""),
        new("ms-settings:notifications", "Notifications", "Benachrichtigungen", "focus fokus do not disturb nicht stören", ""),
        new("ms-settings:powersleep", "Power & battery", "Energie & Akku", "power energie sleep standby battery akku energiesparen", ""),
        new("ms-settings:storagesense", "Storage", "Speicher", "disk festplatte storage sense cleanup speicherplatz", ""),
        new("ms-settings:multitasking", "Multitasking", "Multitasking", "snap andocken virtual desktops alt tab", ""),
        new("ms-settings:clipboard", "Clipboard", "Zwischenablage", "clipboard history verlauf", ""),
        new("ms-settings:about", "About", "Info", "system info pc name rename umbenennen specs version", ""),
        new("ms-settings:bluetooth", "Bluetooth & devices", "Bluetooth & Geräte", "bluetooth devices geräte pair koppeln", ""),
        new("ms-settings:printers", "Printers & scanners", "Drucker & Scanner", "printer drucker scanner", ""),
        new("ms-settings:mousetouchpad", "Mouse", "Maus", "mouse maus cursor zeiger touchpad", ""),
        new("ms-settings:typing", "Typing", "Eingabe", "keyboard tastatur typing autocorrect", ""),
        new("ms-settings:network", "Network & internet", "Netzwerk & Internet", "network netzwerk internet ethernet proxy", ""),
        new("ms-settings:network-wifi", "Wi-Fi", "WLAN", "wifi wlan wireless", ""),
        new("ms-settings:network-vpn", "VPN", "VPN", "vpn", ""),
        new("ms-settings:personalization-background", "Background", "Hintergrund", "wallpaper hintergrundbild desktop background", ""),
        new("ms-settings:colors", "Colors", "Farben", "accent akzentfarbe dark mode dunkel hell light theme transparency transparenz", ""),
        new("ms-settings:themes", "Themes", "Designs", "theme design", ""),
        new("ms-settings:lockscreen", "Lock screen", "Sperrbildschirm", "lock screen sperrbildschirm", ""),
        new("ms-settings:taskbar", "Taskbar", "Taskleiste", "taskbar taskleiste alignment ausrichtung tray", ""),
        new("ms-settings:fonts", "Fonts", "Schriftarten", "fonts schrift", ""),
        new("ms-settings:appsfeatures", "Installed apps", "Installierte Apps", "apps uninstall deinstallieren programs programme features", ""),
        new("ms-settings:defaultapps", "Default apps", "Standard-Apps", "default standard browser associations zuordnung", ""),
        new("ms-settings:startupapps", "Startup apps", "Autostart-Apps", "startup autostart", ""),
        new("ms-settings:optionalfeatures", "Optional features", "Optionale Features", "optional features", ""),
        new("ms-settings:yourinfo", "Your info", "Ihre Infos", "account konto profile profil picture bild", ""),
        new("ms-settings:signinoptions", "Sign-in options", "Anmeldeoptionen", "password kennwort pin windows hello fingerprint", ""),
        new("ms-settings:otherusers", "Other users", "Andere Benutzer", "users benutzer family familie accounts", ""),
        new("ms-settings:dateandtime", "Date & time", "Datum & Uhrzeit", "time zeit date datum timezone zeitzone clock uhr", ""),
        new("ms-settings:regionlanguage", "Language & region", "Sprache & Region", "language sprache region keyboard layout tastaturlayout", ""),
        new("ms-settings:gaming-gamemode", "Game Mode", "Spielmodus", "gaming game mode spiel", ""),
        new("ms-settings:easeofaccess", "Accessibility", "Barrierefreiheit", "accessibility magnifier lupe contrast kontrast narrator", ""),
        new("ms-settings:privacy", "Privacy & security", "Datenschutz & Sicherheit", "privacy datenschutz permissions berechtigungen", ""),
        new("ms-settings:windowsdefender", "Windows Security", "Windows-Sicherheit", "defender antivirus virus security sicherheit firewall", ""),
        new("ms-settings:windowsupdate", "Windows Update", "Windows Update", "update updates aktualisierung", ""),
        new("ms-settings:recovery", "Recovery", "Wiederherstellung", "recovery reset zurücksetzen advanced startup", ""),
        new("ms-settings:developers", "For developers", "Für Entwickler", "developer mode entwicklermodus", ""),
        new("control.exe", "Control Panel", "Systemsteuerung", "control panel classic", ""),
        new("devmgmt.msc", "Device Manager", "Geräte-Manager", "devices drivers treiber hardware", ""),
        new("diskmgmt.msc", "Disk Management", "Datenträgerverwaltung", "disk partition festplatte format", ""),
        new("compmgmt.msc", "Computer Management", "Computerverwaltung", "management verwaltung", ""),
        new("services.msc", "Services", "Dienste", "services dienste", ""),
        new("eventvwr.msc", "Event Viewer", "Ereignisanzeige", "events log protokoll", ""),
        new("taskmgr.exe", "Task Manager", "Task-Manager", "processes prozesse performance leistung kill", ""),
        new("regedit.exe", "Registry Editor", "Registrierungs-Editor", "registry regedit", ""),
        new("msconfig.exe", "System Configuration", "Systemkonfiguration", "msconfig boot", ""),
        new("resmon.exe", "Resource Monitor", "Ressourcenmonitor", "resources ressourcen monitor", ""),
        new("cleanmgr.exe", "Disk Cleanup", "Datenträgerbereinigung", "cleanup bereinigung temp", ""),
        new("dfrgui.exe", "Defragment and Optimize Drives", "Laufwerke defragmentieren und optimieren", "defrag optimize trim", ""),
        new("ncpa.cpl", "Network Connections", "Netzwerkverbindungen", "adapter network connections", ""),
        new("sysdm.cpl", "System Properties", "Systemeigenschaften", "environment variables umgebungsvariablen system properties", ""),
        new("powercfg.cpl", "Power Options", "Energieoptionen", "power plan energiesparplan", ""),
        new("mmsys.cpl", "Sound Control Panel", "Sound (Systemsteuerung)", "playback wiedergabe recording aufnahme devices", ""),
        new("appwiz.cpl", "Programs and Features", "Programme und Features", "uninstall deinstallieren programs", ""),
        new("shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}", "Run", "Ausführen", "run ausführen dialog", ""),
    ];

    public string Name => "Settings";
    public bool IsEnabled => isEnabled();

    public IEnumerable<SearchResult> Search(SearchQuery query)
    {
        if (query.Normalized.Length < 2) yield break;
        var german = Loc.Culture.TwoLetterISOLanguageName == "de";
        foreach (var e in Entries)
        {
            var title = german ? e.German : e.English;
            var other = german ? e.English : e.German;
            var score = Math.Max(
                FuzzyMatcher.ScoreNormalized(query.Normalized, TextNormalizer.Normalize(title)),
                FuzzyMatcher.ScoreNormalized(query.Normalized, TextNormalizer.Normalize(other)) - 50);

            if (score < 600)
            {
                // Keywords only count on word prefix hits.
                foreach (var keyword in e.Keywords.Split(' '))
                {
                    if (TextNormalizer.Normalize(keyword).StartsWith(query.Normalized, StringComparison.Ordinal))
                    {
                        score = Math.Max(score, 500);
                        break;
                    }
                }
            }
            if (score < 0) continue;

            yield return new SearchResult
            {
                Title = title,
                Subtitle = Loc.Get(e.Target.StartsWith("ms-settings:") ? "Search_SettingsPage" : "Search_SystemTool"),
                Kind = SearchResultKind.Setting,
                Target = e.Target,
                Glyph = e.Glyph,
                Score = score - 30, // apps with equal text quality come first
            };
        }
    }
}
