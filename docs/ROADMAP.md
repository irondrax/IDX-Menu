# Roadmap

## Meilenstein 1 – Startmenü ✅ (dieser Stand)
- Grundgerüst, Tray, Autostart, Single-Instance
- Win-Taste, Startknopf und Strg+Esc ersetzen; Original per Umschalt+Win
- Fünf Stile: Modern, Windows 10 (Kacheln), Windows 7, KDE Kickoff, KDE Application Dashboard
- Suche (Apps, Einstellungen, Rechner, Befehle, Web), Pins/Ordner/Kacheln mit Drag & Drop
- Aussehen: Theme, Acrylic/Mica/Blur/Vollton, Farben, Größen, Position
- Einstellungsfenster, Deutsch/Englisch

## Meilenstein 2 – Taskleiste (TranslucentTB-artig)
- `ITaskbarStyler`-Implementierung über `SetWindowCompositionAttribute` auf `Shell_TrayWnd`
  und `Shell_SecondaryTrayWnd` (alle Monitore)
- Zustände mit eigenem Effekt + Farbe: Desktop sichtbar, Fenster maximiert, Startmenü offen,
  Aufgabenansicht/Suche offen
- Erkennung maximierter Fenster per `SetWinEventHook` (ohne Polling)
- Einstellungsseite „Taskleiste“ freischalten (Modell und UI sind bereits vorhanden)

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
