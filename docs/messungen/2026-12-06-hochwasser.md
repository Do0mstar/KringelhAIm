# Hochwasser: Regen nach Jahressumme und Grundwasser (06.12.2026, ADR 0013)

Welt Küste/Gebirge 192×128. Vorher: main (8b68645). Nachher: dieser Zweig.
Hochwasser mit dem neuen Runner-Modus `wasser` (2 Jahre, Zuwanderung aus), Tiere mit `lauf` (5 Jahre, Seeds 1–5, Zuwanderung aus).

## Hochwasser

Überflutet: mehr als 0,15 Schichthöhen (m) Wasser, einmal am Tag gemessen. Trinkstelle: mehr als 0,01 m.
„Regen je Jahr“ zählt nur Regen, Schnee kommt dazu. Der Ankunftsort ist der, den die Ankunft am Ende wählen würde.

### Vorher

| Seed | Regen je Jahr | Schicht 1 (Felder) | Spitze Schicht 1 | Spitze Schicht 2 | Mittel Schicht 1 | mehr als die Hälfte der Tage nass (Schicht 1 / 2) | Trinkstellen Sommer / Jahr | Ankunftsort nass (Feld / Umkreis 2) |
|---|---|---|---|---|---|---|---|---|
| 1 | 2016 mm | 6974 | 72 % | 38 % | 17 % | 6 % / 4 % | 6,9 % / 19,6 % | 0 % / 0 % |
| 2 | 2116 mm | 3896 | 73 % | 82 % | 29 % | 25 % / 22 % | 21,8 % / 29,8 % | 0 % / 0 % |
| 3 | 2621 mm | 6565 | 75 % | 57 % | 37 % | 35 % / 3 % | 23,2 % / 28,2 % | 0 % / 16 % |
| 1337 | 1997 mm | 6707 | 61 % | 34 % | 18 % | 6 % / 3 % | 12,7 % / 20,6 % | 0 % / 0 % |

### Nachher

| Seed | Regen je Jahr | Schicht 1 (Felder) | Spitze Schicht 1 | Spitze Schicht 2 | Mittel Schicht 1 | mehr als die Hälfte der Tage nass (Schicht 1 / 2) | Trinkstellen Sommer / Jahr | Ankunftsort nass (Feld / Umkreis 2) |
|---|---|---|---|---|---|---|---|---|
| 1 | 504 mm | 6974 | 6 % | 4 % | 6 % | 6 % / 4 % | 4,0 % / 4,4 % | 0 % / 0 % |
| 2 | 529 mm | 3844 | 36 % | 6 % | 17 % | 9 % / 3 % | 5,2 % / 6,2 % | 0 % / 0 % |
| 3 | 655 mm | 6564 | 17 % | 3 % | 6 % | 5 % / 3 % | 4,3 % / 5,9 % | 0 % / 0 % |
| 1337 | 499 mm | 6705 | 6 % | 3 % | 6 % | 6 % / 3 % | 4,0 % / 4,1 % | 0 % / 0 % |

Die Spitzen fallen von 61–75 % auf 6–36 % von Schicht 1. Was mehr als die Hälfte der Tage nass bleibt, sind Teiche,
Senken ohne Abfluss und Küstenmarsch (5–9 %). In Seed 2 und 3 steht das Tiefland nach langen Regenzeiten noch
kurz unter Wasser und läuft dann binnen Tagen leer; so bleibt Hochwasser als seltenes Ereignis erhalten.
Pfützen zum Trinken gibt es deutlich weniger (Sommer 4–5 % der Landfelder statt 7–23 %).

## Zwischenstände (2 Jahre, Seeds 1–3, Arten am Ende)

| Stand | Seed 1 | Seed 2 | Seed 3 | Auffällig |
|---|---|---|---|---|
| vorher (main) | 9 | 7 | 9 | Schilf 78 %, Laubbaum 43 % |
| Regen 0,05 + Grundwasser, Verdunstung wie bisher (5 Jahre) | 0 | 0 | 2 | Bewuchs vertrocknet im ersten Jahr, Tiere verdursten |
| + Verdunstung Boden 0,1, Pflanzenverbrauch 35 %, offenes Wasser 0,02 | 10 | 8 | 10 | Schilf 11 % |
| + Grundwasser nur bis Meereshöhe, kapillarer Aufstieg | 9 | 10 | 10 | Schilf 16 % |
| + Schilf Feuchte-Optimum 0,65 statt 0,9 (gewählt) | 7 | 9 | 10 | Schilf 41 % |
| Gegenprobe: Boden 0,15, Pflanzen 50 % (5 Jahre, verworfen) | 3 | 2 | 4 | Durst ab Jahr 1 |

## Langzeitlauf vorher (5 Jahre, Seeds 1–5)

Arten am Ende erhalten: Seed 1: 8/11, Seed 2: 6/11, Seed 3: 2/11, Seed 4: 6/11, Seed 5: 7/11

| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 4/5 | 557 | 403 | 0 | 1185 | 478 | 1×, ab Jahr 4,3 | 9 | Durst 33 % |
| Reh | 4/5 | 186 | 153 | 0 | 339 | 136 | 1×, ab Jahr 3,9 | 13 | Hunger 41 % |
| Wildschwein | 5/5 | 111 | 86 | 5 | 429 | 106 | nie | 0 | Hunger 46 % |
| Feldmaus | 1/5 | 743 | 188 | 0 | 1584 | 65 | 4×, ab Jahr 1,1 | 148 | gefressen 66 % |
| Eichhörnchen | 3/5 | 223 | 234 | 0 | 1338 | 38 | 2×, ab Jahr 0,9 | 62 | Hunger 69 % |
| Stockente | 5/5 | 149 | 86 | 1 | 486 | 37 | nie | 0 | Durst 45 % |
| Dachs | 4/5 | 74 | 113 | 0 | 291 | 62 | 1×, ab Jahr 3,9 | 13 | Hunger 55 % |
| Waldkauz | 0/5 | 56 | 13 | 0 | 101 | 0 | 5×, ab Jahr 1,2 | 221 | Hunger 100 % |
| Baummarder | 0/5 | 46 | 15 | 0 | 77 | 0 | 5×, ab Jahr 1,2 | 191 | Hunger 57 % |
| Fuchs | 2/5 | 56 | 28 | 0 | 131 | 3 | 3×, ab Jahr 2,4 | 46 | Hunger 56 % |
| Wolf | 1/5 | 46 | 13 | 0 | 75 | 0 | 4×, ab Jahr 1,9 | 122 | Hunger 73 % |

| Pflanze | Start Ø | Min Ø | Ende Ø | Ende in % vom Start | unter 1 % gefallen (Läufe, erstes Jahr) |
|---|---|---|---|---|---|
| Wiesengras | 3635 | 974 | 3086 | 84 % | nie |
| Wildblumen | 816 | 100 | 146 | 18 % | nie |
| Wildgetreide | 490 | 70 | 93 | 19 % | nie |
| Schilf | 476 | 96 | 275 | 54 % | nie |
| Beerenstrauch | 801 | 163 | 316 | 39 % | nie |
| Laubbaum | 2081 | 638 | 1112 | 53 % | nie |
| Nadelbaum | 499 | 297 | 556 | 115 % | nie |

## Langzeitlauf nachher (5 Jahre, Seeds 1–5)

Arten am Ende erhalten: Seed 1: 6/11, Seed 2: 6/11, Seed 3: 2/11, Seed 4: 2/11, Seed 5: 9/11

| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 3/5 | 557 | 470 | 0 | 1154 | 397 | 2×, ab Jahr 4,0 | 23 | gefressen 39 % |
| Reh | 3/5 | 186 | 207 | 0 | 691 | 260 | 2×, ab Jahr 4,1 | 22 | Hunger 42 % |
| Wildschwein | 3/5 | 111 | 199 | 0 | 1164 | 382 | 2×, ab Jahr 4,1 | 22 | Hunger 53 % |
| Feldmaus | 1/5 | 743 | 562 | 0 | 3898 | 325 | 4×, ab Jahr 1,0 | 117 | gefressen 46 % |
| Eichhörnchen | 3/5 | 223 | 982 | 0 | 2588 | 742 | 2×, ab Jahr 4,0 | 24 | Hunger 60 % |
| Stockente | 1/5 | 149 | 93 | 0 | 470 | 0 | 4×, ab Jahr 1,7 | 83 | Durst 45 % |
| Dachs | 3/5 | 74 | 317 | 0 | 812 | 320 | 2×, ab Jahr 4,1 | 22 | Hunger 64 % |
| Waldkauz | 0/5 | 56 | 16 | 0 | 102 | 0 | 5×, ab Jahr 1,3 | 187 | Hunger 96 % |
| Baummarder | 3/5 | 46 | 32 | 0 | 102 | 5 | 2×, ab Jahr 4,7 | 6 | Hunger 51 % |
| Fuchs | 5/5 | 56 | 80 | 4 | 169 | 52 | nie | 0 | Hunger 44 % |
| Wolf | 0/5 | 46 | 16 | 0 | 70 | 0 | 5×, ab Jahr 1,9 | 97 | Hunger 88 % |

| Pflanze | Start Ø | Min Ø | Ende Ø | Ende in % vom Start | unter 1 % gefallen (Läufe, erstes Jahr) |
|---|---|---|---|---|---|
| Wiesengras | 3635 | 1273 | 5512 | 157 % | nie |
| Wildblumen | 816 | 285 | 564 | 70 % | nie |
| Wildgetreide | 490 | 294 | 705 | 144 % | nie |
| Schilf | 476 | 37 | 46 | 10 % | nie |
| Beerenstrauch | 801 | 359 | 1277 | 163 % | nie |
| Laubbaum | 2081 | 1218 | 2677 | 132 % | nie |
| Nadelbaum | 499 | 448 | 1210 | 236 % | nie |

## Was im Log stand

- Der Bewuchs gedeiht deutlich besser (Laubbaum 132 % statt 53 %, Beerenstrauch 163 % statt 39 %). Pflanzenfresser
  vermehren sich daraufhin stark: in Seed 4 bis Ende Jahr 4 auf 2400 Eichhörnchen, 700 Dachse, 540 Rehe.
- In Seed 3 und 4 bricht dieser Bestand Ende Winter von Jahr 4 zusammen (Hunger, dann Durst und Räuber), mehrere
  Arten sterben aus. Das ist ein Boom-und-Absturz der Pflanzenfresser, kein Hochwasser- oder Trinkwasserproblem;
  die Räuber halten die Bestände nicht klein (Waldkauz und Wolf sterben weiter früh aus).
- Die Stockente stirbt öfter aus (4 von 5 Läufen, vorher nie): ihr fehlen die vielen Pfützen, häufigste Ursache Durst.
