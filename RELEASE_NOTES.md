**Neu in Blockx 1.6.10**

**Hinweis, wenn Stardock Fences die Desktop-Symbole festhält**
- Ist Stardock Fences installiert und aktiv, hängt es sich in den Explorer ein und zeigt die Desktop-Symbole, die es kennt, weiter an seinen eigenen Plätzen an. Das gilt auch dann, wenn Blockx sie längst hinter einen Block gelegt hat. Neu angelegte Dateien kennt Fences noch nicht, deshalb verschwanden nur diese.
- Blockx erkennt Fences jetzt beim Start, egal ob als eigener Prozess, im Explorer eingebunden oder nur installiert. Läuft Fences, erscheint ein Hinweis im Infobereich: Fences deinstallieren (Einstellungen → Apps → Installierte Apps) und Windows neu starten.
- Meldet die Symbolliste ein Symbol am richtigen Platz, während es woanders angezeigt wird, sagt das Fehlerprotokoll jetzt ausdrücklich, dass ein anderes Programm dazwischenfunkt.

**Desktop-Symbole folgen dem Block sofort**
- Beim Verschieben eines Blocks lagen die verdeckten Desktop-Symbole bisher kurz frei, bis du den Block losgelassen hattest und Blockx sie nachgezogen hat. Jetzt wandern sie schon während des Ziehens mit, ebenso beim Ändern der Größe.
- Nach dem Loslassen ordnet Blockx die Symbole sofort endgültig an und prüft sie nach, ohne die bisherige Wartezeit.

**Liquid Glass entfernt**
- Der Stil „Liquid Glass“ ist nicht mehr in den Einstellungen unter *Design* zu finden. Die Blöcke nutzen wieder durchgehend den normalen Glaseffekt.
- Wer Liquid Glass eingeschaltet hatte, behält seine Werte für Deckkraft, Glaseffekt, Ecken, Rahmen und Titelleiste. Nur Lichtkante, Glanz und der Rand mit Lichtbrechung entfallen.
- Blockx braucht dadurch etwas weniger Speicher, weil die farbverstärkte Kopie des Hintergrundbilds nicht mehr erzeugt wird.
