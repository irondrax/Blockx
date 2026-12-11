**Neu in Blockx 1.6.19**

**Kein Aufblitzen der Symbole beim Verschieben**
- Beim Verschieben oder Größe-Ändern eines Blocks blitzten seine Desktop-Symbole an der alten Stelle kurz auf. Blockx räumt sie zwar sofort weg, Windows zeichnete den Desktop aber manchmal erst einen Augenblick später neu.
- Jetzt deckt Blockx die alte Stelle während der Bewegung mit genau dem passenden Ausschnitt deines Hintergrundbilds ab, bis Windows neu gezeichnet hat. Man sieht dort nur noch Hintergrund.
- Die ersten drei Bewegungen je Sitzung werden in `error.log` protokolliert. Falls doch noch etwas aufblitzt, lässt sich damit die Ursache finden.
