# Leistungsbudget

## Ziel

Tempo **x100 läuft flüssig auf der 192×128-Welt** (bis 06.12.2026: 96×96-Insel), auch nachdem in Meilenstein 2 die Förmlinge dazukommen.

- Der Kern tickt 10-mal je Sekunde. Bei x100 sind das 1000 Ticks je Sekunde, also 1 ms je Tick.
- Davon darf die Simulation höchstens **60 % (0,6 ms je Tick)** nutzen; der Rest gehört der Darstellung.
- x10 (0,06 s Spielzeit je Bild) muss immer flüssig sein; x100 ist das Ziel für Meilenstein 2.

## Messen

```
dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4
```

Optionen: `--breite 192 --tiefe 128` (Standard) oder `--groesse 96` für quadratisch, `--seed 1337`, `--tage 4`, `--tempo 100`,
`--kerne N` (Standard: alle; `1` rechnet alles nacheinander), `--ausgabe <datei.md>`,
`--rohdaten <datei.json>` (maschinenlesbare Rohdaten; ohne Angabe neben `--ausgabe` als gleichnamige `.json`),
`--diagnose` (Diagnoselauf: einzelne Tickzeiten und Thread-Beteiligung, siehe unten).
Gemessen wird mit den Demo-Häusern nach einem Tag Vorlauf, Zeit je System über `Simulation.EnableTimings()`.
Werte schwanken je nach Rechner; vergleichen nur auf derselben Maschine.

### Rohdaten (`--rohdaten`)

Die Markdown-Ausgabe bleibt unverändert. Die JSON-Datei (`schema: kringelheim.leistung/1`) enthält dieselben und
zusätzliche Größen mit voller Gleitkommagenauigkeit, unabhängig von der deutschen Zahlenformatierung:

- `config`: Weltgröße, Seed, Tage, Ticks, Tempo, Budget, angefordertes und wirksames Threadlimit, `diagnostic`,
  Betriebssystem, .NET-Version, Prozessorenzahl.
- `world`: Start- und Endpopulation der Messung, `checksum_after_warmup` und `checksum_end` (hex, 16 Stellen),
  Dauer von Weltaufbau und Vorlauf, Spitzenspeicher nach Aufbau und nach Vorlauf. Prüfsummen und Speicherabfragen
  liegen außerhalb der Zeitmessung; `setup_ms`/`warmup_ms` sind nur zur Einordnung.
- `measurement`: `elapsed_ms` und `ms_per_tick` nur über die Messticks, daneben `budget_ratio` und
  `max_smooth_speed`. Mit `--diagnose` zusätzlich `tick_ms` (Anzahl, Mittel, Minimum, Median, p95, p99, Maximum;
  p95/p99 nach Nearest-Rank). Der Messspeicher für die Tickzeiten wird vor dem Lauf reserviert.
- `systems`: je System `ms_per_tick`, `share_of_system_sum` (wie die alte Prozentangabe) und neu
  `share_of_tick_time` (Anteil an der gesamten Tickzeit einschließlich Zeit außerhalb der Systeme).
- `memory`: prozessweit allokierte Bytes gesamt und je Tick (`GC.GetTotalAllocatedBytes`), GC-Läufe je Generation,
  Arbeitssatz zu Beginn und Ende, maximaler Arbeitssatz (`PeakWorkingSet64`, prozessweit und **einschließlich
  Weltaufbau und Vorlauf**) sowie die verwaltete Heapgröße. Im Diagnoselauf enthalten die Allokationen auch die
  Diagnoseaufzeichnung (`diagnostic_allocation_overhead_included`).
- `participation` (nur mit `--diagnose`): je System und Aufrufer die Arbeitsrunden im Messfenster, angeforderte
  Threads, Arbeitspakete gesamt und je Runde (min/Median/max), Teilnehmer je Runde samt Histogramm, Pakete des
  Aufrufers (`caller_packages`) getrennt von den Helfern (`helper_packages`), beteiligte Thread-IDs mit Rolle.
  Ein Arbeitspaket ist ein Stück einer `For`- oder ein Index einer `ForEach`-Runde; auch nacheinander gerechnete
  Runden werden erfasst. **Thread-IDs belegen Beteiligung, nicht gleichzeitige Auslastung.** Die innere Feldschleife
  gibt nichts aus; aufgezeichnet wird nur im Diagnosemodus je Runde am Ende (`FieldParallel.DiagnosticRounds()`).

