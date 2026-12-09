**Neu in Blockx 1.6.5**

**Papierkorb und Systemsymbole in Blöcken**
- Den Papierkorb – und ebenso *Dieser PC*, *Netzwerk*, *Systemsteuerung* oder deinen Benutzerordner, falls sie auf dem Desktop eingeblendet sind – kannst du jetzt wie eine Datei in einen Block ziehen. Sein Desktop-Symbol liegt dann verdeckt hinter dem Block.
- Doppelklick öffnet den Papierkorb. Ziehst du Dateien auf den Papierkorb im Block, landen sie im Papierkorb – wie auf dem Desktop.
- Rechtsklick → *Papierkorb leeren*. Das Symbol zeigt wie gewohnt, ob der Papierkorb leer oder voll ist.
- Herausziehen auf den freien Desktop legt ihn wieder dort ab.

**Desktop-Symbole zuverlässiger hinter die Blöcke legen**
- Blockx prüft jetzt nach, ob die Desktop-Symbole der Dateien in einem Block wirklich hinter den Block gewandert sind, und versucht es sonst Symbol für Symbol erneut.
- Klappt es trotzdem nicht, meldet sich Blockx einmal im Infobereich und schreibt den Grund ins Fehlerprotokoll (`%APPDATA%\Blockx\error.log`) – z. B. wenn Blockx als Administrator gestartet wurde und deshalb den Desktop nicht erreicht.

