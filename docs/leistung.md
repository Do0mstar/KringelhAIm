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
`--kerne N` (Standard: alle; `1` rechnet alles nacheinander), `--ausgabe <datei.md>`.
Gemessen wird mit den Demo-Häusern nach einem Tag Vorlauf, Zeit je System über `Simulation.EnableTimings()`.
Werte schwanken je nach Rechner; vergleichen nur auf derselben Maschine.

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