Messaufwand des Diagnoselaufs gegen den normalen Lauf prüfen: dieselbe Kombination mit und ohne `--diagnose`
laufen lassen und `measurement.ms_per_tick` vergleichen (der Diagnoselauf ist wegen Reservierung, Zeitstempeln je Tick
und Aufzeichnung je Runde etwas langsamer; er dient nicht als Zeitreferenz der Matrix).
Der Serienlauf über die Benchmarkmatrix steht in `tools/leistung/benchmark.ps1`, die Auswertung in
`tools/leistung/auswerten.py`.

## Stand 05.12.2026, nach „Tempo x100 flüssiger“ (Cloud-Rechner, 4 Kerne, .NET 8, Release)

Bodenfeuchte und Pflanzen rechnen jetzt nur jeden 5. Tick, Tiere nutzen eine Nahrungskarte je Art.
Vorher waren es 1,75 ms je Tick (Tiere 0,67, Bewuchs 0,53, Feuchte 0,30).

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,546 | 51 % |
| HydrologySystem | 0,195 | 18 % |
| VegetationSystem | 0,163 | 15 % |
| MoistureSystem | 0,084 | 8 % |
| TemperatureSystem | 0,060 | 6 % |
| ErosionSystem | 0,029 | 3 % |
| übrige | < 0,01 | 0 % |
| **gesamt** | **1,08** | 1,8× über Budget, flüssig bis etwa x56 |

`Simulation.Advance` hat zusätzlich ein Zeitbudget je Bild: Das Bild bleibt flüssig, das erreichte Tempo
liegt dann unter dem Sollwert (Anzeige in der Kopfzeile).

## Stand 06.12.2026, nach „Leistung 192×128“ (Cloud-Rechner, 4 Kerne, .NET 8, Release)

Vorher auf demselben Rechner: **2,56 ms** je Tick (Tiere 1,28, Bewuchs 0,39, Wasser 0,37, Feuchte 0,19, Wetter 0,16),
flüssig bis etwa x23. Jetzt **1,1–1,3 ms** (schwankt je Lauf), flüssig bis etwa x45–50; auf einem Kern 1,8 ms.

| System | ms je Tick (4 Kerne) | ms je Tick (1 Kern) |
|---|---|---|
| CreatureSystem | 0,55–0,64 | 0,58 |
| HydrologySystem | 0,25–0,28 | 0,53 |
| VegetationSystem | 0,10–0,11 | 0,29 |
| TemperatureSystem | 0,08–0,09 | 0,07 |
| MoistureSystem | 0,06–0,07 | 0,17 |
| ErosionSystem | 0,06 | 0,06 |
| WeatherSystem | 0,05 | 0,12 |

**Das Verhalten ist bitgleich:** Prüfsumme (`World.Checksum`) nach 30 Tagen identisch zum alten Stand, Langzeitlauf
(3 Jahre, Seeds 1–3) Zeile für Zeile gleich. Test `MehrereKerne_RechnenBitgleichZuEinemKern` sichert das ab.

Was geändert wurde:

- **Teure Nachschlagungen:** Arten sind Records; als Wörterbuch-Schlüssel hashte jeder Zugriff alle Felder samt
  Listen (allein 17 % der Zeit). Jetzt Schlüssel nach Referenz. `HexCoord.SpiralOffsets` las unter einer Sperre (21 %).
- **Wahrnehmung der Tiere:** Spirale gleich als Rasterversatz (`HexCoord.SpiralSteps`), Feldbelegung als Merker
  (`CreatureState.At`), Paarungszeit einmal je Suche.
