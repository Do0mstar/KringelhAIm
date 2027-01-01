# P1a — Kann die Wahrnehmung parallelisiert werden? (28.12.2026)

Auftrag (P1a): Parallelisierbarkeit von `Perceive` und insbesondere `PerceiveSpiral` untersuchen.
Wenn eine bitgleiche Parallelisierung wegen sequenzieller Abhängigkeiten nicht möglich ist, die
Abhängigkeiten dokumentieren und vor einem Architekturumbau Rücksprache halten.

## Kurzergebnis

**Eine bitgleiche Parallelisierung der Wahrnehmung über Tiere ist nicht möglich.** `Perceive` liest
Zustand, den frühere Tiere im selben Tick durch `UpdateBody`/`Act` ändern: Geruch (jede Schritt- und
Marken-Ausgabe), Pflanzendichte (Fressen), Alive-Flag (Tod), Hör-Zustand (`MoveProgress`/`Ran`),
Aas und die Entscheider-Menge. Die Tierschleife bleibt seriell, solange diese Abhängigkeiten
bestehen.

- **Bit-identisch möglich** ist nur eine serialisierte Spiraloptimierung (`PerceiveSpiral` ist
  36,9 % der CreatureSystem-Zeit). Selbst eine Halbierung verfehlt das Ziel „CreatureSystem −20 %".
- **Die Zielwerte** (CreatureSystem ≥ 20 % weniger, Gesamttick ≥ 10 % weniger) erreicht nur eine
  **Snapshot-Architektur** (Wahrnehmung zu Tickbeginn parallel vorausberechnen, `Decide`/`Act`
  seriell). Sie ändert das Verhalten (Tiere verlieren die Tick-Innensicht) und braucht eine
  Freigabe — das ist der vorher zu haltende Rücksprache-Punkt.

## Grundlage: P0d-Messwerte

Lauf `messungen/p0d/runs/192x128-p1-k8.json` (Standardwelt 192×128, Population 1, Seed 1337,
2000 Mess-Ticks, Population 2080 → 2004, 8 Kerne, Diagnose an). Teilezeiten je Tick:

| Teil | ms/Tick | Anteil CreatureSystem | Aufrufe je 2000 Ticks |
|---|---:|---:|---:|
| CreatureSystem.Tick | 1,582 | 100 % | 2000 |
| Decide | 0,890 | 56,3 % | 362.387 |
| — Perceive | 0,726 | 45,9 % | 362.387 |
| — PerceiveSpiral | 0,583 | 36,9 % | 362.387 |
| — PerceiveSmell | 0,043 | 2,7 % | 362.387 |
| Act | 0,254 | 16,0 % | 4.061.108 |
| UpdateBody | 0,096 | 6,1 % | 4.061.109 |
| Graze | 0,086 | 5,4 % | 767.320 |

Serielle Referenz ohne Diagnose: Gesamttick 1,873 ms (P0d `…-ohne-probe`, 8 Kerne); P0c ohne
Diagnose: 1,732 ms Median, CreatureSystem-Anteil 60,7 % ≈ 1,05 ms/Tick.

Pro Tick gemessen: ~181 `Perceive`-Aufrufe (Entscheider), ~129 Spiralen-Zellen je Aufruf,
~35 Tier-Prüfungen je Aufruf, ~384 `Graze`-Aufrufe, ~202 `Mark`-Aufrufe, ~0,06 Todesfälle.

## Was `Perceive` liest und schreibt

