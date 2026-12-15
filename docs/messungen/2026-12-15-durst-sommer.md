# Durst im Sommer: Diagnose und Reparatur (15.12.2026)

Vorstufe vor Phase 1 ([Plan](../plan-jaeger.md)). Frage: Warum verdursten Feldhase, Reh, Stockente, Fuchs und Baummarder
im Sommer? Gemessen mit dem neuen Runner-Modus `durst` (2 Jahre, Seeds 1–3, 192×128, ohne Zuwanderung) und dem
Referenzlauf. Vollständige Tabellen: [vorher](durst/2026-12-15-vorher-a564eb1.md), [nachher](durst/2026-12-15-nachher-2aba9d9.md),
Referenz [a564eb1](referenz/2026-12-15-a564eb1.md) gegen [2aba9d9](referenz/2026-12-15-2aba9d9.md).

## Befund in einem Satz

Es fehlte nicht an Wasser und nicht an Zeit, sondern am **Gedächtnis und an der Suche**: Ein Tier merkte sich nur eine
Trinkstelle. Trocknete sie aus, suchte es per Zufallsschritt (60 % Stehenbleiben), und das erst spät.

## Adrians Fragen

| Frage | Befund | Beleg |
|---|---|---|
| 1. Erkennen Tiere vorhandene Wasserstellen? | Ja, im Sichtkreis der Art (3–9 Felder). Aber nur **eine** Stelle wurde gemerkt; vergessen wurde sie erst, wenn das Tier auf ihr stand. 89 % der im Sommer Verdursteten kannten kein Wasser, 77 % davon hatten schon getrunken. | `Perceive`, `Decide` (alt: `KnownWater`); Tabelle „Durst-Tode“ vorher; Test `WasserInSicht_WirdErkanntUndGetrunken` (alle 12 Arten) |
| 2. Trinken vom Nachbarfeld? | Ja, am Ufer ohne Hineinwaten. | `CanDrinkAt`; Test `AmUfer_TrinktVomNachbarfeldAus` |
| 3. Trinken Schwimmer direkt? | Ja, Stockente und Fischotter auf tiefem Süßwasser. Meer ist kein Trinkwasser. | `CanDrinkAt`; Test `Schwimmer_TrinkenAufTiefemWasser` |
| 4. Unterbricht Durst rechtzeitig? | Nein, zweifach. Ohne bekanntes Wasser zählte Durst nur zu 40 %, gesucht wurde zu spät; 20 % der Sommertoten schliefen beim Tod. Bei gleichzeitigem Hunger gewann Fressen auch direkt am Wasser (Reh im Winter: 94 % starben mit Wasser in Sicht). Jetzt: Suche 70 %, ab Durst 0,8 Zuschlag bis 0,6. Schlafend Verdurstete: 0 %. Flucht bleibt vorn. | `UtilityEvaluator`; Tests `GrosserDurst_GehtVorFressenUndSchlafen` (alle Arten), `Gefahr_GehtVorDurst` |
| 5. Wasserverlust über der Aufnahme? | Nein. Durst steigt 0,15–0,35 je Tag, Trinken senkt ihn um 6 je Tag. Von Durst 0,5 bis zum Tod bleiben rund 2,5 Tage, etwa 150 Schritte; die nächste Trinkstelle lag im Median 30 Schritte entfernt. Hitze wirkt bisher nicht auf Durst. | `UpdateBody`, `tiere.json` (`thirstRate`, `stepTicks`), 500 Ticks je Tag |
| 6. Trocknen Wasserstellen aus? | Ja. Landfelder mit Trinkstelle Sommer Jahr 1: 7 / 13 / 10 % (Frühling 13 / 20 / 17 %); 47 / 29 / 27 % der Landfelder liegen dann über 10 Felder vom Wasser. Jahr 2 ist deutlich nasser (Sommer 15 / 25 / 23 %). | Tabelle „Wasser in der Landschaft“ |
| 7. Wasser aus Nahrung? | Ja: Pflanzen und Fisch 0,4 × gestillter Hunger, Beute 0,3 je Fang. Nicht nach Jahreszeit oder Pflanze verschieden. | `Graze`, `Act` (Hunt); Test `FrischesGras_StilltAuchDurst` |

## Was geändert ist (Mechanik, keine Raten)

| Baustein | Vorher | Nachher |
|---|---|---|
| Gedächtnis | eine Stelle, vergessen erst beim Draufstehen | bis zu 4 (`WaterMemory`), eine je Gegend (Sichtweite); trockene Stelle in Sicht wird vergessen, dann zur nächsten gemerkten. Junge übernehmen die Stellen der Mutter (`InheritWater`) |
| Suche ohne bekannte Stelle | `Wander`: Zufallsschritt, 60 % verweilen | gerichtet wie Futtersuche, Richtung selten wechseln (`SeekTurn` 0,05), neue Richtung talwärts |
| Entscheidung (nur Tiere) | ohne bekanntes Wasser 0,4 | `SearchWaterWeight` 0,7; ab `CriticalThirst` 0,8 Zuschlag bis `CriticalThirstWeight` 0,6 |

