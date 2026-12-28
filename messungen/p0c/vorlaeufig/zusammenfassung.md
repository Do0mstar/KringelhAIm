# P0c Leistungsmatrix — VORLÄUFIGE Auswertung der Rohdaten

Datenstand: **109 Läufe** (109 von 125 Messläufen, 0 von 25 Diagnoseläufen); Rohdaten `F:/Games/AI-ddy/Kringelheim-perf/messungen/p0c/runs`.

> **Unvollständig:** Es fehlen noch Messläufe oder Diagnoseläufe (Liste unter „Unvollständige Messreihen“). Alle Angaben zu diesen Karten beruhen auf dem aktuellen Zwischenstand und sind vorläufig.

Beschleunigung = Median der Laufmittel bei Limit 1 ÷ Median bei Limit N. Spannweite = Minimum und Maximum der Laufmittel über die Wiederholungen. Effizienz = Beschleunigung ÷ Threadlimit (100 % = lineare Skalierung mit allen angeforderten Threads; tatsächlich tätige Threads können darunterliegen). Max. Ticks/s = 1000 ÷ Median ms/Tick. Flüssiges Tempo = Median der Runner-Angabe `max_smooth_speed` (Tempo, dessen Tickzeit im Budget von 0,600 ms bei x100 bleibt).


## Kennzahlen je Karte

| Karte | Messläufe | Diagnoseläufe | Stand | schnellstes Limit | Median ms/Tick | Beschleunigung | Effizienz ggü. Limit | max. Ticks/s | flüssiges Tempo |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|
| 64x64 | 25/25 | 0/5 | vollständig | 8 | 0,5825 | 1,33× | 16,6 % | 1717 | x103,0 |
| 128x128 | 25/25 | 0/5 | vollständig | 4 | 1,2040 | 1,60× | 40,1 % | 831 | x49,8 |
| 192x128 | 25/25 | 0/5 | vollständig | 8 | 1,7320 | 1,65× | 20,6 % | 577 | x34,6 |
| 256x256 | 25/25 | 0/5 | vollständig | 8 | 4,3396 | 1,70× | 21,2 % | 230 | x13,8 |
| 512x512 | 9/25 | 0/5 | unvollständig | 2 | 46,6538 | 1,04× | 51,8 % | 21 | x1,3 |

„Schnellstes Limit“ ist das Limit mit der kleinsten mittleren Tickzeit; bei vorläufigen Karten kann sich das noch ändern.


## Mittlere Tickzeit, Beschleunigung und Effizienz (Messläufe)

