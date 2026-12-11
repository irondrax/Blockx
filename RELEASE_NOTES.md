**Neu in Blockx 1.6.16**

**Blockx als Installationsdatei**
- Zusätzlich zur einzelnen `Blockx.exe` gibt es jetzt die Installationsdatei **`Blockx-Setup.exe`**.
- Sie installiert Blockx für deinen Benutzer nach `%LOCALAPPDATA%\Programs\Blockx`, ohne Administratorrechte.
- Sie legt einen Eintrag im Startmenü an und startet Blockx auf Wunsch mit Windows. Eine Desktop-Verknüpfung ist optional.
- Deinstallieren geht wie bei jedem Programm: Einstellungen → Apps → Installierte Apps → Blockx. Dabei fragt Blockx, ob auch deine Blöcke und Einstellungen gelöscht werden sollen. Deine Dateien auf dem Desktop bleiben in jedem Fall erhalten.
- Automatische Updates funktionieren auch in der installierten Version. Die Versionsnummer unter Apps zieht dabei mit.
- Wer bisher die einzelne `Blockx.exe` genutzt hat:
  - Blockx über das Tray beenden und das Setup ausführen. Blöcke und Einstellungen bleiben erhalten, sie liegen in `%APPDATA%\Blockx`.
  - Der Autostart zeigt danach auf die installierte Version.
  - Die alte `Blockx.exe` kannst du anschließend löschen.
- Windows SmartScreen kann beim ersten Start des Setups warnen, weil es nicht signiert ist. Dann *Weitere Informationen* → *Trotzdem ausführen* wählen.
