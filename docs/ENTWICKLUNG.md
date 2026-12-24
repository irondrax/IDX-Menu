# Entwicklung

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

Die Explorer-Erweiterung für die Taskleiste ist C++ und braucht eine C++-Entwicklungsumgebung mit
Windows SDK sowie CMake. Die fertige DLL kommt neben `IDX-Menu.exe`; für ARM-PCs zusätzlich die ARM64-Fassung
als `IdxMenu.TaskbarTap.arm64.dll` (`-A ARM64`, Shimsho Shell wählt die passende automatisch):

```bash
cmake -S src/IdxMenu.TaskbarTap -B build/tap-x64 -A x64
```

```bash
cmake --build build/tap-x64 --config Release
```

Gebaut werden kann der .NET-Teil auch auf anderen Systemen (`EnableWindowsTargeting` ist gesetzt), ausführen nur unter Windows.
Texte werden in `tools/localization/strings.py` gepflegt und mit
`python3 tools/localization/gen_resx.py tools/localization/strings.py src/IdxMenu.Core/Localization` erzeugt.

## Manuelle Testliste (Windows 11)

- [ ] Win-Taste öffnet/schließt Shimsho Shell; Win+E, Win+R, Win+D funktionieren unverändert
- [ ] Umschalt+Win und Tray → „Windows-Startmenü öffnen“ öffnen das Original
- [ ] Klick auf den Startknopf (zentriert und links ausgerichtete Taskleiste, zweiter Monitor)
- [ ] Alle vier Stile in den Einstellungen umschalten, Vorschau-Knopf
- [ ] Stil „Windows 11 (aktuell)“: Angeheftet „Alle anzeigen“, Empfohlen aus/an, Alle als Kategorie/Raster/Liste,
      Kategorie öffnen und mit Esc schließen
- [ ] Tastatur: ↓ im leeren Suchfeld → erste App, Pfeiltasten von App zu App; Treffer am Listenende bleiben sichtbar
- [ ] Suchfeld: Text eingeben → x rechts leert ihn; „Alle Apps“ scrollen → Buchstabe neben der Bildlaufleiste
- [ ] Suche: App-Name, Tippfehler/Abkürzung (z. B. „vsc“), `=5*7`, `>cmd`, „Bluetooth“ (Einstellungsseite)
- [ ] Pins: anheften, lösen, per Drag & Drop sortieren, Ordner bilden und umbenennen
- [ ] Zwei angeheftete Apps aufeinanderziehen: Ziel leuchtet auf, Ordner entsteht; App aus dem offenen Ordner herausziehen; bleibt nur eine übrig, verschwindet der Ordner
- [ ] Windows-10-Stil: Kacheln verschieben, Größe ändern, Gruppen umbenennen
- [ ] Hell/Dunkel/System, Glas/Acryl/Mica/Blur/Vollton, eigene Akzentfarbe über Farbfelder und „Eigene Farbe“
- [ ] Sprache Deutsch/Englisch live umschalten
- [ ] Angeheftete Apps (auch in Ordnern) stehen nicht zusätzlich unter „Meistverwendet“ oder „Empfohlen“; nach dem Lösen wieder
- [ ] Startmenü und Schnelleinstellungen schieben sich vom Rand der Taskleiste herein (unten, oben, links, rechts); Ordner und Kategorien wachsen aus ihrer Kachel; beim Schließen beides rückwärts
- [ ] Speicher: viele Einstellungen nacheinander ändern → eine halbe Minute später zeigt der Task-Manager wieder unter 300 MB
- [ ] Energie: Sperren, Abmelden, Energiesparen, Neustart, Herunterfahren
- [ ] Neue App installieren → erscheint nach wenigen Sekunden im Menü
- [ ] Taskleiste: einschalten → Status „Explorer-Erweiterung: aktiv“; Desktop durchsichtig
- [ ] Fenster maximieren → Acryl; wiederherstellen/minimieren → wieder durchsichtig
- [ ] Zwei Monitore: maximiertes Fenster ändert nur die eigene Taskleiste („Je Monitor“)
- [ ] Windows-Startmenü, Shimsho Shell, Suche, Aufgabenansicht (Win+Tab) öffnen → jeweilige Einstellung greift
- [ ] Linie oben ausblenden; Hell/Dunkel wechseln
- [ ] Explorer im Task-Manager neu starten → Effekt kommt nach wenigen Sekunden zurück
- [ ] Shimsho Shell beenden (auch per Task-Manager „Task beenden“) → Taskleiste sieht wieder normal aus
- [ ] Einstellungen: jede Vorlage anwenden, einfache/erweiterte Ansicht, Suche („Glas“, „Uhr“, „Sprache“)
      springt zur Karte, „Standard wiederherstellen“ je Seite, Einstellungsfenster im Menü-Aussehen
