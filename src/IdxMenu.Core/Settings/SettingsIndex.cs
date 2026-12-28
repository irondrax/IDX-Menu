using IdxMenu.Core.Search;

namespace IdxMenu.Core.Settings;

/// <summary>Pages of the settings window, in navigation order.</summary>
public enum SettingsPage { Overview, Presets, StartMenu, Appearance, Search, Taskbar, BarApps, BarTray, Calendar, General, About }

/// <summary>One searchable setting: the page it lives on, its title (resource key), extra search words, and whether it only shows with the advanced options.</summary>
public sealed record SettingsEntry(SettingsPage Page, string TitleKey, string Keywords = "", bool IsAdvanced = false);

/// <summary>
/// Search index for the settings window ("Einstellungen durchsuchen"). Every <see cref="SettingsEntry.TitleKey"/>
/// is also the search key of a card in the window, so a hit can scroll to and highlight that card.
/// </summary>
public static class SettingsIndex
{
    public static readonly IReadOnlyList<SettingsEntry> All =
    [
        new(SettingsPage.Overview, "Nav_Overview", "einfach simple start auswählen choose bausteine bricks"),
        new(SettingsPage.Presets, "Set_Presets", "vorlage preset theme design look aussehen stil eigene speichern own save"),
        new(SettingsPage.StartMenu, "Set_MenuStyle", "stil style layout windows 7 11 kde kategorien categories kacheln tiles karten cards tokamak kickoff"),
        new(SettingsPage.StartMenu, "Set_AllAppsView", "alle apps kategorie raster liste ordner category grid list folders"),
        new(SettingsPage.StartMenu, "Set_ShowRecent", "zuletzt recent empfohlen recommended dateien files"),
        new(SettingsPage.StartMenu, "Set_ShowMostUsed", "häufig meistverwendet most used frequent"),
        new(SettingsPage.StartMenu, "Set_QuickLinks", "orte places ordner folders dokumente downloads"),
        new(SettingsPage.StartMenu, "Set_Layout", "spalten zeilen columns rows größe", IsAdvanced: true),
        new(SettingsPage.StartMenu, "Set_Pins", "angeheftet pinned favoriten favorites", IsAdvanced: true),
        new(SettingsPage.StartMenu, "Set_HiddenApps", "ausgeblendet hidden verstecken"),
        new(SettingsPage.StartMenu, "Set_HideUninstallers", "deinstallieren uninstall", IsAdvanced: true),
        new(SettingsPage.StartMenu, "Set_SwitchOnHover", "maus kategorie hover", IsAdvanced: true),
        new(SettingsPage.Appearance, "Set_Theme", "hell dunkel light dark modus mode"),
        new(SettingsPage.Appearance, "Set_MenuMatchBar", "taskleiste taskbar gleich same design look farbe color"),
        new(SettingsPage.Appearance, "Set_Backdrop", "glas glass acryl acrylic mica blur material hintergrund"),
        new(SettingsPage.Appearance, "Set_TintColor", "hintergrundfarbe background color tönung tint"),
        new(SettingsPage.Appearance, "Set_TintOpacity", "transparenz transparency deckkraft opacity"),
        new(SettingsPage.Appearance, "Set_AccentColor", "farbe color akzent accent"),
        new(SettingsPage.Appearance, "Set_ShowBorder", "rand rahmen border"),
        new(SettingsPage.Appearance, "Set_MenuScale", "größe size groß klein big small"),
        new(SettingsPage.Appearance, "Set_MenuWidth", "breite width größe size breit schmal"),
        new(SettingsPage.Appearance, "Set_MenuHeight", "höhe height größe size hoch"),
        new(SettingsPage.Appearance, "Set_Placement", "position mitte links center"),
        new(SettingsPage.Appearance, "Set_MenuGap", "abstand gap distance lücke rand"),
        new(SettingsPage.Appearance, "Set_FontScale", "schrift font text größe"),
        new(SettingsPage.Appearance, "Set_CornerRadius", "ecken corners rund round"),
        new(SettingsPage.Appearance, "Set_IconSize", "symbole icons größe", IsAdvanced: true),
        new(SettingsPage.Appearance, "Set_GridIconSize", "symbole icons größe raster", IsAdvanced: true),
        new(SettingsPage.Appearance, "Set_Animations", "animation bewegung motion"),
        new(SettingsPage.Appearance, "Set_GrowingPreviews", "vorschau vorschaubilder animation wachsen preview thumbnail grow tokamak kde"),
        new(SettingsPage.Appearance, "Set_MakingRoom", "ziehen verschieben anordnen platz animation drag reorder making room tokamak kde"),
        new(SettingsPage.Appearance, "Set_Veil", "schleier veil unschärfe weichzeichnen umgebung blur dim fokus tokamak kde"),
        new(SettingsPage.Search, "Set_SearchSources", "suche search rechner calculator web befehle commands"),
        new(SettingsPage.Search, "Set_WebSearchUrl", "internet web adresse google bing", IsAdvanced: true),
        new(SettingsPage.Search, "Set_MaxResults", "anzahl treffer count", IsAdvanced: true),
        new(SettingsPage.Taskbar, "Set_TaskbarMode", "taskleiste taskbar leiste bar dock ersetzen replace"),
        new(SettingsPage.Taskbar, "Set_BarEdge", "position oben unten links rechts seite top bottom left right side"),
        new(SettingsPage.Taskbar, "Set_BarSize", "höhe breite dicke größe height size thick"),
        new(SettingsPage.Taskbar, "Set_BarMonitors", "monitor bildschirm screen display zweiter second alle ausblenden deaktivieren hide"),
        new(SettingsPage.Taskbar, "Set_BarLook", "farbe color milchglas frosted glass transparent deckend solid opaque maximiert"),
        new(SettingsPage.Taskbar, "Set_BarForm", "form shape dock dockingstation topbar obere leiste gnome macos ecken eckenrundung rundung corners radius schwebend floating abstand gap pillen pills inseln islands rund plasma kde"),
        new(SettingsPage.Taskbar, "Set_DockMotion", "dock animation vergrößern lupe zoom hüpfen springen magnify bounce macos symbole"),
        new(SettingsPage.Taskbar, "Set_BarTitleBars", "titelleiste fenster knöpfe schließen minimieren maximiert title bar window buttons close topbar dock ziehen"),
        new(SettingsPage.Taskbar, "Set_BarAutoHide", "ausblenden verstecken hide"),
        new(SettingsPage.Taskbar, "Set_BarReserve", "maximiert überdecken platz maximized cover"),
        new(SettingsPage.Taskbar, "Set_TaskbarEnabled", "effekte effects transparent"),
        new(SettingsPage.Taskbar, "Set_TaskbarUseHelper", "explorer helfer helper", IsAdvanced: true),
        new(SettingsPage.Taskbar, "Set_TaskbarHideBorder", "linie line rand", IsAdvanced: true),
        new(SettingsPage.Taskbar, "Set_TaskbarPerMonitor", "monitor bildschirm screen", IsAdvanced: true),
        new(SettingsPage.Taskbar, "Set_TaskbarStates", "transparent durchsichtig acryl blur effekt translucent maximiert"),
        new(SettingsPage.BarApps, "Set_BarGroups", "gruppe group apps anheften pin"),
        new(SettingsPage.BarApps, "Set_BarShowStart", "startknopf start button"),
        new(SettingsPage.BarApps, "Set_BarStartPlacement", "start startknopf symbol mitte mittig zentriert center reihenfolge order position"),
        new(SettingsPage.BarApps, "Set_BarStartIcon", "start startknopf symbol icon logo windows bild picture"),
        new(SettingsPage.BarApps, "Set_BarStartLabel", "text beschriftung", IsAdvanced: true),
        new(SettingsPage.BarApps, "Set_BarAlignment", "mitte mittig zentriert links center left"),
        new(SettingsPage.BarApps, "Set_BarIconSize", "größe size symbole icons"),
        new(SettingsPage.BarApps, "Set_BarAppSpacing", "abstand symbole distance spacing icons gap lücke eng weit"),
        new(SettingsPage.BarApps, "Set_BarMarks", "indikator indicator markierung strich punkt rahmen line dot frame aktiv offen geöffnet geschlossen fenster active open closed windows"),
        new(SettingsPage.BarApps, "Set_BarPreviews", "vorschau miniatur thumbnail preview"),
        new(SettingsPage.BarApps, "Set_BarShowTitles", "titel text beschriftung title"),
        new(SettingsPage.BarApps, "Set_BarGroupWindows", "gruppieren zusammenfassen combine"),
        new(SettingsPage.BarApps, "Set_BarOnlyMonitorWindows", "monitor bildschirm screen", IsAdvanced: true),
        new(SettingsPage.BarTray, "Set_BarTray", "uhr clock datum date position anfang ende seite beginning side infobereich tray symbole icons auslastung cpu ram prozessor arbeitsspeicher load memory desktop anzeigen show"),
        new(SettingsPage.BarTray, "Set_BarTrayPins", "infobereich tray symbole icons ausblenden einklappen pfeil hide overflow"),
        new(SettingsPage.BarTray, "Set_BarTraySpacing", "abstand symbole distance spacing icons gap lücke eng weit"),
        new(SettingsPage.BarTray, "Set_BarQuickSettings", "schnelleinstellungen quick settings gnome wlan bluetooth helligkeit lautstärke volume brightness schaltflächen buttons anordnen"),
        new(SettingsPage.Calendar, "Set_BarCalendar", "kalender calendar benachrichtigungen notifications uhr clock"),
        new(SettingsPage.Calendar, "Cal_Remind", "erinnerung reminder termine appointments benachrichtigung"),
        new(SettingsPage.Calendar, "Cal_Connected", "google kalender calendar farbe color entfernen remove"),
        new(SettingsPage.Calendar, "Cal_Add", "google kalender calendar ical adresse address verbinden connect"),
        new(SettingsPage.Calendar, "Cal_Mark", "indikator punkt strich fläche markierung dot line area"),
        new(SettingsPage.Calendar, "Cal_MarkSize", "indikator punkt größe size"),
        new(SettingsPage.General, "Set_Language", "sprache language deutsch englisch german english"),
        new(SettingsPage.General, "Set_StartWithWindows", "autostart starten boot"),
        new(SettingsPage.General, "Set_TrimMemory", "speicher memory ram", IsAdvanced: true),
        new(SettingsPage.General, "Set_ReplaceWinKey", "windows taste key tastatur keyboard"),
        new(SettingsPage.General, "Set_ReplaceStartButton", "startknopf klick click"),
        new(SettingsPage.General, "Set_ReplaceCtrlEsc", "strg ctrl esc tastatur", IsAdvanced: true),
        new(SettingsPage.General, "Set_OriginalModifier", "original startmenü umschalt shift", IsAdvanced: true),
        new(SettingsPage.General, "Set_CloseOnFocusLoss", "schließen klick außerhalb close", IsAdvanced: true),
        new(SettingsPage.General, "Set_Backup", "sichern speichern laden wiederherstellen sicherung datei exportieren importieren backup save load restore export import"),
        new(SettingsPage.General, "Set_CheckForUpdates", "update aktualisieren automatisch"),
        new(SettingsPage.General, "Set_IncludePrereleases", "vorabversion beta update", IsAdvanced: true),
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
