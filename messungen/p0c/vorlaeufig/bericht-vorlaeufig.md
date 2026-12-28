# P0c — Vorläufige Auswertung der Benchmarkmatrix (Zwischenstand)

**Datenstand:** 109 von 125 Messläufen, 0 von 25 Diagnoseläufen (Rohdaten `messungen/p0c/runs/*.json`).
Vollständige Messreihen (5 Wiederholungen je Limit): 64×64, 128×128, 192×128, 256×256.
**Unvollständig:** 512×512 mit 9 von 25 Läufen (k1 1/5, k2 2/5, k4 2/5, k8 2/5, k16 2/5); Diagnoseläufe fehlen noch für alle Karten.
Alle Angaben sind vorläufig; der Serienlauf läuft unverändert weiter.

> **Warnung zur Belastbarkeit:** Während der Prüfung um ca. 20:26 lief auf demselben Rechner `llama-server`
> (LM Studio) und verbrauchte etwa 50 % aller 16 logischen Prozessoren. Die 512×512-Läufe der 2. Wiederholung
> waren dadurch durchweg langsamer (Vorlauf 35–37 s statt 18–21 s, `CreatureSystem` 40–61 ms statt 27–32 ms),
> obwohl `CreatureSystem` nacheinander rechnet. Die 512×512-Zahlen sind deshalb **nicht belastbar** und müssen
> nach sauberem Lauf wiederholt werden. Die Karten 128×128 bis 256×256 zeigen enge Spannen (1–3 % um den Median)
> und liegen im Bereich der früheren Basis (192×128 k1 2,86 ms, k4 1,77 ms); 64×64 streut 10–28 % um Mediane
> unter 1 ms (absolut höchstens 0,21 ms).

Grundlage: Seed 1337, ein Vorlauftag, vier Messtage, 5 Wiederholungen je Kombination, frischer Prozess je Lauf,
Limits 1, 2, 4, 8, 16 (alle ≤ 16 Prozessoren). Median der Laufmittel; Spannweite = Minimum–Maximum der Laufmittel.

## Kennzahlen je Karte

| Karte | Messläufe | Diagnoseläufe | Stand | schnellstes Limit | Median ms/Tick | Beschleunigung | Effizienz ggü. Limit | max. Ticks/s | flüssiges Tempo |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|
| 64×64 | 25/25 | 0/5 | Messläufe vollständig | 8 | 0,5825 | 1,33× | 16,6 % | 1717 | x103,0 |
| 128×128 | 25/25 | 0/5 | Messläufe vollständig | 4 | 1,2040 | 1,60× | 40,1 % | 831 | x49,8 |
| 192×128 | 25/25 | 0/5 | Messläufe vollständig | 8 | 1,7320 | 1,65× | 20,6 % | 577 | x34,6 |
| 256×256 | 25/25 | 0/5 | Messläufe vollständig | 8 | 4,3396 | 1,70× | 21,2 % | 230 | x13,8 |
| 512×512 | 9/25 | 0/5 | **unvollständig, gestört** | (2) | (46,6538) | (1,04×) | (51,8 %) | (21) | (x1,3) |

- **Beschleunigung** = Median der Laufmittel bei Limit 1 ÷ Median bei Limit N.
- **Effizienz ggü. Limit** = Beschleunigung ÷ Threadlimit (100 % = lineare Skalierung mit allen angeforderten Threads;
  tatsächlich tätige Threads können darunterliegen, siehe ausstehende Diagnoseläufe).
- **max. Ticks/s** = 1000 ÷ Median ms/Tick (nur Simulationskern, ohne Darstellung).
- **flüssiges Tempo** = Median der Runner-Angabe `max_smooth_speed` (Tempo, dessen Tickzeit im 0,600-ms-Budget bei x100 bleibt).
- Werte in Klammern bei 512×512: vorläufig und durch Fremdlast verfälscht.

## Tickzeit, Beschleunigung und Effizienz je Karte und Limit

