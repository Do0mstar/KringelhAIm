# Gebäude nach Bauregeln aus Blöcken, Ziehen für Zäune

Entschieden von Adrian am 20.12.2026 ([Konzeptentwurf](https://claude.ai/artifact/8dXyGtvfCQxSmjJ8L7YHRW)).

Ersetzt [ADR 0008](0008-bauen-aus-bauteilen-waende-auf-kanten.md) und [ADR 0010](0010-bauraster-ueber-dem-sechseck-gelaende.md)
für Gebäude. Anlass: Das Sechseck-Gelände und das gedrehte Quadrat-Bauraster kamen sich in die Quere (Abstände,
Einebnen, eigene Wegregeln), und Wand für Wand zu bauen war viel Handarbeit ohne Zweck außer Wohnen.

## Entscheidung

- **Gebäudetypen geben Regeln vor, der Spieler baut selbst.** Ein Gebäudetyp (Sägegrube, Backhaus, Wohnhaus …) legt
  einen **Bauraum**, **Pflichtblöcke** und ein **Mindestvolumen** fest. Darin klickt der Spieler den Bau frei aus
  Grundformen zusammen (Würfel, Halbwürfel, Keil, Zylinder, Kugel, Kegel) und setzt Deko-Blöcke dazu, wie im Editor von
  Spore. Sind alle Regeln erfüllt, ist das Gebäude fertig erkannt und nimmt seine Arbeit auf (wie bisher ein Raum aus
  einem geschlossenen Umriss).
- **Bauraum ist ein fester Kasten je Gebäudetyp:** eine Grundstücksform aus ganzen Feldern plus eine Höchsthöhe. Kein
  Block ragt darüber hinaus. Für Wasser, Wind, Wege und Tiere ist ein Feld des Grundstücks einfach belegt; die Simulation
  rechnet weiter je Feld (ADR 0001 bleibt).
- **Ein Block ist 0,5 m groß**: zwei je Schicht, vier je Geschoss (2 m, ADR 0010). Das Blockraster eines Grundstücks
  liegt fest zum Feld-Raster; wie es auf die Sechseckform gelegt wird, klärt der erste Prototyp.
- **Statik wie bei Bauklötzen.** Blöcke haben Gewicht. Liegt der Schwerpunkt eines Teils außerhalb seiner Auflage,
  kippt es, und was darauf steht, fällt mit. Das entscheidet die Simulation in `sim/` (deterministisch, ohne Godot);
  Godot zeigt den Einsturz nur. Geprüft wird beim Planen (Vorschau zeigt wackelige Blöcke) und beim Bauen, weil
  halbfertige Bauten anders kippen können.
- **Ziehen bleibt Grundsteuerung, für Linien auf Feldkanten:** Zaun, Hecke, Palisade, Mauer mit Tor, Damm und Graben;
  Wege über Feldmitten. Ein geschlossener Ring wird automatisch zu Gehege oder Weide.
- **Vorkommen am Boden:** Felder tragen Vorkommen mit Menge (Stein, Lehm, Ton, Sand, Erz, Kräuter …), aus dem Weltbau,
  im Gelände sichtbar. Nicht nachwachsende Vorkommen erschöpfen sich.
- **Warenketten:** Gebäude verarbeiten Stapel nach Rezepten (Daten in JSON), alles bleibt physisch in der Welt (ADR 0009).
- **Arbeit nach Nutzen (ADR 0007):** Gebäude bieten Arbeit an, Dringlichkeit lenkt, keine feste Zuweisung. Ein
  Förmling bleibt eine Weile an seinem Arbeitsplatz und wird darin geschickter.
- **Fortschritt:** Bedürfnisstufen schalten neue Gebäudetypen frei (Gerüst), Wünsche einzelner Förmlinge geben Farbe.

## Folgen

- Bauraster, gedrehter Bauplatz und freies Wände-Bauen bleiben hinter einem Startschalter spielbar, bis das neue Bauen
  sie ersetzt. Der Stand vor dem Umbau bekommt das Git-Tag `vor-bauregeln`.
- Raum-Erkennung, Walmdach (ADR 0016), Baupläne mit Dringlichkeit und Material aus der Welt werden weiterverwendet.
- Erster spielbarer Schnitt: Vorkommen Stein und Lehm sichtbar; Gebäudetypen als Daten mit Regelprüfung und Anzeige, was
  fehlt; Kette Holzfällerhütte → Sägegrube → Bretter; Holzzaun per Ziehen.