| Karte | Limit | Läufe | Median ms/Tick | Spannweite ms/Tick | Beschleunigung | Effizienz | max. Ticks/s | flüssiges Tempo |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 64x64 | 1 | 5 | 0,7731 | 0,6484–0,8617 | 1,00× | 100,0 % | 1293 | x77,6 |
| 64x64 | 2 | 5 | 0,6267 | 0,5918–0,6545 | 1,23× | 61,7 % | 1596 | x95,7 |
| 64x64 | 4 | 5 | 0,6248 | 0,4906–0,6538 | 1,24× | 30,9 % | 1600 | x96,0 |
| 64x64 | 8 | 5 | 0,5825 | 0,4627–0,6243 | 1,33× | 16,6 % | 1717 | x103,0 |
| 64x64 | 16 | 5 | 0,6451 | 0,5160–0,6979 | 1,20× | 7,5 % | 1550 | x93,0 |
| 128x128 | 1 | 5 | 1,9289 | 1,9168–1,9485 | 1,00× | 100,0 % | 518 | x31,1 |
| 128x128 | 2 | 5 | 1,4290 | 1,4201–1,4763 | 1,35× | 67,5 % | 700 | x42,0 |
| 128x128 | 4 | 5 | 1,2040 | 1,1896–1,2227 | 1,60× | 40,1 % | 831 | x49,8 |
| 128x128 | 8 | 5 | 1,2320 | 1,2158–1,2415 | 1,57× | 19,6 % | 812 | x48,7 |
| 128x128 | 16 | 5 | 1,3626 | 1,3520–1,4157 | 1,42× | 8,8 % | 734 | x44,0 |
| 192x128 | 1 | 5 | 2,8587 | 2,7903–2,9208 | 1,00× | 100,0 % | 350 | x21,0 |
| 192x128 | 2 | 5 | 2,1105 | 2,0692–2,1900 | 1,35× | 67,7 % | 474 | x28,4 |
| 192x128 | 4 | 5 | 1,7664 | 1,7370–1,9039 | 1,62× | 40,5 % | 566 | x34,0 |
| 192x128 | 8 | 5 | 1,7320 | 1,7187–1,7754 | 1,65× | 20,6 % | 577 | x34,6 |
| 192x128 | 16 | 5 | 1,8495 | 1,8223–1,9014 | 1,55× | 9,7 % | 541 | x32,4 |
| 256x256 | 1 | 5 | 7,3685 | 7,2597–7,3965 | 1,00× | 100,0 % | 136 | x8,1 |
| 256x256 | 2 | 5 | 5,5539 | 5,4878–5,6204 | 1,33× | 66,3 % | 180 | x10,8 |
| 256x256 | 4 | 5 | 4,5740 | 4,5389–4,6351 | 1,61× | 40,3 % | 219 | x13,1 |
| 256x256 | 8 | 5 | 4,3396 | 4,3092–4,3514 | 1,70× | 21,2 % | 230 | x13,8 |
| 256x256 | 16 | 5 | 4,5930 | 4,5574–4,6128 | 1,60× | 10,0 % | 218 | x13,1 |
| 512x512 | 1 | 1 | 48,3150 | 48,3150–48,3150 | 1,00× | 100,0 % | 21 | x1,2 |
| 512x512 | 2 | 2 | 46,6538 | 39,1696–54,1379 | 1,04× | 51,8 % | 21 | x1,3 |
| 512x512 | 4 | 2 | 55,8712 | 39,8205–71,9220 | 0,86× | 21,6 % | 18 | x1,2 |
| 512x512 | 8 | 2 | 53,1722 | 37,2140–69,1305 | 0,91× | 11,4 % | 19 | x1,2 |
| 512x512 | 16 | 2 | 48,9319 | 39,3493–58,5144 | 0,99× | 6,2 % | 20 | x1,3 |

## Die fünf teuersten Subsysteme je Karte

Jeweils beim schnellsten gemessenen Limit (Median über die Wiederholungen): Anteil an der gesamten Tickzeit (`share_of_tick_time`), Anteil an der Systemsumme und Beschleunigung des Systems von Limit 1 auf das schnellste Limit (nur aussagekräftig, wenn Limit 1 vorhanden ist).


### 64x64 (Limit 8, 5 Läufe, Tickzeit 0,5825 ms)

| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k8 |
|---:|---|---:|---:|---:|---:|
| 1 | CreatureSystem | 0,2461 | 44,0 % | 44,1 % | 1,52× |
| 2 | HydrologySystem | 0,1246 | 21,8 % | 21,8 % | 1,08× |
| 3 | ScentSystem | 0,0478 | 9,3 % | 9,3 % | 1,48× |
| 4 | MoistureSystem | 0,0341 | 7,0 % | 7,0 % | 1,42× |
| 5 | TemperatureSystem | 0,0382 | 6,4 % | 6,4 % | 0,75× |

Summe der fünf: **88,5 %** der Tickzeit.


### 128x128 (Limit 4, 5 Läufe, Tickzeit 1,2040 ms)

| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k4 |
|---:|---|---:|---:|---:|---:|
| 1 | CreatureSystem | 0,6862 | 57,1 % | 57,2 % | 1,11× |
| 2 | HydrologySystem | 0,1961 | 16,3 % | 16,3 % | 2,25× |
| 3 | VegetationSystem | 0,0697 | 5,8 % | 5,8 % | 2,92× |
| 4 | ScentSystem | 0,0674 | 5,6 % | 5,6 % | 3,36× |
| 5 | TemperatureSystem | 0,0641 | 5,3 % | 5,3 % | 0,89× |

Summe der fünf: **90,2 %** der Tickzeit.


### 192x128 (Limit 8, 5 Läufe, Tickzeit 1,7320 ms)

| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k8 |
|---:|---|---:|---:|---:|---:|
| 1 | CreatureSystem | 1,0529 | 60,7 % | 60,7 % | 1,06× |
| 2 | HydrologySystem | 0,2612 | 15,0 % | 15,0 % | 2,67× |
| 3 | TemperatureSystem | 0,1043 | 6,0 % | 6,0 % | 0,82× |
| 4 | VegetationSystem | 0,0785 | 4,5 % | 4,5 % | 3,88× |
| 5 | ScentSystem | 0,0769 | 4,4 % | 4,4 % | 4,25× |

