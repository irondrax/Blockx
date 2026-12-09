# Blockx

Blockx räumt den Windows‑11‑Desktop auf – ähnlich wie *Fences*: Du legst halbtransparente
**Blöcke** auf den Desktop und ziehst Dateien und Ordner hinein. Der Inhalt wird sortiert
angezeigt und lässt sich scrollen.

## Funktionen

- **Blöcke anlegen** über das Tray‑Symbol oder per Rechtsklick in einen Block → *Neuer Block…*
- **Dateien bleiben auf dem Desktop – wie bei Fences.** Ein Block merkt sich nur, welche
  Desktop-Dateien er anzeigt. Es gibt keine Unterordner und nichts wird versteckt; im Explorer
  siehst du unter „Desktop“ weiterhin alle Dateien ganz normal.
- **Dateien hineinziehen**: Desktop-Dateien werden nur dem Block zugeordnet. Dateien aus anderen
  Ordnern werden – wie bei Fences – auf den Desktop verschoben (mit <kbd>Strg</kbd> kopiert)
  und dem Block zugeordnet.
- **Herausziehen** auf den Desktop (das Symbol erscheint dort, wo du loslässt), in einen
  anderen Block oder in einen Explorer-Ordner. Oder Rechtsklick → *Aus Block entfernen*.
- **Sortieren** nach Name, Typ, Änderungsdatum oder Größe – auf- oder absteigend
  (Ordner stehen immer oben, Namen werden „natürlich“ sortiert: *Datei2* vor *Datei10*).
- **Scrollen**, wenn mehr Dateien im Block liegen als hineinpassen.
- **Einstellungsfenster** (Tray → *Einstellungen…* oder Rechtsklick in einen Block) mit
  Schiebereglern für das Design aller Blöcke – jede Änderung ist sofort auf dem Desktop zu sehen:
  Deckkraft, **Glaseffekt** (Hintergrundbild unscharf wie Milchglas), Farbe, Titelleiste,
  Ecken, Rahmen, Symbol‑ und Schriftgröße. Bei hellen Farben wird die Schrift automatisch dunkel.
- **Doppelklick auf eine freie Stelle des Desktops** blendet alle Blöcke *und* die
  Desktop‑Symbole aus – nur das Hintergrundbild bleibt. Ein weiterer Doppelklick holt alles zurück.
  (Ein Doppelklick auf ein Desktop‑Symbol öffnet es ganz normal.)
- Blöcke bleiben bei **Win + D** („Desktop anzeigen“) sichtbar und liegen immer unter
  allen anderen Fenstern.
- **Tray‑Symbol** mit Menü; Linksklick blendet ebenfalls aus/ein.
- **Autostart** mit Windows (in den Einstellungen unter *Allgemein*).
- **Updater**: Blockx sucht höchstens einmal am Tag nach einer neuen Version und meldet sich mit einer
  Benachrichtigung. In den Einstellungen unter *Updates* (oder Tray → *Nach Updates suchen…*) siehst du
  die Neuerungen und installierst das Update mit einem Klick – Blockx startet danach von selbst neu.
- Position, Größe, Sortierung und Aussehen werden gespeichert
  (`%APPDATA%\Blockx\settings.json`).

## Bedienung

| Aktion | So geht's |
|---|---|
| Block verschieben | Titelleiste ziehen |
| Block‑Größe ändern | Am Rand ziehen |
| Block umbenennen | Doppelklick auf die Titelleiste (benennt auch den Ordner um) |
| Datei öffnen | Doppelklick oder <kbd>Enter</kbd> |
| Datei umbenennen | <kbd>F2</kbd> oder Rechtsklick → *Umbenennen* |
| Datei löschen | <kbd>Entf</kbd> (in den Papierkorb) |
| Alles auswählen | <kbd>Strg</kbd> + <kbd>A</kbd> |
| Aktualisieren | <kbd>F5</kbd> |
| Block‑Menü | Rechtsklick auf Titelleiste oder freie Fläche im Block |
| Block entfernen | Block‑Menü → *Block entfernen…* – die Symbole liegen danach sichtbar an der Stelle des Blocks |

## So funktioniert es

Damit eine Datei nicht doppelt zu sehen ist (im Block *und* als normales Desktop‑Symbol),
legt Blockx das echte Desktop‑Symbol **verdeckt hinter den Block**. Dazu schaltet Blockx beim
Desktop *Symbole automatisch anordnen* und *Am Raster ausrichten* aus – genau wie Fences.
Wird ein Block verschoben, wandern die verdeckten Symbole mit.

Gut zu wissen:

- Schaltest du *Symbole automatisch anordnen* von Hand wieder ein, schiebt Blockx die Symbole
  nach ein paar Sekunden wieder hinter die Blöcke.
- Beim Beenden über das Tray‑Menü fragt Blockx, ob die Symbole wieder ordentlich auf dem Desktop
  angeordnet werden sollen (einstellbar: *Nachfragen / Immer / Nie*). Sonst liegen sie gestapelt an
  den Stellen der Blöcke, solange Blockx nicht läuft.
- Der Glaseffekt entsteht, indem Blockx das Hintergrundbild selbst unscharf hinter den Block zeichnet.
  Dadurch bleiben auch die verdeckten Desktop‑Symbole hinter einem Block unsichtbar. Wechselt das
  Hintergrundbild (auch per Diashow), passt sich der Effekt automatisch an.
- Tray → *Desktop‑Symbole ordentlich anordnen* räumt die freien Desktop‑Symbole auf.
- Wer Blockx 1.0 genutzt hat: Dateien aus den alten Block‑Ordnern (`%USERPROFILE%\Blockx\…`)
  werden beim ersten Start automatisch zurück auf den Desktop verschoben und bleiben ihrem Block
  zugeordnet.