- **Feldschleifen auf mehreren Kernen** (`Core/FieldParallel`): Wasserfluss, Bodenfeuchte, Bewuchs (je Art),
  Nahrungskarten, Trinkstellen. Regel: jedes Feld schreibt nur seine eigenen Werte. Wasser und Feuchte
  tauschten bisher paarweise aus (schreibt beim Nachbarn); jetzt sammelt jedes Feld seine Zuflüsse in derselben
  Reihenfolge wie die alte Schleife (`TerrainGrid.GatherOrder`), darum bleiben auch die Rundungen gleich.
  Eigene Helfer-Threads statt `Parallel.For`: dessen Aufwecken kostete je Aufruf 50–75 µs, mehr als manche Schleife.
  Die Helfer warten nach jeder Arbeit 0,25 ms aktiv und schlafen dann.
- Wasser rechnet auf einem Kern etwas langsamer als vorher (0,53 statt 0,37 ms), weil Abgeben und Sammeln
  getrennt laufen; ab zwei Kernen ist es schneller.

## Was naheliegt (noch nicht umgesetzt)

- **Tiere** sind jetzt die Hälfte und laufen nacheinander (jedes Tier sieht, was die vorigen im selben Tick getan
  haben). Bitgleich ist dort kaum noch etwas zu holen. Weiter ginge es nur mit kleinen Verhaltensänderungen, z. B.
  alle Wahrnehmungen eines Ticks parallel vorab rechnen (Tiere sähen dann den Stand vom Tickbeginn) oder seltener
  entscheiden. Vorher und nachher mit `lauf` vergleichen.
- Das neue `WindSystem` (aus PR 4) kostet nur 0,02 ms je Tick und bleibt darum auf einem Kern.
- **Wasser** wie Feuchte und Bewuchs gestaffelt rechnen (ändert die Ergebnisse leicht, mit `lauf` vergleichen).

## Darstellung: Stand 11.12.2026, nach „Grafik-Probe schneller“ (Adrians PC, RTX 4060, Debug-Build, 1280×720, ohne VSync)

Gemessen mit dem Spiel selbst: `Main.tscn -- --messen=10 …` läuft 3 s an, misst 10 s und schreibt eine Zeile
`MESSUNG …` (mittlere Bildrate, langsamstes Prozent, GPU-Zeit, Draw Calls, Dreiecke) plus die teuersten Abschnitte
(`MESSUNG-ABSCHNITT …`, über `PerfProbe.Time`). Weitere Schalter: `--zoom=60` (Bildhöhe in Einheiten, Standard 28,
`--nah` = 9), `--tempo=20`, `--ohne-modelle` (nur Grundformen), `--messbild=<pfad.png>` (Bild vom letzten Frame,
mit `--fps` samt Bildrate). Alle Läufe mit `--uhr=12`, Seed 1337, Welt 192×128.

| Ansicht | vorher ohne Modelle (main) | vorher mit Modellen (d6d265c) | nachher mit Modellen | nachher ohne Modelle |
|---|---|---|---|---|
| nah (`--nah`) | 77 FPS | 8,7 FPS | **325 FPS** | 500 FPS |
| weit (Standard) | 74 FPS | 8,9 FPS | **179 FPS** | 403 FPS |
| sehr weit (`--zoom=60`) | 67 FPS | 7,5 FPS | **113 FPS** | 323 FPS |
| weit, Tempo x20 | 77 FPS (1 %: 13) | 8,8 FPS | **171 FPS (1 %: 91)** | 314 FPS (1 %: 102) |
| Dreiecke je Bild (weit) | 60 Mio. | 471 Mio. | 1,3 Mio. | 2,1 Mio. |

Ursache: Jede Baumart war **eine** MultiMesh über die ganze Welt mit festen 3 Plätzen je Feld (rund 74 000 Plätze je
Art); leere Plätze waren nur auf Größe 0 gesetzt und liefen trotzdem durch die GPU, samt Schattenkarte, ohne dass
Godot etwas wegschneiden konnte. Mit dem Laubbaum-Modell (1366 Dreiecke statt der Kugelkrone) wurden daraus
471 Mio. Dreiecke je Bild.

Was geändert wurde:

- **Bäume in Kacheln** zu 16×16 Feldern (VegetationView), je Kachel, Art und Bauteil eine MultiMesh mit fester
  Begrenzung: Kacheln außerhalb von Bild und Schattenkarte fallen weg, und es stehen nur Bäume darin, die es gibt
  (`VisibleInstanceCount`). Instanzdaten als ein Block (`MultiMesh.Buffer`).
