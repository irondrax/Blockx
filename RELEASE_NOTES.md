**Neu in Blockx 1.6.8**

**Fehlerbehebung: Desktop-Symbole bei mehreren Bildschirmen**
- Mit mehreren Monitoren – besonders mit einem Bildschirm links von oder über dem Hauptbildschirm – hat Windows die Desktop-Symbole nicht hinter die Blöcke gelegt, sondern um eine ganze Bildschirmbreite versetzt daneben. Grund: Die Desktop-Ansicht von Windows rechnet hier mit einem anderen Nullpunkt, als ihr Fenster angibt.
- Blockx misst jetzt einmal nach, wo die Desktop-Symbole wirklich auf dem Bildschirm liegen, und rechnet mit diesem Wert. Nach dem Update wandern die bisher sichtbaren Symbole nach wenigen Sekunden von selbst hinter ihre Blöcke.
- Die Messung wird wiederholt, sobald sich die Bildschirme ändern (Monitor angesteckt, abgesteckt, umgestellt) oder der Explorer neu startet.
- Auch Dateien, die du aus einem Block auf den Desktop ziehst, landen jetzt genau dort, wo du sie loslässt.
