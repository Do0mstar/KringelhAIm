# P0c Leistungsmatrix — vollständige Auswertung der Rohdaten

Datenstand: **150 Läufe** (125 von 125 Messläufen, 25 von 25 Diagnoseläufen); Rohdaten `F:/Games/AI-ddy/Kringelheim-perf/messungen/p0c/runs`.

Beschleunigung = Median der Laufmittel bei Limit 1 ÷ Median bei Limit N. Spannweite = Minimum und Maximum der Laufmittel über die Wiederholungen. Effizienz = Beschleunigung ÷ Threadlimit (100 % = lineare Skalierung mit allen angeforderten Threads; tatsächlich tätige Threads können darunterliegen). Max. Ticks/s = 1000 ÷ Median ms/Tick. Flüssiges Tempo = Median der Runner-Angabe `max_smooth_speed` (Tempo, dessen Tickzeit im Budget von 0,600 ms bei x100 bleibt).


## Kennzahlen je Karte

| Karte | Messläufe | Diagnoseläufe | Stand | schnellstes Limit | Median ms/Tick | Beschleunigung | Effizienz ggü. Limit | max. Ticks/s | flüssiges Tempo |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|
| 64x64 | 25/25 | 5/5 | vollständig | 8 | 0,5825 | 1,33× | 16,6 % | 1717 | x103,0 |
| 128x128 | 25/25 | 5/5 | vollständig | 4 | 1,2040 | 1,60× | 40,1 % | 831 | x49,8 |
| 192x128 | 25/25 | 5/5 | vollständig | 8 | 1,7320 | 1,65× | 20,6 % | 577 | x34,6 |
| 256x256 | 25/25 | 5/5 | vollständig | 8 | 4,3396 | 1,70× | 21,2 % | 230 | x13,8 |
| 512x512 | 25/25 | 5/5 | vollständig | 8 | 37,2140 | 1,35× | 16,9 % | 27 | x1,6 |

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
| 512x512 | 1 | 5 | 50,3716 | 48,3150–54,0321 | 1,00× | 100,0 % | 20 | x1,2 |
| 512x512 | 2 | 5 | 42,7230 | 39,1696–45,3877 | 1,18× | 59,0 % | 23 | x1,4 |
| 512x512 | 4 | 5 | 37,7418 | 36,4180–40,7816 | 1,33× | 33,4 % | 26 | x1,6 |
| 512x512 | 8 | 5 | 37,2140 | 35,7671–39,5326 | 1,35× | 16,9 % | 27 | x1,6 |
| 512x512 | 16 | 5 | 39,3493 | 35,4056–40,9842 | 1,28× | 8,0 % | 25 | x1,5 |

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


### 512x512 (Limit 8, 5 Läufe, Tickzeit 37,2140 ms)

| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k8 |
|---:|---|---:|---:|---:|---:|
| 1 | CreatureSystem | 30,2068 | 81,2 % | 81,2 % | 0,99× |
| 2 | HydrologySystem | 2,2841 | 6,2 % | 6,2 % | 3,66× |
| 3 | TemperatureSystem | 1,0022 | 2,8 % | 2,8 % | 0,99× |
| 4 | VegetationSystem | 0,9211 | 2,5 % | 2,5 % | 4,04× |
| 5 | ScentSystem | 0,8078 | 2,1 % | 2,1 % | 4,55× |

Summe der fünf: **94,8 %** der Tickzeit.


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
| CreatureSystem | 29,8200 | 29,7783 | 29,4061 | 30,2068 | 32,4796 |
| HydrologySystem | 8,3685 | 5,1133 | 3,1511 | 2,2841 | 2,1717 |
| TemperatureSystem | 0,9957 | 0,9846 | 1,0114 | 1,0022 | 0,9964 |
| VegetationSystem | 3,7217 | 1,9195 | 1,2218 | 0,9211 | 1,0001 |
| ScentSystem | 3,6760 | 1,8081 | 1,0193 | 0,8078 | 0,7368 |
| MoistureSystem | 2,4979 | 1,5562 | 0,8926 | 0,6804 | 0,6515 |
| **Tick gesamt** | **50,3716** | **42,7230** | **37,7418** | **37,2140** | **39,3493** |