| Karte | Limit | Läufe | Median ms/Tick | Spannweite ms/Tick | Beschleunigung | Effizienz | max. Ticks/s | flüssiges Tempo |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 64×64 | 1 | 5 | 0,7731 | 0,6484–0,8617 | 1,00× | 100,0 % | 1293 | x77,6 |
| 64×64 | 2 | 5 | 0,6267 | 0,5918–0,6545 | 1,23× | 61,7 % | 1596 | x95,7 |
| 64×64 | 4 | 5 | 0,6248 | 0,4906–0,6538 | 1,24× | 30,9 % | 1600 | x96,0 |
| 64×64 | 8 | 5 | 0,5825 | 0,4627–0,6243 | 1,33× | 16,6 % | 1717 | x103,0 |
| 64×64 | 16 | 5 | 0,6451 | 0,5160–0,6979 | 1,20× | 7,5 % | 1550 | x93,0 |
| 128×128 | 1 | 5 | 1,9289 | 1,9168–1,9485 | 1,00× | 100,0 % | 518 | x31,1 |
| 128×128 | 2 | 5 | 1,4290 | 1,4201–1,4763 | 1,35× | 67,5 % | 700 | x42,0 |
| 128×128 | 4 | 5 | 1,2040 | 1,1896–1,2227 | 1,60× | 40,1 % | 831 | x49,8 |
| 128×128 | 8 | 5 | 1,2320 | 1,2158–1,2415 | 1,57× | 19,6 % | 812 | x48,7 |
| 128×128 | 16 | 5 | 1,3626 | 1,3520–1,4157 | 1,42× | 8,8 % | 734 | x44,0 |
| 192×128 | 1 | 5 | 2,8587 | 2,7903–2,9208 | 1,00× | 100,0 % | 350 | x21,0 |
| 192×128 | 2 | 5 | 2,1105 | 2,0692–2,1900 | 1,35× | 67,7 % | 474 | x28,4 |
| 192×128 | 4 | 5 | 1,7664 | 1,7370–1,9039 | 1,62× | 40,5 % | 566 | x34,0 |
| 192×128 | 8 | 5 | 1,7320 | 1,7187–1,7754 | 1,65× | 20,6 % | 577 | x34,6 |
| 192×128 | 16 | 5 | 1,8495 | 1,8223–1,9014 | 1,55× | 9,7 % | 541 | x32,4 |
| 256×256 | 1 | 5 | 7,3685 | 7,2597–7,3965 | 1,00× | 100,0 % | 136 | x8,1 |
| 256×256 | 2 | 5 | 5,5539 | 5,4878–5,6204 | 1,33× | 66,3 % | 180 | x10,8 |
| 256×256 | 4 | 5 | 4,5740 | 4,5389–4,6351 | 1,61× | 40,3 % | 219 | x13,1 |
| 256×256 | 8 | 5 | 4,3396 | 4,3092–4,3514 | 1,70× | 21,2 % | 230 | x13,8 |
| 256×256 | 16 | 5 | 4,5930 | 4,5574–4,6128 | 1,60× | 10,0 % | 218 | x13,1 |
| 512×512 *(vorläufig)* | 1 | 1 | 48,3150 | – | 1,00× | 100,0 % | 21 | x1,2 |
| 512×512 *(vorläufig)* | 2 | 2 | 46,6538 | 39,1696–54,1379 | 1,04× | 51,8 % | 21 | x1,3 |
| 512×512 *(vorläufig)* | 4 | 2 | 55,8712 | 39,8205–71,9220 | 0,86× | 21,6 % | 18 | x1,2 |
| 512×512 *(vorläufig)* | 8 | 2 | 53,1722 | 37,2140–69,1305 | 0,91× | 11,4 % | 19 | x1,2 |
| 512×512 *(vorläufig)* | 16 | 2 | 48,9319 | 39,3493–58,5144 | 0,99× | 6,2 % | 20 | x1,3 |

## Die fünf teuersten Subsysteme je Karte

Jeweils beim schnellsten gemessenen Limit (Median über die Wiederholungen). Anteil = `share_of_tick_time`, also Anteil an
der gesamten Tickzeit einschließlich Zeit außerhalb der Systeme. Beschleunigung des Systems von Limit 1 auf das schnellste Limit.

