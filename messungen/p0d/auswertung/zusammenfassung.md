# P0d Lebewesen-Analyse — Auswertung der Rohdaten

Datenstand: **10 Läufe** aus `F:/Games/AI-ddy/Kringelheim-perf/messungen/p0d/runs` (Standardwelt 192×128, Seed 1337, 4 Messtage, 1 Vorlauftag).

Jeder Lauf ein frischer Prozess. Die Lebewesen-Schleifen-Diagnose (`CreatureProbe`) misst nur; die Spiellogik bleibt unverändert — Prüfsummen müssen wie im unbeeinflussten Lauf übereinstimmen.


## Laufübersicht

| Lauf | Population | Kerne | Probe | ms/Tick | Creature ms/Tick | Creature-Anteil | Allok. Bytes/Tick | Population Start→Ende | Prüfsumme Ende |
|---|---:|---:|---|---:|---:|---:|---:|---|---|
| p0.25-k1 | 0,25 | 1 | an | 2,682 | 0,653 | 24,3 % | 0,01 M | 522→576 | `0xE4421E0604C8E892` |
| p0.25-k8 | 0,25 | 8 | an | 1,097 | 0,393 | 35,8 % | 0,02 M | 522→576 | `0xE4421E0604C8E892` |
| p0.5-k1 | 0,50 | 1 | an | 2,990 | 1,010 | 33,8 % | 0,01 M | 1040→1018 | `0xE5ED83F8D8AC1572` |
| p0.5-k8 | 0,50 | 8 | an | 1,498 | 0,776 | 51,8 % | 0,02 M | 1040→1018 | `0xE5ED83F8D8AC1572` |
| p1-k1 | 1,00 | 1 | an | 3,426 | 1,601 | 46,7 % | 0,02 M | 2080→2004 | `0x179E4B74B7B17895` |
| p1-k1-ohne-probe | 1,00 | 1 | aus | 2,919 | 1,213 | 41,6 % | 0,02 M | 2080→2004 | `0x179E4B74B7B17895` |
| p1-k8 | 1,00 | 8 | an | 2,283 | 1,583 | 69,3 % | 0,03 M | 2080→2004 | `0x179E4B74B7B17895` |
| p1-k8-ohne-probe | 1,00 | 8 | aus | 1,873 | 1,159 | 61,9 % | 0,03 M | 2080→2004 | `0x179E4B74B7B17895` |
| p2-k1 | 2,00 | 1 | an | 5,560 | 3,776 | 67,9 % | 0,03 M | 4161→3929 | `0xFD4405C35F3D8924` |
| p2-k8 | 2,00 | 8 | an | 4,402 | 3,667 | 83,3 % | 0,05 M | 4161→3929 | `0xFD4405C35F3D8924` |

## Messaufwand der Diagnose gegen den unbeeinflussten Lauf

Vergleich je Kernezahl: Lebewesen-Schleifen-Diagnose **an** vs. **aus** (Population 1). Gleiche Prüfsumme bedeutet: die Diagnose verändert den Weltzustand nicht. Der Tickzeit-Unterschied ist der reine Messaufwand der Probe.

| Kerne | ms/Tick (Probe an) | ms/Tick (Probe aus) | Messaufwand | Prüfsummen gleich |
|---:|---:|---:|---:|---|
| 1 | 3,426 | 2,919 | +17,4 % | ja |
| 8 | 2,283 | 1,873 | +21,9 % | ja |

## Skalierung über die Startmenge (Population 0,25–2, Probe an)

ms/Tick und Creature-Anteil je Population; die Spalte Skalierung zeigt den Faktor gegen Population 1. Zeigt, wie stark die Lebewesen-Kosten mit der Population wachsen und ob 8 Kerne gegen 1 Kern tragen.


### 1 Kerne

| Population | ms/Tick | Creature ms/Tick | Creature-Anteil | Allok. Bytes/Tick | Skalierung ggü. p1 | Population Start→Ende |
|---:|---:|---:|---:|---:|---:|---|
| 0,25 | 2,682 | 0,653 | 24,3 % | 0,01 M | 0,78× | 522→576 |
| 0,50 | 2,990 | 1,010 | 33,8 % | 0,01 M | 0,87× | 1040→1018 |
| 1,00 | 3,426 | 1,601 | 46,7 % | 0,02 M | 1,00× | 2080→2004 |
| 2,00 | 5,560 | 3,776 | 67,9 % | 0,03 M | 1,62× | 4161→3929 |

### 8 Kerne

| Population | ms/Tick | Creature ms/Tick | Creature-Anteil | Allok. Bytes/Tick | Skalierung ggü. p1 | Population Start→Ende |
|---:|---:|---:|---:|---:|---:|---|
| 0,25 | 1,097 | 0,393 | 35,8 % | 0,02 M | 0,48× | 522→576 |
| 0,50 | 1,498 | 0,776 | 51,8 % | 0,02 M | 0,66× | 1040→1018 |
| 1,00 | 2,283 | 1,583 | 69,3 % | 0,03 M | 1,00× | 2080→2004 |
| 2,00 | 4,402 | 3,667 | 83,3 % | 0,05 M | 1,93× | 4161→3929 |

