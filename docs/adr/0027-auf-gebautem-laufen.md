# Auf Gebautem laufen: Stege, Brücken und der Angelsteg

Entschieden am 23.12.2026 nach Adrians Vorgabe („dass man im Wasser bauen kann und dann … dass die Firmlinge auch auf den
Strukturen laufen können, damit wir mehrstöckige Häuser zum Beispiel bauen können oder halt eben Brücken“; „so eine Art Steg-
oder Anglerplattform ins Wasser“). Baut auf [ADR 0026](0026-frei-gebautes-erkennen.md) auf, gültig mit Adrians Test-OK.

## Entscheidung

- **Die Welt bleibt feldbasiert.** Förmlinge gehen weiter von Feld zu Feld. Gebautes kann einen Schritt erlauben, den der
  Boden verbietet: in ein Feld unter Wasser hinein. Alles andere (Wegsuche, Befehle, Sammeln) bleibt, wie es ist.
- **Begehbares berechnet `WalkFinder`** aus der Ruhelage der Teile, auf einem 10-cm-Raster: Lücken bis 20 cm und Stufen bis
  25 cm gehen, die Fläche muss 25 cm breit, höchstens 40° steil und oben 45 cm frei sein. Reine Funktion, ohne Zufall.
- **Schritte** (`BuildingState.DeckBetween`): Für jedes nasse Feld des Baus zählt die größte begehbare Fläche und darauf die
  Stelle, die der Feldmitte am nächsten liegt. Zwei Felder sind verbunden, wenn man zwischen ihren Stellen (an Land: vom
  Boden aus) laufen kann. Derselbe Weg wird im Bild gegangen.
- **Wasser ändert sich.** Steigt oder fällt es, wird neu gesucht. Eine Brücke über einen trockenen Graben zählt erst, wenn er
  voll ist; vorher geht man unten durch.
- **Steg weg, Förmling drauf:** Er schwimmt ans Ufer. Von Land aus geht niemand ins tiefe Wasser.
- **Förmlinge belasten, worauf sie gehen** (Adrian, 29.12.2026): je 25 kg, nach denselben Regeln wie im Baumodus
  (`FrameMath`). Wird ein Holz dadurch überlastet, bricht es. Was daran hing, fällt mit, und die Chronik nennt den Grund.
  Was schon leer über der Grenze lag, bricht nicht durch bloßes Dastehen. Lose aufliegende Hölzer stützen einander.
- **Wind und Strömung drücken von der Seite** (`BuildingState.Sturm.cs`, 31.12.2026): Laub und Lehm fangen den Wind, die
  Kraft läuft über die Bindungen in die Pfosten, Streben verkürzen deren Hebel. Einmal je Stunde bricht höchstens ein Holz
  je Bau, mit Grund in der Chronik. Böen sind 1,3-mal so schnell wie der Wind am Feld. Strömung aus Tiefe und Gefälle,
  höchstens 3 m/s; stehendes Wasser drückt nicht.
- **Nur Förmlinge** laufen über Gebautes, dazu ein Tier, das einer führt.
- **Angelsteg** (`SpotKind.Jetty`): begehbare Fläche ab 0,2 m² über mindestens 30 cm tiefem Wasser, vom Ufer aus erreichbar.
  Fehlt nur der Anschluss, kommt ein Hinweis. Geangelt wird an der Stelle, die am weitesten draußen liegt, einer zur Zeit.
  Dort fängt er doppelt so schnell wie vom Ufer, und es macht Spaß: Er geht auch hin, wenn das Lager voll ist. Beißt nichts
  mehr, versucht er es nach zwei Tagen wieder.
- **Obere Stockwerke:** Laub auf einem begehbaren Boden ist ein Bett, wenn vom Boden eine Rampe oder Treppe hinaufführt; sonst
  kommt ein Hinweis. Im Feldraster liegt das Bett einfach auf seinem Feld. Den Weg hinauf (`SpotShape.Way`) sieht man, er
  kostet in der Simulation keine Zeit. Feuerstellen gibt es oben nicht, der Boden ist aus Holz.
- **Worauf man läuft, ist kein Trockengestell.** Sonst würde jede Bohle eines Stegs als Stange gemeldet.

## Grenzen

- Pro Feld gibt es eine Höhe: Oben gibt es bisher nur Betten, und wer an Land über eine Brücke könnte, geht untendrunter.
- Ob etwas schwimmt oder fest steht, unterscheidet die Erkennung nicht. Was beim „Fertig“ ruht und breit genug ist, trägt.