| Karte | # | System | ms/Tick | Anteil Tickzeit | Beschl. k1 → schnellstes Limit |
|---|---:|---|---:|---:|---:|
| 64×64 (k8) | 1 | CreatureSystem | 0,2461 | 44,0 % | 1,52× |
| 64×64 (k8) | 2 | HydrologySystem | 0,1246 | 21,8 % | 1,08× |
| 64×64 (k8) | 3 | ScentSystem | 0,0478 | 9,3 % | 1,48× |
| 64×64 (k8) | 4 | MoistureSystem | 0,0341 | 7,0 % | 1,42× |
| 64×64 (k8) | 5 | TemperatureSystem | 0,0382 | 6,4 % | 0,75× |
| 128×128 (k4) | 1 | CreatureSystem | 0,6862 | 57,1 % | 1,11× |
| 128×128 (k4) | 2 | HydrologySystem | 0,1961 | 16,3 % | 2,25× |
| 128×128 (k4) | 3 | VegetationSystem | 0,0697 | 5,8 % | 2,92× |
| 128×128 (k4) | 4 | ScentSystem | 0,0674 | 5,6 % | 3,36× |
| 128×128 (k4) | 5 | TemperatureSystem | 0,0641 | 5,3 % | 0,89× |
| 192×128 (k8) | 1 | CreatureSystem | 1,0529 | 60,7 % | 1,06× |
| 192×128 (k8) | 2 | HydrologySystem | 0,2612 | 15,0 % | 2,67× |
| 192×128 (k8) | 3 | TemperatureSystem | 0,1043 | 6,0 % | 0,82× |
| 192×128 (k8) | 4 | VegetationSystem | 0,0785 | 4,5 % | 3,88× |
| 192×128 (k8) | 5 | ScentSystem | 0,0769 | 4,4 % | 4,25× |
| 256×256 (k8) | 1 | CreatureSystem | 2,7290 | 62,8 % | 1,12× |
| 256×256 (k8) | 2 | HydrologySystem | 0,5563 | 12,8 % | 2,97× |
| 256×256 (k8) | 3 | TemperatureSystem | 0,2730 | 6,3 % | 0,83× |
| 256×256 (k8) | 4 | VegetationSystem | 0,1782 | 4,1 % | 3,97× |
| 256×256 (k8) | 5 | ScentSystem | 0,1742 | 4,0 % | 4,87× |
| 512×512 *(vorläufig, k2)* | 1 | CreatureSystem | 33,6424 | 71,6 % | 0,82× (gestört) |
| 512×512 *(vorläufig, k2)* | 2 | HydrologySystem | 5,1358 | 11,2 % | 1,59× |
| 512×512 *(vorläufig, k2)* | 3 | VegetationSystem | 1,9988 | 4,4 % | 1,86× |
| 512×512 *(vorläufig, k2)* | 4 | ScentSystem | 1,8936 | 4,1 % | 1,89× |
| 512×512 *(vorläufig, k2)* | 5 | MoistureSystem | 1,5610 | 3,4 % | 1,60× |

Die Summe der fünf teuersten Systeme beträgt 88,5 % (64×64), 90,2 % (128×128), 90,6 % (192×128), 90,1 % (256×256)
und 94,7 % (512×512) der Tickzeit. Kein anderes System erreicht auf den vollständigen Karten mehr als 3 % (Erosion,
Fische, Wind); die Systemzeiten decken zusammen 99,7–100,2 % der Tickzeit ab (Messaufwand der Systemzeitnahme also vernachlässigbar).

## Optimale Threadanzahl je Weltgröße

| Karte | Messläufe | schnellstes Limit | Nächstbester Median | Einordnung |
|---|---:|---:|---|---|
| 64×64 | 25/25 | 8 (0,5825 ms) | k2 0,6267 / k4 0,6248 (je +7,6 %) | Unterschiede liegen in der Streuung (10–28 %); praktisch kein Gewinn über 2 Threads. Laut Code höchstens 2 Teilnehmer je `For`-Runde (4.096 Felder ÷ Mindeststück 2.048). |
| 128×128 | 25/25 | 4 (1,2040 ms) | k8 1,2320 (+2,3 %), k16 1,3626 (+13,2 %) | 4 Threads klar sinnvoll; mehr schadet. |
| 192×128 (Standard) | 25/25 | 8 (1,7320 ms) | k4 1,7664 (+2,0 %, Spanne bei k4 bis 1,9039) | 4 und 8 gleichwertig (Unterschied innerhalb der Streuung); 16 schlechter (+6,8 %). |
| 256×256 | 25/25 | 8 (4,3396 ms) | k4 4,5740 (+5,4 %), k16 4,5930 (+5,8 %) | 8 Threads; ab 4 nur noch flacher Gewinn, 16 wieder schlechter. |
| 512×512 | 9/25 | vorläufig 2 (46,65 ms) | nicht belastbar | **offen**; wegen Fremdlast und fehlender Wiederholungen kein optimales Limit bestimmbar. |

## Maximal erreichbare Simulationsgeschwindigkeit

| Karte | schnellstes Limit | Median ms/Tick | max. Ticks/s | flüssiges Tempo | Faktor über dem 0,600-ms-Budget |
|---|---:|---:|---:|---:|---:|
| 64×64 | 8 | 0,5825 | 1717 | x103,0 | 0,97× (im Budget) |
| 128×128 | 4 | 1,2040 | 831 | x49,8 | 2,0× |
| 192×128 | 8 | 1,7320 | 577 | x34,6 | 2,9× |
| 256×256 | 8 | 4,3396 | 230 | x13,8 | 7,2× |
| 512×512 *(vorläufig)* | (2) | (46,6538) | (21) | (x1,3) | (77,8×) |

