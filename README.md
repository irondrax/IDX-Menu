# IDX-Menu

Ein schlanker, stark anpassbarer Ersatz für das Startmenü von **Windows 11** – inspiriert von
Stardock Start11 v3 und KDE Plasma (Kickoff, Application Dashboard, KRunner).
Dazu kommt eine anpassbare Taskleiste à la TranslucentTB.

> Status: **Meilenstein 2** (Version 0.2.0, Vorabversion) – Startmenü + Taskleisten-Effekte. Siehe [docs/ROADMAP.md](docs/ROADMAP.md).

## Funktionen

- **Ersetzt das Original-Startmenü**: Die Win-Taste, ein Klick auf den Startknopf und Strg+Esc öffnen IDX-Menu.
  Tastenkombinationen wie Win+E oder Win+R funktionieren weiterhin. **Umschalt+Win** (einstellbar) oder der
  Eintrag im Tray-Menü öffnen das Original.
- **Fünf Menü-Stile**, live umschaltbar:
  | Stil | Beschreibung |
  |---|---|
  | Modern | Windows 11, verbessert: Pin-Seiten, Ordner, „Alle Apps“, Empfohlen/zuletzt verwendet |
  | Windows 10 | App-Liste links, frei anordenbare Kachelgruppen (klein/mittel/breit/groß) |
  | Windows 7 | Zweispaltig: Programme + „Alle Programme“-Baum, rechts Orte und Systemlinks |
  | KDE Kickoff | Kategorien-Seitenleiste, Favoriten, Orte-Tab, Fußleiste mit Benutzer und Energie |
  | KDE Application Dashboard | Vollbild mit großer Suche und Kategorien |
- **Suche wie KRunner**: Fuzzy-Suche über Apps, Windows-Einstellungsseiten und Systemsteuerung,
  Rechner (`=2*21` oder einfach `2*21`), Befehle (`>ipconfig`), Pfade und URLs, Websuche.
  Komplett per Tastatur bedienbar (Pfeiltasten, Enter, Esc).
- **Pins, Ordner & Kacheln** per Drag & Drop sortieren, Kontextmenü mit „Als Administrator ausführen“,
  „Dateispeicherort öffnen“, „Deinstallieren“, „Ausblenden“.
- **Aussehen**: Hell/Dunkel/System, Acrylic, Mica, Blur oder Vollton, Deckkraft, Akzentfarbe
  (System oder eigene), Eckenradius, Icon-/Schrift-/Menügröße, Position (folgt Taskleiste, links, zentriert).
- **Taskleiste wie TranslucentTB**: durchsichtig, Weichzeichner, Acryl oder deckend – mit eigener Farbe und
  Deckkraft, getrennt nach Situation: Desktop, sichtbares Fenster, maximiertes Fenster, Startmenü, Windows-Suche
  und Aufgabenansicht offen. Auf Wunsch je Monitor, optional ohne die Linie am oberen Rand.
- **Mehrsprachig**: Deutsch und Englisch (automatisch nach Windows-Sprache oder fest).
- **Sparsam**: Icons werden erst bei Bedarf und in Zielgröße geladen, nach Inaktivität wird der
  Arbeitsspeicher getrimmt; kein Polling im Hintergrund.

## Systemvoraussetzungen

- Windows 11 (22H2 oder neuer empfohlen; Mica/Acrylic benötigen Build 22621+), x64 oder ARM64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

## Installation