## Diagnoseläufe: Tickzeiten, Aufwand und Beteiligung

| Karte | Limit | ms/Tick (diag) | Median Tick | p95 Tick | max Tick | Aufwand ggü. normal | Threads beteiligt | Aufrufer-Pakete | Helfer-Pakete | Allok. Bytes/Tick | Spitzenspeicher |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 64x64 | 1 | 0,8599 | 0,6831 | 2,0822 | 8,3257 | +11,2 % | 1 | 12794 | 0 | 4,7 k | 53,3 MB |
| 64x64 | 2 | 0,7124 | 0,5967 | 1,4209 | 6,6579 | +13,7 % | 2 | 25890 | 23874 | 6,2 k | 54,8 MB |
| 64x64 | 4 | 0,8169 | 0,6913 | 1,6879 | 8,3294 | +30,7 % | 4 | 25008 | 24756 | 6,2 k | 54,8 MB |
| 64x64 | 8 | 0,7925 | 0,6455 | 1,7778 | 8,8872 | +36,1 % | 8 | 24054 | 25710 | 6,3 k | 55,0 MB |
| 64x64 | 16 | 0,9904 | 0,8136 | 2,1604 | 7,9750 | +53,5 % | 14 | 25003 | 24761 | 6,3 k | 55,3 MB |
| 128x128 | 1 | 2,5868 | 2,1547 | 5,9844 | 13,1885 | +34,1 % | 1 | 12800 | 0 | 12,5 k | 70,0 MB |
| 128x128 | 2 | 1,9978 | 1,7543 | 3,9839 | 11,9248 | +39,8 % | 2 | 26098 | 23702 | 14,0 k | 68,7 MB |
| 128x128 | 4 | 1,7640 | 1,5873 | 3,3110 | 10,5696 | +46,5 % | 4 | 25531 | 68669 | 14,9 k | 71,7 MB |
| 128x128 | 8 | 1,6819 | 1,5353 | 2,8252 | 11,0567 | +36,5 % | 8 | 27498 | 155502 | 16,1 k | 73,2 MB |
| 128x128 | 16 | 1,9864 | 1,8077 | 3,3727 | 9,6251 | +45,8 % | 14 | 33360 | 149640 | 15,3 k | 73,9 MB |
| 192x128 | 1 | 3,9967 | 3,3436 | 9,5557 | 20,5311 | +39,8 % | 1 | 12800 | 0 | 17,6 k | 72,8 MB |
| 192x128 | 2 | 3,0882 | 2,7315 | 6,4379 | 17,0290 | +46,3 % | 2 | 25593 | 24207 | 19,1 k | 71,9 MB |
| 192x128 | 4 | 2,6943 | 2,4581 | 4,9095 | 14,9924 | +52,5 % | 4 | 24566 | 69634 | 19,9 k | 75,4 MB |
| 192x128 | 8 | 2,6895 | 2,4754 | 4,6179 | 15,3011 | +55,3 % | 8 | 26245 | 156755 | 21,2 k | 77,1 MB |
| 192x128 | 16 | 2,8265 | 2,5968 | 4,7417 | 15,6841 | +52,8 % | 14 | 35220 | 236580 | 21,0 k | 80,1 MB |
| 256x256 | 1 | 10,7415 | 9,1686 | 26,7765 | 58,0400 | +45,8 % | 1 | 12800 | 0 | 37,2 k | 106,8 MB |
| 256x256 | 2 | 8,3997 | 7,6457 | 16,9453 | 41,9126 | +51,2 % | 2 | 24988 | 24812 | 38,7 k | 108,4 MB |
| 256x256 | 4 | 7,3666 | 6,9353 | 12,9517 | 39,1773 | +61,1 % | 4 | 24640 | 69560 | 39,6 k | 113,0 MB |
| 256x256 | 8 | 6,9280 | 6,5753 | 11,2775 | 34,1362 | +59,6 % | 8 | 25098 | 157902 | 41,0 k | 119,7 MB |
| 256x256 | 16 | 7,1000 | 6,6794 | 11,4874 | 39,8845 | +54,6 % | 16 | 32936 | 327664 | 41,1 k | 134,1 MB |
| 512x512 | 1 | 78,9627 | 70,7262 | 146,6559 | 294,9412 | +56,8 % | 1 | 12800 | 0 | 188,5 k | 256,0 MB |
| 512x512 | 2 | 66,1482 | 61,8599 | 104,1052 | 254,9902 | +54,8 % | 2 | 24371 | 25429 | 190,0 k | 274,4 MB |
| 512x512 | 4 | 69,0689 | 66,7025 | 94,6185 | 310,7135 | +83,0 % | 4 | 22564 | 71636 | 190,8 k | 290,3 MB |
| 512x512 | 8 | 65,9988 | 63,8472 | 84,3837 | 269,2793 | +77,3 % | 8 | 22016 | 160984 | 192,4 k | 317,7 MB |
| 512x512 | 16 | 68,2348 | 65,9227 | 89,2138 | 293,1357 | +73,4 % | 16 | 26391 | 334209 | 192,5 k | 374,5 MB |

