**Neu in Blockx 1.6.6**

**Fehlerbehebung: Desktop-Symbole blieben neben dem Block sichtbar**
- Zog man Dateien vom Desktop in einen Block, blieben ihre Desktop-Symbole bei neueren Windows-Versionen unter oder neben dem Block sichtbar. Löschte man sie dort, verschwanden sie (als dieselben Dateien) auch aus dem Block.
- Ursache: Blockx hat alle Symbole eines Blocks auf denselben Punkt hinter den Block gelegt. Windows lässt aber keine übereinanderliegenden Desktop-Symbole mehr zu und hat sie auf freie Plätze daneben geschoben.
- Jetzt bekommt jedes Symbol einen eigenen Platz in einem Raster hinter dem Block. Beim Verschieben des Blocks wandern sie mit.
- Hinweis: Liegen in einem sehr kleinen Block mehr Dateien, als echte Desktop-Symbole dahinter Platz haben, kann Windows einzelne weiterhin daneben legen – dann den Block etwas größer ziehen.
