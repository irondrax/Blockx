# Blockx

Blockx räumt den Windows‑11‑Desktop auf: Du legst halbtransparente
**Blöcke** auf den Desktop und ziehst Dateien und Ordner hinein. Der Inhalt wird sortiert
angezeigt und lässt sich scrollen.

![Desktop mit mehreren Blockx-Blöcken: Programme, Dokumente, Bilder, Musik und ein Ordner-Block für Downloads](docs/images/desktop.jpg)

<sub>Abbildungen nachgestellt.</sub>

## Funktionen

- **Blöcke anlegen** über das Tray‑Symbol oder per Rechtsklick in einen Block → *Neuer Block*
- **Dateien bleiben auf dem Desktop.** Ein Block merkt sich nur, welche
  Desktop-Dateien er anzeigt. Es gibt keine Unterordner und nichts wird versteckt; im Explorer
  siehst du unter „Desktop“ weiterhin alle Dateien ganz normal.
- **Dateien hineinziehen**: Desktop-Dateien werden nur dem Block zugeordnet. Dateien aus anderen
  Ordnern werden auf den Desktop verschoben (mit <kbd>Strg</kbd> kopiert)
  und dem Block zugeordnet. Lässt du sie auf der Mitte eines Ordners im Block los, werden sie in diesen Ordner verschoben.
- **Papierkorb & Systemsymbole**: Papierkorb, *Dieser PC*, *Netzwerk* & Co. lassen sich wie Dateien in einen
  Block ziehen. Doppelklick öffnet sie; Dateien auf den Papierkorb im Block ziehen löscht sie; Rechtsklick →
  *Papierkorb leeren*. Das Symbol zeigt leer/voll wie auf dem Desktop.
- **Neue Dateien automatisch einsortieren**: Rechtsklick
  auf einen Block → *Dieser Block* → *Neue Desktop-Dateien hierher einsortieren* oder Einstellungen → *Allgemein* →
  *Desktop*. Neue Dateien und Ordner (Downloads, Screenshots, Verknüpfungen, *Neu → Ordner*) landen dann sofort in diesem Block.
- **Regeln nach Dateityp**: Neue Desktop-Dateien kommen je nach Typ in einen eigenen Block (Bilder, Dokumente,
  Videos, Musik, Archive, Programme & Verknüpfungen, Ordner oder eigene Endungen wie `.stl; .blend`).
  Rechtsklick auf einen Block → *Dieser Block* → *Dateitypen hierher einsortieren* oder Einstellungen → *Allgemein* →
  *Regeln nach Dateityp*. Gilt automatisch für neue Dateien; was keiner Regel entspricht, landet im Block für
  neue Dateien. Vorhandene Dateien (lose und in anderen Blöcken) per Tray → *Desktop jetzt nach Regeln
  einsortieren…* – mit Rückfrage und Snapshot zum Rückgängigmachen.
- **Herausziehen** auf den Desktop (das Symbol erscheint dort, wo du loslässt), in einen
  anderen Block oder in einen Explorer-Ordner. Oder Rechtsklick → *Aus Block entfernen*.
- **Sortieren** nach Name, Typ, Änderungsdatum oder Größe – auf- oder absteigend
  (Ordner stehen immer oben, Namen werden „natürlich“ sortiert: *Datei2* vor *Datei10*).
- **Eigene Reihenfolge**: Symbole im Block per Ziehen an eine andere Stelle legen – eine Marke zeigt, wo sie
  landen, die anderen rücken nach. Der Block wechselt dabei auf *Sortieren nach → Eigene Reihenfolge*.
- **Scrollen**, wenn mehr Dateien im Block liegen als hineinpassen.
- **Ordner-Blöcke**: Ein Ordner-Block zeigt live den Inhalt
  eines beliebigen Ordners – z. B. *Downloads*, *Dokumente* oder ein Netzlaufwerk. Der Ordner bleibt
  dabei, wo er ist. Anlegen über Tray → *Neuer Ordner-Block…*, Block-Menü → *Neuer Block* → *Ordner-Block…* oder Rechtsklick auf
  einen Ordner → *Als Ordner-Block anzeigen*. Doppelklick auf einen Unterordner öffnet ihn direkt im
  Block (zurück mit dem Pfeil in der Titelleiste, <kbd>Rücktaste</kbd> oder der Zurück-Taste der Maus);
  der Ordner-Knopf rechts in der Titelleiste öffnet den Ordner im Explorer. Hineingezogene Dateien
  werden in den Ordner verschoben (anderes Laufwerk oder <kbd>Strg</kbd>: kopiert).
- **Widget-Block mit Energie-Widget**: zeigt die Laufzeit des PCs, wechselt den Energieplan (*Absent*, *Minimum*,
  *Ausbalanciert*, *Maximum*) mit einem Klick und startet Ruhezustand, Neustart oder Herunterfahren mit einem
  **Doppelklick**. Es sieht aus wie die übrigen Blöcke (Farbe, Unschärfe, Rahmen, Ecken, Schrift) und lässt sich genauso
  verschieben, andocken und in der Größe ändern. Anlegen über Tray → *Neuer Widget-Block…* oder Block-Menü → *Neuer Block* → *Widget-Block…*; einzeln
  verbergen über Tray → *Energie-Widget*. Die Energiepläne ordnet Blockx nach Namen bzw. den Windows-Standardplänen zu,
  ändern per Rechtsklick → *Energiepläne*. *Absent* (niemand am Rechner) braucht einen eigenen Plan mit diesem Namen oder eine
  Zuordnung von Hand. Ist der Ruhezustand in Windows abgeschaltet, steht dort *Energie sparen*.
- **Notizen**: *Neuer Widget-Block…* → *Notizen* legt einen Block zum Schreiben an, auf Wunsch mehrere. Der Text wird beim
  Schreiben von selbst gespeichert (je Notiz eine Textdatei unter `%APPDATA%\Blockx\Notizen`). Umbenennen per Doppelklick auf
  den Titel, einzeln verbergen über das Tray-Menü. Beim Entfernen kommt der Text in den Papierkorb.
- **Tabs**: Ein Block kann mehrere Tabs haben – jeder mit eigenem
  Inhalt (Desktop-Dateien oder ein Ordner), eigener Sortierung und Ansicht. Die Reiter stehen in der
  Titelleiste, ein Klick wechselt den Tab. Zieht man Dateien über einen Reiter, öffnet sich dieser Tab
  und man lässt sie einfach im Block los. Block-Menü → *Dieser Block* → *Tabs*: neuer Tab, neuer Ordner-Tab,
  Reihenfolge ändern, Tab als eigenen Block lösen, Tab entfernen oder einen ganzen Block als Tab(s)
  in einen anderen Block einfügen. Die Desktop-Symbole aller Tabs bleiben verdeckt hinter dem Block.

  ![Block mit drei Tabs; ein Symbol wird per Ziehen an eine andere Stelle gelegt, eine Marke zeigt den Einfügeplatz](docs/images/tabs.png)
- **Magnetisch andocken**: Beim Verschieben und beim Ändern der Größe rasten Blöcke an anderen Blöcken
  (daneben, darüber, darunter, Kanten bündig) und an den Bildschirmrändern ein – mit einem einstellbaren
  Abstand, damit sie sich nie berühren. Jeder Block bleibt einzeln verschiebbar; mit gedrückter
  <kbd>Strg</kbd>-Taste ganz ohne Magnet. Einstellungen → *Allgemein* → *Anordnen*.
- **Position sperren**: Alle Blöcke auf einmal (Einstellungen → *Allgemein* → *Anordnen*) oder einzelne, auch das
  Widget (dort oder Rechtsklick auf den Block → *Dieser Block* → *Position sperren*, beim Widget direkt im Menü), lassen sich gegen Verschieben sperren. Die Größe
  bleibt änderbar.
- **Größe rastet an den Symbolen ein**: Beim Ziehen am Rand passen immer ganze Symbolspalten und -zeilen in
  den Block – keine halb abgeschnittenen Symbole, kein leerer Rest. Liegt ein anderer Block in der Nähe, hat
  der Magnet Vorrang; mit <kbd>Strg</kbd> frei. Abschaltbar unter Einstellungen → *Allgemein* → *Anordnen*.
