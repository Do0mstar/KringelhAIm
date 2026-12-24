# Der eigene Schlafplatz

Entschieden am 23.12.2026 nach Adrians Vorgabe („man baut quasi einen Schlafplatz und dass der Firmlinge sich diesen
Schlafplatz dann nehmen, … merken und dann vielleicht diesen Schlafplatz am Ende auch so ein bisschen individualisieren“).
Baut auf [ADR 0026](0026-frei-gebautes-erkennen.md) auf, gültig mit Adrians Test-OK.

## Entscheidung

- **Nehmen:** Wer in einem Bett ohne Besitzer gut geschlafen hat und noch keins hat, nimmt es sich. Der Spieler teilt nichts zu.
- **Merken:** Der Besitzer steht nur am Platz (`Spot.Owner`, Nummer des Förmlings). Der Förmling hat dazu sein Gedächtnis
  (`Foermling.OwnBed`), das veraltet sein darf. Er geht für sein Bett bis zu 40 Felder weit, für ein anderes 15.
- **Andere** wissen erst, dass ein Bett jemandem gehört, wenn sie Schmuck daran oder den Besitzer darin gesehen haben
  (ADR 0020). Dann lassen sie es in Ruhe. Bis dahin kann sich einer hineinlegen, es gehört ihm dadurch nicht.
- **Persönlich machen:** Nach jeder guten Nacht kommt tagsüber ein Schmuckstück dazu, höchstens vier. Zuerst ein Kissen in
  seiner Farbe, dann nach seinen Merkmalen: Gesellige stellen Blumen hin, Mutige einen Wimpel, Fleißige legen bunte Steine.
  Das Schmücken ist eine eigene Handlung (`ActionKind.Adorn`) und macht Freude.
- **Wirkung:** Im eigenen Bett erholt er sich 4 Prozentpunkte besser, je Schmuckstück noch einmal 4.
- **Aufgeben:** Hat er sein Bett in schlechter Erinnerung (nass, zugig), zieht er aus. Ist es abgerissen, merkt er das erst
  dort und ist traurig. Danach nimmt er sich ein neues.

## Grenzen

- Schmuck verbraucht noch keine Ware, er bringt ihn einfach mit.
- Die Spielfigur schläft in freien Betten, nimmt sich aber keins und schmückt nicht: Sonst bliebe das einzige Bett ungeschmückt.
- Ärger über ein besetztes Bett und Betten zu zweit gehören zum Plan Beziehungen.