| Quelle | Zustand im Tier-Loop | Beleg |
|---|---|---|
| Terrain (Layers, Width, Height, NeighborIndices) | fixiert | Terrain ändert sich erst in Hydrology/Erosion (vorher) |
| Ecology.Temperature, WaterDepth, Snow | fixiert | Temperature/Hydrology/Moisture laufen vorher |
| `_drinkable` (Trinkstellen) | fixiert | wird vor der Schleife aktualisiert (alle 10 Ticks) |
| `creatures.At(j)` — Positionen | **fixiert** | `RebuildIndex` nur zu Tickbeginn; `MoveTo` pflegt den Index nicht |
| `creatures.At(j)` — Live-Flags (`Alive`, `MoveProgress`, `Ran`, `Pen`, `LedBy`, `IsPregnant`, `FatherlessCooldown`) | **änderlich** | `UpdateBody`/`Act` früherer Tiere |
| `world.Scent` (Prey/Threat/Carrion/Mark-Kanäle) | **änderlich** | `MoveTo.EmitGround`, `Mark.EmitMark` |
| `Ecology.Plants` (Dichte) | **änderlich** | `Graze` senkt Dichte |
| `Carcasses.Food` | **änderlich** | `EatCarcass` |
| `c.Places` (eigenes Gedächtnis) | fast fixiert | `RememberKill` früherer Tiere schreibt `Danger`-Orte |
| `timeOfDay`, Season, `world.Tick` | fixiert | — |

Schreibziele von `Perceive`: nur das eigene `Perception`-Objekt `p` und die System-Puffer
`_placeSeen`/`_waterPlaces` (die an `p.SeenPlaces` **aliastiert** werden!), `_occ`/`_cov`.
Kein RNG in `Perceive` (im Code geprüft) — eine Vorausberechnung verbraucht keine Zufallszahlen.

## Konkrete sequenzielle Abhängigkeiten

1. **Geruch.** `MoveTo` gibt bei jedem Schritt Duftspur (`EmitGround`), `Mark` setzt alle
   MarkInterval Stunden eine Marke (`EmitMark`, gemessen ~202/Tick). `Smell`/`ForeignMark` lesen
   das Geruchsfeld live. `ScentSystem` läuft zwar vor `CreatureSystem`, aber die Ausgaben während
   der Schleife sind für spätere Tiere sichtbar. → Ein späteres Tier riecht die Spur eines früheren.
2. **Pflanzendichte.** `Graze` (gemessen ~384/Tick) senkt die Dichte. `FoodMap` wird alle 25 Ticks
   neu berechnet (gemessen 800-mal je 2000 Ticks) und liest die dann aktuelle, teils abgefressene
   Dichte; `FoodOn` (eigenes Feld, in `UpdateMemory`) rechnet exakt und live. → Futterangebot hängt
   davon ab, wer vorher gefressen hat.
3. **Alive-Flag.** `UpdateBody` (Verhungern, Alter) und `ActHunt` (Riss) töten. Ein späteres
   `Perceive` überspringt tote Tiere (`!o.Alive`) — Beute/Gefahr/Druck anders. Gemessen ~0,06
   Todesfälle/Tick; seltener, aber real.
4. **Hör-Zustand.** `MoveTo` setzt `MoveProgress = 0` und `Ran`; das Hör-Prüfen
   (`o.MoveProgress < 1f && dist <= hear * loud`) macht ein Tier, das vorher diesen Tick bewegt hat,
   für spätere Tiere hörbar. Fast jedes bewegte Tier ändert so die Wahrnehmung späterer Tiere.
5. **Aas und Gedächtnis.** `EatCarcass` ändert `Carcasses.Food` (Aas-Sicht); `RememberKill` schreibt
   `Danger`-Orte in andere Tiere.
6. **Entscheider-Menge.** `--c.DecisionCooldown <= 0` entscheidet je Tier; `ActHunt`/`Gehege` setzen
   `prey.DecisionCooldown = 0` mitten in der Schleife. Wer diesen Tick entscheidet, ist daher nicht
   nur der Tick-Beginn-Zustand.
7. **Gemeinsame Puffer (kein Blocker, aber nötig).** `_placeSeen`/`_waterPlaces` werden je Tier
   zurückgesetzt und an `p.SeenPlaces` weitergereicht (ein Array für alle!), `_occ`/`_cov` sind
   Scratch. Bei Parallelbetrieb je Tier/Worker getrennte Puffer nötig — die Werte bleiben gleich.

**Nicht** abhängig: Tier-**Positionen** (Index fixiert — ein Tier sieht andere auf ihren
Tick-Beginn-Positionen, auch wenn sie bereits gezogen sind) und der **Zufall** (`Perceive` ist RNG-frei;
`Decide`/`Act` nutzen `_rng`, bleiben aber seriell in gleicher Reihenfolge).