## Teilfunktionen der Lebewesen-Schleife (Probe an)

Innere Abschnitte von `CreatureSystem` (Median/Aggregat über die 4 Messtage). Zeiten ineinander geschachtelter Abschnitte enthalten sich (z. B. Decide enthält Perceive). Anteile bezogen auf die CreatureSystem-Zeit.


### 1 Kern (seriell) — `p1-k1`, Creature 1,601 ms/Tick

| Abschnitt | Aufrufe | ms/Tick | ms/Aufruf | Anteil Creature | p95 ms | Allok. MB |
|---|---:|---:|---:|---:|---:|---:|
| Tick | 2.000 | 1,6007 | 1,6007 | 100,0 % | 2,621 | 31,5 |
| Decide | 362.387 | 0,9279 | 0,0051 | 58,0 % | 0,010 | 28,9 |
| Perceive | 362.387 | 0,7744 | 0,0043 | 48,4 % | 0,008 | 28,7 |
| PerceiveSpiral | 362.387 | 0,5763 | 0,0032 | 36,0 % | 0,007 | 0,0 |
| Act | 4.061.108 | 0,2347 | 0,0001 | 14,7 % | 0,000 | 2,2 |
| UpdateBody | 4.061.109 | 0,0885 | 0,0000 | 5,5 % | 0,000 | 0,0 |
| PerceiveFoodMap | 362.387 | 0,0875 | 0,0005 | 5,5 % | 0,000 | 14,2 |
| Graze | 767.320 | 0,0835 | 0,0002 | 5,2 % | 0,001 | 0,0 |
| FoodMapCompute | 800 | 0,0766 | 0,1916 | 4,8 % | 0,393 | 0,4 |
| RebuildIndex | 2.000 | 0,0670 | 0,0670 | 4,2 % | 0,164 | 0,3 |
| ScoreLoop | 362.387 | 0,0635 | 0,0004 | 4,0 % | 0,000 | 0,0 |
| MemoryUpdate | 362.387 | 0,0608 | 0,0003 | 3,8 % | 0,001 | 0,2 |
| AdvanceStep | 4.061.108 | 0,0487 | 0,0000 | 3,0 % | 0,000 | 0,0 |
| PerceiveSmell | 362.387 | 0,0384 | 0,0002 | 2,4 % | 0,001 | 0,0 |

### 8 Kerne — `p1-k8`, Creature 1,583 ms/Tick

| Abschnitt | Aufrufe | ms/Tick | ms/Aufruf | Anteil Creature | p95 ms | Allok. MB |
|---|---:|---:|---:|---:|---:|---:|
| Tick | 2.000 | 1,5824 | 1,5824 | 100,0 % | 2,097 | 32,9 |
| Decide | 362.387 | 0,8901 | 0,0049 | 56,2 % | 0,010 | 30,1 |
| Perceive | 362.387 | 0,7264 | 0,0040 | 45,9 % | 0,008 | 29,9 |
| PerceiveSpiral | 362.387 | 0,5834 | 0,0032 | 36,9 % | 0,008 | 0,0 |
| Act | 4.061.108 | 0,2536 | 0,0001 | 16,0 % | 0,000 | 2,2 |
| UpdateBody | 4.061.109 | 0,0963 | 0,0000 | 6,1 % | 0,000 | 0,0 |
| Graze | 767.320 | 0,0859 | 0,0002 | 5,4 % | 0,001 | 0,0 |
| RebuildIndex | 2.000 | 0,0693 | 0,0693 | 4,4 % | 0,164 | 0,3 |
| MemoryUpdate | 362.387 | 0,0663 | 0,0004 | 4,2 % | 0,001 | 0,2 |
| ScoreLoop | 362.387 | 0,0653 | 0,0004 | 4,1 % | 0,001 | 0,0 |
| AdvanceStep | 4.061.108 | 0,0495 | 0,0000 | 3,1 % | 0,000 | 0,0 |
| PerceiveSmell | 362.387 | 0,0426 | 0,0002 | 2,7 % | 0,001 | 0,0 |
| PerceiveFoodMap | 362.387 | 0,0319 | 0,0002 | 2,0 % | 0,000 | 15,3 |
| FoodMapCompute | 800 | 0,0222 | 0,0555 | 1,4 % | 0,115 | 1,5 |

## Feldparallel-Abschnitte im Lebewesen-System (8 Kerne)

Wandzeit inkl. Wartezeit des Aufrufers, Rechenzeit getrennt nach Aufrufer und Helfern. Helfer-Anteil zeigt, wie viel der Arbeit tatsächlich auf Helfer-Threads wandert.


### Population 1 — `p1-k8`

Helfer-ms ist die **Aggregat-Rechenzeit** über alle Helfer-Threads; sie darf die Wandzeit überragen, weil Helfer parallel rechnen. Helfer-Anteil = Anteil der gesamten Rechenzeit (Aufrufer + Helfer), den die Helfer leisten. Parallelität = (Aufrufer + Helfer) ÷ Wandzeit, also Thread-Äquivalente Arbeit je Wandzeit.

