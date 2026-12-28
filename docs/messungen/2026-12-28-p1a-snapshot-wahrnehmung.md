# P1a — Wahrnehmung parallel als Snapshot (Option A) (28.12.2026)

Auftrag (P1 des Workerplans): `CreatureSystem` mindestens 20 % und Gesamttick mindestens 10 % schneller
auf der Standardwelt (192×128, Population 1, Seed 1337, Threadlimit 8), Determinismus unabhängig von der
Threadzahl, Performancevergleich ohne Diagnoseinstrumentierung, danach Ökosystem-Untersuchung über
mehrere Seeds. Spielregeln und Balancing wurden nicht geändert.

## Entscheidung: Option A (Snapshot)

Die Analyse ([P1a-Parallelisierbarkeits-Untersuchung](2026-12-28-p1a-wahrnehmung-parallelisierbar.md))
zeigte: eine **bitgleiche** Parallelisierung der Wahrnehmung über Tiere ist unmöglich, weil `Perceive`
Zustand liest, den frühere Tiere im selben Tick ändern (Geruch, Pflanzendichte, Alive-Flag, Aas).
Adrian hat **Option A freigegeben**: Die Wahrnehmung wird zu Tickbeginn für alle Entscheider parallel
vorausberechnet; `Decide`/`Act` bleiben seriell in alter Reihenfolge. Die Verhaltensänderung (Tiere
sehen nicht mehr, was im Tick vorher passiert ist) ist bewusst in Kauf genommen.

Der alte serielle Pfad bleibt Default hinter dem Schalter `CreatureSystem.SnapshotPerception`
(aus = altes Verhalten, unverändert). Förmlinge bleiben am seriellen Pfad (Dorfschronik, geteilte
Scratch-Felder); die Standardwelt hat keine Förmlinge, die Perf-Ziele gelten dort.

## Umsetzung

- `Creature.cs`: Felder `Snapshot` (letzte Wahrnehmung), `HasSnapshot`, `SeenBuffer` (je Tier eine
  wiederverwendete Zeile für die gesehenen Felder — keine laufenden Heap-Allokationen im Messpfad).
- `CreatureSystem.cs`: Schalter `SnapshotPerception`; `PerceiveSnapshot(world, tod)` wird in `Tick`
  nach `RebuildIndex`, `Spoil` und `UpdateDrinkable` aufgerufen — die Weltzustände, die `Perceive`
  liest, sind zu diesem Zeitpunkt fixiert.
- `CreatureSystem.Wahrnehmung.cs`: `PerceiveSnapshot` sammelt die Menge
  (`Alive && nicht Foermling && DecisionCooldown <= 1`, entspricht der alten Entscheider-Bedingung),
  wärmt `CoverMap`/`FoodMap` seriell vor (gemeinsame Caches bleiben seriell; Worker erhalten
  Cache-Treffer, kein verschachteltes `FieldParallel`), verteilt die Tiere über
  `FieldParallel.ForEach`. `PerceiveSnapshotOne` rechnet je Tier in dessen `SeenBuffer` mit
  ThreadStatic-Scratch (`_wOcc`/`_wCov`/`_wWater`).
- `CreatureSystem.Entscheidung.cs`: `Decide` konsumiert den Snapshot
  (`c.HasSnapshot ? c.Snapshot : Perceive(...)`), danach `HasSnapshot = false`. Förmlinge und im Tick
  aufgewachte Tiere (ActHunt setzt `prey.DecisionCooldown = 0`) nehmen live wahr — serieller Pfad,
  Reihenfolge unverändert.
- `CreatureSystem.Gedaechtnis.cs`: unverändert; `RememberWater` liest `SeenPlaces` nur (keine
  Referenz-Speicherung), Puffer-Wiederverwendung ist sicher.
- `CreatureProbe.cs`: threadsicher gemacht (volatile Schalter, `lock` in `End`, `Interlocked.Add` in
  `Count`) — nur für Diagnoseläufe, im Perf-Vergleich ist die Diagnose aus.
- `tools/Kringelheim.Runner/Program.cs`: Schalter `--snapshot` im Modus `leistung`, Rohdatenfeld
  `snapshot_perception`.

## Prüfprotokoll

- `dotnet build sim/Kringelheim.Sim.Tests` und `tools/Kringelheim.Runner -c Release`: 0 Warnungen,
  0 Fehler.