Summe der fünf: **90,6 %** der Tickzeit.


### 256x256 (Limit 8, 5 Läufe, Tickzeit 4,3396 ms)

| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k8 |
|---:|---|---:|---:|---:|---:|
| 1 | CreatureSystem | 2,7290 | 62,8 % | 62,9 % | 1,12× |
| 2 | HydrologySystem | 0,5563 | 12,8 % | 12,8 % | 2,97× |
| 3 | TemperatureSystem | 0,2730 | 6,3 % | 6,3 % | 0,83× |
| 4 | VegetationSystem | 0,1782 | 4,1 % | 4,1 % | 3,97× |
| 5 | ScentSystem | 0,1742 | 4,0 % | 4,0 % | 4,87× |

Summe der fünf: **90,1 %** der Tickzeit.


### 512x512 (Limit 2, 2 Läufe, Tickzeit 46,6538 ms)

| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k2 |
|---:|---|---:|---:|---:|---:|
| 1 | CreatureSystem | 33,6424 | 71,6 % | 71,6 % | 0,82× |
| 2 | HydrologySystem | 5,1358 | 11,2 % | 11,2 % | 1,59× |
| 3 | VegetationSystem | 1,9988 | 4,4 % | 4,4 % | 1,86× |
| 4 | ScentSystem | 1,8936 | 4,1 % | 4,1 % | 1,89× |
| 5 | MoistureSystem | 1,5610 | 3,4 % | 3,4 % | 1,60× |

Summe der fünf: **94,7 %** der Tickzeit.


## Skalierung der teuersten Systeme über die Limits

ms/Tick je System (Median über die Wiederholungen) für die sechs teuersten Systeme der Karte beim schnellsten Limit; letzte Zeile die gesamte Tickzeit. Zeigt, welche Systeme mit mehr Threads schneller werden und welche nicht.


### 64x64

| System | k1 | k2 | k4 | k8 | k16 |
|---|---:|---:|---:|---:|---:|
| CreatureSystem | 0,3733 | 0,2929 | 0,2789 | 0,2461 | 0,2636 |
| HydrologySystem | 0,1340 | 0,1108 | 0,1206 | 0,1246 | 0,1459 |
| ScentSystem | 0,0710 | 0,0493 | 0,0519 | 0,0478 | 0,0550 |
| MoistureSystem | 0,0485 | 0,0423 | 0,0459 | 0,0341 | 0,0388 |
| TemperatureSystem | 0,0286 | 0,0335 | 0,0333 | 0,0382 | 0,0358 |
| VegetationSystem | 0,0722 | 0,0543 | 0,0427 | 0,0244 | 0,0317 |
| **Tick gesamt** | **0,7731** | **0,6267** | **0,6248** | **0,5825** | **0,6451** |

### 128x128

| System | k1 | k2 | k4 | k8 | k16 |
|---|---:|---:|---:|---:|---:|
| CreatureSystem | 0,7592 | 0,7118 | 0,6862 | 0,7290 | 0,7702 |
| HydrologySystem | 0,4408 | 0,2727 | 0,1961 | 0,1952 | 0,2500 |
| VegetationSystem | 0,2038 | 0,1085 | 0,0697 | 0,0579 | 0,0708 |
| ScentSystem | 0,2263 | 0,1165 | 0,0674 | 0,0559 | 0,0627 |
| TemperatureSystem | 0,0569 | 0,0584 | 0,0641 | 0,0751 | 0,0743 |
| MoistureSystem | 0,1510 | 0,0882 | 0,0566 | 0,0464 | 0,0537 |
| **Tick gesamt** | **1,9289** | **1,4290** | **1,2040** | **1,2320** | **1,3626** |

### 192x128