Der Spitzenspeicher ist prozessweit (`PeakWorkingSet64`) und enthält Weltaufbau und Vorlauf. Die Allokationen im Diagnoselauf enthalten die Diagnoseaufzeichnung. p95 nach Nearest-Rank. Thread-IDs belegen Beteiligung, nicht gleichzeitige Auslastung.


## Weltzustand und Prüfsummen je Karte

| Karte | Läufe | Population Start → Ende | Prüfsumme nach Vorlauf | Prüfsumme Ende |
|---|---:|---|---|---|
| 64x64 | 30 | 353 → 339 | 0x0CE3272D60CD4131 | 0xF0590F772D3894B7 |
| 128x128 | 30 | 1409 → 1345 | 0x6164360D56340844 | 0x67D573D32DB42C64 |
| 192x128 | 30 | 2080 → 2004 | 0x3401D02EEE45B78D | 0x179E4B74B7B17895 |
| 256x256 | 30 | 4680 → 4489 | 0x4D6D4F16644B20AB | 0xD8893A9658D9F8B9 |
| 512x512 | 30 | 24227 → 23016 | 0x0039019CAA7BA271 | 0xC8D5A3B28B7DC99B |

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
| CreatureSystem | 29,8200 | 59,2 % | 29,4061 | 77,9 % | 32,4796 | 82,5 % |
| HydrologySystem | 8,3685 | 16,6 % | 3,1511 | 8,1 % | 2,1717 | 5,6 % |
| VegetationSystem | 3,7217 | 7,3 % | 1,2218 | 3,2 % | 1,0001 | 2,5 % |
| ScentSystem | 3,6760 | 7,2 % | 1,0193 | 2,7 % | 0,7368 | 1,9 % |
| TemperatureSystem | 0,9957 | 2,0 % | 1,0114 | 2,6 % | 0,9964 | 2,6 % |
| MoistureSystem | 2,4979 | 4,7 % | 0,8926 | 2,3 % | 0,6515 | 1,7 % |
| ErosionSystem | 0,6128 | 1,2 % | 0,6051 | 1,6 % | 0,6513 | 1,7 % |
| FishSystem | 0,6426 | 1,3 % | 0,3193 | 0,8 % | 0,3675 | 0,9 % |
| WindSystem | 0,2138 | 0,4 % | 0,2184 | 0,6 % | 0,2300 | 0,6 % |

## Beteiligung je Schleife (Auszug)


### 192x128, Limit 1 (Diagnoselauf)

Runden gesamt: 8300, Arbeitspakete gesamt: 12800, davon Aufrufer 12800, Helfer 0, beteiligte Thread-IDs gesamt: 1.