## Herunterladen

Bei jedem Push baut GitHub Actions automatisch eine fertige `Blockx.exe`
(eine einzelne Datei, keine .NET‑Installation nötig):
Repository → **Actions** → neuester Lauf von *Build* → Artefakt **Blockx-win-x64**.

## Neue Version veröffentlichen

Der Updater lädt die `Blockx.exe` aus dem neuesten **GitHub-Release** dieses Repositorys.
Ein Release lässt sich auf zwei Wegen anlegen:

**Im Browser:** Repository → *Releases* → *Draft a new release* → bei *Choose a tag* einen neuen
Tag wie `v1.4.0` eintippen und *Create new tag* wählen → Titel eingeben → *Publish release*.

**Per Git:**

```bash
git tag v1.4.0
```

```bash
git push origin v1.4.0
```

In beiden Fällen baut GitHub Actions die `Blockx.exe` mit dieser Versionsnummer und hängt sie an
das Release an (beim Git-Weg wird das Release samt Änderungsnotizen automatisch erstellt). Das dauert
etwa 3–4 Minuten; erst dann bietet der Updater die neue Version an. Die Version muss höher sein als die installierte
(aktuell im Projekt: siehe `<Version>` in `src/Blockx/Blockx.csproj`).

Sicherheit: Die heruntergeladene Datei wird vor dem Austausch geprüft (Größe, Windows-Programm,
SHA-256-Prüfsumme aus dem Release). Bei einem Fehler bleibt die bisherige Version unverändert.
Liegt die `Blockx.exe` in einem schreibgeschützten Ordner (z. B. *Programme*), verweist Blockx
stattdessen auf die Release-Seite.

## Selbst bauen

Voraussetzung: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) unter Windows.

```bash
dotnet run --project src/Blockx
```

Eigenständige `Blockx.exe` erzeugen:

```bash
dotnet publish src/Blockx/Blockx.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

## Projektaufbau

```
src/Blockx/
  App.xaml(.cs)            Start, Blöcke verwalten, Aus-/Einblenden, Explorer-Neustart abfangen
  Views/FenceWindow        Das Block-Fenster (Anzeige, Drag & Drop, Menüs)
  Views/FenceItem.cs       Eine Datei im Block + Sortierung
  Views/InputDialog        Namenseingabe
  Views/SettingsWindow     Einstellungsfenster (Design, Allgemein, Info)
  Models/FenceAppearance   Gemeinsames Design aller Blöcke
  Services/DesktopFiles    Desktop-Ordner kennen und überwachen (Umbenennen, Löschen …)
  Services/DesktopFolderView  Echte Desktop-Symbole verschieben (IFolderView2)
  Services/DesktopHook     Erkennt Doppelklicks auf den freien Desktop
  Services/DesktopIcons    Desktop-Symbole aus-/einblenden
  Services/ShellIcons      Symbole/Vorschaubilder wie im Explorer
  Services/WallpaperImage  Hintergrundbild für den Glaseffekt
  Services/FileOps         Verschieben/Kopieren/Papierkorb mit Windows-Dialogen
  Services/TrayIcon        Symbol im Infobereich
  Services/Autostart       Start mit Windows
  Services/Updater         Updates über GitHub-Releases suchen, laden, prüfen, installieren
  Services/SettingsStore   Einstellungen als JSON
  Native/NativeMethods.cs  Windows-API-Aufrufe
```

## Test-Checkliste (Windows 11)

1. Blockx starten → ein Block „Blockx“ erscheint, Tray‑Symbol ist da.
2. Datei vom Desktop in den Block ziehen → sie erscheint im Block, das normale Desktop‑Symbol ist
   nicht mehr zu sehen. Im Explorer unter „Desktop“ ist die Datei weiterhin ganz normal vorhanden.
3. Viele Dateien hineinziehen → Scrollleiste erscheint, Mausrad scrollt.
4. Sortierung umstellen (Rechtsklick → *Sortieren nach*).
5. Datei aus dem Block auf den Desktop ziehen → das Symbol erscheint an dieser Stelle.
   Block verschieben → es kommen keine verdeckten Symbole zum Vorschein.
   Datei im Explorer umbenennen oder löschen → der Block zeigt das sofort an.
6. Tray → *Einstellungen…*: jeden Schieberegler bewegen → alle Blöcke ändern sich sofort.
   Glaseffekt hochziehen → Hintergrundbild hinter den Blöcken wird unscharf, auch nach dem Verschieben.
   *Abbrechen* → altes Aussehen ist zurück; *OK* → bleibt auch nach einem Neustart von Blockx.
   Block verschieben und Größe ändern, Blockx neu starten → alles bleibt erhalten.
7. <kbd>Win</kbd> + <kbd>D</kbd> → Blöcke bleiben sichtbar.
8. Doppelklick auf freien Desktop → Blöcke und Symbole verschwinden; erneuter Doppelklick → alles wieder da.
9. Doppelklick auf ein Desktop‑Symbol → es öffnet sich, Blöcke bleiben.
10. Tray → *Mit Windows starten* aktivieren, neu anmelden → Blockx startet automatisch.

11. Einstellungen → *Updates* → *Nach Updates suchen*: zeigt „auf dem neuesten Stand“ oder die neue
    Version. *Jetzt aktualisieren und neu starten* → Fortschrittsbalken, danach startet Blockx neu und
    meldet „Blockx wurde aktualisiert“.

Fehler werden in `%APPDATA%\Blockx\error.log` protokolliert.
