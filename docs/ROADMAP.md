# Roadmap

## Meilenstein 1 – Startmenü ✅
- Grundgerüst, Tray, Autostart, Single-Instance
- Win-Taste, Startknopf und Strg+Esc ersetzen; Original per Umschalt+Win
- Fünf Stile: Modern, Windows 10 (Kacheln), Windows 7, KDE Kickoff, KDE Application Dashboard
- Suche (Apps, Einstellungen, Rechner, Befehle, Web), Pins/Ordner/Kacheln mit Drag & Drop
- Aussehen: Theme, Acrylic/Mica/Blur/Vollton, Farben, Größen, Position
- Einstellungsfenster, Deutsch/Englisch

## Meilenstein 2 – Taskleiste (TranslucentTB-artig) ✅
- Effekte über `SetWindowCompositionAttribute` auf `Shell_TrayWnd` und `Shell_SecondaryTrayWnd` (alle Monitore)
- Sechs Situationen mit eigenem Effekt, Farbe und Deckkraft: Desktop, sichtbares Fenster, maximiertes Fenster,
  Startmenü, Windows-Suche, Aufgabenansicht – einzeln abschaltbar, wahlweise je Monitor
- Explorer-Erweiterung (XAML-Diagnose) blendet ab 22H2 den Windows-Hintergrund und optional die obere Linie aus

## Meilenstein 3 – Shimsho-Leiste, Glas, neue Einstellungen ✅ (dieser Stand)
- Shimsho-Leiste als eigene Taskleiste: durchgehend mit eigenem Aussehen (Milchglas, Farbe, transparent), jede Kante, alle Monitore, automatisch ausblenden
- Benannte, farbige App-Gruppen, Drag & Drop, Live-Vorschau (DWM-Miniaturen), Infobereich, Uhr, Systemstatus
- Absturzsicherung: Explorer-Erweiterung blendet die Windows-Taskleiste wieder ein, wenn Shimsho Shell endet
- Glas-Material, Menüstil „Windows 11 (aktuell)“ (Kategorie/Raster/Liste)
- Einstellungen mit Vorlagen, einfacher/erweiterter Ansicht, Suche, Farbfeldern, „Standard wiederherstellen“

## Meilenstein 4 – Feinschliff
- Startmenü: Suche ausbauen (Dateien über Windows Search, Verlauf), Gruppenfarben auch im Startmenü
- Shimsho-Leiste: Sprunglisten, Medien-Steuerung in der Vorschau, Benachrichtigungs-Zähler, Dock-Vergrößerung,
  Widgets (Systemüberwachung, Ordneransicht), mehrere Leisten
- Eigenes Startknopf-Bild, Themes importieren/exportieren, mehrere Profile
- Mehr Kachel-Optionen (Live-Inhalte, eigene Bilder, Farben)