| System | k1 | k2 | k4 | k8 | k16 |
|---|---:|---:|---:|---:|---:|
| CreatureSystem | 1,1164 | 1,0592 | 1,0340 | 1,0529 | 1,0996 |
| HydrologySystem | 0,6967 | 0,4156 | 0,2636 | 0,2612 | 0,2893 |
| TemperatureSystem | 0,0852 | 0,0882 | 0,0911 | 0,1043 | 0,1036 |
| VegetationSystem | 0,3041 | 0,1545 | 0,1009 | 0,0785 | 0,0980 |
| ScentSystem | 0,3269 | 0,1643 | 0,0966 | 0,0769 | 0,0747 |
| MoistureSystem | 0,2201 | 0,1336 | 0,0808 | 0,0600 | 0,0665 |
| **Tick gesamt** | **2,8587** | **2,1105** | **1,7664** | **1,7320** | **1,8495** |

### 256x256

| System | k1 | k2 | k4 | k8 | k16 |
|---|---:|---:|---:|---:|---:|
| CreatureSystem | 3,0627 | 2,8961 | 2,7597 | 2,7290 | 2,8566 |
| HydrologySystem | 1,6547 | 1,0034 | 0,6437 | 0,5563 | 0,5892 |
| TemperatureSystem | 0,2270 | 0,2342 | 0,2468 | 0,2730 | 0,2770 |
| VegetationSystem | 0,7079 | 0,3693 | 0,2370 | 0,1782 | 0,2102 |
| ScentSystem | 0,8479 | 0,4208 | 0,2349 | 0,1742 | 0,1715 |
| MoistureSystem | 0,5285 | 0,3242 | 0,1944 | 0,1501 | 0,1678 |
| **Tick gesamt** | **7,3685** | **5,5539** | **4,5740** | **4,3396** | **4,5930** |

### 512x512

| System | k1 | k2 | k4 | k8 | k16 |
|---|---:|---:|---:|---:|---:|
| CreatureSystem | 27,7285 | 33,6424 | 45,9196 | 45,0539 | 40,9751 |
| HydrologySystem | 8,1620 | 5,1358 | 3,5649 | 2,5989 | 2,4801 |
| VegetationSystem | 3,7144 | 1,9988 | 1,3200 | 1,0600 | 1,1145 |
| ScentSystem | 3,5855 | 1,8936 | 1,2571 | 0,9962 | 0,8743 |
| MoistureSystem | 2,4979 | 1,5610 | 1,0470 | 0,7845 | 0,7567 |
| TemperatureSystem | 0,9957 | 0,9891 | 1,1651 | 1,1239 | 1,2023 |
| **Tick gesamt** | **48,3150** | **46,6538** | **55,8712** | **53,1722** | **48,9319** |

## Diagnoseläufe: Tickzeiten, Aufwand und Beteiligung

| Karte | Limit | ms/Tick (diag) | Median Tick | p95 Tick | max Tick | Aufwand ggü. normal | Threads beteiligt | Aufrufer-Pakete | Helfer-Pakete | Allok. Bytes/Tick | Spitzenspeicher |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|

Der Spitzenspeicher ist prozessweit (`PeakWorkingSet64`) und enthält Weltaufbau und Vorlauf. Die Allokationen im Diagnoselauf enthalten die Diagnoseaufzeichnung. p95 nach Nearest-Rank. Thread-IDs belegen Beteiligung, nicht gleichzeitige Auslastung.


## Weltzustand und Prüfsummen je Karte

| Karte | Läufe | Population Start → Ende | Prüfsumme nach Vorlauf | Prüfsumme Ende |
|---|---:|---|---|---|
| 64x64 | 25 | 353 → 339 | 0x0CE3272D60CD4131 | 0xF0590F772D3894B7 |
| 128x128 | 25 | 1409 → 1345 | 0x6164360D56340844 | 0x67D573D32DB42C64 |
| 192x128 | 25 | 2080 → 2004 | 0x3401D02EEE45B78D | 0x179E4B74B7B17895 |
| 256x256 | 25 | 4680 → 4489 | 0x4D6D4F16644B20AB | 0xD8893A9658D9F8B9 |
| 512x512 | 9 | 24227 → 23016 | 0x0039019CAA7BA271 | 0xC8D5A3B28B7DC99B |

## Systemanteile an der Tickzeit

Anteile am gesamten Tick (`share_of_tick_time`) bei Limit 4; davor je System die ms/Tick bei Limit 1, 4 und 16 (falls vorhanden).


### 192x128