- **Mesh-LOD** für alle Modelle (`ModelLibrary.WithLods`, `ImporterMesh.GenerateLods`): Kleine oder ferne Kacheln
  zeichnen vereinfachte Stufen. Tiere teilen sich je Art eine große MultiMesh, dort greift die Stufenwahl nicht:
  feste vereinfachte Fassung (`ModelLibrary.Simplified`, Mäuse höchstens ~300, andere ~1200 Dreiecke).
- **Ruckler bei hohem Tempo:** Bäume frischen ihre Kacheln über zehn Bilder verteilt auf (vorher 16 ms am Stück),
  die Bodenfarben rechnen auf allen Kernen und laden nur noch den Farbpuffer hoch (34 ms → 3 ms).

Noch offen: Die Simulation selbst braucht in einzelnen Bildern bis 25–35 ms (Mittel 1,5–2 ms), das ist jetzt der
größte Ruckler bei Tempo x20. Ursache noch nicht gesucht (vermutlich ein System, das einmal am Tag rechnet);
`leistung` im Runner zeigt nur Mittelwerte. Die Messwerte schwanken je Lauf um 10–20 %, wenn der Rechner nebenbei
arbeitet.

## Stand 15.12.2026: Jäger-Zähler und reparierter Pool (Adrians PC, 16 Kerne)

`leistung --tage 4`, fünf Läufe abwechselnd: vorher im Mittel 1,32 ms je Tick (1,26–1,38), nachher 1,26 ms (1,18–1,30).
Der Unterschied liegt im Rauschen. Die Zähler (`CreatureSystem.Hunters`) sind im Spiel aus. Nach jeder größeren Änderung
der Mechanik `referenz` laufen lassen, siehe [messungen/referenz](messungen/referenz/README.md).

## Stand 17.12.2026: Phase 4 Geruch (Adrians PC, 16 Kerne)

`leistung --tage 4`, je 3 Läufe: main 1,70 ms → Phase 4 1,89 ms je Tick (+0,18 ms). `ScentSystem` 0,096 ms (alle 10 Ticks,
parallel), dazu Riechen in `CreatureSystem` etwa 0,07 ms. Bildrate ohne Overlay unverändert, Overlay (Taste R) etwa
0,45 ms GPU je Bild. Details: [messungen/2026-12-17-phase4-geruch.md](messungen/2026-12-17-phase4-geruch.md).
Nachtrag 18.12.: Geruchsfeld alle 20 Ticks und Abgabe parallel: `ScentSystem` 0,077 ms, Phase 4 gesamt +0,11 ms
(je 6 Läufe: main 1,82 ms, Phase 4 1,94 ms je Tick).

## Stand 20.12.2026: Phase 5 (Adrians PC, 16 Kerne)

`leistung --tage 4`, je 3 Läufe abwechselnd: main 1,74 ms, Phase 5 1,77 ms je Tick (im Rauschen). Reviermarken kosten in
`ScentSystem` nichts Messbares. Beim Bauen gefunden: Dösende Tiere entschieden in jedem Tick neu (3,2 ms je Tick), behoben.
Bildrate unverändert. Details: [messungen/2026-12-20-phase5.md](messungen/2026-12-20-phase5.md).

## Darstellung: Stand 16.12.2026, Tiere zeichnen (Adrians PC, RTX 4060, Debug-Build, 1280×720, ohne VSync)

`CreatureView` brauchte nach Phase 3 rund 4,5 ms je Bild (vor Phase 3 4,1 ms) für etwa 2300 Tiere, mehr als die Hälfte der
Bildzeit ohne Modelle. Aufgeteilt (Stoppuhr im Zeichenpfad): **1,3 ms** zwei Godot-Aufrufe je Tier
(`SetInstanceTransform`, `SetInstanceColor`), **gut 3 ms** vier Wörterbuch-Zugriffe je Tier mit `CreatureSpecies` als
Schlüssel. `CreatureSpecies` ist ein Record mit rund 30 Feldern (darin weitere Records); Hash und Vergleich gehen über
alle Felder. Phase 3 hat mit `MemoryCapacity` noch einen Record hinzugefügt, daher der Anstieg 4,1 → 4,5 ms. (Die Sim
sucht ihre Arten schon länger nach Verweis, `ReferenceEqualityComparer`.)