Das Tempo ×100 verlangt höchstens 0,600 ms je Tick. Auf der Standardwelt 192×128 bleibt es bei bestenfalls x34,6
(4 und 8 Threads praktisch gleich: x34,0 bzw. x34,6). Das ist eine Aussage über den Simulationskern ohne Darstellung,
kein Nachweis einer flüssigen Bildrate im Spiel.

## Auffälligkeiten und mögliche Flaschenhälse

1. **Unvollständige Messreihen:** 512×512 hat erst 9 von 25 Messläufen (k1 1/5, k2 2/5, k4 2/5, k8 2/5, k16 2/5);
   Diagnoseläufe fehlen für alle Karten (0/25). Die 512×512-Zeilen sind vorläufig.
2. **Fremdlast durch `llama-server` (LM Studio):** Bei der Prüfung um 20:26 nahm der Prozess etwa 50 % aller 16 logischen
   Prozessoren. Die 512×512-Läufe der 2. Wiederholung waren durchweg ~1,5× langsamer als die der 1. (Vorlauf 35–37 s statt
   18–21 s; `CreatureSystem` 40–61 ms statt 27–32 ms). Da `CreatureSystem` nacheinander rechnet, kann das nicht am
   Threadlimit liegen, sondern an Fremdlast, Taktabfall oder thermischer Drosselung. Die 512×512-Daten sind unbrauchbar,
   bis der Serienlauf sauber wiederholt ist. Die vollständigen Karten 128–256 weisen enge Spannen (1–3 %) auf.
3. **Sättigung früh, 16 Threads schaden:** Maximale Beschleunigung 1,60–1,70× (128–256). Effizienz: 2 Threads 62–68 %,
   4 Threads 31–40 %, 8 Threads 11–21 %, 16 Threads 6–10 % (64×64: 62/31/17/8 %). Limit 16 ist auf allen vier
   vollständigen Karten langsamer als Limit 8 (64×64 +10,7 %, 128×128 +10,6 %, 192×128 +6,8 %, 256×256 +5,8 %).
   16 logische Prozessoren sind 8 physische Kerne mit SMT; vermutlich Konkurrenz um Kerne und Speicherbandbreite plus
   fester Anteil nacheinander gerechneter Arbeit. Ursache im Detail offen (Diagnoseläufe).
4. **Wichtigster Flaschenhals: `CreatureSystem` rechnet nacheinander und wächst mit.** Auf 192×128: 1,116 ms bei Limit 1
   (39,5 % der Tickzeit) → 1,034 ms bei k4 (58,4 %) → 1,053 ms bei k8 (60,7 %) → 1,100 ms bei k16 (59,5 %). Es wird
   also kaum schneller (1,06–1,11×) und bestimmt bei mittleren und großen Karten 57–63 % der Tickzeit bei bestem Limit
   (128×128 57,1 %, 192×128 60,7 %, 256×256 62,8 %). Gemeinsam mit den übrigen nacheinander rechnenden Systemen
   (Temperatur, Erosion, Wind, Wetter u. a.) ergibt sich auf 192×128 bei Limit 1 ein sequenzieller Anteil von rund 44 %;
   daraus folgt eine Obergrenze von etwa 2,2–2,3×, egal wie viele Threads man einsetzt. Gemessen sind 1,65×.
5. **`TemperatureSystem` und `ErosionSystem` werden mit mehr Threads langsamer**, obwohl beide keine Feldschleife
   parallelisieren: 192×128 Temperatur 0,085 ms (k1) → 0,104 ms (k8, +22 %) → 0,104 ms (k16); 256×256 0,227 → 0,273 ms
   (+20 %). Erosion 192×128 0,047 → 0,057 ms (+22 %). Weil die Systeme selbst nicht parallel rechnen, liegt der Verdacht
   auf Konkurrenz um Speicherbandbreite/Cache oder SMT-Effekten durch die parallel arbeitenden Systeme nahe; **belegt ist das nicht**.