## Arbeitsaufteilung und Threadbeteiligung (für den Snapshot-Fall)

`FieldParallel.For` teilt **Feldbereiche** (MinChunk 2048) — für die Tierberechnung passt das nicht.
Nötig ist eine Aufteilung **je Tier** (z. B. `FieldParallel.ForEach` über die Entscheider, ~181
Stücke/Tick, oder ein eigener Helfer). Pro Worker eigene `_occ`/`_cov`- und
`placeSeen`/`waterPlaces`-Puffer. Die tatsächliche Beteiligung lässt sich mit dem vorhandenen
`FieldParallel.DiagnosticMode` nachweisen (zeichnet je Runde die IDs der rechnenden Threads).

Rechenlage: ~181 Entscheider × ~3,2 µs Spirale ≈ 0,58 ms/Tick seriell; über 8 Kerne ≈ 0,07–0,12 ms
plus Verteilungsaufwand. `Perceive` gesamt (0,726 ms/Tick mit Diagnose) würde auf ~0,15–0,25 ms
sinken — CreatureSystem −30…40 %, Gesamttick −20…28 %. Das erreicht die Zielwerte.

## Optionen

### A) Snapshot-Architektur (bit-anders, Freigabe nötig)
Zwei Phasen je Tick: (1) `Perceive` für alle Tiere (oder die potentiellen Entscheider) zu
Tickbeginn parallel vorausberechnen, (2) `UpdateBody`/`Decide`/`Act` seriell in alter Reihenfolge,
mit den vorberechneten Wahrnehmungen. RNG-Reihenfolge unverändert (`Perceive` ist RNG-frei).
**Verhaltensänderung:** Tiere reagieren nicht mehr auf Tod, Geräusch, Geruch und abgefressene
Flächen aus demselben Tick — nur auf den Stand zu Tickbeginn. Das ist eine gameplay-seitige
Änderung (Beute-Jagd, Flucht und Fressverhalten werden träger) und muss von Adrian freigegeben
werden, bevor gebaut wird.

### B) Seriellen Spiralen-Loop optimieren (bit-identisch, keine Freigabe)
`PerceiveSpiral` = 36,9 % der CreatureSystem-Zeit (~0,39 ms/Tick ohne Diagnose). Kandidaten:
billigere Deckungs-Akkumulation, frühe Abbrüche, SoA/SIMD für die Zell-Checks. Realistisch 20–40 %
Weniger auf der Spirale → CreatureSystem −7…15 %, Gesamttick −6…13 %. **Verfehlt das Ziel
„CreatureSystem −20 %"** auch im Optimistischen; erreicht nur das Tick-Ziel.

### C) Ring-parallele Spirale innerhalb eines `Perceive` (bit-identisch, lohnt nicht)
Zellen gleicher Entfernung hängen nur von inneren Ringen ab (`occ`/`cov`-Rekursion), also ringsweise
parallelisierbar — aber die „wer zuerst gewinnt"-Felder (`FoodScore`-Gleichstand, `CarcassField`,
`WaterField`, `Threat`, `Prey`, `Mate`) folgen der Spiral-Reihenfolge; ein paralleler Zell-Durchlauf
bricht den Gleichstand. Ein serieller Merge würde die Reihenfolge retten, doch pro Zelle sind nur
~25 ns Arbeit — der Verteilungsaufwand frisst den Gewinn auf ~129 Zellen.

## Empfehlung

1. **B** als sicherer, bit-identischer Schritt bauen und messen (keine Freigabe nötig, serieller
   Referenzpfad bleibt). Erwarteter Gewinn unter den Zielwerten — das wird offen berichtet.
2. **A** nur mit Adrians Freigabe: sie erreicht die Zielwerte, ändert aber das Wahrnehmungsverhalten.
   Vorher Together-Entscheidung, ob die Tick-Innensicht für Tiere gameplay-relevant ist.

Entscheidungsschwelle aus dem Workerplan §7 gilt: Korrektheit hat Vorrang; bei unklarer Aussage
bleibt der bisherige Pfad.