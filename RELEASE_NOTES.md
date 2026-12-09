**Neu in Blockx 1.6.7**

**Fehlerbehebung: Desktop-Symbole bleiben neben dem Block sichtbar**
- Blockx findet die Liste der Desktop-Symbole jetzt direkt über die Desktop-Ansicht von Windows. Bisher wurde sie über die Fensterreihenfolge gesucht – bei neueren Windows-11-Versionen und mit Live-Hintergründen (z. B. Wallpaper Engine, Lively) liegt sie aber an anderer Stelle. Dann hat Blockx die Symbole stillschweigend gar nicht verschoben.
- Jeder Grund, aus dem Symbole nicht hinter einen Block wandern, landet jetzt im Fehlerprotokoll `%APPDATA%\Blockx\error.log`, und Blockx meldet sich einmal im Infobereich.
- Einmal je Start prüft Blockx zusätzlich auf dem Bildschirm nach, ob ein Symbol wirklich hinter seinem Block liegt, und protokolliert Abweichungen samt Bildschirmskalierung.
