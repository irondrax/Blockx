**Neu in Blockx 1.6.21**

**Fehler behoben**
- **Aufblitzen nach Explorer-Neustart:** Startete Windows den Explorer neu (z. B. nach einem Update oder Absturz), blitzten die Symbole beim Verschieben eines Blocks wieder kurz auf, bis Blockx neu gestartet wurde. Die Abdeckung wird jetzt automatisch neu angelegt.
- **Kein Hängen mehr bei getrenntem Netzlaufwerk:** Zeigte ein Ordner-Block einen Ordner auf einem ausgeschalteten NAS oder getrennten Netzlaufwerk, hing Blockx alle paar Sekunden. Netzlaufwerke werden jetzt im Hintergrund geprüft.
- **Gleichnamige Dateien beim Hineinziehen:** Zog man eine Datei in einen Block, deren Name auf dem Desktop schon vorkam, und wählte „nicht ersetzen“, landete trotzdem die alte Desktop-Datei im Block. Jetzt kommen nur Dateien in den Block, die wirklich übertragen wurden.
- **Snapshot vor dem Einsortieren:** Der Snapshot „Vor dem Einsortieren nach Regeln“ hat jetzt einen eigenen Dateinamen und kann den Snapshot „Vor dem Wiederherstellen“ nicht mehr überschreiben.

**Kleine Verbesserungen**
- Die Einstellungen werden sicherer gespeichert. Nach einem Stromausfall bleibt keine leere Einstellungsdatei zurück.
- Wird das Fehlerprotokoll zu groß, wird es als `error.old.log` aufbewahrt statt gelöscht.
- Weniger unnötige Arbeit im Hintergrund, z. B. bei der täglichen Layout-Sicherung. Die Diagnosezeilen „Verschieben: …“ im Protokoll entfallen.