- `dotnet test sim/Kringelheim.Sim.Tests`: **512 bestanden** (505 alte + 7 neue Snapshot-Tests).
- **Determinismus** (`SnapshotPerceptionTests.Snapshot_UnabhaengigVonThreadzahl`): vier Welten
  (128×128 Seed 1337 und 42, 129×97 Seed 7, 192×128 Seed 99), Threadlimit 1 gegen 8, je 250–400 Ticks;
  `World.Checksum` alle 100 Ticks und am Ende der vollständige Schnappschuss (`WorldSnapshot.Dump`,
  deckt auch die von der Checksumme nicht erfassten Arrays ab). **Bitgleich** in allen vier Fällen.
  Der Vergleich ist gegen sich selbst (Snapshot bei Limit 1 gegen Snapshot bei Limit 8); gegen den
  seriellen Pfad weicht die Checksumme bewusst ab (Option A).
- **Ökosystem-Stabilität** (`Snapshot_Oekosystem_BleibtAmLeben`): drei Seeds (1337, 42, 99), 128×128,
  500 Ticks, Snapshot gegen seriellen Pfad: beide Pfade halten die Population am Leben, gleiche
  Größenordnung (Toleranz Faktor 10). Kein Kollaps, keine Explosion.

## Performance (ohne Diagnoseinstrumentierung)

Release, 8 Kerne, Welt 192×128, Seed 1337, 1 Vorlauftag, 4 Messtage (2000 Ticks), je zwei Läufe;
Werte aus `messungen/p1a/vorher-seriell.{md,json}` und `nachher-snapshot.{md,json}`:

| Größe | seriell | Snapshot | Δ |
|---|---:|---:|---|
| Zeit je Tick (gesamt) | 1,770 ms | 1,514 ms | **−14,5 %** (Ziel ≥ 10 % ✓) |
| CreatureSystem | 1,101 ms (62 %) | 0,838 ms (55 %) | **−23,9 %** (Ziel ≥ 20 % ✓) |
| Allokationen je Tick | 17,3 KB | 17,9 KB | +3,6 % (Snapshot-Sammelaufwand) |
| GC-Läufe (Gen 0/1/2) | 5 / 2 / 2 | 5 / 2 / 2 | unverändert |
| Population am Ende | 2004 | 1990 | gleiche Größenordnung |
| Prüfsumme am Ende | `0x179E4B74B7B17895` | `0x9F62D345AAE8D31B` | weicht ab (Option A) |

Die Erstläufe (live, vor dem Speichern) lagen bei 1,782/1,109 ms (seriell) und 1,516/0,845 ms
(Snapshot) — die Reihen sind über Läufe hinweg stabil (< 1 %). Die serielle Endprüfsumme deckt sich
mit der P0-Referenz `0x179E4B74B7B17895`: der alte Pfad ist unverändert.

Beide Zielwerte sind übertroffen; der erwartete Gewinn (CS −30…40 %, Tick −20…28 %) wurde nur
teilweise erreicht, weil `Decide`/`Act`/`UpdateBody` weiter seriell laufen und die restlichen
CreatureSystem-Anteile (Stoffwechsel, Gedächtnis) unverändert sind.

## Thread-Beteiligung (Diagnoselauf, getrennt von der Perf-Messung)

Lauf `messungen/p1a/diagnose-snapshot.json` (`--diagnose --rohdaten`, Snapshot an, 8 Kerne):

- 2000 Runden (eine je Tick), je Runde 8 Threads angefordert; Stücke pro Runde: Median 182
  (Min 139, Max 224) — passend zur Entscheider-Menge (~181).
- 8 verschiedene Threads beteiligt: der rufende Thread rechnet 53.070 Stücke (14,6 %), sieben Helfer
  309.998 Stücke (85,4 %), je Helfer ~44.000 — die Verteilung ist fair, kein Helfer hungert.

## Godot-Spielstart (vor Freigabe)

- **Verdrahtung im Spiel:** `SimulationHost._EnterTree` schaltet `SnapshotPerception` für die
  Spielwelt ein (Default an; Förmlinge bleiben seriell). Vergleichsschalter `--wahrnehmung=seriell`
  (in `Switches.cs` und `docs/bildpruefung.md` eingetragen) stellt für Messungen auf den alten Pfad.
- **Normaler Spielstart:** `Main.tscn` mit `--schnell --tempo=20`, 600 Frames ohne `--messen`,
  Snapshot an — Exit 0, keine Fehler/Ausnahmen in der Konsole (Rohlogs lokal; extrahierte Messzeilen
  in `messungen/p1a/godot/messungen.md`, `*.log` ist per `.gitignore` ausgeschlossen).
