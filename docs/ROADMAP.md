# Roadmap

## Meilenstein 1 – Startmenü ✅
- Grundgerüst, Tray, Autostart, Single-Instance
- Win-Taste, Startknopf und Strg+Esc ersetzen; Original per Umschalt+Win
- Fünf Stile: Modern, Windows 10 (Kacheln), Windows 7, KDE Kickoff, KDE Application Dashboard
- Suche (Apps, Einstellungen, Rechner, Befehle, Web), Pins/Ordner/Kacheln mit Drag & Drop
- Aussehen: Theme, Acrylic/Mica/Blur/Vollton, Farben, Größen, Position
- Einstellungsfenster, Deutsch/Englisch

## Meilenstein 2 – Taskleiste (TranslucentTB-artig) ✅ (dieser Stand)
- Effekte über `SetWindowCompositionAttribute` auf `Shell_TrayWnd` und `Shell_SecondaryTrayWnd` (alle Monitore)
- Sechs Situationen mit eigenem Effekt, Farbe und Deckkraft: Desktop, sichtbares Fenster, maximiertes Fenster,
  Startmenü, Windows-Suche, Aufgabenansicht – einzeln abschaltbar, wahlweise je Monitor
- Erkennung per `SetWinEventHook`; Explorer-Erweiterung (XAML-Diagnose) blendet ab 22H2 den
  Windows-Hintergrund und optional die obere Linie aus, mit automatischer Wiederherstellung
- Offen/Ideen: Energiesparmodus als eigene Situation, eigene Farbe je Monitor, Explorer-Hook statt
  periodischem Neu-Anwenden (vermeidet kurzes Aufblitzen)

## Meilenstein 3 – Feinschliff Startmenü
- Eigenes Startknopf-Bild
- Dateisuche über Windows Search (OLE DB `SystemIndex`)
- Sprunglisten (zuletzt geöffnete Dateien je App)
- Themes importieren/exportieren, mehrere Profile
- Mehr Kachel-Optionen (Live-Inhalte, eigene Bilder, Farben)

## Meilenstein 4 – KDE-Panel-Modus
- Eigene, schwebende Leiste (Panel) als Alternative zur Windows-Taskleiste
- Widgets: Uhr, Taskmanager, Systemüberwachung, Ordneransicht
- Mehrere Panels, beliebige Bildschirmkante
