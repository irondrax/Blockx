**Neu in Blockx 1.7.2: Block reagiert wieder zuverlässig auf die Maus**

**Behoben**
- In seltenen Fällen reagierte ein Block nicht mehr auf die Maus: Ein Symbol blieb hervorgehoben, andere zeigten beim Darüberfahren nichts, und Dateien ließen sich nicht mehr ziehen (Öffnen per Doppelklick ging weiter). Blockx erkennt diesen Zustand jetzt und löst ihn bei der nächsten Mausbewegung selbst.
- Nach dem Herausziehen von Dateien wird der Mauszustand zusätzlich zurückgesetzt.
- F5 bzw. Block-Menü → *Aktualisieren* setzt auch den Mauszustand zurück.
- Tritt der Zustand auf, steht in `error.log` eine Zeile „Maus hing im Block …“ mit der Ursache – gern an uns schicken.
