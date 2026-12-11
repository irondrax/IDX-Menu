# IDX-Menu

Ein schlanker, stark anpassbarer Ersatz für das Startmenü von **Windows 11** – inspiriert von
Stardock Start11 v3 und KDE Plasma (Kickoff, Application Dashboard, KRunner).
Die Anpassung der Taskleiste (à la TranslucentTB / KDE-Panel) ist vorbereitet und folgt im nächsten Meilenstein.

> Status: **Meilenstein 1** – Grundgerüst + funktionierendes Startmenü. Siehe [docs/ROADMAP.md](docs/ROADMAP.md).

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
- **Mehrsprachig**: Deutsch und Englisch (automatisch nach Windows-Sprache oder fest).
- **Sparsam**: Icons werden erst bei Bedarf und in Zielgröße geladen, nach Inaktivität wird der
  Arbeitsspeicher getrimmt; kein Polling im Hintergrund.

## Systemvoraussetzungen

- Windows 11 (22H2 oder neuer empfohlen; Mica/Acrylic benötigen Build 22621+), x64 oder ARM64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

## Installation

1. Unter *Actions* → letzter Lauf von **Build** das Artefakt `IDX-Menu-win-x64` herunterladen
   (bzw. selbst bauen, siehe unten) und in einen Ordner entpacken, z. B. `%LocalAppData%\Programs\IDX-Menu`.
2. `IDX-Menu.exe` starten. Das Symbol erscheint im Infobereich der Taskleiste.
3. In den Einstellungen (Rechtsklick auf das Tray-Symbol) „Mit Windows starten“ aktivieren.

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

Gebaut werden kann auch unter Linux/macOS (`EnableWindowsTargeting` ist gesetzt), ausführen nur unter Windows.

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
- [ ] Arbeitsspeicher im Task-Manager nach einigen Minuten Leerlauf (Ziel: unter ~90 MB)

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `src/IdxMenu.Core` | Plattformunabhängig: Modelle, Einstellungen, Suche, Kategorien, Lokalisierung |
| `src/IdxMenu.Platform` | Windows-Interop: Hooks, App-Index, Icons, Start/Power, DWM-Effekte, Tray |
| `src/IdxMenu.App` | WPF-Oberfläche: Menüfenster, fünf Stile, Einstellungen |
| `tests/IdxMenu.Core.Tests` | xUnit-Tests für den Core |

Details: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Hinweise

IDX-Menu verändert keine Systemdateien und patcht den Explorer nicht. Es fängt Eingaben über
Low-Level-Hooks ab und zeigt ein eigenes Fenster. Wird IDX-Menu beendet, ist sofort wieder das
Original-Startmenü aktiv.
