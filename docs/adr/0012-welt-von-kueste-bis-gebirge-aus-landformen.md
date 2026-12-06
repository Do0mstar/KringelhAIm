# Welt von der Küste bis ins Gebirge, aus Landformen zusammengesetzt

Die Welt ist keine Insel mehr, sondern ein Landstrich: Im Norden (im Bild hinten) liegt ein Gebirge, in der Mitte Hügelland, im Süden die Küste mit offenem Meer. Ost- und Westrand sind offen, dort geht das Land über den Kartenrand weiter. Standardgröße sind **192 × 128 Felder** (Breite entlang der Küste × Tiefe vom Gebirge zum Meer). Wir wollen später viele Biome nebeneinander zeigen („einmal alles“); eine Insel bietet dafür zu wenig Abwechslung zwischen Rand und Mitte, und ein Höhenverlauf vom Meer bis zum Gebirge gibt Wasser, Temperatur und Arten von selbst eine Richtung.

Der Generator setzt die Rohhöhe aus **Landformen** zusammen (`ILandform`: `Hills`, `Mountains`, `Coast`), die ein `LandscapeProfile` auflistet. Jede Landform bekommt einen eigenen Zufallsstrom und trägt je Feld einen Höhenbeitrag bei; die Lage eines Felds wird dafür in „entlang der Küste“ und „Tiefe vom Gebirge zum Meer“ umgerechnet, damit die Ausrichtung (`SeaSide`) frei bleibt. Neue Biome kommen als weitere Landformen und als Arten-Daten (ADR 0003) dazu, ohne den Generator umzubauen.

## Konsequenzen

- Meer gibt es nur, wo es mit dem Meeresrand verbunden ist. Senken im Landesinneren werden Land auf Schicht 1; dort sammelt sich Regen von selbst zu Seen (ADR 0005), statt dass ein „Binnenmeer“ alles Wasser schluckt.
- Über einen Landrand fließt Wasser ab, als ginge das Land dahinter auf gleicher Höhe weiter: Bäche verlassen die Karte, Gebirgsränder laufen aber nicht schlagartig leer.
- Zuwanderung kommt nicht mehr „vom Festland über die Küste“, sondern über die offenen Kartenränder.
- Die Welt hat fast dreimal so viele Felder wie die 96×96-Insel; die Rechenzeit je Tick steigt entsprechend (siehe `docs/leistung.md`).
- Mit 13 Schichten ist das Gebirge nur etwa 12 m hoch und steigt sanft an. Ob es mehr Schichten braucht, ist offen.
