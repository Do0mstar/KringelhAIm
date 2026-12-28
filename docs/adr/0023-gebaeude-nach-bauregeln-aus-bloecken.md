# Gebäude nach Bauregeln aus Blöcken, Ziehen für Zäune

> **Abgelöst** durch [ADR 0026](0026-frei-gebautes-erkennen.md); seit 24.12.2026 nicht mehr im Spiel. Der Code liegt in
> [archiv/altes-lagerfeuer](../../archiv/altes-lagerfeuer/README.md).

Entschieden von Adrian am 20.12.2026 ([Konzeptentwurf](https://claude.ai/artifact/8dXyGtvfCQxSmjJ8L7YHRW)), am
21.12.2026 an die [Spielvision](../spielvision.md) angepasst: Der Spieler steuert einen einzelnen Förmling in einer
Steinzeit-Welt, andere Förmlinge helfen freiwillig, Fortschritt kommt aus Wissen und Können.

Ersetzt [ADR 0008](0008-bauen-aus-bauteilen-waende-auf-kanten.md) und [ADR 0010](0010-bauraster-ueber-dem-sechseck-gelaende.md)
für Gebäude. Anlass: Das Sechseck-Gelände und das gedrehte Quadrat-Bauraster kamen sich in die Quere (Abstände,
Einebnen, eigene Wegregeln), und Wand für Wand zu bauen war viel Handarbeit ohne Zweck außer Wohnen.

## Entscheidung

- **Gebäudetypen geben Regeln vor, der Bau ist frei.** Ein Gebäudetyp (Windschutz, Hütte, Räuchergestell,
  Vorratsgrube, Schmiede …) legt einen **Bauraum** (Größe in Sechseckfeldern, etwa 1, 6 oder 12), **Pflichtformen**
  (etwa ein Schornstein in der Schmiede) sowie ein **Mindest- und Höchstvolumen** fest. Darin wird der Bau frei aus
  Grundformen zusammengesetzt (Würfel, Halbwürfel, Keil, Zylinder, Kugel, Kegel), dazu Deko-Blöcke, wie im Editor von
  Spore. Formen werden wie bisher die Wände **gezogen**: Startpunkt klicken, ziehen bis zur gewünschten Größe, loslassen.
- **Jede Form hat ein Material** (Holz, Lehm, Stein, Schilf …) mit eigenen Werten: Gewicht, Festigkeit, Wärme,
  Haltbarkeit, Brandgefahr, Arbeitsaufwand (wie heute `materialien.json`). Das Material bestimmt Kosten, Statik und
  was das Gebäude kann. Sind alle Regeln erfüllt, ist das Gebäude erkannt und erfüllt seine Funktion (Schutz, Schlafplatz, Lager,
  Zubereitung).
- **Bauraum ist ein fester Kasten je Gebäudetyp:** eine Grundstücksform aus ganzen Feldern plus eine Höchsthöhe. Kein
  Block ragt darüber hinaus. Für Wasser, Wind, Wege und Tiere ist ein Feld des Grundstücks einfach belegt; die Simulation
  rechnet weiter je Feld (ADR 0001 bleibt).
- **Das Raster der Formen ist 0,5 m**: zwei je Schicht, vier je Geschoss (2 m, ADR 0010). Wie das Blockraster auf die
  Sechseckform gelegt wird, klärt der erste Prototyp.
- **Statik wie bei Bauklötzen.** Blöcke haben Gewicht. Liegt der Schwerpunkt eines Teils außerhalb seiner Auflage,
  kippt es, und was darauf steht, fällt mit. Das entscheidet die Simulation in `sim/` (deterministisch, ohne Godot),
  bewertet beim Planen und bei jeder Änderung, keine Echtzeit-Starrkörperphysik; Godot zeigt den Einsturz nur.
  Halbfertige Bauten können anders kippen als fertige.
- **Wer baut:** Der eigene Förmling plant ein Bauvorhaben oder eine Warenkette und arbeitet selbst mit. Andere Förmlinge entscheiden
  nach Nutzen, Bedürfnissen und Beziehung, ob sie helfen (ADR 0007, Spielvision Kap. 8 und 9). Gewicht macht Kooperation
  nötig: Ein Block, der zu schwer für einen ist, braucht gleichzeitige Helfer; die Gesamtarbeit kann einer allein leisten.
- **Fortschritt aus Wissen und Können:** Ein Gebäudetyp ist baubar, wenn der Förmling ihn kennt (gesehen, gelernt,
  entdeckt). Können bestimmt Arbeitszeit, Fehlversuche und Qualität. Kein globaler Forschungsbaum, keine Bedürfnisstufen.
- **Ziehen bleibt Grundsteuerung, für Linien auf Feldkanten:** Dornenbarriere, Zaun, Hecke, Palisade mit Tor, Damm und
  Graben; Wege über Feldmitten. Ein geschlossener Ring wird automatisch zu Gehege oder Weide.
- **Vorkommen am Boden:** Felder tragen Vorkommen mit Menge (Feldstein, Feuerstein, Lehm, Ton, Schilf, Kräuter …), aus
  dem Weltbau, im Gelände sichtbar. Nicht nachwachsende Vorkommen erschöpfen sich.
- **Spielschleife:** Förmlinge gehen zum fertigen Gebäude, arbeiten dort und erzeugen Güter, aus denen weitergebaut wird.
- **Verarbeitung nach Rezepten:** Bauobjekte verarbeiten Stapel nach Rezepten als Daten (Nahrung am Feuer garen,
  Fisch räuchern, Lehm brennen). Alles bleibt physisch in der Welt (ADR 0009). Die Spielfigur plant, welche Ketten entstehen; Tiere, Wetter und Vorkommen behalten ihr Eigenleben.

## Folgen

- Reihenfolge nach der Spielvision: Zuerst Meilenstein 1 „Das erste Lagerfeuer“ mit einer Feuerstelle als einfachem,
  festem Bauobjekt. Bauregeln und Blöcke kommen mit Meilenstein 2 „Das erste Zuhause“ (Windschutz, Hütte), Zäune und
  schwere Blöcke mit Meilenstein 3 „Die erste Kooperation“.
- Bauraster, gedrehter Bauplatz und freies Wände-Bauen bleiben hinter einem Startschalter spielbar, bis das neue Bauen
  sie ersetzt. Der alte Stand bleibt in der Historie von `main`.
- Raum-Erkennung, Walmdach (ADR 0016) und Material aus der Welt werden weiterverwendet.
- Spielerrolle (Adrian, 21.12.2026): Der Spieler steuert einen einzelnen Förmling und plant mit ihm von Anfang an
  Gebäude und Warenketten (Amt Architekt). Anders als bisher baut er nicht Wand für Wand, und andere Förmlinge werden
  nicht kommandiert, sondern helfen freiwillig. Abwahl bleibt möglich.
