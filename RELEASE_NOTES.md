**Neu in Blockx 1.6.24**

**Schneller durch die Anmeldung**
- Direkt nach der Anmeldung laden viele Programme gleichzeitig, und alles läuft deutlich langsamer. Blockx bekommt beim Autostart jetzt Vorrang (Priorität „Höher als normal“, auch beim Lesen von der Festplatte).
- Windows 11 lässt Programme ohne sichtbares Fenster sparsam laufen (Effizienzkerne, niedriger Takt). Blockx schaltet das während des Starts ab.
- Sobald die Blöcke stehen, läuft Blockx wieder mit normaler Priorität und darf wieder sparsam laufen. Im Alltag bremst es andere Programme also nicht aus.
- Die bestehende Autostart-Aufgabe wird beim nächsten Start automatisch aktualisiert.

**Genauere Startzeit**
- Das Protokoll (`%APPDATA%\Blockx\error.log`) trennt jetzt den ersten Block (mit dem einmaligen Start der Oberfläche) von den weiteren Blöcken. Bisher landeten „Inhalte lesen“ und „Zeichnen“ fälschlich bei „Blöcke anlegen“.
- Die Startzeile steht jetzt auch bei einem normalen Start (z. B. über das Startmenü), zum Vergleich ohne Anmeldelast.