- [ ] Shimsho-Leiste einschalten → Windows-Taskleiste verschwindet, angeheftete Apps wurden übernommen
- [ ] Unten/oben/links/rechts; zwei Monitore; automatisch ausblenden
- [ ] Aussehen Milchglas, Feste Farbe, Transparent und Farbe ändern: Leiste ändert sich sofort, ohne Flackern;
      Einstellungsfenster behält seine Farbe; Fenster maximieren → Leiste deckend (falls eingeschaltet)
- [ ] Rand oder Höhe der Leiste ändern: Einstellungsfenster flackert nicht, error.log bleibt leer
- [ ] Einstellungen offen, dahinter ein maximiertes Fenster: Milchglas/Transparent sind trotzdem sofort zu sehen
- [ ] Höhen-Regler ziehen: Leiste baut sich nur einmal neu auf, maximierte Fenster springen nicht hin und her
- [ ] Viele Apps/Tray-Symbole, Ausrichtung „Anfang“ und „Mitte“: Start, Apps und Infobereich überdecken sich nicht;
      Leiste links/rechts: Gruppen sind nicht breiter als die Leiste
- [ ] Startmenü öffnet über der Start-Schaltfläche; Win-Taste funktioniert weiterhin
- [ ] Apps starten, Fenster wechseln/minimieren, Mittelklick, mehrere Fenster einer App durchschalten
- [ ] Gruppe anlegen (App auf App ziehen oder Rechtsklick), umbenennen, Farbe ändern, auflösen
- [ ] Live-Vorschau beim Darüberfahren, Fenster aus der Vorschau schließen
- [ ] Infobereich: App-Symbole (Klick, Rechtsklick), ausgeblendete Symbole, Akku/Netzwerk/Lautstärke, Uhr
- [ ] Vollbild-Video/Spiel → Leiste verschwindet; Explorer neu starten → Leiste bleibt, Windows-Leiste bleibt verborgen
- [ ] Shimsho Shell per Task-Manager „Task beenden“ → Windows-Taskleiste erscheint wieder
- [ ] Schwebende Leiste einschalten: Abstand rundum; Fenster maximieren oder bis an die Leiste schieben → sie legt sich an den Rand; Klick ganz am Bildschirmrand trifft das Symbol daneben
- [ ] Netzwerksymbol: Kabel, WLAN, ohne Internet (Warnzeichen) und ganz ohne Verbindung (durchgestrichene Weltkugel)
- [ ] Lautstärke ändern, stumm schalten: das Tonsymbol folgt sofort
- [ ] Pfeil anklicken: ausgeblendete Symbole öffnen sich neben der Leiste, an allen vier Seiten
- [ ] App-Symbol zwischen Leiste und kleinem Fenster hin- und herziehen und in den Einstellungen umschalten; bleibt nach Neustart
- [ ] Menü-Aussehen → „Gleiches Design wie die Taskleiste“: Menü folgt Material, Farbe und Deckkraft der Leiste
- [ ] Startmenü öffnen, leere Stelle der Leiste oder Desktop anklicken: es schließt sich; danach öffnet der nächste Klick auf Start es wieder (mehrmals)
- [ ] Taskleiste → Abstand der Symbole: beide Regler wirken sofort, ohne Flackern
- [ ] Startmenü → Verhalten: Empfohlen, meistverwendete Apps, zuletzt geöffnete Dateien und „Alle Apps anzeigen als“ wirken in allen vier Menüstilen
- [ ] Pfeil für ausgeblendete Symbole, Netzwerk/Ton/Akku und Uhr: ein zweiter Klick darauf oder ein Klick auf die Leiste schließt das Fenster wieder
- [ ] Taskleiste → Eigene Schnelleinstellungen: Panel neben der Leiste, jeder Schalter wirkt und zeigt den Zustand von Windows; Flugmodus und zurück; zweiter Monitor
- [ ] Schnelleinstellungen → Stift: Schaltflächen ziehen (auch zwischen runden Knöpfen und Kacheln), entfernen, hinzufügen, auf Standard zurücksetzen; bleibt nach Neustart
- [ ] Schnelleinstellungen: WLAN zeigt den Namen des Netzes, Bluetooth das verbundene Gerät bzw. bei mehreren die Anzahl; Gerät bei offenem Fenster verbinden und trennen
- [ ] Taskleiste → Eigene Benachrichtigungen und Kalender: Klick auf die Uhr öffnet ein Fenster so hoch wie sein Inhalt; Benachrichtigung öffnen, einzeln und alle löschen; Kalender über die Privatadresse verbinden und entfernen; Erinnerung kommt; neuer Termin öffnet den Online-Kalender ausgefüllt; Leiste oben: Monat steht oben
- [ ] Taskleiste → Markierung der Apps: jede Auswahl für aktiv, im Hintergrund geöffnet und geschlossen wirkt sofort; blinkende App bleibt erkennbar
- [ ] Hinweise stehen neben der Leiste und nicht darauf; Startknopf und Netzwerk/Ton/Akku bleiben hervorgehoben, solange ihr Fenster offen ist
- [ ] Allgemein → Einstellungen speichern und laden: speichern, etwas ändern, laden, rückgängig machen; eine fremde Datei wird abgelehnt
- [ ] Rechtsklick auf das Symbol von Shimsho Shell hinter dem Pfeil → Einstellungen: Seitenleiste reagiert sofort
- [ ] Shimsho-Leiste an derselben Seite wie die Windows-Taskleiste (auch rechts): maximiertes Fenster endet direkt an der Leiste,
      kein Flackern; `bar.log` zeigt „others reserve … px“