- **Titelleiste optional**: Einstellungen → *Design* → *Titelleiste anzeigen* (für alle Blöcke) oder je
  Block per Rechtsklick → *Ansicht* → *Titelleiste*. Blöcke mit mehreren Tabs zeigen sie immer, weil dort
  die Reiter sitzen. Ohne Titelleiste verschiebst du einen Block am Griff am oberen Rand (der kleine Balken,
  der beim Darüberfahren erscheint – ganz oben am Rand änderst du weiter die Größe).
- **Kein Windows-Kacheln**: Blöcke lassen sich nicht von Windows 11 andocken oder kacheln – kein
  Snap-Layout am oberen Rand, keine halbe Bildschirmbreite am Rand, kein <kbd>Win</kbd> + Pfeiltaste.
- **Layout-Snapshots**: Blockx sichert einmal am Tag das komplette Layout – Positionen, Tabs,
  Dateizuordnung, Ordner-Tabs, Ansicht und Sortierung. Unter Einstellungen → *Layouts* stehen die
  Snapshots mit einer kleinen Vorschau; ein Klick stellt das Layout wieder her. *Jetzt Snapshot erstellen*
  sichert sofort. Vor jedem Wiederherstellen entsteht automatisch ein Snapshot „Vor dem Wiederherstellen“,
  so lässt sich alles rückgängig machen. Aufbewahrt werden 30 tägliche und 20 weitere Snapshots.
- **Farbe vom Hintergrundbild**: Einstellungen → *Design* → *Farbe an das Hintergrundbild anpassen* – jeder
  Block nimmt die Farbe des Bildausschnitts hinter sich an und passt sie beim Verschieben an.
- **Endungen ausblenden**: Einstellungen → *Allgemein* → *Dateiendungen in Blöcken ausblenden* – dann zeigen die Blöcke bei allen Dateien nur den Namen, z. B. „bericht“ statt „bericht.pdf“. Ordner bleiben unverändert, Verknüpfungen (`.lnk`, `.url`) stehen immer ohne Endung da.
- **Suchen im Block**: <kbd>Strg</kbd> + <kbd>F</kbd> oder Rechtsklick → *Suchen…* öffnet oben im Block ein
  Suchfeld. Schon beim Tippen bleiben nur passende Dateien stehen (Groß-/Kleinschreibung und Umlaute egal,
  mehrere Wörter in beliebiger Reihenfolge). <kbd>Enter</kbd> öffnet den Treffer, <kbd>Esc</kbd> zeigt wieder alles.
- **Privatmodus**: Einstellungen → *Allgemein* → *Privatmodus für alle Blöcke* oder Tray → *Privatmodus*. Statt der Dateien
  zeigen die Blöcke neutrale Platzhalter (keine Namen, Symbole oder Tooltips). Erst wenn die Maus über
  einem Block ist, erscheinen seine Dateien – verlässt sie ihn, sind sie sofort wieder verdeckt. Jeder Block
  lässt sich abweichend einstellen: Rechtsklick → *Ansicht* → *Privatmodus* → *An* / *Aus*.

  ![Privatmodus: links nur neutrale Platzhalter, rechts zeigt der Block unter der Maus seinen Inhalt](docs/images/privatmodus.png)
- **Positionen bleiben erhalten**: Blockx merkt sich Position und Größe jedes Blocks genau (in echten
  Bildschirm-Pixeln, auch bei Monitoren mit unterschiedlicher Skalierung). Ist ein Monitor nicht
  verfügbar (abgesteckt, ausgeschaltet, beim Anmelden noch nicht bereit), rücken seine Blöcke
  **vorübergehend** an die entsprechende Stelle des nächstgelegenen Bildschirms. Kommt der Monitor
  zurück, wandern sie von selbst wieder an ihren Platz. Verschiebst du einen umgezogenen Block selbst,
  bleibt er dort, wo du ihn hingelegt hast.
- **Darstellungsstil je Tab**: *Symbole*, *Liste* oder *Details* (mit Spalten Name,
  Änderungsdatum, Typ, Größe, auf Wunsch auch Erstellungsdatum und Erweiterung; Klick auf einen
  Spaltenkopf sortiert, die Kopfzeile lässt sich ausblenden). Welche Spalten zu sehen sind und wie breit
  sie sind, merkt sich jeder Block (jeder Tab) für sich. Die **Symbolgröße** lässt sich je Block einstellen – auch mit <kbd>Strg</kbd> + Mausrad.

  ![Derselbe Block in den Ansichten Symbole, Liste und Details](docs/images/ansichten.png)
- **Einstellungsfenster** im Stil der Windows-11-Einstellungen (Tray → *Einstellungen…* oder Rechtsklick in
  einen Block) mit Schiebereglern für das Design aller Blöcke – jede Änderung ist sofort auf dem Desktop zu
  sehen und wird automatisch gespeichert, ganz ohne *OK*: Deckkraft, **Glaseffekt** (Hintergrundbild
  unscharf wie Milchglas), Farbe, Titelleiste, Ecken, Rahmen, Symbol‑ und Schriftgröße. Bei hellen Farben
  wird die Schrift automatisch dunkel. Ein/Aus-Einstellungen sind Schalter wie in Windows.
- **Hell oder dunkel wie Windows**: Einstellungen, Kontextmenüs (mit Symbolen), Tooltips und Meldungen
  folgen dem Farbmodus und der **Akzentfarbe** von Windows – auch wenn du sie umstellst, während Blockx
  läuft. Markierungen, der aktive Tab und der Rahmen beim Hineinziehen nutzen ebenfalls die Akzentfarbe.
- **Doppelklick auf eine freie Stelle des Desktops** blendet alle Blöcke *und* die
  Desktop‑Symbole aus – nur das Hintergrundbild bleibt. Ein weiterer Doppelklick holt alles zurück.
  (Ein Doppelklick auf ein Desktop‑Symbol öffnet es ganz normal.)
- Blöcke bleiben bei **Win + D** („Desktop anzeigen“) und bei der **Fenster-Vorschau der Taskleiste**
  (Aero Peek) sichtbar und liegen immer unter allen anderen Fenstern.
- **Tray‑Symbol** mit Menü im Windows-Stil; Linksklick blendet ebenfalls aus/ein.
- **Autostart** mit Windows (in den Einstellungen unter *Allgemein*). Blockx startet über eine geplante Aufgabe
  direkt nach der Anmeldung, ohne die Verzögerung, mit der Windows normale Autostart-Programme startet. Während
  des Starts hat Blockx Vorrang (Priorität „Höher als normal“, keine Energiespar-Drosselung), danach läuft es
  wieder mit normaler Priorität.
- **Updater**: Blockx sucht höchstens einmal am Tag nach einer neuen Version und meldet sich mit einer
  Benachrichtigung. In den Einstellungen unter *Updates* (oder Tray → *Nach Updates suchen…*) siehst du
  die Neuerungen und installierst das Update mit einem Klick – Blockx startet danach von selbst neu.
- Position, Größe, Tabs, Sortierung, Ansicht und Aussehen werden gespeichert
  (`%APPDATA%\Blockx\settings.json`).

## Bedienung