Geändert: Arten nach Verweis suchen, die letzte Art merken, je Art einen Zahlenpuffer füllen (16 Zahlen je Tier) und in
einem Aufruf übergeben (`MultiMesh.Buffer`), kein neues Wörterbuch je Bild. Aussehen unverändert (gleiche Lage, Drehung,
Farbe; Bilder `tiere-zeichnen-*.png` neben dem Repo).

Je Stand direkt hintereinander, gleiche Schalter `--beobachter --alles-sichtbar --ohne-hud --nah --uhr=19`:

| Lauf | vorher afcf842: FPS / 1 % / CreatureView | nachher: FPS / 1 % / CreatureView |
|---|---|---|
| ohne Modelle, 3× | 133 / 137 / 135 FPS; 1 %: 112 / 114 / 109; 4,6 / 4,4 / 4,5 ms | **227 / 234 / 226 FPS**; 1 %: 161 / 202 / 184; 1,7 / 1,7 / 1,7 ms |
| ohne Modelle, Tempo x10 | 115 FPS, 1 %: 66, 4,6 ms | **200 FPS**, 1 %: 99, 1,7 ms |
| ohne Modelle, Tempo x100 | 45 FPS, 1 %: 32, 4,7 ms (Sim 13,3 ms) | 53 FPS, 1 %: 41, 1,9 ms (Sim 13,0 ms) |
| ohne Modelle, Tag 40 (Herbst) | 119 FPS, 1 %: 91, 5,6 ms | **217 FPS**, 1 %: 149, 2,1 ms |
| mit Modellen, 2× | 79 / 78 FPS, GPU 12,3 ms, 4,3 ms | 79 / 79 FPS, GPU 12,4 ms, 1,75 ms |

**Wichtig:** Mit Modellen (so, wie das Spiel nach dem Import im Editor aussieht) bremst die Grafikkarte: 12,3 ms je Bild,
die Rechenzeit (jetzt 4,4 statt 7,3 ms) läuft daneben her, die Bildrate bleibt 78 FPS. Probe: alle Tiere als Grundformen,
Bäume als Modelle: GPU 11,3 ms, 86 FPS; alles ohne Modelle (`--ohne-modelle`): GPU 2,9 ms, 236 FPS. **Die Baummodelle
kosten rund 8 ms GPU je Bild**, die Tiermodelle rund 1 ms. Das ist der nächste Hebel für die Bildrate mit Modellen.

Bisherige Bildraten-Messungen in diesem Arbeitsordner (`Kringelheim-arbeit`, damals `Kringelheim-jaeger`, Phasen 1–3) liefen **ohne Modelle**, weil
der Ordner nie im Editor importiert war (`pruefen.ps1 -Importieren` holt das nach). Vergleiche innerhalb einer Phase
bleiben gültig, absolute Werte sind nicht die des Spiels mit Modellen.

Verworfen: nur Tiere im Kamerabild eintragen (Sichtpyramide plus Rand). In der `--nah`-Ansicht lagen 1768 von 2288 Tieren
im Bild; kein messbarer Gewinn (1,70 → 1,68 ms), dafür Gefahr, dass Schatten von Tieren knapp außerhalb fehlen. Der Rest
(1,7 ms) ist Lage (0,8 ms: Mitte von Feld und Vorfeld, Höhe, Bogen) und Drehung (0,5 ms) je Tier, das Hochladen 0,15 ms.

## Freies Bauen (Physikschritt)

Messen mit `--bauphysik=reihe:99 --messen=60`: Die Zeile `MESSUNG-REIHE abschnitte` nennt je Abschnitt des eigenen
Physikschritts Mittel/95 %/Höchstwert, den Abstand der Schritte, die Läufe des Müllsammlers samt Pausen und den Speicher je
Schritt (`Observer.Bauphysik.Leistung.cs`). Achtung: `Performance.Monitor.TimePhysicsProcess` ist **der längste Schritt
der letzten vollen Sekunde**, kein Mittelwert. Eine einzelne Pause des Müllsammlers oder das Setzen kurz vorher bestimmt ihn.