| System | ms/Tick k1 | Anteil k1 | ms/Tick k4 | Anteil k4 | ms/Tick k16 | Anteil k16 |
|---|---:|---:|---:|---:|---:|---:|
| CreatureSystem | 1,1164 | 39,5 % | 1,0340 | 58,4 % | 1,0996 | 59,5 % |
| HydrologySystem | 0,6967 | 24,0 % | 0,2636 | 15,1 % | 0,2893 | 15,7 % |
| VegetationSystem | 0,3041 | 10,6 % | 0,1009 | 5,7 % | 0,0980 | 5,3 % |
| ScentSystem | 0,3269 | 11,4 % | 0,0966 | 5,5 % | 0,0747 | 4,0 % |
| TemperatureSystem | 0,0852 | 3,0 % | 0,0911 | 5,2 % | 0,1036 | 5,5 % |
| MoistureSystem | 0,2201 | 7,7 % | 0,0808 | 4,6 % | 0,0665 | 3,6 % |
| ErosionSystem | 0,0467 | 1,6 % | 0,0457 | 2,6 % | 0,0570 | 3,0 % |
| FishSystem | 0,0524 | 1,9 % | 0,0286 | 1,6 % | 0,0386 | 2,1 % |
| WindSystem | 0,0123 | 0,4 % | 0,0129 | 0,7 % | 0,0139 | 0,8 % |

### 512x512

| System | ms/Tick k1 | Anteil k1 | ms/Tick k4 | Anteil k4 | ms/Tick k16 | Anteil k16 |
|---|---:|---:|---:|---:|---:|---:|
| CreatureSystem | 27,7285 | 57,4 % | 45,9196 | 81,3 % | 40,9751 | 83,5 % |
| HydrologySystem | 8,1620 | 16,9 % | 3,5649 | 6,8 % | 2,4801 | 5,2 % |
| VegetationSystem | 3,7144 | 7,7 % | 1,3200 | 2,5 % | 1,1145 | 2,3 % |
| ScentSystem | 3,5855 | 7,4 % | 1,2571 | 2,3 % | 0,8743 | 1,8 % |
| TemperatureSystem | 0,9957 | 2,1 % | 1,1651 | 2,2 % | 1,2023 | 2,5 % |
| MoistureSystem | 2,4979 | 5,2 % | 1,0470 | 2,0 % | 0,7567 | 1,6 % |
| ErosionSystem | 0,6012 | 1,2 % | 0,8324 | 1,5 % | 0,7664 | 1,6 % |
| FishSystem | 0,7721 | 1,6 % | 0,3643 | 0,7 % | 0,4233 | 0,9 % |
| WindSystem | 0,1995 | 0,4 % | 0,3292 | 0,6 % | 0,2695 | 0,6 % |

## Beteiligung je Schleife (Auszug)


Noch keine Diagnoseläufe vorhanden (Beteiligung je Schleife folgt mit den Diagnoseläufen).


## Unvollständige Messreihen

- Messläufe 512x512: k1 1/5, k2 2/5, k4 2/5, k8 2/5, k16 2/5

## Auffälligkeiten

- Streuung 64x64 k1: 27,6 % um den Median
- Streuung 64x64 k2: 10,0 % um den Median
- Streuung 64x64 k4: 26,1 % um den Median
- Streuung 64x64 k8: 27,8 % um den Median
- Streuung 64x64 k16: 28,2 % um den Median
- Rückschritt 64x64: Limit 16 (0,6451 ms/Tick) langsamer als Limit 8 (0,5825 ms/Tick)
- Rückschritt 128x128: Limit 8 (1,2320 ms/Tick) langsamer als Limit 4 (1,2040 ms/Tick)
- Rückschritt 128x128: Limit 16 (1,3626 ms/Tick) langsamer als Limit 8 (1,2320 ms/Tick)
- Streuung 192x128 k2: 5,7 % um den Median
- Streuung 192x128 k4: 9,4 % um den Median
- Rückschritt 192x128: Limit 16 (1,8495 ms/Tick) langsamer als Limit 8 (1,7320 ms/Tick)
- Rückschritt 256x256: Limit 16 (4,5930 ms/Tick) langsamer als Limit 8 (4,3396 ms/Tick)
- Streuung 512x512 k2: 32,1 % um den Median
- Streuung 512x512 k4: 57,5 % um den Median
- Streuung 512x512 k8: 60,0 % um den Median
- Streuung 512x512 k16: 39,2 % um den Median
- Rückschritt 512x512: Limit 4 (55,8712 ms/Tick) langsamer als Limit 2 (46,6538 ms/Tick)
