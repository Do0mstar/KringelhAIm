# Ortsgedächtnis und Kurzzeitgedächtnis

Seit der Durst-Arbeit merken sich Tiere bis zu vier Trinkstellen, und das hat den Sommerdurst entschärft. Adrian fragte,
ob sich das für Futter und Jagdgebiete verallgemeinern lässt (15.12.2026); Phase 3 setzt das um (entschieden mit Adrian,
16.12.2026, Skizze in `docs/plan-jaeger.md`):

1. **Ein Ortsgedächtnis für alles:** `Creature.Places` ist eine Liste gemerkter Orte `Place(Kind, Field, Seen, Yield, Peak)`
   mit `Kind` = Wasser, Futter, Jagd oder Gefahr. Für alle Arten von Orten gelten die Regeln der Trinkstellen: eine Stelle je
   Gegend (Sichtweite) und Art des Ortes, eine neue verdrängt die alte in derselben Gegend, sind es zu viele, fällt die
   älteste heraus, Junge erben die Orte der Mutter. Wasser verhält sich genau wie vorher (trocken in Sicht: vergessen,
   Ziel ist die nächste gemerkte Stelle).
2. **Plätze je Art als Daten:** `memory` in tiere.json (`water`, `food`, `hunt`, `danger`; meist 4/4/0/2, Jäger mit 4
   Jagdorten, Förmlinge 8/8/6/4). Jedes Lebewesen streut um ±10 %, zufällig gerundet, damit 4 auch 3 oder 5 werden kann.
   Vererbung erst in Phase 7.
3. **Ertrag und Alter:** Futter merkt sich ein Tier mit Vorliebe × Dichte, Jagdorte mit einem Fang (bis 3) oder einem
   halben, wenn dort nur Beute zu sehen war. Ein leer vorgefundener Ort (eigenes Feld oder Nachbar, nichts da) behält die
   Hälfte seines Werts statt vergessen zu werden; unter 10 % des besten Ertrags fällt er heraus. Futterorte werden in
   10 Tagen wieder so gut wie zu ihren besten Zeiten (Nachwachsen), Jagdorte verlieren mit einer Halbwertszeit von 3 Tagen
   (Beute zieht weiter). Gewählt wird nach Wert / (1 + 0,1 × Abstand).
4. **Nutzung:** Ein hungriges Tier ohne Futter in Sicht geht zum besten gemerkten Futterort, ein jagender Jäger ohne Beute
   zum besten Jagdort, statt ziellos zu suchen. Gibt es keinen, sucht es wie bisher.
5. **Kurzzeitgedächtnis:** Verschwindet Beute oder ein Räuber aus der Wahrnehmung, rechnet das Tier eine Spielstunde lang
   mit der letzten Position und Richtung. Der Jäger läuft dorthin, wohin die Beute zuletzt lief (ein Feld weiter), und
   jagt dabei mit 0,8 statt 1; Beute meidet die letzte Stelle des Räubers (Flucht halb so dringend wie vor einem gesehenen).
6. **Gefahrenorte:** Wer sieht, wie ein Artgenosse gefressen wird, oder selbst knapp entkommt, merkt sich die Stelle. Sie
   wirken erst in Phase 6 (Fluchtverhalten).
7. **Förmlinge** nutzen dasselbe Gedächtnis mit mehr Plätzen, ohne eigene Regeln.

## Folgen

- `Creature.WaterPlaces` ist nur noch eine Ansicht auf die Wasser-Orte; `CreatureSystem.WaterMemory` und `InheritWater`
  heißen jetzt `Capacity.Water` und `InheritPlaces`.
- Das Gedächtnis kostet je Entscheidung einige Durchläufe über höchstens rund 15 Einträge; gemessen in
  `docs/messungen/2026-12-16-phase3-gedaechtnis.md`.
- **Grenzen (Nachtrag 18.12.2026):** Je Art des Ortes erlaubt sind 0 bis 32 Plätze (`MemoryCapacity.MaxPerKind`);
  `tiere.json` und `foermlinge.json` werden beim Laden geprüft und brechen sonst mit klarer Meldung ab. Die Grenze ist
  keine technische: Die Wahrnehmung merkt sich gesehene Orte in einem Puffer, der mit dem Gedächtnis wächst (vorher
  fest 64 Orte und 16 Trinkstellen). Mehr Plätze kosten Zeit je Entscheidung. Test: `MemoryLimitTests`.
- Läufe sind nicht bitgleich mit früheren Ständen (Streuung der Plätze beim Erzeugen).