- [ ] Taskleiste auf „Windows“ und wieder auf „Shimsho-Leiste“ (oder Voreinstellung anklicken): Shimsho Shell startet kurz neu,
      die Einstellungen öffnen sich wieder auf derselben Seite, keine Fehlermeldung
- [ ] Shimsho-Leiste an einer anderen Seite: Hinweis auf der Taskleisten-Seite, Knopf öffnet die Windows-Taskleisteneinstellungen
- [ ] Info → „Nach Updates suchen“ (aktuell bzw. neue Version); „Version … installieren“ → Neustart mit neuer Version,
      `*.old-update`-Dateien sind nach dem Start verschwunden; Tray-Menü zeigt das Update ebenfalls
- [ ] Arbeitsspeicher im Task-Manager nach einigen Minuten Leerlauf (Ziel: unter ~90 MB)

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `src/IdxMenu.Core` | Plattformunabhängig: Modelle, Einstellungen, Suche, Kategorien, Lokalisierung |
| `src/IdxMenu.Platform` | Windows-Interop: Hooks, App-Index, Icons, Start/Power, DWM-Effekte, Tray, Shimsho-Leiste (AppBar, Vorschau, Systemstatus) |
| `src/IdxMenu.App` | WPF-Oberfläche: Menüfenster, vier Stile, Shimsho-Leiste, Einstellungen |
| `src/IdxMenu.TaskbarTap` | Native Explorer-Erweiterung (C++/WinRT) für den Taskleistenhintergrund |
| `tests/IdxMenu.Core.Tests` | xUnit-Tests für den Core |
| `tests/IdxMenu.App.Tests` | Lädt jede Seite und Ansicht der Oberfläche einmal (nur unter Windows, läuft in der CI) |

Details: [ARCHITECTURE.md](ARCHITECTURE.md).

## Release erstellen

1. Version in `Directory.Build.props` anheben und Release-Notes unter `docs/releases/vX.Y.Z.md` anlegen.
2. Auf GitHub unter *Actions* → **Build** → *Run workflow* den Branch wählen und bei
   „Release erstellen mit diesem Tag“ z. B. `v0.3.1` eintragen.

Der Workflow baut die App (x64) und die Taskleisten-Erweiterung für x64 und ARM64, legt den Tag an und
veröffentlicht das Release mit einem ZIP und Prüfsumme
(Versionen unter 1.0 als Vorabversion). Alternativ funktioniert auch ein gepushter Tag `vX.Y.Z` oder ein im
GitHub-Webinterface angelegtes Release – die Dateien werden dann angehängt.

## Bilder der Beschreibung

Die Bilder in `docs/bilder` zeichnet der Test `PicturesOfTheReadme` aus der echten Oberfläche mit erfundenen Daten.
Er läuft nur, wenn die Umgebungsvariable `IDX_DOCS` den Zielordner nennt. Bildschirmfotos kommen nicht ins Projekt.
