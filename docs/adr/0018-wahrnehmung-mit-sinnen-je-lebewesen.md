# Wahrnehmung mit Sinnen je Lebewesen: Sichtkegel, Deckung, Licht, Gehör

Bis Phase 1 sah jedes Tier alles in einem festen Umkreis (`perception` je Art), rundum, bei Tag und Nacht, durch jeden Wald.
Damit lässt sich nicht abbilden, dass ein Waldkauz nachts eine raschelnde Maus findet, ein Hase im Rücken einen Fuchs
übersieht oder Wald Deckung gibt. Ab Phase 2 nehmen Lebewesen über Sinne wahr (entschieden mit Adrian, 16.12.2026):

1. **Sinne als Daten je Art** (ADR 0003): `sight` (Sichtweite in Feldern, bei Tag ohne Deckung), `sightAngle` (Breite des
   Sichtkegels in Grad), `hearing` (so weit hört die Art ein rennendes Tier), `smell` (angelegt, wirkt erst mit dem
   Geruchsfeld in Phase 4). Sie ersetzen `perception`; die Sichtweiten sind die alten Werte. Beutetiere sehen fast rundum
   (300–350°), Jäger nach vorn (120–180°).
2. **Sichtkegel und Blickrichtung:** Jedes Tier hat eine Blickrichtung. Beim Gehen ist sie die Laufrichtung, im Stehen
   schaut es sich bei jeder zweiten Entscheidung in eine neue Richtung um (Sichern). Gesehen wird nur im Kegel; das eigene
   und die Nachbarfelder nimmt ein Tier immer wahr.
3. **Deckung:** Gehölz auf dem Weg zum Ziel kostet Sichtweite, ein Feld dichter Wald (Deckung 1, dieselbe wie beim
   Verstecken vor Jägern) ein Feld. Die Deckung wird entlang der Sichtlinie aufsummiert, genähert über die ein oder zwei
   Nachbarn einen Ring weiter innen (ein Durchgang über die Spirale, keine echte Linie).
4. **Licht:** Tagtiere sehen nachts ein Drittel so weit, Dämmerungstiere 60 %, Nachttiere nachts voll und tags 80 %; dazwischen
   gleitend mit der Dämmerung um 6 und 18 Uhr. Wetter spielt noch keine Rolle.
5. **Gehör rundum:** Bewegte Tiere werden gehört, rennende bis zur vollen Hörweite, gehende halb so weit, ruhende gar nicht.
   Deckung dämpft Schall nicht.
6. **Gleiche Regeln für alle Tiere:** Beute nimmt Räuber über dieselben Sinne wahr wie Räuber ihre Beute.
7. **Sichtbudget:** Die Kegelfläche ist je Art fest. Ein Tier mit breiterem Kegel als seine Art sieht weniger weit,
   Reichweite ∝ √(Artwinkel / eigener Winkel); doppelter Winkel ≈ 70 %. Weitere Nachteile kommen später (Phase 6).
8. **Eigene Werte je Lebewesen:** Jedes Lebewesen hat eigene Sinneswerte = Artwert × Streuung (gleichverteilt ±10 %, über
   `SimRandom`, je Seed gleich). Sie sind die Anlage, die in Phase 7 vererbt wird (Mittel der Eltern plus kleine Abweichung).
   Dazu kommt **Übung** (Start 1), die alle Reichweiten vervielfacht; für Förmlinge später durch Training steigerbar.

Was ein Tier über seine Umgebung weiß, ohne es gerade zu sehen (Nahrungsvorrat, Zahl der Artgenossen für die
Fortpflanzung), zählt weiter im Umkreis der Tagsichtweite rundum. Das bleibt bis zum Ortsgedächtnis (Phase 3) so.

Förmlinge haben eigene Sinneswerte (Sicht 6 wie das Reh, Gehör 5) und Übung, sehen aber vorerst rundum ohne Kegel, Deckung
und Licht; sie kommen nach dem Ökosystem dran.

## Folgen

- `CreatureSpecies.Perception` gibt es nicht mehr; Code fragt `Creature.Senses` (`SightRange`, `HearingRange`).
- Ein Tier sucht in einem Umkreis bis zur größeren von Sicht- und Hörweite; Jäger mit großem Gehör (Waldkauz 12) suchen
  weiter als früher. Leistung gemessen in `docs/messungen/2026-12-16-phase2-wahrnehmung.md`.
- Die Zufallsfolgen verschieben sich (Streuung beim Erzeugen, Umschauen); Läufe sind nicht bitgleich mit früheren Ständen.
