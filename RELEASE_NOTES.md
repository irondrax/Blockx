**Neu in Blockx 1.6.9**

**Fehlerbehebung: Desktop-Symbole, die schon vorher auf dem Desktop lagen, bleiben sichtbar**
- Neu angelegte Dateien verschwanden hinter ihrem Block, Symbole, die schon länger auf dem Desktop lagen, blieben dagegen stehen. Windows hat für sie zwar gemeldet „verschoben“, auf dem Bildschirm aber nichts bewegt.
- Blockx sieht jetzt direkt in der sichtbaren Symbolliste des Desktops nach, wo jedes Symbol wirklich liegt. Hat es sich nicht bewegt, setzt Blockx es dort selbst an seinen Platz hinter dem Block.
- Etwa anderthalb Sekunden später prüft Blockx noch einmal nach. Hat Windows ein Symbol zurückgeschoben, wird es erneut gesetzt.
- Die Kontrolle auf dem Bildschirm verwechselt keine gleichnamigen Symbole mehr (z. B. eine Verknüpfung auf deinem und eine auf dem öffentlichen Desktop).
- Der Umweg über Löschen und Wiederherstellen aus dem Papierkorb ist damit nicht mehr nötig.
- Bleibt doch ein Symbol sichtbar, steht im Fehlerprotokoll `%APPDATA%\Blockx\error.log` eine genaue Zeile mit allen Positionen, gleichnamigen Symbolen und dem Dateipfad.

**Fehlerbehebung: Dateien aus dem Papierkorb behalten ihren Namen**
- Wer eine gelöschte Datei aus dem Papierkorb-Fenster in einen Block gezogen hat, bekam sie unter dem internen Papierkorb-Namen zurück (z. B. `$RB577Q3.jpg`). Blockx stellt sie jetzt unter ihrem ursprünglichen Namen wieder her und entfernt den Eintrag sauber aus dem Papierkorb.
- Dateien, die so schon falsch benannt im Block liegen, bekommen beim nächsten Start von Blockx automatisch ihren ursprünglichen Namen zurück – sofern der Papierkorb ihn noch kennt und der Name auf dem Desktop frei ist.
