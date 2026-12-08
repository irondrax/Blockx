# Blockx

Blockx räumt den Windows‑11‑Desktop auf – ähnlich wie *Fences*: Du legst halbtransparente
**Blöcke** auf den Desktop und ziehst Dateien und Ordner hinein. Der Inhalt wird sortiert
angezeigt und lässt sich scrollen.

## Funktionen

- **Blöcke anlegen** über das Tray‑Symbol oder per Rechtsklick in einen Block → *Neuer Block…*
- **Dateien hineinziehen** – vom Desktop, aus dem Explorer oder aus einem anderen Block.
  Die Datei wird **wirklich in den Ordner des Blocks verschoben** (mit <kbd>Strg</kbd> kopiert).
  Jeder Block ist ein echter Ordner unter `%USERPROFILE%\Blockx\<Blockname>`.
- **Herausziehen** zurück auf den Desktop, in den Explorer oder in einen anderen Block.
- **Sortieren** nach Name, Typ, Änderungsdatum oder Größe – auf- oder absteigend
  (Ordner stehen immer oben, Namen werden „natürlich“ sortiert: *Datei2* vor *Datei10*).
- **Scrollen**, wenn mehr Dateien im Block liegen als hineinpassen.
- **Farbe und Transparenz** je Block, mit Live‑Vorschau. Bei hellen Farben wird die Schrift
  automatisch dunkel.
- **Doppelklick auf eine freie Stelle des Desktops** blendet alle Blöcke *und* die
  Desktop‑Symbole aus – nur das Hintergrundbild bleibt. Ein weiterer Doppelklick holt alles zurück.
  (Ein Doppelklick auf ein Desktop‑Symbol öffnet es ganz normal.)
- Blöcke bleiben bei **Win + D** („Desktop anzeigen“) sichtbar und liegen immer unter
  allen anderen Fenstern.
- **Tray‑Symbol** mit Menü; Linksklick blendet ebenfalls aus/ein.
- **Autostart** mit Windows (abschaltbar im Tray‑Menü).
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
| Block entfernen | Block‑Menü → *Block entfernen…* – der Inhalt wandert zurück auf den Desktop |

## Herunterladen

Bei jedem Push baut GitHub Actions automatisch eine fertige `Blockx.exe`
(eine einzelne Datei, keine .NET‑Installation nötig):
Repository → **Actions** → neuester Lauf von *Build* → Artefakt **Blockx-win-x64**.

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
  Views/AppearanceDialog   Farbe & Transparenz
  Services/DesktopHook     Erkennt Doppelklicks auf den freien Desktop
  Services/DesktopIcons    Desktop-Symbole aus-/einblenden
  Services/ShellIcons      Symbole/Vorschaubilder wie im Explorer
  Services/FileOps         Verschieben/Kopieren/Papierkorb mit Windows-Dialogen
  Services/TrayIcon        Symbol im Infobereich
  Services/Autostart       Start mit Windows
  Services/SettingsStore   Einstellungen als JSON
  Native/NativeMethods.cs  Windows-API-Aufrufe
```

## Test-Checkliste (Windows 11)

1. Blockx starten → ein Block „Blockx“ erscheint, Tray‑Symbol ist da.
2. Datei vom Desktop in den Block ziehen → sie verschwindet vom Desktop und erscheint im Block
   (und in `%USERPROFILE%\Blockx\Blockx`).
3. Viele Dateien hineinziehen → Scrollleiste erscheint, Mausrad scrollt.
4. Sortierung umstellen (Rechtsklick → *Sortieren nach*).
5. Datei aus dem Block zurück auf den Desktop ziehen.
6. Farbe/Transparenz ändern, Block verschieben und Größe ändern, Blockx neu starten → alles bleibt erhalten.
7. <kbd>Win</kbd> + <kbd>D</kbd> → Blöcke bleiben sichtbar.
8. Doppelklick auf freien Desktop → Blöcke und Symbole verschwinden; erneuter Doppelklick → alles wieder da.
9. Doppelklick auf ein Desktop‑Symbol → es öffnet sich, Blöcke bleiben.
10. Tray → *Mit Windows starten* aktivieren, neu anmelden → Blockx startet automatisch.

Fehler werden in `%APPDATA%\Blockx\error.log` protokolliert.