Förmlinge: Gedächtnis und Suche gelten auch für sie, die Gewichtung nicht (ungemessen, Dorf-Läufe nicht Teil dieser Messung).

## Einzeln gemessen (Durst-Tode, 2 Jahre, Summe Seeds 1–3)

Vorläufer mit `ForageTurn` 0,15 statt `SeekTurn` 0,05. „Keiner“ ist nicht gleich „vorher“: Das neue Vergessen aus der
Ferne ohne zweite Stelle macht es schlechter.

| Variante | Frühling | Sommer | Herbst | Winter | Sommer J1 | Sommer J2 |
|---|---|---|---|---|---|---|
| vorher (a564eb1) | 686 | 2641 | 884 | 2342 | 2364 | 277 |
| keiner der Bausteine | 821 | 3094 | 1027 | 2581 | 2823 | 271 |
| nur Entscheidung | 958 | 2869 | 901 | 1809 | 2497 | 372 |
| nur Suche (geradeaus) | 456 | 2110 | 643 | 2082 | 2000 | 110 |
| nur Suche talwärts | 525 | 2431 | 600 | 1601 | 2306 | 125 |
| nur Gedächtnis | 765 | 2250 | 571 | 1917 | 2129 | 121 |
| alle, talwärts | 253 | 1521 | 265 | 427 | 1493 | 28 |
| alle, geradeaus | 258 | 1396 | 344 | 676 | 1377 | 19 |
| **alle, talwärts, `SeekTurn` 0,05 (2aba9d9)** | **248** | **828** | **353** | **466** | **801** | **27** |

Einzeln bringt jeder Baustein wenig; erst zusammen greifen sie.

## Vorher/nachher im Referenzlauf (5 Jahre, Seeds 1–3)

Durst-Tode je Art und Jahreszeit, Summe der drei Seeds (Frühling / Sommer / Herbst / Winter):

| Art | vorher | nachher |
|---|---|---|
| Feldhase | 574 / 1783 / 327 / 578 | 200 / 507 / 153 / 116 |
| Reh | 178 / 343 / 65 / 153 | 69 / 132 / 46 / 54 |
| Wildschwein | 157 / 203 / 35 / 88 | 30 / 81 / 26 / 28 |
| Feldmaus | 24 / 54 / 393 / 1792 | 116 / 14 / 90 / 343 |
| Eichhörnchen | 560 / 132 / 290 / 1319 | 79 / 8 / 28 / 261 |
| Stockente | 245 / 749 / 190 / 275 | 43 / 211 / 48 / 48 |
| Dachs | 59 / 347 / 61 / 99 | 26 / 60 / 11 / 105 |
| Waldkauz | 7 / 17 / 1 / 9 | 0 / 0 / 0 / 0 |
| Baummarder | 69 / 147 / 22 / 8 | 15 / 22 / 2 / 4 |
| Fuchs | 136 / 264 / 50 / 37 | 18 / 35 / 7 / 3 |
| Wolf | 6 / 52 / 7 / 15 | 0 / 5 / 3 / 1 |
| Fischotter | 3 / 69 / 10 / 4 | 1 / 3 / 1 / 3 |
| **alle** | **2018 / 4160 / 1451 / 4377 = 12006** | **597 / 1078 / 415 / 966 = 3056** |

Alle Tode zusammen: Hunger 15376 → 21953, gefressen 10836 → 14651, Alter 2516 → 2505, Geburten 42374 → 44192.
Wer nicht mehr verdurstet, verhungert jetzt öfter oder wird gefressen: Hunger ist bei fast allen Arten die häufigste
Todesursache (vorher Durst bei Feldhase, Reh, Stockente, Baummarder, Fuchs). Das ist Phase 1.

| Art | überlebt vorher → nachher | Mittel Ø | Max |
|---|---|---|---|
| Feldhase | 3/3 → 3/3 | 439 → 313 | 1347 → 1170 |
| Reh | 3/3 → 3/3 | 120 → 180 | 275 → 324 |
| Wildschwein | 3/3 → 3/3 | 92 → 173 | 364 → 527 |
| Feldmaus | 1/3 → 2/3 | 406 → 516 | 2550 → 1999 |
| Eichhörnchen | 3/3 → 3/3 | 880 → 773 | 2058 → 2689 |
| Stockente | 3/3 → **2/3** | 270 → 146 | 820 → 638 |
| Dachs | 3/3 → 3/3 | 260 → 358 | 751 → 844 |
| Waldkauz | 0/3 → 0/3 | 15 → 14 | 91 → 100 |
| Baummarder | 1/3 → **3/3** | 21 → 50 | 85 → 124 |
| Fuchs | 3/3 → 3/3 | 58 → 110 | 122 → 222 |
| Wolf | 1/3 → **0/3** | 10 → 15 | 51 → 78 |
| Fischotter | 3/3 → 3/3 | 29 → 35 | 66 → 74 |

