# Lebewesen-Analyse (P0d): Welt 192û128, Seed 1337, 4 Messtage (2000 Ticks), 8 Kerne

- Startmenge je Art û1; Population am Messbeginn: 2080, am Ende: 2004
- Zeit je Tick: **1,873 ms**, davon CreatureSystem **1,159 ms** (62 %); Systemsumme 1,873 ms
- Diagnose: Lebewesen-Schleife aus, Feldparallel-Diagnose an; PrÅfsummen nach Vorlauf `3401D02EEE45B78D`, nach Ende `179E4B74B7B17895`

## Abschnitte (Zeiten je Aufruf, Anteil an Tick und CreatureSystem)

| Abschnitt | Aufrufe | ms gesamt | ms/Aufruf | ms je Tick | Anteil Tick | Anteil Creature | max ms | p95 ms (~) | MB Allokation |
|---|---|---|---|---|---|---|---|---|---|
| Tick | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| RebuildIndex | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| CarcassSpoil | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| UpdateDrinkable | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| UpdateBody | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| ActKept | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Decide | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Perceive | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| PerceiveCoverMap | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| PerceiveFoodMap | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| PerceiveSpiral | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| PerceiveSmell | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| CoverMapCompute | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| FoodMapCompute | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| MemoryUpdate | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| ScoreLoop | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| BestPlace | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Act | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Graze | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Step | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Converse | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Look | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| Mark | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| AdvanceStep | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| DeathCleanup | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |
| BirthAdd | 0 | 0,000 | 0,0000 | 0,000 | 0 % | 0 % | 0,000 | 0,000 | 0,0 |

## ZÑhler

| ZÑhler | Wert | je Tick |
|---|---|---|
| PerceiveCalls (Wahrnehmungsafrufe) | 0 | 0,0 |
| PerceiveCells (Felder in der Sichtspirale) | 0 | 0,0 |
| PerceiveCreaturesChecked (Lebewesen-Kontrollen in der Spirale) | 0 | 0,0 |
| CoverMapCalls (Deckungskarten-Aufrufe (auch Cache-Treffer)) | 0 | 0,0 |
| CoverMapRebuilds (neuberechnete Deckungskarten) | 0 | 0,0 |
| FoodMapCalls (Nahrungskarten-Aufrufe (auch Cache-Treffer)) | 0 | 0,0 |
| FoodMapRebuilds (neuberechnete Nahrungskarten) | 0 | 0,0 |
| ScoreCalls (Handlungsbewertungen (Evaluator.Score)) | 0 | 0,0 |
| GrazeCalls (FressvorgÑnge) | 0 | 0,0 |
| GrazePlantChecks (Pflanzenpopulationen je Fressvorgang geprÅft) | 0 | 0,0 |
| BestFishChecks (Fischpopulationen je Fischfeld geprÅft) | 0 | 0,0 |
| BestPlaceCalls (Suchen im OrtsgedÑchtnis) | 0 | 0,0 |
| BestPlacePlacesScanned (OrtseintrÑge je Suche geprÅft) | 0 | 0,0 |
| UpdateDrinkableRuns (Neubestimmung der Trinkstellen) | 0 | 0,0 |
| UpdateDrinkableCells (Felder je Neubestimmung) | 0 | 0,0 |
| RebuildIndexAll (Lebewesen im Feld-Index) | 0 | 0,0 |
| RebuildIndexTouched (belegte Felder im Feld-Index) | 0 | 0,0 |
| TickCreatures (Lebewesen-DurchlÑufe) | 0 | 0,0 |
| ActKeptCalls (ActKept (gehegte Tiere)) | 0 | 0,0 |
| ConverseCalls (Converse (Fîrmlinge)) | 0 | 0,0 |
| LookCalls (Look (Fîrmlinge)) | 0 | 0,0 |
| MarkCalls (Mark (Arten mit Marken)) | 0 | 0,0 |
| AdvanceStepCalls (AdvanceStep) | 0 | 0,0 |
| DeathsRemoved (entfernte Lebewesen) | 0 | 0,0 |
| BirthsAdded (aufgenommene Neugeborene) | 0 | 0,0 |

## Feldparallel-Abschnitte im Lebewesen-System (Wandzeit inkl. Wartezeit, Rechenzeit je Threadrolle)

| System/Auftreter | Runden | Wand-ms | Aufrufer-rechnet ms | Helfer-rechnet ms | Warte-ms | Helfer-Anteil | MB Allokation (Aufrufer/Helfer) |
|---|---|---|---|---|---|---|---|
| CreatureSystem.Wahrnehmung.FoodMap | 800 | 0,013 | 0,010 | 0,057 | -0,054 | 453 % | 0,0 / 0,0 |
| CreatureSystem.Wahrnehmung.AddFishFood | 320 | 0,005 | 0,003 | 0,018 | -0,016 | 401 % | 0,0 / 0,0 |
| CreatureSystem.Stoffwechsel.UpdateDrinkable | 200 | 0,004 | 0,003 | 0,023 | -0,023 | 572 % | 0,0 / 0,0 |
| CreatureSystem.Wahrnehmung.CoverMap | 80 | 0,001 | 0,001 | 0,007 | -0,007 | 532 % | 0,0 / 0,0 |

Hinweis: Zeitspannen ineinander geschachtelter Abschnitte enthalten sich (z. B. Decide enthÑlt Perceive).
Perzentile kommen aus dem groben Zeit-Histogramm (Genauigkeit Faktor 2), die Allokationen stammen vom aufrufenden Thread;
Allokationen der Feldparallel-Helfer stehen im Abschnitt "Feldparallel".