1. Unter [Releases](https://github.com/irondrax/IDX-Menu/releases) das ZIP `IDX-Menu-…-win-x64.zip`
   (bzw. `win-arm64` für ARM-Geräte) herunterladen und in einen Ordner entpacken,
   z. B. `%LocalAppData%\Programs\IDX-Menu`. Alternativ selbst bauen, siehe unten.
2. `IDX-Menu.exe` starten. Das Symbol erscheint im Infobereich der Taskleiste.
3. In den Einstellungen (Rechtsklick auf das Tray-Symbol) „Mit Windows starten“ aktivieren.
4. Optional: Unter *Taskleiste* „Taskleiste anpassen“ einschalten.

### Hinweis zur Taskleiste (Windows 11 22H2 und neuer)

Seit 22H2 zeichnet Windows den Taskleistenhintergrund selbst (XAML) und überdeckt damit jeden Effekt.
IDX-Menu lädt dafür – wie TranslucentTB – die kleine Erweiterung `IdxMenu.TaskbarTap.dll` über die
dokumentierte XAML-Diagnoseschnittstelle in den Explorer. Sie macht nur diesen Hintergrund (und auf Wunsch die
obere Linie) durchsichtig und stellt ihn wieder her, sobald IDX-Menu beendet wird – auch nach einem Absturz.
Die Erweiterung lässt sich in den Einstellungen abschalten. Manche Virenscanner melden das Laden von DLLs in den
Explorer; das ist hier gewollt. Nach einem Neustart des Explorers lädt IDX-Menu sie automatisch erneut.

Einstellungen liegen in `%AppData%\IDX-Menu\settings.json`, der App-Cache in `%LocalAppData%\IDX-Menu`.
Ein erneuter Start von `IDX-Menu.exe` öffnet die Einstellungen der laufenden Instanz.

## Selbst bauen

```bash
dotnet build IDX-Menu.sln -c Release
```

```bash
dotnet test tests/IdxMenu.Core.Tests
```

```bash
dotnet publish src/IdxMenu.App/IdxMenu.App.csproj -c Release -r win-x64 --self-contained false -o publish
```

Die Explorer-Erweiterung für die Taskleiste ist C++ und braucht Visual Studio 2022 (C++-Workload) mit
Windows SDK sowie CMake. Die fertige DLL kommt neben `IDX-Menu.exe`:

```bash
cmake -S src/IdxMenu.TaskbarTap -B build/tap-x64 -A x64
```

```bash
cmake --build build/tap-x64 --config Release
```

Gebaut werden kann der .NET-Teil auch unter Linux/macOS (`EnableWindowsTargeting` ist gesetzt), ausführen nur unter Windows.
Texte werden in `tools/localization/strings.py` gepflegt und mit
`python3 tools/localization/gen_resx.py tools/localization/strings.py src/IdxMenu.Core/Localization` erzeugt.

## Manuelle Testliste (Windows 11)

- [ ] Win-Taste öffnet/schließt IDX-Menu; Win+E, Win+R, Win+D funktionieren unverändert
- [ ] Umschalt+Win und Tray → „Windows-Startmenü öffnen“ öffnen das Original
- [ ] Klick auf den Startknopf (zentriert und links ausgerichtete Taskleiste, zweiter Monitor)
- [ ] Alle fünf Stile in den Einstellungen umschalten, Vorschau-Knopf
- [ ] Suche: App-Name, Tippfehler/Abkürzung (z. B. „vsc“), `=5*7`, `>cmd`, „Bluetooth“ (Einstellungsseite)
- [ ] Pins: anheften, lösen, per Drag & Drop sortieren, Ordner bilden und umbenennen
- [ ] Windows-10-Stil: Kacheln verschieben, Größe ändern, Gruppen umbenennen
- [ ] Hell/Dunkel/System, Acrylic/Mica/Blur/Vollton, eigene Akzentfarbe
- [ ] Sprache Deutsch/Englisch live umschalten
- [ ] Energie: Sperren, Abmelden, Energiesparen, Neustart, Herunterfahren
- [ ] Neue App installieren → erscheint nach wenigen Sekunden im Menü
- [ ] Taskleiste: einschalten → Status „Explorer-Erweiterung: aktiv“; Desktop durchsichtig
- [ ] Fenster maximieren → Acryl; wiederherstellen/minimieren → wieder durchsichtig
- [ ] Zwei Monitore: maximiertes Fenster ändert nur die eigene Taskleiste („Je Monitor“)
- [ ] Windows-Startmenü, IDX-Menu, Suche, Aufgabenansicht (Win+Tab) öffnen → jeweilige Einstellung greift
- [ ] Linie oben ausblenden; Hell/Dunkel wechseln
- [ ] Explorer im Task-Manager neu starten → Effekt kommt nach wenigen Sekunden zurück
- [ ] IDX-Menu beenden (auch per Task-Manager „Task beenden“) → Taskleiste sieht wieder normal aus
- [ ] Arbeitsspeicher im Task-Manager nach einigen Minuten Leerlauf (Ziel: unter ~90 MB)

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `src/IdxMenu.Core` | Plattformunabhängig: Modelle, Einstellungen, Suche, Kategorien, Lokalisierung |
| `src/IdxMenu.Platform` | Windows-Interop: Hooks, App-Index, Icons, Start/Power, DWM-Effekte, Tray |
| `src/IdxMenu.App` | WPF-Oberfläche: Menüfenster, fünf Stile, Einstellungen |
| `src/IdxMenu.TaskbarTap` | Native Explorer-Erweiterung (C++/WinRT) für den Taskleistenhintergrund |
| `tests/IdxMenu.Core.Tests` | xUnit-Tests für den Core |

Details: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Release erstellen

1. Version in `Directory.Build.props` anheben und Release-Notes unter `docs/releases/vX.Y.Z.md` anlegen.
2. Auf GitHub unter *Actions* → **Build** → *Run workflow* den Branch wählen und bei
   „Release erstellen mit diesem Tag“ z. B. `v0.2.0` eintragen.

Der Workflow baut x64 und ARM64, legt den Tag an und veröffentlicht das Release mit ZIPs und Prüfsummen
(Versionen unter 1.0 als Vorabversion). Alternativ funktioniert auch ein gepushter Tag `vX.Y.Z` oder ein im
GitHub-Webinterface angelegtes Release – die Dateien werden dann angehängt.

## Hinweise

IDX-Menu verändert keine Systemdateien. Es fängt Eingaben über Low-Level-Hooks ab und zeigt ein eigenes
Fenster. Für die Taskleiste wird nur zur Laufzeit die oben beschriebene Erweiterung in den Explorer geladen.
Wird IDX-Menu beendet, sind sofort wieder das Original-Startmenü und die normale Taskleiste aktiv.
