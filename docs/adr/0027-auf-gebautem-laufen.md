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
- **Nur Förmlinge** laufen über Gebautes, dazu ein Tier, das einer führt.
- **Angelsteg** (`SpotKind.Jetty`): begehbare Fläche ab 0,2 m² über mindestens 30 cm tiefem Wasser, vom Ufer aus erreichbar.
  Fehlt nur der Anschluss, kommt ein Hinweis. Geangelt wird an der Stelle, die am weitesten draußen liegt, einer zur Zeit.
  Dort fängt er doppelt so schnell wie vom Ufer, und es macht Spaß: Er geht auch hin, wenn das Lager voll ist. Beißt nichts
  mehr, versucht er es nach zwei Tagen wieder.
- **Worauf man läuft, ist kein Trockengestell.** Sonst würde jede Bohle eines Stegs als Stange gemeldet.

## Grenzen

- Pro Feld gibt es eine Höhe: Obere Stockwerke an Land sind noch nicht erreichbar, das ist der nächste Schritt.
- Ob etwas schwimmt oder fest steht, unterscheidet die Erkennung nicht. Was beim „Fertig“ ruht und breit genug ist, trägt.