Stand 23.12.2026, 36 Teile, alles schläft: Vorher kamen die Schritte zwar pünktlich alle 8,3 ms, aber der eigene Code legte
24 KB je Schritt an (Randprüfung mit LINQ 12,5 KB, Durchsicht mit 42 Strahlen 7 KB). Der Müllsammler lief in 10 s zehnmal
(einmal Stufe 2) mit 38 ms Pausen und einzelnen Schritten bis 15–19 ms. Danach (Schleifen statt LINQ, Durchsicht nur neu,
wenn sich Stelle, Blick oder ein Teil bewegt): eigener Code 0,17 ms im Mittel, 1,9 ms höchstens; Godots Wert 0,8 ms im
Mittel, 2,2 ms höchstens; der Müllsammler lief dreimal (nur Stufe 0, 14 ms zusammen). Offen: Im Wasserbau-Stand braucht die
Erkennung (`FindSpots`) einmal 82 ms in einem Schritt.

## Laden (Vorlauf)

Stand 23.12.2026, Cloud mit 4 Kernen, Release, Welt 192×128: Der Vorlauf rechnet 60.187 Ticks mit rund 3 ms je Tick, davon
1,9 ms Tiere, die nacheinander rechnen, weil jedes auf die anderen reagiert. Mehr Kerne helfen deshalb kaum (rund 2 sind
ausgelastet). Das Ereignis-Log kostet etwa 6 %.

Weil jedes neue Spiel mit derselben Welt beginnt (`StartWorld`), rechnet `tools/export-windows.sh` sie einmal vorab
(Runner-Modus `startwelt`) und legt sie als `startwelt.bin` in die Datei; der Ladebildschirm lädt sie nur noch
(`WorldSnapshot`). Einmal 235 s rechnen, danach lädt sie in 0,2 s (6 MB). Die exportierte Datei war unter Wine 14 s nach dem Start im Spiel, samt erstem Entpacken von .NET. Geladen und gerechnet laufen bitgleich weiter, auch nach der Ankunft
(`WorldSnapshotTests`, vergleicht jedes Feld). Im Editor liegt keine Startwelt bei, dort wird weiter gerechnet
(`--schnell` für 8 Tage). Das ist kein Spielstand: Die Datei gilt nur für den Programmstand, der sie geschrieben hat.

## Runde am Feuer (Darstellung)

Stand 23.12.2026, Cloud ohne Bild (`--headless`, dort höchstens 145 Bilder je Sekunde), `--lichtung --feuerstelle
--treffpunkt --tag=2 --uhr=20 --nah`: vorher und nachher 145 FPS, langsamstes Prozent 144. Die Bildblasen wurden zuerst im
laufenden Bild gerechnet, das drückte das langsamste Prozent auf 96 bis 109; sie entstehen jetzt im Hintergrund. Auf einer
echten Grafikkarte ist die Runde noch nicht gemessen.

Stand 28.12.2026, altes Lagerfeuer archiviert, Teststand mit frei gebauter Feuerstelle (`--runde --uhr=20 --nah`, ebenfalls
`--headless`): vorher und nachher 145 FPS, langsamstes Prozent 144 bis 145.

Stand 24.12.2026, Beziehungen Schritt 2 mit offenem Beziehungsstern (`--runde --stern=gefuehl --auswahl=foermling`, ebenfalls
`--headless`): vorher und nachher 145 FPS, langsamstes Prozent 144. Mit echter Grafikkarte noch nicht gemessen.

Stand 24.12.2026, Beziehungen Schritt 3, ebenfalls `--headless`: `--runde` wie zuvor 145 FPS, langsamstes Prozent 144. Mitten im
Gespräch (`--gespraech`) im Mittel 145, langsamstes Prozent 121 (dreimal gemessen). Woher die einzelnen langsameren Bilder
kommen, ist nicht untersucht; ein Vergleichswert ohne Gespräche zum selben Zeitpunkt fehlt. Auf einer echten Grafikkarte
noch nicht gemessen.
