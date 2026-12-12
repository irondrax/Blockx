**Neu in Blockx 1.6.22**

**Schnellerer Start nach der Anmeldung**
- Blockx startet jetzt über eine geplante Aufgabe direkt nach der Anmeldung. Bisher hat Windows Blockx wie alle Autostart-Programme absichtlich verzögert gestartet, oft erst nach vielen Sekunden.
- Bestehende Installationen werden beim ersten Start automatisch umgestellt. Lässt Windows die Aufgabe nicht zu, startet Blockx wie bisher.
- Die Blöcke erscheinen zuerst. Der Glaseffekt mit dem Hintergrundbild folgt einen Moment später, und Reste eines Updates werden im Hintergrund aufgeräumt.
- Das Fehlerprotokoll (`%APPDATA%\Blockx\error.log`) notiert nach einem Autostart, wie lange der Start gedauert hat.

**Fehler behoben**
- **Markierung bleibt nicht mehr hängen:** Ein markiertes Symbol in einem Block blieb markiert, wenn man auf den Desktop oder in einen anderen Block klickte. Jetzt hebt Blockx die Markierung auf, wie bei den Desktop-Symbolen.

**Hinweis:** Der Autostart steht jetzt in der Aufgabenplanung (Aufgabe *Blockx*) und nicht mehr im Task-Manager unter *Autostart-Apps*. Ein- und ausschalten geht wie gewohnt in den Blockx-Einstellungen unter *Allgemein*.
