# Plan: Warum verhungern die Jäger? (Stand 14.12.2026)

Anlass: Waldkauz und Baummarder sterben ohne Zuwanderung in jedem Lauf aus, fast immer an Hunger (Waldkauz 97 %),
siehe [offene-punkte.md](offene-punkte.md), Abschnitt Ökosystem. Automatisches Balancing (Optuna o. ä.) ist
**zurückgestellt**: Ein Optimierer würde fehlende Mechanik mit extremen Zahlen überdecken. Erst verstehen, dann
reparieren, zuletzt fein einstellen. Alles in der bestehenden C#-Werkzeugkette (`tools/Kringelheim.Runner`).

## Grundregeln

- **Eine Phase, eine Änderung:** Wind kommt erst nach der Jäger-Mechanik, sonst ändern sich zu viele Größen auf einmal.
- **Gleiche Referenzläufe nach jeder Phase** (vorher/nachher, Ergebnis nach `docs/messungen/`):
  - `lauf --jahre 5 --seeds 1-3 --zuwanderung aus` (Arten am Ende, Todesursachen je Art)
  - `teststand` mit allen Szenarien (ab Phase 0)
  - `jaeger --jahre 2 --seeds 1-3` (ab Phase 1)
- Neue Rechenarbeit mit `leistung` gegen das Budget in [leistung.md](leistung.md) prüfen.
- Neue große Themen (Geruch, Fliegen) erst als ADR klären, dann bauen.

## Phasen

| Phase | Ziel | Was es im Code schon gibt |
|---|---|---|
| 0 Teststand | Mechanik in Sekunden statt Jahren prüfen | `Alone(...)` in `WinterFoodTests.cs` (48×48, Welt leer, ein Tier); keine Schalter für Jahreszeit, Wetter, Fortpflanzung |
| 1 Diagnose | Wo reißt die Nahrungskette der Jäger ab? | Todesursachen und Geburten je Art im `lauf`; Ereignis-Log `Tiere`; keine Zähler für Sichtungen, Jagdversuche, Erfolg |
| 2 Hunger und Sättigung | Plausible Zyklen statt Pendeln | Jagdwert = `Urgency(Hunger)`, ohne Hysterese; Fettreserve (`Reserve`, `reserveDays`); `HuntCooldown` nach Fehlschlag; Förmlinge haben schon einen Bonus für die laufende Handlung (`Commitment`), Tiere nicht |
| 3 Wahrnehmung und Gedächtnis | Sinnvoll handeln mit begrenztem Wissen | Sichtweite je Art (`perception`), Aktivitätszeit (`activity`, `Wakefulness`), Deckung senkt Jagderfolg; Gedächtnis nur für Wasser (`KnownWater`) |
| 4 Wind und Geruch | Geruchsfeld auf dem Sechseck-Raster, vom Wind getragen | Wind je Feld (ADR 0011) ohne Folgen in der Simulation; braucht ADR und Leistungsmessung (Tiere sind schon 51 % der Tickzeit) |
| 5 Arten unterscheiden | Waldkauz hört/sieht, Marder riecht; Fliegen vs. Boden/Baum | Arten als Daten (ADR 0003); Bewegungsmodell „fliegend“ fehlt, braucht ADR |
| 6 Automatisches Balancing | Werte je Lauf überschreiben, Bewertungszahl, Empfindlichkeitsmatrix, CSV, Studien über Nacht | `lauf` mit Seeds und Zuwanderung an/aus; deterministisch (bitgleich) |

### Phase 0: Teststand

Klasse `Auswertung/Teststand` im Kern, Runner-Modus `teststand`:

- Kleine Welt, Tiere/Bewuchs/Wasser geleert, Futter, Wasser und Tiere gezielt gesetzt.
- Schalter in der Simulation: Jahreszeit und Tageszeit festhalten, Wetter aus, Fortpflanzung aus, Zuwanderung aus.
- Szenarien mit Messwerten statt Ja/Nein, z. B.
  - Waldkauz und 20 Feldmäuse: Fänge je Tag, Hungerverlauf, Tage bis satt bzw. bis zum Hungertod.
  - Fuchs bei 5, 10, 20, 40 Feldhasen: ab welcher Beutedichte reicht es?
  - Reh bei abnehmendem Futter: wann zieht es weiter, wann verhungert es?
- Die wichtigsten Ergebnisse zusätzlich als Tests in `sim/Kringelheim.Sim.Tests`.

### Phase 1: Diagnose je Jägerart

Zähler je Art (nur Arten mit `diet.prey`), je Tag gemittelt über die lebenden Tiere:

| Messgröße | Frage | Im Modell |
|---|---|---|
| Beutesichtungen je Tag | Finden sie Nahrung? | Ticks mit `Perception.Prey != null`, neue Sichtungen |
| Jagdversuche je Tag | Entscheiden sie sich zur Jagd? | Wechsel zu `ActionKind.Hunt`, Fangwürfe |
| Erfolgsquote | Gelingen die Versuche? | Fänge / Fangwürfe |
| Nahrungsaufnahme je Tag | Reicht der Ertrag? | Hunger-Einheiten aus Beute (`preyNutrition`) |
| Verbrauch je Tag | Ist der Bedarf zu hoch? | `hungerRate` (Kalendertage) |
| Zeitanteil je Handlung | Bleibt Zeit für Anderes? | Ticks je `ActionKind` |
| Mittlere Sättigung, Reserve | Bauen sie Vorräte auf? | `1 − Hunger`, `Reserve` |

Es gibt kein Energiekonto mit Grundumsatz und Thermoregulation; Hunger-Einheiten sind die Energie im Modell.
Ausgabe als Runner-Modus `jaeger` (Tabelle je Art und Jahreszeit) und im Teststand.
Damit lässt sich trennen: Wahrnehmungsproblem (keine Sichtungen), Entscheidungsproblem (Sichtungen, aber keine
Versuche), Fangproblem (Versuche, aber kein Erfolg) oder Bilanzproblem (Erfolg, aber Ertrag unter Bedarf).

### Phase 2: Hysterese (Vorschlag, Werte vorläufig)

| Sättigung | Verhalten |
|---|---|
| unter 40 % | Nahrungssuche beginnen |
| 40–80 % | Zustand beibehalten |
| über 80 % | Nahrungssuche beenden |
| unter 15 % | Nahrung hat Vorrang |

Danach prüfen, ob ein Fang die nächste Hungerphase überbrückt. Aus den offenen Punkten dazu: Sättigung der Jäger,
Beute nur jagen, wenn hungrig genug, Tragfähigkeit mit Blick auf den Winter.