6. **Die parallelen Systeme skalieren, aber unter linear und ab 8 Threads nicht weiter:**
   - HydrologySystem 192×128: 0,697 (k1) → 0,416 (k2) → 0,264 (k4) → 0,261 (k8) → 0,289 ms (k16); bestes Ergebnis 2,67× bei k8, k4 praktisch gleich.
   - VegetationSystem 192×128: 0,304 → 0,101 (k4) → 0,079 (k8) → 0,098 (k16); 3,9× bei k8.
   - ScentSystem 192×128: 0,327 → 0,097 (k4) → 0,077 (k8) → 0,075 (k16); 4,3× bei k8.
   - MoistureSystem 192×128: 0,220 → 0,081 (k4) → 0,060 (k8) → 0,067 (k16); 3,7× bei k8.
   Mögliche Ursachen sind die Aufteilungsgrenze von 2.048 Feldern je Arbeitspaket (`For`: 192×128 = 24.576 Felder →
   höchstens 12 Pakete je Runde; 128×128 = 8; 64×64 = 2), Runden- und Synchronisationsaufwand des Workerpools und
   Konkurrenz mit den sequenziellen Systemen. **Offen**, die Diagnoseläufe (Teilnehmer je Runde, Pakete, Thread-IDs)
   fehlen noch.
7. **Allokationen und GC wachsen mit der Karte:** 4,3 KB/Tick (64×64), 12,2 KB (128×128), 17,3 KB (192×128),
   36,9 KB (256×256), 188,1 KB/Tick (512×512). Auf 512×512 summiert sich das je Lauf (inklusive Vorlauf) auf viele
   Gen0-Sammlungen (Median 46 Gen0, 15 Gen1, 1 Gen2 bei k1; bis 54/30/3 bei k16) – ein sekundärer Flaschenhals für
   große Karten, nicht für die Standardwelt. Die GC-Zahlen sind kumuliert über den gesamten Prozesslauf (inklusive Vorlauf).
8. **Arbeitssatz steigt mit dem Threadlimit:** 192×128 von 72 MB (k1) auf 80 MB (k16), 512×512 von 267 auf 361 MB
   (Spitzenspeicher prozessweit, inklusive Weltaufbau und Vorlauf; 512×512 vorläufig). Das zeigt den Speicherbedarf
   des Pools und der Threads, nicht den des Simulationszustands allein.
9. **64×64 ist sehr verrauscht:** Spannen von 10–28 % um Mediane zwischen 0,58 und 0,77 ms. Die absoluten
   Unterschiede sind klein (≤ 0,10 ms); die „Beschleunigung“ von 1,33× dort ist nicht belastbar. Ursache der Streuung
   offen (kurze Laufzeiten, sub-Millisekunden-Messung, Fremdlast).
10. **Summe der Systemzeiten ≈ Tickzeit:** 96,1–102,1 % über alle Karten/Limits. Die Systemzeitnahme selbst kostet
    also praktisch nichts; fast die gesamte Tickzeit steckt in den Systemen.

### Vorläufige Einordnung der Flaschenhälse

| Rang | Ort | Belegter Anteil / Effekt | Art | Status |
|---|---|---|---|---|
| 1 | CreatureSystem (nacheinander) | 39,5 % bei Limit 1 → 57–63 % bei bestem Limit (128–256); 1,06–1,12× Beschleunigung | sequenzielle Rechenarbeit (Amdahl-Grenze) | **belegt** durch Systemzeiten; innere Aufteilung (Stoffwechsel/Wahrnehmung/Entscheidung) noch offen |
| 2 | Sättigung des Workerpools ab 4–8 Threads, Rückschritt bei 16 | 16 Threads 6–11 % Effizienz, langsamer als 8 | Synchronisation/Konkurrenz um Kerne (SMT), evtl. Aufteilungsgrenze 2.048 | **offen**, Diagnoseläufe ausstehend |
| 3 | Langsame parallele Systeme (Hydrology 2,67×, Vegetation 3,9×, Scent 4,3×) | zusammen 15–26 % der Tickzeit bei bestem Limit | vermutlich Speicherzugriffe/Rundenaufwand, Ursache nicht isoliert | **offen** |
| 4 | Temperatur/Erosion werden mit Threads langsamer | +20–22 % Zeit bei k8 gegenüber k1, obwohl sequenziell | vermutlich Speicherbandbreite/SMT | **offen** |
| 5 | Allokationen/GC auf 512×512 | 188 KB/Tick, 46+ Gen0-Läufe je Lauf | Speicherverwaltung | **belegt** (Größenordnung); Auswirkung auf Tickzeit offen |

Ausgehend davon wäre der erste Optimierungsversuch auf der Standardwelt bei `CreatureSystem` anzusetzen (dort stecken
60 % der Tickzeit), nicht bei der Threadzahl. Das ist eine vorläufige Einordnung solange die Diagnoseläufe fehlen.
