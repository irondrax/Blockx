**Neu in Blockx 1.6.3**

**Schneller und sparsamer**
- Weniger Arbeitsspeicher: Die Programmdatei wird nicht mehr komprimiert, Windows liest die Programmteile direkt aus der Datei, statt sie beim Start entpackt im Speicher zu halten. Speicher, der nur beim Start oder für das Einstellungsfenster gebraucht wurde, gibt Blockx danach an Windows zurück.
- Schnellerer Start: Der Programmcode ist bereits vorübersetzt.
- Der systemweite Maus-Hook läuft nur noch, wenn *Doppelklick auf freien Desktop blendet alle Blöcke aus und ein* eingeschaltet ist. Ist die Option aus, bekommt Blockx keinen einzigen Mausklick mehr mit.
- Flüssigeres Verschieben und Hovern mit Glaseffekt und Liquid Glass: Die Unschärfe wird nur noch neu berechnet, wenn sich der Ausschnitt wirklich ändert.
- Ordner-Blöcke (z. B. *Downloads*) bauen ihre Liste nicht mehr bei jedem Schreibzugriff auf eine Datei neu auf, sondern nur, wenn sich der Inhalt geändert hat.
- Das Hintergrundbild wird nur neu geladen, wenn es sich tatsächlich geändert hat, nicht bei jeder Windows-Einstellung.
- Der Symbol-Zwischenspeicher ist begrenzt und behält die zuletzt gezeigten Symbole.

**Fehlerbehebungen**
- Werden sehr viele Dateien auf einmal auf den Desktop kopiert oder gelöscht, zeigen die Blöcke danach trotzdem den richtigen Inhalt.
- Dateien, deren Symbol sich nicht laden lässt, füllen nicht mehr bei jeder Aktualisierung das Fehlerprotokoll.
- Nach einem Neustart des Explorers bleibt kein altes Block-Fenster mehr im Speicher.

Hinweis: Der Download ist dadurch etwas größer als bisher.
