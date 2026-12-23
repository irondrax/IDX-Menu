using IdxMenu.Core.Search;

namespace IdxMenu.Core.Settings;

/// <summary>Pages of the settings window, in navigation order.</summary>
public enum SettingsPage { Overview, StartMenu, Taskbar, Appearance, Search, General, About }

/// <summary>One searchable setting: the page it lives on, its title (resource key) and extra search words.</summary>
public sealed record SettingsEntry(SettingsPage Page, string TitleKey, string Keywords = "");

/// <summary>
/// Search index for the settings window ("Einstellungen durchsuchen"). Every <see cref="SettingsEntry.TitleKey"/>
/// is also the search key of a card in the window, so a hit can scroll to and highlight that card.
/// </summary>
public static class SettingsIndex
{
    public static readonly IReadOnlyList<SettingsEntry> All =
    [
        new(SettingsPage.Overview, "Set_Presets", "vorlage preset theme design look aussehen stil"),
        new(SettingsPage.StartMenu, "Set_MenuStyle", "stil style layout windows 7 11 kde kickoff kacheln tiles karten cards"),
        new(SettingsPage.StartMenu, "Set_Pins", "angeheftet pinned favoriten favorites"),
        new(SettingsPage.StartMenu, "Set_QuickLinks", "orte places ordner folders dokumente downloads"),
        new(SettingsPage.StartMenu, "Set_Layout", "spalten zeilen columns rows größe"),
        new(SettingsPage.StartMenu, "Set_ShowRecent", "zuletzt recent empfohlen recommended dateien files"),
        new(SettingsPage.StartMenu, "Set_ShowRecommended", "empfohlen recommended dateien files"),
        new(SettingsPage.StartMenu, "Set_ShowMostUsed", "häufig meistverwendet most used frequent"),
        new(SettingsPage.StartMenu, "Set_AllAppsView", "alle apps kategorie raster liste ordner category grid list folders"),
        new(SettingsPage.StartMenu, "Set_HiddenApps", "ausgeblendet hidden verstecken"),
        new(SettingsPage.Taskbar, "Set_TaskbarMode", "taskleiste taskbar leiste bar dock ersetzen replace"),
        new(SettingsPage.Taskbar, "Set_BarEdge", "position oben unten links rechts seite top bottom left right side"),
        new(SettingsPage.Taskbar, "Set_BarSpacing", "abstand symbole distance spacing icons gap lücke eng weit"),
        new(SettingsPage.Taskbar, "Set_BarMarks", "indikator indicator markierung strich punkt rahmen line dot frame aktiv offen geöffnet geschlossen fenster active open closed windows"),
        new(SettingsPage.Taskbar, "Set_BarFloating", "schwebend floating abstand gap plasma kde"),
        new(SettingsPage.Taskbar, "Set_BarLook", "farbe color milchglas frosted glass transparent deckend solid opaque maximiert"),
        new(SettingsPage.Taskbar, "Set_BarStartPlacement", "start startknopf symbol mitte mittig zentriert center reihenfolge order position"),
        new(SettingsPage.Taskbar, "Set_BarStartIcon", "start startknopf symbol icon logo windows bild picture"),
        new(SettingsPage.Taskbar, "Set_BarGroups", "gruppe group apps anheften pin"),
        new(SettingsPage.Taskbar, "Set_BarTrayPins", "infobereich tray symbole icons ausblenden einklappen pfeil hide overflow"),
        new(SettingsPage.Taskbar, "Set_BarTray", "uhr clock datum date infobereich tray symbole icons"),
        new(SettingsPage.Taskbar, "Set_BarQuickSettings", "schnelleinstellungen quick settings gnome wlan bluetooth helligkeit lautstärke volume brightness schaltflächen buttons anordnen"),
        new(SettingsPage.Taskbar, "Set_BarCalendar", "kalender calendar google termine appointments erinnerung reminder benachrichtigungen notifications uhr ical farbe color punkt markierung indikator"),
        new(SettingsPage.Taskbar, "Set_TaskbarStates", "transparent durchsichtig acryl blur effekt translucent maximiert"),
        new(SettingsPage.Appearance, "Set_Theme", "hell dunkel light dark modus mode"),
        new(SettingsPage.Appearance, "Set_MenuMatchBar", "taskleiste taskbar gleich same design look farbe color"),
        new(SettingsPage.Appearance, "Set_Backdrop", "glas glass acryl acrylic mica blur material hintergrund"),
        new(SettingsPage.Appearance, "Set_TintOpacity", "transparenz transparency deckkraft opacity"),
        new(SettingsPage.Appearance, "Set_AccentColor", "farbe color akzent accent"),
        new(SettingsPage.Appearance, "Set_TintColor", "hintergrundfarbe background color tönung tint"),
        new(SettingsPage.Appearance, "Set_MenuScale", "größe size groß klein big small"),
        new(SettingsPage.Appearance, "Set_MenuWidth", "breite width größe size breit schmal"),
        new(SettingsPage.Appearance, "Set_MenuHeight", "höhe height größe size hoch"),
        new(SettingsPage.Appearance, "Set_MenuGap", "abstand gap distance lücke rand"),
        new(SettingsPage.Appearance, "Set_CornerRadius", "ecken corners rund round"),
        new(SettingsPage.Appearance, "Set_FontScale", "schrift font text größe"),
        new(SettingsPage.Appearance, "Set_Animations", "animation bewegung motion"),
        new(SettingsPage.Search, "Set_SearchSources", "suche search rechner calculator web befehle commands"),
        new(SettingsPage.General, "Set_Language", "sprache language deutsch englisch german english"),
        new(SettingsPage.General, "Set_StartWithWindows", "autostart starten boot"),
        new(SettingsPage.General, "Set_ReplaceWinKey", "windows taste key tastatur keyboard"),
        new(SettingsPage.General, "Set_OriginalModifier", "original startmenü umschalt shift"),
        new(SettingsPage.General, "Set_TrimMemory", "speicher memory ram"),
        new(SettingsPage.General, "Set_CheckForUpdates", "update aktualisieren automatisch"),
        new(SettingsPage.General, "Set_Backup", "sichern speichern laden wiederherstellen sicherung datei exportieren importieren backup save load restore export import"),
        new(SettingsPage.About, "Update_Title", "update aktualisieren neue version installieren new"),
        new(SettingsPage.About, "Nav_About", "version info über about hilfe help"),
    ];

    /// <summary>Best matches for <paramref name="query"/>; <paramref name="localize"/> turns a resource key into text.</summary>
    public static IReadOnlyList<SettingsEntry> Search(string query, Func<string, string> localize, int max = 8)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<SettingsEntry>();
        return All
            .Select(e => (Entry: e, Score: Math.Max(
                FuzzyMatcher.Score(query, localize(e.TitleKey)),
                // Keywords count a little less than a hit in the title.
                FuzzyMatcher.Score(query, e.Keywords) - 100)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(max)
            .Select(x => x.Entry)
            .ToList();
    }
}