| System/Operation | Runden | Wand-ms | Aufrufer-ms | Helfer-ms (Aggregat) | Helfer-Anteil der Arbeit | Parallelität | threads |
|---|---:|---:|---:|---:|---:|---:|---:|
| HydrologySystem.Tick | 4.000 | 275,694 | 238,862 | 1401,730 | 85,4 % | 5,95× | 8 |
| VegetationSystem.Tick | 800 | 158,435 | 150,830 | 627,064 | 80,6 % | 4,91× | 8 |
| ScentSystem.Update | 400 | 87,463 | 77,872 | 541,091 | 87,4 % | 7,08× | 8 |
| FishSystem.Tick | 800 | 72,306 | 28,135 | 93,037 | 76,8 % | 1,68× | 8 |
| MoistureSystem.Tick | 800 | 66,455 | 58,949 | 398,247 | 87,1 % | 6,88× | 8 |
| ScentSystem.Emit | 100 | 37,159 | 31,840 | 109,734 | 77,5 % | 3,81× | 8 |
| CreatureSystem.Wahrnehmung.FoodMap | 800 | 26,380 | 20,460 | 115,083 | 84,9 % | 5,14× | 8 |
| CreatureSystem.Stoffwechsel.UpdateDrinkable | 200 | 12,398 | 6,521 | 45,612 | 87,5 % | 4,20× | 8 |
| CreatureSystem.Wahrnehmung.AddFishFood | 320 | 8,406 | 5,991 | 39,330 | 86,8 % | 5,39× | 8 |
| CreatureSystem.Wahrnehmung.CoverMap | 80 | 2,459 | 1,911 | 13,027 | 87,2 % | 6,07× | 8 |

### Population 2 — `p2-k8`

Helfer-ms ist die **Aggregat-Rechenzeit** über alle Helfer-Threads; sie darf die Wandzeit überragen, weil Helfer parallel rechnen. Helfer-Anteil = Anteil der gesamten Rechenzeit (Aufrufer + Helfer), den die Helfer leisten. Parallelität = (Aufrufer + Helfer) ÷ Wandzeit, also Thread-Äquivalente Arbeit je Wandzeit.

| System/Operation | Runden | Wand-ms | Aufrufer-ms | Helfer-ms (Aggregat) | Helfer-Anteil der Arbeit | Parallelität | threads |
|---|---:|---:|---:|---:|---:|---:|---:|
| HydrologySystem.Tick | 4.000 | 283,948 | 246,418 | 1427,642 | 85,3 % | 5,90× | 8 |
| VegetationSystem.Tick | 800 | 160,326 | 153,940 | 620,740 | 80,1 % | 4,83× | 8 |
| ScentSystem.Update | 400 | 88,010 | 80,233 | 538,021 | 87,0 % | 7,02× | 8 |
| ScentSystem.Emit | 100 | 75,031 | 59,602 | 221,865 | 78,8 % | 3,75× | 8 |
| FishSystem.Tick | 800 | 68,593 | 28,550 | 90,856 | 76,1 % | 1,74× | 8 |
| MoistureSystem.Tick | 800 | 63,889 | 58,082 | 391,280 | 87,1 % | 7,03× | 8 |
| CreatureSystem.Wahrnehmung.FoodMap | 800 | 27,379 | 22,036 | 112,117 | 83,6 % | 4,90× | 8 |
| CreatureSystem.Stoffwechsel.UpdateDrinkable | 200 | 8,377 | 7,154 | 43,582 | 85,9 % | 6,06× | 8 |
| CreatureSystem.Wahrnehmung.AddFishFood | 320 | 7,815 | 5,785 | 36,082 | 86,2 % | 5,36× | 8 |
| CreatureSystem.Wahrnehmung.CoverMap | 80 | 2,558 | 2,000 | 13,570 | 87,2 % | 6,09× | 8 |

## Zähler (Beispiel Population 1, 1 Kern)

| Zähler | Wert |
|---|---:|
| PerceiveCalls | 362.387
| PerceiveCells | 46.754.507
| PerceiveCreaturesChecked | 12.752.736
| CoverMapCalls | 416.107
| CoverMapRebuilds | 80
| FoodMapCalls | 345.667
| FoodMapRebuilds | 800
| ScoreCalls | 7.596.952
| GrazeCalls | 767.320
| GrazePlantChecks | 5.347.734
| BestFishChecks | 1.356.342
| BestPlaceCalls | 1.382
| BestPlacePlacesScanned | 2.810
| UpdateDrinkableRuns | 200
| UpdateDrinkableCells | 4.915.200
| RebuildIndexAll | 0
| RebuildIndexTouched | 0
| TickCreatures | 4.061.109
| ActKeptCalls | 0
| ConverseCalls | 0
| LookCalls | 0
| MarkCalls | 403.639
| AdvanceStepCalls | 4.061.108
| DeathsRemoved | 111
| BirthsAdded | 35

## Prüfungen

- Je Lauf vorhanden: Endprüfsumme, Prüfsumme nach Vorlauf, positive Tickzeit.
- Probe an/aus liefert gleiche Prüfsummen (Diagnose verändert den Weltzustand nicht).