| System | Aufrufer (Methode) | Runden | Threads angefordert | Pakete/Runde (Median) | Teilnehmer/Runde (Median / max) | Aufrufer-Pakete | Helfer-Pakete | Thread-IDs |
|---|---|---:|---|---:|---|---:|---:|---:|
| HydrologySystem | Tick | 4000 | 1–1 | 1,0 | 1,0 / 1 | 4000 | 0 | 1 |
| VegetationSystem | Tick | 800 | 1–1 | 4,0 | 1,0 / 1 | 3200 | 0 | 1 |
| FishSystem | Tick | 800 | 1–1 | 2,0 | 1,0 / 1 | 1600 | 0 | 1 |
| ScentSystem | Emit | 100 | 1–1 | 14,0 | 1,0 / 1 | 1400 | 0 | 1 |
| CreatureSystem.Wahrnehmung | FoodMap | 800 | 1–1 | 1,0 | 1,0 / 1 | 800 | 0 | 1 |
| MoistureSystem | Tick | 800 | 1–1 | 1,0 | 1,0 / 1 | 800 | 0 | 1 |
| ScentSystem | Update | 400 | 1–1 | 1,0 | 1,0 / 1 | 400 | 0 | 1 |
| CreatureSystem.Wahrnehmung | AddFishFood | 320 | 1–1 | 1,0 | 1,0 / 1 | 320 | 0 | 1 |
| CreatureSystem.Stoffwechsel | UpdateDrinkable | 200 | 1–1 | 1,0 | 1,0 / 1 | 200 | 0 | 1 |
| CreatureSystem.Wahrnehmung | CoverMap | 80 | 1–1 | 1,0 | 1,0 / 1 | 80 | 0 | 1 |

### 192x128, Limit 4 (Diagnoselauf)

Runden gesamt: 8300, Arbeitspakete gesamt: 94200, davon Aufrufer 24566, Helfer 69634, beteiligte Thread-IDs gesamt: 4.

| System | Aufrufer (Methode) | Runden | Threads angefordert | Pakete/Runde (Median) | Teilnehmer/Runde (Median / max) | Aufrufer-Pakete | Helfer-Pakete | Thread-IDs |
|---|---|---:|---|---:|---|---:|---:|---:|
| HydrologySystem | Tick | 4000 | 4–4 | 12,0 | 4,0 / 4 | 12778 | 35222 | 4 |
| CreatureSystem.Wahrnehmung | FoodMap | 800 | 4–4 | 12,0 | 4,0 / 4 | 2689 | 6911 | 4 |
| MoistureSystem | Tick | 800 | 4–4 | 12,0 | 4,0 / 4 | 2375 | 7225 | 4 |
| VegetationSystem | Tick | 800 | 4–4 | 9,5 | 4,0 / 4 | 1711 | 5889 | 4 |
| FishSystem | Tick | 800 | 3–4 | 7,5 | 3,0 / 4 | 1818 | 4182 | 4 |
| ScentSystem | Update | 400 | 4–4 | 12,0 | 4,0 / 4 | 1217 | 3583 | 4 |
| CreatureSystem.Wahrnehmung | AddFishFood | 320 | 4–4 | 12,0 | 4,0 / 4 | 912 | 2928 | 4 |
| CreatureSystem.Stoffwechsel | UpdateDrinkable | 200 | 4–4 | 12,0 | 4,0 / 4 | 585 | 1815 | 4 |
| ScentSystem | Emit | 100 | 4–4 | 14,0 | 4,0 / 4 | 242 | 1158 | 4 |
| CreatureSystem.Wahrnehmung | CoverMap | 80 | 4–4 | 12,0 | 4,0 / 4 | 239 | 721 | 4 |

### 512x512, Limit 1 (Diagnoselauf)

Runden gesamt: 8300, Arbeitspakete gesamt: 12800, davon Aufrufer 12800, Helfer 0, beteiligte Thread-IDs gesamt: 1.