- **Headless** (`--headless`, `--messen=5 --schnell --tempo=100`, Dummy-Renderer): seriell
  `Simulation` mittel 16,13 ms/Frame, Snapshot 14,85 ms/Frame (jeweils ~270 Frames, 5 s); Exit 0.
  Headless hat kein echtes Rendering und ist nur ein Funktionstest.
- **Fenster-Messung, Bildzeit und Simulationszeit getrennt** (`--messen=5 --schnell --tempo=20`,
  im Fenster, je 5 Läufe abwechselnd; Messzeilen in `messungen/p1a/godot/messungen.md`, aus den
  Rohlogs `fenster-t20-*.log`):

| Lauf | FPS | Bild ms | Simulation ms |
|---|---:|---:|---:|
| seriell 1 (Ausreißer, GPU-Fremdlast 264 ms) | 7,5 | 133,24 | 14,66 |
| seriell 2 | 107,3 | 9,32 | 3,65 |
| seriell 3 | 104,1 | 9,60 | 3,98 |
| seriell 4 | 116,9 | 8,55 | 2,97 |
| seriell 5 | 118,4 | 8,44 | 2,90 |
| Snapshot 1 | 108,7 | 9,20 | 3,32 |
| Snapshot 2 | 122,2 | 8,19 | 2,42 |
| Snapshot 3 | 125,3 | 7,98 | 2,27 |
| Snapshot 4 | 125,8 | 7,95 | 2,26 |
| Snapshot 5 | 126,7 | 7,89 | 2,21 |

  Letzte drei Paare (ruhige Maschine): Simulation **2,97 → 2,26 ms** (−24 %), Bildzeit
  **8,55 → 7,95 ms** (−7 %), FPS **118 → 126**. Bei `--tempo=100` greift das Frame-Budget
  (10 ms): beide Pfade laufen in den Deckel (15,08 vs. 14,66 ms), dort ist kein Unterschied messbar.
  Die Werte sind Debug-Assemblies aus dem Godot-Editor-Lauf, kein Release; sie zeigen die Wirkung
  im Spielbetrieb, die belastbare Release-Messung steht oben.

## Bekannte Abweichungen (Option A, freigegeben)

- **Wahrnehmungszeitpunkt:** Alle Tiere sehen den Weltzustand zu Tickbeginn, nicht zum eigenen
  Entscheidungszeitpunkt. Tick-Innen-Änderungen (Geruchsausgaben, Fressen, Todesfälle) werden erst im
  nächsten Tick sichtbar. Das ist die freigegebene Verhaltensänderung.
- **Umschau-RNG in `Decide`:** läuft nach der Snapshot-Berechnung und ändert `c.Facing`; der Snapshot
  nutzt damit die Blickrichtung von Tickbeginn. `Act` prüft Ziele und Ressourcen live nach (keine
  doppelte Entnahme, kein mehrfaches Töten), die Abweichung ist tolerabel.
- **Checksummen:** Der Snapshot-Pfad ist deterministisch gegen sich selbst (Threadlimit 1 = 8),
  nicht gegen den alten Pfad. Die alte Prüfsumme gilt nur für den seriellen Pfad.

## Fazit und nächste Schritte

- Die Perf-Ziele sind nachgewiesen (CS −23,9 %, Tick −14,5 %, ohne Diagnoseinstrumentierung),
  Determinismus und Ökosystemstabilität sind gesichert. Das Spiel nutzt den Snapshot-Pfad jetzt
  standardmäßig (`SimulationHost`, Vergleichsschalter `--wahrnehmung=seriell`), der Godot-Spielstart
  ist geprüft; Entscheidung: **übernehmen** (PR nach `main`).
- Förmlinge: bei Weltgrößen mit Förmlingen ist der serielle Wahrnehmungspfad für sie erhalten;
  eine Snapshot-Verteilung für Förmlinge wäre ein Folgeschritt (Dorfschronik muss dann gesichert werden).
- Nächster Hebel laut P0d: `Decide` ohne Wahrnehmung (0,890 − 0,726 ≈ 0,16 ms) und `Act` (0,254 ms)
  sind jetzt die größten CreatureSystem-Posten; weitere Parallelisierung würde dort ansetzen und
  weitere Abweichungen bringen — Rücksprache nötig.