<p align="center"><img src="docs/logo.svg" width="112" alt="Logo: eine Sonne, geteilt durch ein S"></p>

<h1 align="center">Shimsho Shell</h1>

<p align="center">
Startmenü und Taskleiste für <b>Windows 11</b>, so wie du sie haben willst.<br>
<i>Shimsho</i> ist Turoyo und bedeutet „Sonne“.
</p>

<p align="center"><a href="https://github.com/irondrax/IDX-Menu/releases"><b>Herunterladen</b></a> · <a href="#installation">Installation</a> · <a href="docs/ENTWICKLUNG.md">Entwicklung</a></p>

![Startmenü mit Kacheln über der Shimsho-Leiste](docs/bilder/uebersicht.png)

> **Vorabversion:** Shimsho Shell wird automatisch gebaut und getestet, ist aber noch nicht auf jedem
> Windows-11-System ausprobiert. Rückmeldungen sind willkommen.

## Startmenü

- **Fünf Stile**, jederzeit umschaltbar: Kacheln, klassisch zweispaltig, mit Kategorien-Seitenleiste wie in KDE Plasma, modern mit
  Pin-Seiten oder nah am aktuellen Windows-Startmenü
- **Ordner:** Ziehe ein Programm auf ein anderes, und beide liegen in einem Ordner
- **Suche:** Programme, Windows-Einstellungen, Befehle, Internetadressen und ein Rechner (`2*21`), auch mit Tippfehlern
- **Meistverwendet und Empfohlen** nur, wenn du es möchtest
- Öffnet mit der Win-Taste. Umschalt+Win öffnet weiterhin das Startmenü von Windows

## Shimsho-Leiste

Eine eigene Taskleiste, die die von Windows ersetzt, an jedem Bildschirmrand und auf allen Monitoren oder nur auf ausgewählten.

![Shimsho-Leiste am rechten Rand mit den Schnelleinstellungen](docs/bilder/leiste-seitlich.png)

- **Aussehen:** Milchglas, feste Farbe oder transparent, am Rand, schwebend, als einzelne Pillen oder als Dock mit schmaler Leiste oben, in deiner Größe und mit deinen Abständen
- **Obere Leiste:** Zeigt beim Dock Titel und Knöpfe maximierter Fenster; nach unten gezogen löst sie das Fenster, ein Doppelklick verkleinert es
- **Programme:** angeheftet und mit der Maus verschiebbar, in farbigen Gruppen mit Namen und mit Live-Vorschau der offenen Fenster
- **Schnelleinstellungen** im Stil von GNOME: WLAN, Bluetooth, Lautstärke, Helligkeit und mehr. Die Schaltflächen ordnest du selbst an
- **Infobereich:** Du entscheidest, welche Symbole sichtbar sind und welche hinter dem Pfeil liegen
- **Auslastung:** Prozessor und Arbeitsspeicher auf einen Blick, mit den Programmen, die am meisten verbrauchen

Lieber bei der Windows-Taskleiste bleiben? Auch sie lässt sich durchsichtig machen oder einfärben.

## Kalender und Benachrichtigungen

<img src="docs/bilder/kalender.png" width="360" align="right" alt="Fenster mit Benachrichtigungen, Terminen und Monatskalender">

Ein Klick auf die Uhr zeigt Benachrichtigungen, Termine und den Monat in einem Fenster.

- **Online-Kalender** über ihre private iCal-Adresse einbinden, auch mehrere
- **Eigene Farbe** für jeden Kalender, Markierung als Punkt, Linie oder Fläche
- **Erinnerungen** vor jedem Termin
- **Privat:** Die Kalenderadressen liegen verschlüsselt nur auf deinem PC

<br clear="right">

## Außerdem

- Hell, dunkel oder wie das System, mit eigener Akzentfarbe, Schriftgröße und Eckenrundung
- Ein Baukasten für den schnellen Einstieg, Vorlagen, eine Suche in den Einstellungen und Speichern und Laden deiner Einstellungen
- Deutsch und Englisch

## Installation

**Du brauchst:** Windows 11 (22H2 oder neuer empfohlen) und die
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Auf ARM-Geräten läuft das Programm
über die Emulation von Windows.

1. Unter [Releases](https://github.com/irondrax/IDX-Menu/releases) die Datei `Shimsho-Shell-Setup-X.Y.Z.exe` herunterladen.
2. Datei starten. Installiert wird nur für dich, ohne Administratorrechte. Sie ist nicht signiert, deshalb kann Windows
   vor einem unbekannten Herausgeber warnen.
3. Im *Baukasten* Taskleiste und Startmenü auswählen und unter *Erweiterte Einstellungen → Allgemein* „Mit Windows starten“ einschalten.

**Ohne Installation:** `IDX-Menu-vX.Y.Z.zip` in einen eigenen Ordner entpacken und `IDX-Menu.exe` starten.

**Updates:** Einmal am Tag fragt Shimsho Shell nach einer neuen Version (abschaltbar). Installiert wird sie erst nach
deinem Klick, deine Einstellungen bleiben erhalten.

**Warum heißt die Datei IDX-Menu?** So hieß das Programm bis Version 0.4.4. Datei und Ordner behalten den Namen, damit
Updates und Einstellungen weiter funktionieren.

## Gut zu wissen

- Shimsho Shell verändert keine Systemdateien. Beendest du es, sind Startmenü und Taskleiste von Windows sofort wieder
  da, auch nach einem Absturz.
- Für die durchsichtige Windows-Taskleiste lädt es eine kleine Erweiterung (`IdxMenu.TaskbarTap.dll`) in den Explorer.
  Manche Virenscanner melden das. Du kannst sie in den Einstellungen abschalten.
- Einstellungen liegen in `%AppData%\IDX-Menu`.

Die Bilder zeigen die echte Oberfläche mit erfundenen Beispieldaten. Hinweise zu verwendeten Bibliotheken stehen in
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