| Aktion | So geht's |
|---|---|
| Block verschieben | Titelleiste ziehen – ohne Titelleiste: Griff am oberen Rand ziehen. Rastet magnetisch ein, <kbd>Strg</kbd> gedrückt = frei |
| Position sperren | Ein Block: Block‑Menü → *Dieser Block* → *Position sperren*; alle: Einstellungen → *Allgemein* → *Anordnen* → *Position aller Blöcke sperren* |
| Dateien markieren | Wie im Explorer: auf freier Fläche im Block ein Auswahlrechteck aufziehen (scrollt am Rand mit), <kbd>Strg</kbd>+Klick bzw. <kbd>Umschalt</kbd>+Klick, <kbd>Strg</kbd>+<kbd>A</kbd>. Rechteck mit <kbd>Strg</kbd> = Auswahl umkehren, mit <kbd>Umschalt</kbd> = hinzufügen, <kbd>Esc</kbd> = abbrechen. Ein Klick auf den Desktop, in einen anderen Block oder ein anderes Fenster hebt die Markierung auf |
| Block‑Größe ändern | Am Rand ziehen – rastet an ganzen Symbolspalten und -zeilen ein, <kbd>Strg</kbd> gedrückt = frei |
| Block / Tab umbenennen | Doppelklick auf die Titelleiste bzw. auf den Reiter |
| Neuer Tab | Block‑Menü → *Dieser Block* → *Tabs* → *Neuer Tab…* oder *Neuer Ordner-Tab…* |
| Tab wechseln | Klick auf den Reiter in der Titelleiste |
| Neue Datei oder Ordner | Rechtsklick auf die freie Fläche im Block → *Neu* (Dateitypen wie im Explorer) |
| Dateien in einen Ordner verschieben | Auf die Mitte des Ordners im Block ziehen, bis er aufleuchtet (<kbd>Strg</kbd> = kopieren) |
| Dateien in einen anderen Tab legen | Über den Reiter ziehen (der Tab öffnet sich), dann im Block loslassen |
| Tab‑Menü | Rechtsklick auf einen Reiter: umbenennen, verschieben, als eigenen Block lösen, entfernen |
| Blöcke zusammenlegen | Block‑Menü → *Dieser Block* → *Tabs* → *Als Tab in anderen Block einfügen* |
| Datei öffnen | Doppelklick oder <kbd>Enter</kbd> |
| Ausschneiden, Kopieren | <kbd>Strg</kbd> + <kbd>X</kbd> / <kbd>C</kbd> oder Rechtsklick auf die Datei. Ausgeschnittenes ist blass, <kbd>Esc</kbd> nimmt es zurück |
| Einfügen | <kbd>Strg</kbd> + <kbd>V</kbd> oder Rechtsklick auf die freie Fläche im Block → *Einfügen* (auch Dateien aus dem Explorer) |
| Mit anderem Programm öffnen | Rechtsklick auf die Datei → *Öffnen mit…* (nicht bei Programmen und Verknüpfungen) |
| Datei teilen | Rechtsklick auf die Datei → *Teilen…* öffnet das Teilen-Fenster von Windows (z. B. *Link zu Windows*), nicht bei Ordnern und Verknüpfungen |
| Datei umbenennen | <kbd>F2</kbd> oder Rechtsklick → *Umbenennen* |
| Datei löschen | <kbd>Entf</kbd> (in den Papierkorb) |
| Alles auswählen | <kbd>Strg</kbd> + <kbd>A</kbd> |
| Im Block suchen | <kbd>Strg</kbd> + <kbd>F</kbd> oder Block‑Menü → *Suchen…*; <kbd>Esc</kbd> schließt die Suche |
| Aktualisieren | <kbd>F5</kbd> |
| Block‑Menü | Rechtsklick auf Titelleiste oder freie Fläche im Block |
| Block entfernen | Block‑Menü → *Dieser Block* → *Block entfernen…* – die Symbole liegen danach sichtbar an der Stelle des Blocks |
| Ordner-Block anlegen | Tray → *Neuer Ordner-Block…*, Block‑Menü → *Neuer Block* → *Ordner-Block…*, oder Rechtsklick auf einen Ordner → *Als Ordner-Block anzeigen* |
| Ordner-Block entfernen | Block‑Menü → *Dieser Block* → *Ordner-Block entfernen…* – der Ordner und seine Dateien bleiben unverändert |
| Widget-Block anlegen | Tray → *Neuer Widget-Block…* oder Block‑Menü → *Neuer Block* → *Widget-Block…*, dann *Notizen* oder *Energie* |
| Widget aus-/einblenden | Tray → *Energie-Widget*, oder Rechtsklick auf das Widget → *Widget ausblenden* |
| In Unterordner wechseln | Doppelklick auf den Ordner im Ordner-Block; zurück mit dem Pfeil, <kbd>Rücktaste</kbd> oder <kbd>Alt</kbd> + <kbd>←</kbd> |
| Ordner im Explorer öffnen | Ordner-Knopf rechts in der Titelleiste eines Ordner-Blocks |
| Darstellungsstil ändern | Block‑Menü → *Ansicht* → *Symbole* / *Liste* / *Details* |
| Kopfzeile ein-/ausblenden | Block‑Menü → *Ansicht* → *Kopfzeile anzeigen* (Detailansicht) |
| Spalten auswählen | Rechtsklick auf einen Spaltenkopf oder Block‑Menü → *Ansicht* → *Spalten* (Detailansicht) |
| Spalten anordnen | Spaltenkopf nach links oder rechts ziehen (je Tab gespeichert); zurück über *Spalten* → *Reihenfolge zurücksetzen* |
| Symbolgröße ändern | <kbd>Strg</kbd> + Mausrad im Block oder Block‑Menü → *Ansicht* → *Symbolgröße* |
| Reihenfolge ändern | Block‑Menü → *Sortieren nach*, in der Detailansicht Klick auf den Spaltenkopf |
| Layout wiederherstellen | Einstellungen → *Layouts* → Snapshot anklicken (Rechtsklick → *Löschen*) |
| Privatmodus umschalten | Tray → *Privatmodus* (alle Blöcke) oder Block‑Menü → *Ansicht* → *Privatmodus* (nur dieser Block) |

## So funktioniert es

Damit eine Datei nicht doppelt zu sehen ist (im Block *und* als normales Desktop‑Symbol),
legt Blockx das echte Desktop‑Symbol **verdeckt hinter den Block**. Dazu schaltet Blockx beim
Desktop *Symbole automatisch anordnen* und *Am Raster ausrichten* aus.
Jedes Symbol bekommt dabei einen eigenen Platz in einem Raster hinter dem Block – neuere
Windows-Versionen schieben übereinanderliegende Desktop-Symbole sonst auf freie Plätze daneben.
Wird ein Block verschoben, wandern die verdeckten Symbole mit.

Gut zu wissen:

- Schaltest du *Symbole automatisch anordnen* von Hand wieder ein, schiebt Blockx die Symbole
  nach ein paar Sekunden wieder hinter die Blöcke.
- Beim Beenden über das Tray‑Menü fragt Blockx, ob die Symbole wieder ordentlich auf dem Desktop
  angeordnet werden sollen (einstellbar: *Nachfragen / Immer / Nie*). Sonst liegen sie an
  den Stellen der Blöcke, solange Blockx nicht läuft.
- Der Glaseffekt entsteht, indem Blockx das Hintergrundbild selbst unscharf hinter den Block zeichnet.
  Dadurch bleiben auch die verdeckten Desktop‑Symbole hinter einem Block unsichtbar. Wechselt das
  Hintergrundbild (auch per Diashow), passt sich der Effekt automatisch an.
- Tray → *Desktop‑Symbole ordentlich anordnen* räumt die freien Desktop‑Symbole auf.
- **Nicht zusammen mit anderen Desktop-Organizern nutzen**, die sich in den Explorer einhängen und die
  Desktop-Symbole selbst anzeigen – Blockx kann deren Symbole dann nicht verdecken. Blockx erkennt solche
  Programme und weist beim Start darauf hin. Abhilfe: das andere Programm deinstallieren
  (Einstellungen → Apps → Installierte Apps) und Windows neu starten.
- Wer Blockx 1.0 genutzt hat: Dateien aus den alten Block‑Ordnern (`%USERPROFILE%\Blockx\…`)
  werden beim ersten Start automatisch zurück auf den Desktop verschoben und bleiben ihrem Block
  zugeordnet.

## Herunterladen und installieren