Arten am Ende: Seed 1/2/3 vorher 9 / 8 / 10, nachher 9 / 9 / 10 von 12. Die Stockente stirbt in einem Lauf aus (Hunger 43 %),
der Wolf verliert seinen letzten Lauf (Hunger 96 %), der Baummarder hält sich in allen drei. Keine Zahl ist nachgestellt.

## Was bleibt

- **Erster Sommer:** 801 Durst-Tode (vorher 2364), im zweiten Sommer 27. 84–92 % der Toten kennen kein Wasser, im
  Median 30 Schritte entfernt. Die Landschaft ist im ersten Sommer viel trockener als im zweiten (Wasser baut sich erst
  auf) und die Tiere starten ohne Rücksicht auf Wasser. Möglich: Wasser vor dem Start einschwingen lassen oder Start in
  Wassernähe (alter Ansatz `job/009`). Entscheidung Adrian.
- **Pendeln beim Trinken:** Tiere trinken in Schlucken und entscheiden alle 10 Ticks neu; ohne Hysterese hören sie bei
  Durst um 0,4 auf. Gehört zu Phase 1.
- **Weg:** `Step` ist gierig ohne Wegsuche; kaum Tode mit nasser bekannter Stelle (1–2 %), also kein Engpass.
- **Hitze** erhöht den Durst nicht. Wasser aus Nahrung ist für alle Pflanzen gleich.
- **Leistung:** `leistung` 1,28 → 1,31 ms je Tick (+2 %), über dem Budget wie vorher.

## Nachtrag: Start am Wasser (8db7b1b)

Entscheidung Adrian (15.12.2026): Tiere starten nahe Wasser, die Landschaft bleibt. Beim Start führen nur die gegrabenen
Teiche offenes Wasser (150–220 Felder je Seed, 20–25 % des Landes in 6 Schritten). Startfeld jetzt höchstens 8 Schritte
über Land von einem Teichufer (`StartWaterSteps`, nasser Boden zählt nicht, wie Ansatz `job/009b`), das Ufer steht als
gemerkte Trinkstelle im Gedächtnis. Ohne Ufer im Lebensraum startet eine Art wie bisher. Zuwanderer bleiben unverändert
(sie kommen von außen). Test: `StartAmWasserTests`. [Tabellen](durst/2026-12-15-start-am-wasser-8db7b1b.md).

| Durst-Tode, 2 Jahre, Seeds 1–3 | Frühling | Sommer | Herbst | Winter | Sommer J1 | Sommer J2 |
|---|---|---|---|---|---|---|
| 2aba9d9 | 248 | 828 | 353 | 466 | 801 | 27 |
| 8db7b1b | 83 | 346 | 185 | 674 | 327 | 19 |

Die meisten übrigen Durst-Toten im ersten Sommer sehen Wasser und verhungern zugleich (am Ufer drängen sich mehr
Tiere); im Winter steigen die Durst-Tode, ebenfalls mit Hunger. Das ist Phase 1.

Referenzlauf [8db7b1b](referenz/2026-12-15-8db7b1b.md) (5 Jahre, Seeds 1–3) gegen 2aba9d9: Durst-Tode 3056 → 2555
(Frühling / Sommer / Herbst / Winter 485 / 577 / 278 / 1215), Hunger 21953 → 24587. Arten am Ende 9 / 9 / 10 → 10 / 9 / 9.
Stockente wieder 3/3 Läufe, Feldmaus 2/3 → 1/3, Waldkauz und Wolf 0/3.

## Bilder

Spielstart nach dem Start am Wasser (8db7b1b, `--beobachter --alles-sichtbar --ohne-hud --zoom=40 --uhr=12`): 143–149 FPS,
langsamstes 1 % 100–138 FPS. Bild liegt neben dem Repo (`durst-start-nachher.png`). Zum Gedächtnis und zur Suche selbst: Ein Standbild zeigt keinen Unterschied, nur wohin ein durstiges Tier über Tage läuft. Prüfen im
Spiel: Tiere im Sommer (`--tag=15`) beobachten; durstige laufen geradlinig bergab statt auf der Stelle zu tappen.
