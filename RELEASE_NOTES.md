**Neu in Blockx 1.6.23**

**Noch schnellerer Start**
- Die Blöcke erscheinen jetzt zuerst. Infobereich-Symbol, Maus-Hook, Update-Prüfung und die anderen Hintergrunddienste starten erst danach.
- Das Infobereich-Symbol braucht kein WinForms mehr. Dadurch ist die Programmdatei rund 23 MB kleiner und wird beim Anmelden schneller geladen.
- Das Fehlerprotokoll (`%APPDATA%\Blockx\error.log`) schlüsselt die Startzeit nach einem Autostart genauer auf: Laden von Windows/.NET, Einstellungen, Blöcke anlegen, Inhalte lesen, Zeichnen und der Rest danach.

**Infobereich**
- Das Menü am Infobereich-Symbol ist jetzt ein natives Windows-Menü und sieht aus wie bei anderen Programmen.
- Startet Blockx so früh, dass die Taskleiste noch nicht bereit ist, erscheint das Symbol automatisch, sobald sie da ist.