**Installationsdatei (empfohlen):**
[`Blockx-Setup.exe`](https://github.com/irondrax/Blockx/releases/latest/download/Blockx-Setup.exe)
aus dem neuesten Release.
- Installiert für den eigenen Benutzer nach `%LOCALAPPDATA%\Programs\Blockx`, ohne Administratorrechte.
- Legt einen Startmenü-Eintrag an, auf Wunsch auch Autostart und eine Desktop-Verknüpfung.
- Deinstallieren: Einstellungen → Apps → Installierte Apps → Blockx. Die Dateien auf dem Desktop bleiben
  erhalten. Blöcke und Einstellungen (`%APPDATA%\Blockx`) werden nur auf Nachfrage gelöscht.
- Das Setup ist nicht signiert. Warnt Windows SmartScreen, *Weitere Informationen* → *Trotzdem ausführen*
  wählen.

**Ohne Installation:** die einzelne
[`Blockx.exe`](https://github.com/irondrax/Blockx/releases/latest/download/Blockx.exe) an einen
beliebigen Ort legen und starten. Keine .NET‑Installation nötig.

Beide Varianten aktualisieren sich über den eingebauten Updater.

**Zum Testen:** Bei jedem Push baut GitHub Actions beide Dateien. Sie liegen unter Repository → **Actions** →
neuester Lauf von *Build* → Artefakte **Blockx-win-x64** und **Blockx-Setup**.

## Neue Version veröffentlichen

Der Updater lädt die `Blockx.exe` aus dem neuesten **GitHub-Release** dieses Repositorys.
Vorbereitet wird ein Release im Code:

- `<Version>` in `src/Blockx/Blockx.csproj` erhöhen (z. B. `1.4.0`)
- `RELEASE_NOTES.md` mit den Neuerungen füllen – der Text erscheint im Release und im Updater
  unter „Neuerungen“

Veröffentlicht wird mit einem Klick: Repository → **Actions** → **Release** → **Run workflow**.
GitHub Actions baut dann die `Blockx.exe` und die Installationsdatei `Blockx-Setup.exe` (mit
[Inno Setup](https://jrsoftware.org/isinfo.php), Skript `installer/Blockx.iss`), legt den Tag `v<Version>` und das Release an. Nach etwa
3–4 Minuten bietet der Updater die neue Version an. Ist die Version schon veröffentlicht, bricht der
Workflow mit einem Hinweis ab.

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
dotnet publish src/Blockx/Blockx.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false -o publish
```

## Projektaufbau

```
src/Blockx/
  App.xaml(.cs)            Start, Blöcke verwalten, Aus-/Einblenden, Explorer-Neustart abfangen
  Views/BlockWindow        Das Block-Fenster (Anzeige, Ordner-Blöcke, Ansichten, Drag & Drop, Menüs)
  Views/BlockItem.cs       Eine Datei im Block + Sortierung
  Views/DesktopCover.cs    Deckt beim Verschieben die alte Stelle mit dem Hintergrundbild ab
  Views/NoteWidget         Notiz-Widget eines Widget-Blocks (Text aus Services/NoteStore)
  Views/PowerWidget        Energie-Widget eines Widget-Blocks (Laufzeit, Energieplan, Ruhezustand …)
  Views/InputDialog        Namenseingabe
  Views/MessageDialog      Meldungen und Rückfragen im Windows-11-Stil (Views/Dialogs.cs)
  Services/NewFiles.cs     Menü „Neu“: Dateitypen aus Windows lesen, Dateien und Ordner anlegen
  Services/FileClipboard.cs  Regeln für Ausschneiden, Kopieren, „Öffnen mit…“
  Services/ClipboardFiles.cs Dateien in der Zwischenablage, ausgeschnittene Symbole
  Services/WindowsShare.cs Teilen-Fenster von Windows öffnen
  Views/MenuIcons.cs       Symbole in den Kontextmenüs
  Views/SettingsWindow     Einstellungsfenster (Design, Allgemein, Layouts, Updates, Info)
  Models/BlockAppearance   Gemeinsames Design aller Blöcke
  Models/TypeRule          Regel: neue Dateien eines Typs in einen Block
  Services/FileTypes       Dateityp-Gruppen (Bilder, Dokumente …) und Regel-Auswahl
  Services/CustomOrder     Eigene Reihenfolge: Umsortieren und Einfügen per Ziehen
  Services/DesktopFiles    Desktop-Ordner kennen und überwachen (Umbenennen, Löschen …)
  Services/DesktopFolderView  Echte Desktop-Symbole verschieben (IFolderView2), Koordinaten nachmessen
  Services/DesktopListView    Sichtbare Symbolliste des Explorers direkt prüfen und setzen
  Services/DesktopRivals      Erkennt andere Desktop-Organizer, die die Desktop-Symbole selbst steuern
  Services/DesktopHook     Erkennt Doppelklicks auf den freien Desktop
  Services/DesktopIcons    Desktop-Symbole aus-/einblenden
  Services/ShellIcons      Symbole/Vorschaubilder wie im Explorer
  Services/WallpaperImage  Hintergrundbild für den Glaseffekt und die Abdeckung beim Verschieben
  Services/FileOps         Verschieben/Kopieren/Papierkorb mit Windows-Dialogen
  Services/FolderProbe     Prüft Ordner auf Netzlaufwerken im Hintergrund (kein Hängen bei getrenntem NAS)
  Services/TrayIcon        Symbol und Menü im Infobereich (Windows-API, ohne WinForms)
  Services/PowerPlans      Energiepläne lesen, wechseln, überwachen (Zuordnung: PowerPlanMap)
  Services/PowerActions    Ruhezustand, Neustart, Herunterfahren
  Services/Autostart       Start mit Windows (geplante Aufgabe bei der Anmeldung, sonst Run-Eintrag)
  Services/Updater         Updates über GitHub-Releases suchen, laden, prüfen, installieren
  Services/SettingsStore   Einstellungen als JSON
  Services/SystemTheme     Hell/dunkel und Akzentfarbe wie Windows, live umschalten
  Themes/                  Farben (Light/Dark.xaml) und Stile aller Bedienelemente (Controls.xaml)
  Services/LayoutSnapshots Tägliche und manuelle Layout-Snapshots
  Services/Monitors        Bildschirme, Skalierung, Ausweichen bei fehlendem Monitor
  Native/NativeMethods.cs  Windows-API-Aufrufe
installer/
  Blockx.iss               Installationsdatei (Inno Setup): Startmenü, Autostart, Deinstallation
  build-installer.ps1      Baut Blockx-Setup.exe in den GitHub-Workflows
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
   Fenster schließen → die Änderung bleibt, auch nach einem Neustart von Blockx.
   Block verschieben und Größe ändern, Blockx neu starten → alles bleibt erhalten.
7. <kbd>Win</kbd> + <kbd>D</kbd> → Blöcke bleiben sichtbar.
8. Doppelklick auf freien Desktop → Blöcke und Symbole verschwinden; erneuter Doppelklick → alles wieder da.
9. Doppelklick auf ein Desktop‑Symbol → es öffnet sich, Blöcke bleiben.
10. Tray → *Mit Windows starten* aktivieren, neu anmelden → Blockx startet automatisch.

11. Einstellungen → *Updates* → *Nach Updates suchen*: zeigt „auf dem neuesten Stand“ oder die neue
    Version. *Jetzt aktualisieren und neu starten* → Fortschrittsbalken, danach startet Blockx neu und
    meldet „Blockx wurde aktualisiert“.
12. Tray → *Neuer Ordner-Block…* → z. B. *Downloads* wählen → der Block zeigt den Ordnerinhalt.
    Im Explorer eine Datei in *Downloads* anlegen/umbenennen/löschen → der Block zeigt es sofort.
    Datei vom Desktop in den Ordner-Block ziehen → sie liegt danach in *Downloads*.
    Doppelklick auf einen Unterordner → Inhalt erscheint im Block, Pfeil oben links führt zurück.
    Ordner-Knopf oben rechts → Explorer öffnet den Ordner.
13. Block‑Menü → *Ansicht* → *Details* → Spalten erscheinen; Klick auf „Größe“ sortiert nach Größe,
    erneuter Klick dreht die Reihenfolge um; *Kopfzeile anzeigen* abhaken → Spaltenköpfe verschwinden.
    <kbd>Strg</kbd> + Mausrad → Symbole werden größer/kleiner. Blockx neu starten → alles bleibt erhalten.
14. Block‑Menü → *Dieser Block* → *Tabs* → *Neuer Tab…* → Reiter erscheinen in der Titelleiste. Datei aus dem ersten Tab
    über den zweiten Reiter ziehen und im Block loslassen → sie liegt jetzt im zweiten Tab, das
    Desktop‑Symbol bleibt verdeckt. Rechtsklick auf einen Reiter → *Tab als eigenen Block lösen* →
    neuer Block daneben; im Block‑Menü → *Dieser Block* → *Tabs* → *Als Tab in anderen Block einfügen* → wieder ein Block.
15. Mehrere Monitore: Blöcke auf den zweiten Monitor legen, Blockx neu starten → gleiche Stelle.
    Zweiten Monitor abstecken → seine Blöcke erscheinen auf dem verbleibenden Monitor. Wieder
    anstecken → nach ein paar Sekunden sind sie zurück an ihrem Platz. Blockx dabei auch einmal neu
    starten, während der Monitor fehlt → nach dem Anstecken stimmt die Position trotzdem.
16. Block an einen anderen heranziehen → er rastet mit Abstand daneben ein, auch oben/unten und bündig;
    am Bildschirmrand ebenso. Mit <kbd>Strg</kbd> lässt er sich frei bewegen. Größe am Rand ändern →
    der Rand rastet am Nachbarn ein. Einstellungen → *Allgemein* → *Abstand* ändern → wirkt beim nächsten Verschieben.
17. Einstellungen → *Design* → *Titelleiste anzeigen* aus → alle Blöcke ohne Titelleiste, außer Blöcken mit
    mehreren Tabs. Am Griff oben ziehen verschiebt den Block. Rechtsklick → *Ansicht* → *Titelleiste* →
    *Anzeigen* → nur dieser Block zeigt sie wieder.
18. Block an den oberen Bildschirmrand ziehen → kein Snap-Layout-Menü; an den linken/rechten Rand ziehen →
    der Block wird nicht auf halbe Bildschirmbreite gezogen. Block anklicken, <kbd>Win</kbd> + Pfeiltaste →
    nichts wird gekachelt. <kbd>Esc</kbd> während des Ziehens → Block springt zurück.
19. Einstellungen → *Layouts* → *Jetzt Snapshot erstellen*. Blöcke verschieben, einen Tab entfernen, eine
    Datei auf den Desktop ziehen → Snapshot anklicken und bestätigen → alles wie vorher. Der Snapshot
    „Vor dem Wiederherstellen“ macht es wieder rückgängig. Am nächsten Tag steht ein täglicher Snapshot da.
20. Einstellungen → *Design* → *Farbe an das Hintergrundbild anpassen* → jeder Block hat eine andere,
    passende Farbe. Block über einen hellen/dunklen Bildbereich ziehen → Farbe folgt. Neues
    Hintergrundbild wählen → Farben passen sich an.
21. Tray → *Privatmodus* → Blöcke zeigen nur Platzhalter, Tooltips verraten nichts. Maus über einen Block →
    seine Dateien erscheinen; Maus weg → sofort wieder Platzhalter. Datei auf einen Block ziehen →
    Inhalt wird sichtbar. Rechtsklick auf einen Block → *Ansicht* → *Privatmodus* → *Aus* → nur dieser Block zeigt seine
    Dateien immer. Tray → *Privatmodus* aus, einen Block auf *An* → nur dieser Block ist verdeckt.
22. Titelleiste ausschalten und einen Block ganz mit Dateien füllen. Maus über den Block → oben erscheint ein
    kleiner Balken. Knapp darunter ziehen → der Block lässt sich verschieben und rastet magnetisch ein.
    Ganz oben am Rand ziehen → die Größe ändert sich. Doppelklick auf den Griff → Block umbenennen.
23. Ein Programm öffnen, in der Taskleiste über sein Symbol und dann über die Vorschau fahren → die Blöcke
    bleiben sichtbar, das Programmfenster liegt darüber. Ganz rechts unten in die Ecke der Taskleiste fahren
    („Desktop kurz anzeigen“) → die Blöcke bleiben sichtbar.
24. Block mit vielen Dateien am rechten Rand ziehen → die Breite springt spaltenweise, keine halben Symbole.
    Am unteren Rand ziehen → der Block endet immer unter einer ganzen Symbolzeile (auch mit leeren Zeilen
    darunter). Neben einem anderen Block → er rastet am Nachbarn ein. Mit <kbd>Strg</kbd> frei. In der
    Listen‑ oder Detailansicht rastet nur die Höhe zeilenweise.
25. Einen Block neben normale Desktopsymbole legen → die Beschriftungen haben dieselbe Schrift, Größe, Schärfe
    und denselben Schatten.
26. Einstellungen öffnen, einen Regler verschieben, sofort mit dem X (oder <kbd>Esc</kbd>) schließen → keine
    Rückfrage, die Änderung ist gespeichert und bleibt nach einem Neustart von Blockx.
27. Task-Manager → *Details* → Blockx: Arbeitsspeicher nach einigen Minuten Leerlauf ist kleiner als bei 1.6.2.
28. Einstellungen → *Doppelklick auf freien Desktop* aus → Doppelklick auf den Desktop tut nichts; wieder an →
    Doppelklick blendet die Blöcke aus und ein.
29. 200 Dateien auf einmal auf den Desktop kopieren und wieder löschen → die Blöcke stimmen danach.
30. Ordner-Block auf *Downloads*, eine große Datei herunterladen → die Liste flackert nicht.
31. Rechtsklick auf einen Block → *Dieser Block* → *Neue Desktop-Dateien hierher einsortieren*. Eine Datei auf den Desktop
    herunterladen → sie erscheint sofort im Block. Rechtsklick auf den Desktop → Neu → Textdokument und
    umbenennen → bleibt im Block. Rechtsklick auf den Desktop → Neu → Ordner → erscheint im Block. Datei in einen *anderen* Block ziehen → bleibt dort. Einstellungen →
    *Nicht einsortieren* → neue Dateien bleiben frei auf dem Desktop.
32. Auf freier Fläche im Block ziehen → blaues Auswahlrechteck, berührte Dateien und Ordner werden markiert;
    der Block bewegt sich nicht. Bis unter den Block ziehen → die Liste scrollt mit. Mit <kbd>Strg</kbd> ziehen
    → Auswahl umkehren. Markierte Dateien zusammen herausziehen oder mit <kbd>Entf</kbd> löschen.
33. Papierkorb vom Desktop in einen Block ziehen → erscheint im Block, das Desktop-Symbol liegt verdeckt dahinter.
    Doppelklick öffnet ihn. Eine Datei auf den Papierkorb im Block ziehen → wird gelöscht, Symbol wird „voll“.
    Rechtsklick → *Papierkorb leeren* → Symbol wird „leer“. Papierkorb auf den freien Desktop ziehen → liegt wieder dort.
34. Zehn Dateien vom Desktop in einen Block ziehen → keines ihrer Desktop-Symbole bleibt neben oder unter dem
    Block sichtbar, auch nicht nach dem Verschieben des Blocks.
35. Mit zwei Monitoren (einer links vom Hauptbildschirm): Blockx starten → nach wenigen Sekunden liegen die
    Desktop-Symbole der Blöcke verdeckt hinter ihren Blöcken, auf beiden Monitoren. Eine Datei aus einem Block
    auf den Desktop ziehen → liegt dort, wo losgelassen. Einen Block auf den anderen Monitor schieben → seine
    Symbole wandern mit. Monitor ab- und wieder anstecken → die Symbole landen wieder hinter den Blöcken.
    Auch Symbole, die schon lange auf dem Desktop liegen (z. B. Spiele-Verknüpfungen), verschwinden. Bleibt eines
    sichtbar, steht in `error.log` eine Zeile mit Ziel, Ansicht, Symbolliste und gleichnamigen Symbolen.
36. Eine Datei löschen, dann aus dem Papierkorb-Fenster in einen Block ziehen → sie liegt unter ihrem
    ursprünglichen Namen (nicht `$R…`) im Block, im Papierkorb ist sie verschwunden.
37. Mit einem anderen Desktop-Organizer, der sich in den Explorer einhängt, Blockx starten → Hinweis im
    Infobereich, `error.log` nennt den Fundort. Nach dessen Deinstallation und Neustart kein Hinweis mehr.
38. Einen Block mit vielen Dateien langsam und schnell über den Desktop ziehen und an der Ecke vergrößern →
    an der alten Stelle blitzt kein Desktop-Symbol auf, auch nicht für einen Bruchteil einer Sekunde; nach dem
    Loslassen bleibt alles verdeckt. Steht in `error.log` „nicht außerhalb des Bildschirms ablegen“, folgen die
    Symbole stattdessen dem Block. Die alte Stelle zeigt dabei nahtlos den Hintergrund (auch bei *Füllen*,
    *Anpassen*, Diashow und einem zweiten Bildschirm links). Mehrere Blöcke schnell nacheinander ziehen und
    vergrößern → Blockx reagiert weiter und friert nicht ein. Im Task-Manager „Windows-Explorer“ neu starten,
    danach erneut ziehen → weiterhin kein Aufblitzen.
39. Rechtsklick auf Block A → *Dieser Block* → *Dateitypen hierher einsortieren* → *Bilder*, Block B → *Dokumente*. Ein Bild und
    eine PDF auf den Desktop speichern → das Bild landet in A, die PDF in B, eine `.mp3` im Block für neue
    Dateien (oder frei auf dem Desktop, wenn keiner gewählt ist). Ein Bild per Browser herunterladen → es landet
    erst nach Abschluss des Downloads in A. Einstellungen → *Regeln nach Dateityp* → *Eigene Endungen* `.pdf`
    auf Block C → neue PDFs landen in C. Vorhandene Block-Inhalte bewegen sich dabei nicht.
40. In einem Block ein Symbol zwischen zwei andere ziehen → eine Marke zeigt die Stelle, das Symbol landet dort,
    die anderen rücken ohne Lücke nach, *Sortieren nach* zeigt *Eigene Reihenfolge*. Drei markierte Symbole
    zusammen verschieben, auch in der Ansicht *Liste*. Blockx neu starten → Reihenfolge bleibt. Neue Datei → kommt
    ans Ende. Datei aus einem anderen Block an eine bestimmte Stelle ziehen → landet dort. In einem Ordner-Block
    dasselbe; eine Datei umbenennen → sie behält ihren Platz. *Sortieren nach → Name* sortiert wieder,
    *Eigene Reihenfolge* stellt die eigene Ordnung wieder her.
41. `Blockx-Setup.exe` ausführen → keine Administrator-Abfrage, Assistent auf Deutsch. Installiert nach
    `%LOCALAPPDATA%\Programs\Blockx`, Startmenü-Eintrag *Blockx*, Blockx startet am Ende. In den Einstellungen
    ist *Mit Windows starten* abgehakt. Setup bei laufendem Blockx erneut starten → Hinweis, Blockx zu beenden.
    Einstellungen → Apps → Blockx → Deinstallieren → Frage nach Blöcken/Einstellungen; danach keine
    Aufgabe *Blockx* in der Aufgabenplanung und kein Autostart-Eintrag mehr, Desktop-Dateien unverändert.
42. Regeln *Bilder* → Block A, *Dokumente* → Block B. Lose Bilder und PDFs auf dem Desktop, eine PDF in Block C,
    eine `.mp3` lose. Tray → *Desktop jetzt nach Regeln einsortieren…* → Rückfrage nennt die Anzahl je Block und
    „1 aus anderen Blöcken“. *Ja* → Bilder in A, PDFs in B (auch die aus C), `.mp3` bleibt lose. Nochmal
    auslösen → „Alles ist schon … einsortiert“. Einstellungen → Layouts → Snapshot „Vor dem Einsortieren nach
    Regeln“ wiederherstellen → alter Zustand.
43. Block mit nur *Dieser PC* und *Papierkorb*: unten und rechts kleiner ziehen → rastet auf eine Zeile mit zwei
    Symbolen ein, weiter auf eine Spalte; ebenso mit eingeblendeter Titelleiste. Mit Strg frei bis auf die
    Mindestgröße. Größere Blöcke rasten wie bisher ein.
44. Ordner-Block auf einen Ordner eines Netzlaufwerks (NAS oder `\\server\freigabe`), dann das Netzwerk trennen
    bzw. das NAS ausschalten → Blockx bleibt bedienbar (Blöcke verschieben, Menüs öffnen), der Block zeigt
    „Ordner nicht gefunden“. Nach dem Verbinden erscheint der Inhalt nach wenigen Sekunden wieder.
45. Auf dem Desktop liegt `Test.txt`. Eine andere `Test.txt` aus einem anderen Ordner in einen Block ziehen und im
    Windows-Dialog „nicht ersetzen“ wählen → die vorhandene Desktop-Datei bleibt, wo sie war, und landet nicht im
    Block. Mit „Ersetzen“ kommt die neue Datei in den Block.
46. Autostart eingeschaltet, abmelden und wieder anmelden → Blockx erscheint kurz nach dem Desktop, nicht erst
    nach einer Wartezeit. In der Aufgabenplanung (`taskschd.msc`) gibt es die Aufgabe *Blockx* (Trigger „Bei
    Anmeldung“), im Task-Manager unter *Autostart-Apps* keinen Eintrag *Blockx* mehr. In `error.log` steht eine
    Zeile „Autostart: Blöcke sichtbar … s nach dem Start des Explorers …“ mit den einzelnen Schritten (Laden,
    Einstellungen, erster Block, weitere Blöcke, Inhalte lesen, Zeichnen, danach Infobereich); hinter „Laden:
    Windows/.NET“ in Klammern die Rechenzeit und die gelesene Datenmenge, dazu die Auslastung des Rechners und ob
    die WPF-Dateien neu entpackt wurden oder aus dem Zwischenspeicher kamen. Blockx beenden und
    über das Startmenü starten → Zeile „Start: …“ zum Vergleich ohne Anmeldelast. Im Task-Manager unter
    *Details* hat Blockx.exe nach dem Start die Basispriorität *Normal*. In den Einstellungen *Blockx mit Windows
    starten* ausschalten → Aufgabe verschwindet; wieder einschalten → Aufgabe ist wieder da. Blockx über das
    Startmenü ein zweites Mal starten → Hinweis „Blockx läuft bereits“.
47. In Block A ein Symbol markieren, dann auf eine freie Stelle des Desktops klicken → Markierung in A verschwindet.
    Wieder markieren, dann in Block B ein Symbol anklicken → nur noch das Symbol in B ist markiert. Mit
    Rechtsklick auf ein markiertes Symbol das Menü öffnen → Markierung bleibt, solange das Menü offen ist.
48. Infobereich-Symbol: scharf, auch bei 150 % Skalierung; Tooltip „Blockx“. Linksklick blendet die Blöcke aus und
    wieder ein. Rechtsklick → Menü im Windows-Stil, *Einstellungen…* fett, *Privatmodus* mit Häkchen, wenn aktiv,
    *Alle Blöcke ein-/ausblenden* passend beschriftet; jeder Eintrag tut, was er soll; Klick daneben oder
    <kbd>Esc</kbd> schließt das Menü. Task-Manager → *Windows-Explorer* → *Neu starten* → das Symbol ist danach
    wieder da. Benachrichtigung (z. B. Einstellungen → Updates → nach einem Update „Blockx wurde aktualisiert“)
    erscheint; Klick auf eine Update-Benachrichtigung öffnet die Seite *Updates*. Nach *Beenden* ist das Symbol weg.
49. Block A in der Detailansicht: Spalte *Name* breiter ziehen, *Typ* schmaler; Doppelklick auf den Rand von
    *Größe* passt die Breite an. Blockx beenden und neu starten → alle Breiten sind wie zuvor. Block B (oder ein
    anderer Tab von A) hat weiterhin seine eigenen Breiten. Rechtsklick auf einen Spaltenkopf → *Erstellungsdatum*
    und *Erweiterung* einschalten, *Typ* ausschalten → Spalten erscheinen bzw. verschwinden in fester Reihenfolge,
    *Name* lässt sich nicht abwählen; dasselbe Menü unter Block‑Menü → *Ansicht* → *Spalten*. Klick auf
    „Erstellungsdatum“ bzw. „Erweiterung“ sortiert danach (Pfeil am Spaltenkopf); im Privatmodus zeigen die neuen
    Spalten Platzhalter. *Spaltenbreiten zurücksetzen* stellt die Standardbreiten wieder her. Neustart → Auswahl bleibt.
50. Papierkorb (leer und voll) und *Dieser PC* in einem Block: Ränder glatt wie auf dem Desktop, auch bei 100 %,
    125 % und 150 % Skalierung und in der Listen-/Detailansicht; übrige Symbole sehen aus wie bisher.
51. Kontextmenüs (Rechtsklick auf Block, Symbol, Tab, Spaltenkopf): runde Ecken, Schatten, Symbole vor den
    Hauptbefehlen, Häkchen bei Ansicht/Sortierung, Tastenkürzel rechts (F2, Entf, F5), Untermenüs klappen
    rechts auf; Pfeiltasten, <kbd>Enter</kbd> und <kbd>Esc</kbd> funktionieren. Windows → Einstellungen →
    Personalisierung → Farben: Modus auf *Dunkel* bzw. *Hell* und eine andere Akzentfarbe, während Blockx läuft →
    Menüs, Tooltips, Einstellungsfenster (samt Titelleiste) und Meldungen wechseln sofort mit.
52. Einstellungen: Navigation mit Symbolen, Schalter statt Häkchen, Auswahllisten und Textfelder im
    Windows-11-Stil. Jeden Schalter umlegen, Auswahl für neue Dateien und eine Regel ändern, in *Eigene
    Endungen* tippen (Cursor bleibt im Feld) → Fenster schließen, Blockx neu starten → alles ist gespeichert.
    *Standard wiederherstellen* (Design) → Blöcke sofort im Standard, bleibt gespeichert.
53. Blöcke: Hover und Auswahl auf einem dunklen und einem hellen Block (helle Farbe, Deckkraft hoch) gut
    sichtbar, in der Akzentfarbe; Auswahlrechteck und Rahmen beim Hineinziehen ebenso. Block mit Tabs →
    aktiver Tab mit Akzent-Strich. Leerer Block → Symbol, „Dateien hierher ziehen“ und Tipp zum Block-Menü;
    leerer Ordner-Block → Ordnersymbol ohne Tipp. Doppelklick auf den Titel → Umbenennen-Feld passt zum Block.
54. Meldungen: Block entfernen, Tab entfernen, Layout wiederherstellen, nach Regeln einsortieren, Blockx
    beenden, zweiter Start („läuft bereits“) → Dialog im Blockx-Stil mit Symbol, Überschrift und passenden
    Knöpfen (z. B. *Entfernen*/*Abbrechen*), Standardknopf in der Akzentfarbe; <kbd>Enter</kbd> wählt ihn,
    <kbd>Esc</kbd> bricht ab. *Neuer Block…* → Eingabefenster im gleichen Stil.
55. Block-Menü (Rechtsklick auf freie Fläche): *Neu*, *Einfügen*; *Ansicht* (am Ende *Aktualisieren*), *Sortieren nach*, *Suchen…*
    (fehlt im leeren Block); *Im Explorer öffnen*; *Dieser Block* (Umbenennen, Position sperren, Tabs, Einsortieren, Entfernen),
    *Neuer Block*, *Einstellungen…*. In einem Ordner-Block steht unter *Dieser Block* stattdessen *Anderen Ordner wählen…*.
    *Kopfzeile* und *Spalten* gibt es nur in der Detailansicht. Rechtsklick auf
    eine Datei: *Ausschneiden*, *Kopieren*, *Umbenennen*, *Teilen…*, *Löschen*, darunter *Aus Block entfernen* und *Eigenschaften*.
56. Suchen: in einem Block mit vielen Dateien <kbd>Strg</kbd> + <kbd>F</kbd> → Suchfeld oben, Platzhalter
    „In diesem Block suchen“. Tippen → nur passende Dateien, Zähler „x von y“, erster Treffer markiert;
    „ubung“ findet „Übung.docx“, „pdf bericht“ findet „Jahresbericht.pdf“. <kbd>Enter</kbd> öffnet den Treffer,
    <kbd>↓</kbd> springt in die Liste. Unsinn eintippen → „Keine Treffer für …“. <kbd>Esc</kbd> oder × → alle
    Dateien wieder da. Während der Suche lassen sich Dateien nicht umsortieren. Tab wechseln oder im
    Ordner-Block einen Unterordner öffnen → Suche schließt sich. Im Privatmodus bleiben die Dateien bei offener
    Suche sichtbar.
57. Maus im Block: Datei auf den Desktop und in einen anderen Block ziehen, ein Ziehen mit <kbd>Esc</kbd>
    abbrechen, Block verschieben, Auswahlrechteck aufziehen und die Maus außerhalb des Blocks loslassen, ein
    Programm aus dem Block starten. Danach zeigen alle Symbole weiter Hover, und Ziehen funktioniert. Hinge der
    Block doch einmal, löst eine Mausbewegung oder <kbd>F5</kbd> das; in `error.log` steht dann eine Zeile
    „Maus hing im Block …“.
58. Detailansicht: Spaltenkopf *Größe* greifen und vor *Name* ziehen → Spalte wandert dorthin, der gezogene
    Kopf ist dabei hervorgehoben. Ein einfacher Klick auf einen Spaltenkopf sortiert weiter. Blockx neu starten →
    Reihenfolge bleibt; ein anderer Tab hat seine eigene. *Spalten* → *Erstellungsdatum* einblenden → kommt ans
    Ende, die eigene Reihenfolge bleibt. *Spalten* → *Reihenfolge zurücksetzen* → Standardreihenfolge.
59. Speicher: Nach einer Stunde Nutzung mit mehreren Blöcken in `error.log` die Zeilen „Speicher: …“ vergleichen.
    Blöcke ausblenden (Tray → *Ausblenden*) und einige Sekunden warten: Der Arbeitsspeicher im Task-Manager
    sollte danach sinken. Ausblenden und sofort wieder einblenden → nichts stockt.
60. Einstellungen → *Allgemein* → *Dateiendungen in Blöcken ausblenden* an: In einem Block zeigt „bericht.pdf“ nur
    noch „bericht“, „setup.exe“ nur „setup“, und eine Verknüpfung „Spiel.lnk“ nur „Spiel“. Ordner bleiben
    unverändert, „.gitignore“ bleibt ganz. Ausschalten → Endungen sind wieder da, nur
    „Spiel“ (Verknüpfung) bleibt ohne „.lnk“. Die Suche findet weiterhin
    „bericht.pdf“ über „bericht“.
61. Zwei Blöcke nebeneinander: einer mit kurzen Namen („Blockx“, „Shutdown“), einer mit langen („Clair Obscur
    Expedition 33“). Die Symbolreihen liegen auf einer Linie. Schriftgröße in den Einstellungen ändern → die
    Namen bleiben zweizeilig, die Reihen fluchten weiter. Detailansicht und Liste bleiben unverändert.
62. <kbd>Strg</kbd> + <kbd>F</kbd> im Block, Rechtsklick ins Suchfeld → das Menü (Kopieren, Einfügen) bleibt offen, auch
    wenn die Maus sich bewegt. Privatmodus an, Suche offen lassen und in ein anderes Fenster klicken → die Dateien
    sind verdeckt; zurück ins Suchfeld klicken → wieder zu sehen. Eine neue Datei in einen Block einsortieren
    lassen → ihr Symbol verschwindet hinter dem Block, in `error.log` steht keine Zeile „nicht in der
    Desktop-Ansicht gefunden“.
63. Programme, deren Symbol keine große Fassung hat (im Explorer unter *Extra große Symbole* klein in einem Rahmen):
    Im Block erscheinen sie ohne Rahmen und so groß wie die anderen. Alle übrigen Symbole sehen aus wie vorher.
64. Einstellungen → *Info* → *Blockx auf GitHub* → die Projektseite öffnet sich im Browser.
65. Tray → *Neuer Widget-Block…* → *Energie* → das Energie-Widget erscheint. Design ändern (Farbe, Unschärfe, Ecken) → es ändert
    sich mit. An einer freien Stelle ziehen → es wandert und dockt an; am Rand ziehen → der Inhalt wächst mit. Alle vier
    Energiepläne anklicken → der Strich wandert; den Plan in den Energieoptionen von Windows wechseln → der Strich folgt.
    Rechtsklick → *Energiepläne* → anderen Plan zuordnen → gilt auch nach einem Neustart von Blockx. Eine Datei
    hineinziehen → wird nicht angenommen. Doppelklick auf den Desktop → verschwindet mit allen Blöcken. Tray →
    *Energie-Widget* → verschwindet einzeln und kommt an derselben Stelle zurück. Mit einem **einfachen** Klick auf
    *Herunterfahren* passiert nichts. Offene Arbeit speichern, dann Doppelklick auf *Ruhezustand* → der PC schläft und wacht nicht
    von selbst auf; Doppelklick auf *Neustarten* → Neustart. *Widget-Block entfernen…* und neu anlegen funktioniert.
66. Rechtsklick auf einen Block → *Dieser Block* → *Position sperren* → er lässt sich weder an der Titelleiste noch am Griff verschieben,
    andere Blöcke schon. Doppelklick auf den Titel, Tabs, Dateien ziehen und Größe ändern gehen weiter. Dasselbe beim
    Energie-Widget. Einstellungen → *Allgemein* → *Anordnen*: Der Schalter des Blocks ist an und
    folgt dem Menü sofort. Blockx neu starten → bleibt gesperrt. Schalter aus → wieder verschiebbar.
    *Position aller Blöcke sperren* an → kein Block lässt sich verschieben, die einzelnen Schalter und der Menüeintrag
    sind grau. Wieder aus → nur die einzeln gesperrten Blöcke bleiben fest.
67. Mehrmals auf den freien Desktop doppelklicken → alle Blöcke verschwinden und erscheinen sofort, ohne Animation;
    dahinter blitzen keine gestapelten Symbole auf. Eine Minute ausgeblendet lassen, dann einblenden → ebenso.
68. Datei aus einem Block auf den Desktop ziehen und mit gehaltener Maustaste *Esc* drücken → sie bleibt im Block.
    Ordner-Block auf einem USB-Stick: Symbole von Hand umsortieren, Stick abziehen, zehn Sekunden warten, wieder
    einstecken → die Reihenfolge ist noch da. F5 und Tab-Wechsel → die Symbole flackern nicht.
69. Block mit Symbolen so breit ziehen, dass genau drei nebeneinander passen, dann niedriger ziehen, bis die
    Scrollleiste erscheint → es bleiben drei nebeneinander, die Leiste liegt am rechten Rand und lässt sich ziehen.
    Ansicht *Liste* und *Details* → dort liegt sie weiter neben dem Text.
70. Rechtsklick auf eine Datei im Block → *Kopieren*, in einem Explorer-Ordner einfügen → Kopie liegt dort, das Original
    bleibt im Block. *Ausschneiden* und einfügen → die Datei verschwindet aus dem Block. Dasselbe mit Strg+C und Strg+X und
    mit mehreren markierten Dateien. *Öffnen mit…* bei einem Textdokument → der Windows-Dialog erscheint im Vordergrund,
    Blöcke bleiben bedienbar, Abbrechen zeigt keine Meldung. Bei einer Verknüpfung ist der Eintrag grau. *Löschen* → Papierkorb.
71. Rechtsklick auf ein Bild im Block → *Teilen…* → das Teilen-Fenster von Windows erscheint im Vordergrund; *Link zu Windows*
    wählen → das Bild kommt am Handy an. Dasselbe mit zwei markierten Dateien. Bei Ordnern und
    Verknüpfungen ist der Eintrag grau.
72. In Block A eine Datei *Ausschneiden* → ihr Symbol wird blass. In Block B <kbd>Strg</kbd> + <kbd>V</kbd> → sie wandert nach B
    und ist wieder normal. *Kopieren* und in B einfügen → in B liegt „… - Kopie“, das Original bleibt in A. Dateien im
    Explorer kopieren bzw. ausschneiden und in einen Block und einen Ordner-Block einfügen. Ausschneiden, dann
    <kbd>Esc</kbd> oder irgendwo Text kopieren → das Symbol ist wieder normal. Nur Text kopiert → *Einfügen* ist grau.
73. Tray → *Neuer Widget-Block…* → *Notizen* → Namen eingeben, mehrere Zeilen mit Umlauten schreiben. Blockx sofort beenden und neu
    starten → der Text ist da. Viel Text → es lässt sich scrollen. Doppelklick auf den Titel → umbenennen. Titelleiste
    ausblenden (Rechtsklick auf den Titel) → am Griff oben lässt sich der Block weiter verschieben. Tray → *Notiz „…“* → verschwindet und kommt mit
    Text zurück. Layout sichern, Text ändern, Layout wiederherstellen → der **neue** Text bleibt. Privatmodus an → der Text ist nur zu sehen,
    solange die Maus darüber ist oder geschrieben wird. Zweite Notiz anlegen → eigener Text. Entfernen → Textdatei im Papierkorb.
74. Update von 1.9 oder älter: Alle Blöcke sind mit Dateien, Tabs, Position und Ansicht da, ein früher gesichertes Layout
    lässt sich wiederherstellen. Unter `%APPDATA%\Blockx` liegt `settings-1.9.json`.
75. Energie-Widget über einem dunklen, einem hellen und einem bunten Teil des Hintergrundbilds → alle Texte sind gut zu lesen,
    auch die nicht aktiven Energiepläne. Der aktive Plan hat ein helles Feld und einen Strich. Kein Text ist abgeschnitten.
76. Im Block eine Datei auf die Mitte eines Ordners ziehen → der Ordner leuchtet auf, nach dem Loslassen liegt die Datei darin und
    ist aus dem Block verschwunden. An den linken oder rechten Rand des Ordners ziehen → Einfügemarke, es wird nur umsortiert.
    Dasselbe mit mehreren Dateien, aus einem anderen Block, vom Desktop, in einem Ordner-Block und in *Liste* und *Details*. Mit
    <kbd>Strg</kbd> → Kopie, das Original bleibt. Einen Ordner auf sich selbst ziehen → nichts passiert. Gleicher Name im Ordner → Windows fragt nach.
77. Rechtsklick auf die freie Fläche → *Neu* → *Textdokument*, Namen eingeben → die Datei liegt im Block und auf dem Desktop. Ebenso
    *Ordner* und, falls installiert, Word und Excel (öffnen sich ohne Fehler). In einem Ordner-Block entsteht die Datei im Ordner. Abbrechen → es
    entsteht nichts. Einen vorhandenen Namen oder „a:b“ eingeben → Meldung, nichts wird überschrieben.
78. Energie-Widget: *Herunterfahren* ist ganz zu lesen, in jeder Größe des Widgets und auch mit einer breiten Schriftart (Einstellungen → Design).
79. Energie-Widget: vier Pläne in zwei Reihen (*Absent*, *Minimum* / *Ausbalanciert*, *Maximum*), jeder mit Symbol und ganz lesbarem Namen.
    Der Plan „Absent“ ist von selbst zugeordnet; Klick → Feld und Strich wandern dorthin. Größe des Widgets und frühere Zuordnungen bleiben.


Fehler werden in `%APPDATA%\Blockx\error.log` protokolliert; dort steht auch alle 10 Minuten eine Zeile „Speicher: …“ mit dem Speicherverbrauch. Reagiert ein Block nicht mehr auf die Maus (kein Hover, kein Ziehen), setzt
<kbd>F5</kbd> bzw. Block-Menü → *Ansicht* → *Aktualisieren* den Mauszustand zurück.