| System | Aufrufer (Methode) | Runden | Threads angefordert | Pakete/Runde (Median) | Teilnehmer/Runde (Median / max) | Aufrufer-Pakete | Helfer-Pakete | Thread-IDs |
|---|---|---:|---|---:|---|---:|---:|---:|
| HydrologySystem | Tick | 4000 | 1–1 | 1,0 | 1,0 / 1 | 4000 | 0 | 1 |
| VegetationSystem | Tick | 800 | 1–1 | 4,0 | 1,0 / 1 | 3200 | 0 | 1 |
| FishSystem | Tick | 800 | 1–1 | 2,0 | 1,0 / 1 | 1600 | 0 | 1 |
| ScentSystem | Emit | 100 | 1–1 | 14,0 | 1,0 / 1 | 1400 | 0 | 1 |
| CreatureSystem.Wahrnehmung | FoodMap | 800 | 1–1 | 1,0 | 1,0 / 1 | 800 | 0 | 1 |
| MoistureSystem | Tick | 800 | 1–1 | 1,0 | 1,0 / 1 | 800 | 0 | 1 |
| ScentSystem | Update | 400 | 1–1 | 1,0 | 1,0 / 1 | 400 | 0 | 1 |
| CreatureSystem.Wahrnehmung | AddFishFood | 320 | 1–1 | 1,0 | 1,0 / 1 | 320 | 0 | 1 |
| CreatureSystem.Stoffwechsel | UpdateDrinkable | 200 | 1–1 | 1,0 | 1,0 / 1 | 200 | 0 | 1 |
| CreatureSystem.Wahrnehmung | CoverMap | 80 | 1–1 | 1,0 | 1,0 / 1 | 80 | 0 | 1 |

### 512x512, Limit 4 (Diagnoselauf)

Runden gesamt: 8300, Arbeitspakete gesamt: 94200, davon Aufrufer 22564, Helfer 71636, beteiligte Thread-IDs gesamt: 4.

| System | Aufrufer (Methode) | Runden | Threads angefordert | Pakete/Runde (Median) | Teilnehmer/Runde (Median / max) | Aufrufer-Pakete | Helfer-Pakete | Thread-IDs |
|---|---|---:|---|---:|---|---:|---:|---:|
| HydrologySystem | Tick | 4000 | 4–4 | 12,0 | 4,0 / 4 | 11403 | 36597 | 4 |
| CreatureSystem.Wahrnehmung | FoodMap | 800 | 4–4 | 12,0 | 4,0 / 4 | 2436 | 7164 | 4 |
| MoistureSystem | Tick | 800 | 4–4 | 12,0 | 4,0 / 4 | 2366 | 7234 | 4 |
| VegetationSystem | Tick | 800 | 4–4 | 9,5 | 4,0 / 4 | 1740 | 5860 | 4 |
| FishSystem | Tick | 800 | 3–4 | 7,5 | 3,0 / 4 | 1582 | 4418 | 4 |
| ScentSystem | Update | 400 | 4–4 | 12,0 | 4,0 / 4 | 1195 | 3605 | 4 |
| CreatureSystem.Wahrnehmung | AddFishFood | 320 | 4–4 | 12,0 | 4,0 / 4 | 924 | 2916 | 4 |
| CreatureSystem.Stoffwechsel | UpdateDrinkable | 200 | 4–4 | 12,0 | 4,0 / 4 | 563 | 1837 | 4 |
| ScentSystem | Emit | 100 | 4–4 | 14,0 | 4,0 / 4 | 126 | 1274 | 4 |
| CreatureSystem.Wahrnehmung | CoverMap | 80 | 4–4 | 12,0 | 4,0 / 4 | 229 | 731 | 4 |

## Unvollständige Messreihen

- keine; die Matrix ist vollständig.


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
- Streuung 512x512 k1: 11,3 % um den Median
- Streuung 512x512 k2: 14,6 % um den Median
- Streuung 512x512 k4: 11,6 % um den Median
- Streuung 512x512 k8: 10,1 % um den Median
- Streuung 512x512 k16: 14,2 % um den Median
- Rückschritt 512x512: Limit 16 (39,3493 ms/Tick) langsamer als Limit 8 (37,2140 ms/Tick)
