# Referenzlauf 2026-12-16, Commit 42b8f2e

**Achtung: Der Code enthielt Änderungen, die nicht in diesem Commit stehen.**

| Merkmal | Wert |
|---|---|
| Datum, Commit | 2026-12-16, 42b8f2e |
| Karte, Seeds, Jahre | 192×128, Seeds 1, 2, 3, 5 Jahre |
| Zuwanderung | aus |
| Startbestand (Seed 1 / 2 / 3) | Feldhase 521/607/478, Reh 174/202/159, Wildschwein 104/121/96, Feldmaus 695/809/637, Eichhörnchen 208/243/191, Stockente 139/162/127, Dachs 69/81/64, Waldkauz 52/61/48, Baummarder 43/51/40, Fuchs 52/61/48, Wolf 43/51/40, Fischotter 43/51/40 |
| Daten (SHA-256, gekürzt) | tiere.json 5e763943f787, pflanzen.json c961fdacb266, fische.json 517a7bcd9aab |
| Prüfsumme der Welt am Ende | Seed 1: 3295a7074a201bdd, Seed 2: caefb48e56e81f13, Seed 3: 7400c50dd5f4f505 |
| Sekunden je Inseljahr (Läufe gleichzeitig gerechnet) | Mittel 149,4; Seed 1: 163,8, Seed 2: 122,6, Seed 3: 161,9 |
| Teuerste Systeme (ms je Tick, Mittel) | CreatureSystem 3,375, HydrologySystem 0,719, VegetationSystem 0,218 |

## Kontrollrechnung

Ende − Anfang = Geburten − Tode + Zuzüge − Abgänge, je Seed, Art und Jahr. Abgänge gibt es im Modell bisher nicht (kein Tier verlässt die Karte).

Geht in allen 180 Artenjahren auf.

## Langzeitlauf: 5 Jahre, Welt 192×128, Seeds 1, 2, 3

### Zuwanderung aus

Arten am Ende erhalten: Seed 1: 11/12, Seed 2: 7/12, Seed 3: 10/12

| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 2/3 | 535 | 247 | 0 | 1180 | 105 | 1×, ab Jahr 2,5 | 51 | Hunger 57 % |
| Reh | 3/3 | 178 | 146 | 35 | 369 | 163 | nie | 0 | Hunger 54 % |
| Wildschwein | 3/3 | 107 | 144 | 17 | 478 | 218 | nie | 0 | Hunger 62 % |
| Feldmaus | 2/3 | 714 | 465 | 0 | 2480 | 165 | 1×, ab Jahr 1,1 | 79 | Hunger 49 % |
| Eichhörnchen | 3/3 | 214 | 831 | 24 | 2625 | 1040 | nie | 0 | Hunger 73 % |
| Stockente | 3/3 | 143 | 141 | 13 | 470 | 112 | nie | 0 | Hunger 51 % |
| Dachs | 3/3 | 71 | 399 | 64 | 1083 | 695 | nie | 0 | Hunger 80 % |
| Waldkauz | 0/3 | 54 | 12 | 0 | 99 | 0 | 3×, ab Jahr 1,2 | 187 | Hunger 100 % |
| Baummarder | 2/3 | 45 | 29 | 0 | 103 | 16 | 1×, ab Jahr 4,8 | 5 | Hunger 90 % |
| Fuchs | 3/3 | 54 | 72 | 15 | 173 | 55 | nie | 0 | Hunger 85 % |
| Wolf | 1/3 | 45 | 20 | 0 | 80 | 2 | 2×, ab Jahr 2,5 | 72 | Hunger 99 % |
| Fischotter | 3/3 | 45 | 24 | 4 | 82 | 21 | nie | 0 | Hunger 95 % |

Raten je 1.000 Tiertage (Tiertage = Summe der täglichen Bestände), alle Seeds zusammen. Ausgestorben je Seed 1 / 2 / 3: Jahr und Tag, an dem der Bestand auf 0 fiel; mit Pfeil: erstes Mal → endgültig.

| Art | Tiertage je Lauf Ø | Geburten | Tode | Hunger | Durst | Alter | Kälte | gefressen | ausgestorben je Seed | wieder aufgetaucht |
|---|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 74236 | 16,8 | 22,6 | 12,9 | 0,6 | 1,4 | 0,0 | 7,8 | lebt / J3 T28 / lebt | 0 |
| Reh | 43754 | 11,5 | 11,8 | 6,4 | 0,8 | 0,3 | 0,0 | 4,4 | lebt / lebt / lebt | 0 |
| Wildschwein | 43344 | 18,5 | 16,0 | 9,9 | 1,0 | 0,1 | 0,0 | 5,1 | lebt / lebt / lebt | 0 |
| Feldmaus | 139525 | 27,0 | 30,9 | 15,2 | 0,7 | 4,4 | 0,0 | 10,5 | lebt / J2 T4 / lebt | 0 |
| Eichhörnchen | 249432 | 15,9 | 12,6 | 9,2 | 0,1 | 0,5 | 0,0 | 2,8 | lebt / lebt / lebt | 0 |
| Stockente | 42402 | 13,4 | 14,2 | 7,2 | 0,6 | 0,8 | 0,0 | 5,6 | lebt / lebt / lebt | 0 |
| Dachs | 119615 | 8,7 | 3,5 | 2,8 | 0,3 | 0,4 | 0,0 | 0,0 | lebt / lebt / lebt | 0 |
| Waldkauz | 3565 | 10,2 | 25,2 | 25,2 | 0,0 | 0,0 | 0,0 | 0,0 | J4 T13 / J2 T12 / J2 T16 | 0 |
| Baummarder | 8817 | 7,5 | 10,7 | 9,6 | 0,2 | 0,9 | 0,0 | 0,0 | lebt / J5 T47 / lebt | 0 |
| Fuchs | 21477 | 8,8 | 8,7 | 7,4 | 0,5 | 0,8 | 0,0 | 0,0 | lebt / lebt / lebt | 0 |
| Wolf | 6084 | 8,7 | 15,7 | 15,5 | 0,2 | 0,1 | 0,0 | 0,0 | lebt / J3 T27 / J4 T59 | 0 |
| Fischotter | 7117 | 6,7 | 10,0 | 9,5 | 0,0 | 0,5 | 0,0 | 0,0 | lebt / lebt / lebt | 0 |

| Pflanze | Start Ø | Min Ø | Ende Ø | Ende in % vom Start | unter 1 % gefallen (Läufe, erstes Jahr) |
|---|---|---|---|---|---|
| Wiesengras | 3527 | 1661 | 5030 | 142 % | nie |
| Wildblumen | 816 | 334 | 564 | 71 % | nie |
| Wildgetreide | 491 | 323 | 772 | 160 % | nie |
| Schilf | 572 | 249 | 892 | 149 % | nie |
| Beerenstrauch | 823 | 345 | 1061 | 132 % | nie |
| Laubbaum | 2061 | 1134 | 2435 | 120 % | nie |
| Nadelbaum | 403 | 307 | 655 | 162 % | nie |


## Bestand je Art und Jahr

Je Zelle Seed 1 / 2 / 3. Winterminimum: kleinster Tagesbestand im Winter. Verschwunden: Jahr, in dem der Bestand zum ersten Mal auf 0 fiel.

| Art | Jahr | Anfang | Mittel | Winterminimum | Ende | Geburten | Tode | Abweichung | verschwunden |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 1 | 521 / 607 / 478 | 697 / 845 / 710 | 74 / 79 / 297 | 74 / 79 / 297 | 652 / 876 / 644 | 1099 / 1404 / 825 | 0 | nie / 2,5 / nie |
| Feldhase | 2 | 74 / 79 / 297 | 66 / 4 / 272 | 60 / 1 / 230 | 60 / 1 / 230 | 79 / 0 / 273 | 93 / 78 / 340 | 0 |  |
| Feldhase | 3 | 60 / 1 / 230 | 99 / 0 / 373 | 82 / 0 / 399 | 82 / 0 / 399 | 134 / 0 / 392 | 112 / 1 / 223 | 0 |  |
| Feldhase | 4 | 82 / 0 / 399 | 63 / 0 / 288 | 58 / 0 / 179 | 58 / 0 / 179 | 91 / 0 / 266 | 115 / 0 / 486 | 0 |  |
| Feldhase | 5 | 58 / 0 / 179 | 88 / 0 / 205 | 71 / 0 / 243 | 71 / 0 / 243 | 124 / 0 / 215 | 111 / 0 / 151 | 0 |  |
| Reh | 1 | 174 / 202 / 159 | 219 / 290 / 208 | 122 / 141 / 117 | 122 / 141 / 117 | 168 / 233 / 163 | 220 / 294 / 205 | 0 | nie / nie / nie |
| Reh | 2 | 122 / 141 / 117 | 123 / 55 / 112 | 106 / 36 / 126 | 106 / 36 / 126 | 97 / 42 / 82 | 113 / 147 / 73 | 0 |  |
| Reh | 3 | 106 / 36 / 126 | 131 / 54 / 171 | 113 / 61 / 197 | 113 / 61 / 197 | 106 / 30 / 111 | 99 / 5 / 40 | 0 |  |
| Reh | 4 | 113 / 61 / 197 | 146 / 91 / 131 | 148 / 109 / 133 | 148 / 109 / 133 | 81 / 56 / 70 | 46 / 8 / 134 | 0 |  |
| Reh | 5 | 148 / 109 / 133 | 136 / 174 / 147 | 129 / 193 / 166 | 129 / 193 / 166 | 74 / 104 / 89 | 93 / 20 / 56 | 0 |  |
| Wildschwein | 1 | 104 / 121 / 96 | 159 / 191 / 174 | 119 / 73 / 128 | 119 / 73 / 128 | 211 / 252 / 240 | 196 / 300 / 208 | 0 | nie / nie / nie |
| Wildschwein | 2 | 119 / 73 / 128 | 122 / 27 / 179 | 132 / 18 / 229 | 133 / 18 / 256 | 138 / 23 / 201 | 124 / 78 / 73 | 0 |  |
| Wildschwein | 3 | 133 / 18 / 256 | 159 / 27 / 284 | 176 / 33 / 352 | 178 / 46 / 444 | 177 / 32 / 320 | 132 / 4 / 132 | 0 |  |
| Wildschwein | 4 | 178 / 46 / 444 | 187 / 57 / 163 | 180 / 66 / 155 | 180 / 96 / 203 | 150 / 55 / 164 | 148 / 5 / 405 | 0 |  |
| Wildschwein | 5 | 180 / 96 / 203 | 136 / 131 / 171 | 172 / 159 / 191 | 186 / 177 / 292 | 157 / 102 / 188 | 151 / 21 / 99 | 0 |  |
| Feldmaus | 1 | 695 / 809 / 637 | 700 / 929 / 633 | 465 / 11 / 308 | 465 / 11 / 308 | 1357 / 1884 / 1108 | 1587 / 2682 / 1437 | 0 | nie / 1,1 / nie |
| Feldmaus | 2 | 465 / 11 / 308 | 662 / 0 / 434 | 889 / 0 / 604 | 889 / 0 / 604 | 966 / 0 / 662 | 542 / 11 / 366 | 0 |  |
| Feldmaus | 3 | 889 / 0 / 604 | 1528 / 0 / 784 | 1019 / 0 / 606 | 1019 / 0 / 606 | 2351 / 0 / 1174 | 2221 / 0 / 1172 | 0 |  |
| Feldmaus | 4 | 1019 / 0 / 606 | 293 / 0 / 592 | 23 / 0 / 447 | 23 / 0 / 447 | 339 / 0 / 868 | 1335 / 0 / 1027 | 0 |  |
| Feldmaus | 5 | 23 / 0 / 447 | 9 / 0 / 412 | 10 / 0 / 486 | 10 / 0 / 486 | 11 / 0 / 573 | 24 / 0 / 534 | 0 |  |
| Eichhörnchen | 1 | 208 / 243 / 191 | 522 / 629 / 539 | 165 / 115 / 277 | 165 / 115 / 277 | 723 / 877 / 740 | 766 / 1005 / 654 | 0 | nie / nie / nie |
| Eichhörnchen | 2 | 165 / 115 / 277 | 340 / 41 / 524 | 427 / 48 / 658 | 427 / 48 / 658 | 359 / 29 / 605 | 97 / 96 / 224 | 0 |  |
| Eichhörnchen | 3 | 427 / 48 / 658 | 1049 / 121 / 1222 | 1103 / 163 / 1452 | 1103 / 163 / 1452 | 1079 / 120 / 1128 | 403 / 5 / 334 | 0 |  |
| Eichhörnchen | 4 | 1103 / 163 / 1452 | 1717 / 432 / 1276 | 1911 / 544 / 820 | 1911 / 544 / 820 | 1449 / 423 / 1088 | 641 / 42 / 1720 | 0 |  |
| Eichhörnchen | 5 | 1911 / 544 / 820 | 1960 / 1209 / 891 | 1016 / 1120 / 983 | 1016 / 1120 / 983 | 1479 / 1074 / 713 | 2374 / 498 / 550 | 0 |  |
| Stockente | 1 | 139 / 162 / 127 | 248 / 343 / 252 | 28 / 60 / 103 | 28 / 60 / 103 | 228 / 311 / 212 | 339 / 413 / 236 | 0 | nie / nie / nie |
| Stockente | 2 | 28 / 60 / 103 | 21 / 18 / 123 | 19 / 15 / 123 | 19 / 15 / 123 | 15 / 14 / 108 | 24 / 59 / 88 | 0 |  |
| Stockente | 3 | 19 / 15 / 123 | 44 / 27 / 280 | 40 / 28 / 259 | 40 / 28 / 259 | 39 / 14 / 218 | 18 / 1 / 82 | 0 |  |
| Stockente | 4 | 40 / 28 / 259 | 67 / 50 / 252 | 59 / 53 / 208 | 59 / 53 / 208 | 58 / 32 / 180 | 39 / 7 / 231 | 0 |  |
| Stockente | 5 | 59 / 53 / 208 | 65 / 105 / 225 | 28 / 105 / 202 | 28 / 105 / 202 | 60 / 78 / 143 | 91 / 26 / 149 | 0 |  |
| Dachs | 1 | 69 / 81 / 64 | 121 / 158 / 118 | 132 / 170 / 131 | 132 / 170 / 131 | 68 / 102 / 72 | 5 / 13 / 5 | 0 | nie / nie / nie |
| Dachs | 2 | 132 / 170 / 131 | 200 / 191 / 214 | 236 / 218 / 244 | 236 / 218 / 244 | 116 / 94 / 122 | 12 / 46 / 9 | 0 |  |
| Dachs | 3 | 236 / 218 / 244 | 427 / 359 / 390 | 494 / 407 / 438 | 494 / 407 / 438 | 272 / 201 / 236 | 14 / 12 / 42 | 0 |  |
| Dachs | 4 | 494 / 407 / 438 | 688 / 654 / 525 | 747 / 740 / 327 | 747 / 740 / 327 | 321 / 361 / 297 | 68 / 28 / 408 | 0 |  |
| Dachs | 5 | 747 / 740 / 327 | 820 / 958 / 158 | 896 / 1018 / 170 | 896 / 1018 / 170 | 330 / 430 / 89 | 181 / 152 / 246 | 0 |  |
| Waldkauz | 1 | 52 / 61 / 48 | 53 / 68 / 47 | 17 / 40 / 15 | 17 / 40 / 15 | 33 / 39 / 34 | 68 / 60 / 67 | 0 | 3,2 / 1,2 / 1,3 |
| Waldkauz | 2 | 17 / 40 / 15 | 5 / 2 / 2 | 1 / 0 / 0 | 1 / 0 / 0 | 3 / 0 / 0 | 19 / 40 / 15 | 0 |  |
| Waldkauz | 3 | 1 / 0 / 0 | 1 / 0 / 0 | 1 / 0 / 0 | 1 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 |  |
| Waldkauz | 4 | 1 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 1 / 0 / 0 | 0 |  |
| Waldkauz | 5 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 |  |
| Baummarder | 1 | 43 / 51 / 40 | 73 / 91 / 65 | 71 / 75 / 71 | 71 / 75 / 71 | 38 / 53 / 35 | 10 / 29 / 4 | 0 | nie / 4,8 / nie |
| Baummarder | 2 | 71 / 75 / 71 | 28 / 10 / 21 | 23 / 3 / 14 | 23 / 3 / 14 | 10 / 0 / 2 | 58 / 72 / 59 | 0 |  |
| Baummarder | 3 | 23 / 3 / 14 | 30 / 3 / 16 | 28 / 3 / 15 | 28 / 3 / 15 | 12 / 0 / 7 | 7 / 0 / 6 | 0 |  |
| Baummarder | 4 | 28 / 3 / 15 | 32 / 3 / 18 | 32 / 3 / 17 | 32 / 3 / 17 | 15 / 0 / 8 | 11 / 0 / 6 | 0 |  |
| Baummarder | 5 | 32 / 3 / 17 | 44 / 1 / 6 | 45 / 0 / 4 | 45 / 0 / 4 | 19 / 0 / 0 | 6 / 3 / 13 | 0 |  |
| Fuchs | 1 | 52 / 61 / 48 | 93 / 106 / 93 | 97 / 92 / 100 | 97 / 92 / 100 | 52 / 57 / 60 | 7 / 26 / 8 | 0 | nie / nie / nie |
| Fuchs | 2 | 97 / 92 / 100 | 55 / 27 / 79 | 51 / 18 / 77 | 51 / 18 / 77 | 23 / 6 / 32 | 69 / 80 / 55 | 0 |  |
| Fuchs | 3 | 51 / 18 / 77 | 67 / 19 / 119 | 70 / 18 / 124 | 70 / 18 / 124 | 31 / 3 / 78 | 12 / 3 / 31 | 0 |  |
| Fuchs | 4 | 70 / 18 / 124 | 73 / 21 / 146 | 70 / 19 / 90 | 70 / 19 / 90 | 42 / 5 / 84 | 42 / 4 / 118 | 0 |  |
| Fuchs | 5 | 70 / 19 / 90 | 78 / 20 / 78 | 69 / 15 / 82 | 69 / 15 / 82 | 45 / 7 / 43 | 46 / 11 / 51 | 0 |  |
| Wolf | 1 | 43 / 51 / 40 | 43 / 51 / 40 | 40 / 49 / 35 | 61 / 71 / 58 | 21 / 28 / 23 | 3 / 8 / 5 | 0 | nie / 2,5 / 4,0 |
| Wolf | 2 | 61 / 71 / 58 | 45 / 35 / 32 | 22 / 6 / 6 | 22 / 6 / 6 | 26 / 16 / 13 | 65 / 81 / 65 | 0 |  |
| Wolf | 3 | 22 / 6 / 6 | 30 / 2 / 4 | 17 / 0 / 4 | 19 / 0 / 4 | 23 / 2 / 0 | 26 / 8 / 2 | 0 |  |
| Wolf | 4 | 19 / 0 / 4 | 13 / 0 / 3 | 7 / 0 / 0 | 7 / 0 / 0 | 4 / 0 / 0 | 16 / 0 / 4 | 0 |  |
| Wolf | 5 | 7 / 0 / 0 | 7 / 0 / 0 | 6 / 0 / 0 | 6 / 0 / 0 | 3 / 0 / 0 | 4 / 0 / 0 | 0 |  |
| Fischotter | 1 | 43 / 51 / 40 | 50 / 72 / 55 | 8 / 30 / 42 | 8 / 30 / 42 | 17 / 32 / 21 | 52 / 53 / 19 | 0 | nie / nie / nie |
| Fischotter | 2 | 8 / 30 / 42 | 8 / 7 / 18 | 9 / 7 / 13 | 9 / 7 / 13 | 5 / 2 / 1 | 4 / 25 / 30 | 0 |  |
| Fischotter | 3 | 9 / 7 / 13 | 13 / 11 / 17 | 15 / 12 / 15 | 15 / 12 / 15 | 8 / 5 / 11 | 2 / 0 / 9 | 0 |  |
| Fischotter | 4 | 15 / 12 / 15 | 22 / 13 / 9 | 24 / 12 / 7 | 24 / 12 / 7 | 10 / 4 / 3 | 1 / 4 / 11 | 0 |  |
| Fischotter | 5 | 24 / 12 / 7 | 40 / 15 / 7 | 43 / 15 / 6 | 43 / 15 / 6 | 21 / 4 / 0 | 2 / 1 / 1 | 0 |  |

## Raten je Art und Seed

Je 1.000 Tiertage über den ganzen Lauf. Absolute Todeszahlen hängen vom Bestand ab, zum Vergleichen die Raten nehmen. Ausgestorben: Jahr und Tag, an dem der Bestand zum ersten Mal auf 0 fiel, und ab wann die Art bis zum Ende fehlt.

| Art | Seed | Tiertage | Geburten | Tode | Hunger | Durst | Alter | Kälte | gefressen | zuerst ausgestorben | endgültig ausgestorben | wieder aufgetaucht |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 1 | 60804 | 17,8 | 25,2 | 13,7 | 0,6 | 0,9 | 0,0 | 10,0 | – | – | 0 |
| Feldhase | 2 | 50985 | 17,2 | 29,1 | 18,3 | 0,6 | 0,7 | 0,0 | 9,4 | J3 T28 | J3 T28 | 0 |
| Feldhase | 3 | 110919 | 16,1 | 18,3 | 9,9 | 0,5 | 2,0 | 0,0 | 5,9 | – | – | 0 |
| Reh | 1 | 45230 | 11,6 | 12,6 | 5,2 | 1,0 | 0,4 | 0,0 | 6,0 | – | – | 0 |
| Reh | 2 | 39850 | 11,7 | 11,9 | 6,9 | 0,5 | 0,2 | 0,0 | 4,3 | – | – | 0 |
| Reh | 3 | 46182 | 11,2 | 11,0 | 7,2 | 0,8 | 0,3 | 0,0 | 2,8 | – | – | 0 |
| Wildschwein | 1 | 45772 | 18,2 | 16,4 | 7,8 | 1,6 | 0,1 | 0,0 | 7,0 | – | – | 0 |
| Wildschwein | 2 | 25968 | 17,9 | 15,7 | 9,0 | 0,5 | 0,1 | 0,0 | 6,1 | – | – | 0 |
| Wildschwein | 3 | 58291 | 19,1 | 15,7 | 11,9 | 0,7 | 0,1 | 0,0 | 3,1 | – | – | 0 |
| Feldmaus | 1 | 191537 | 26,2 | 29,8 | 15,9 | 1,1 | 4,5 | 0,0 | 8,2 | – | – | 0 |
| Feldmaus | 2 | 55752 | 33,8 | 48,3 | 17,2 | 0,6 | 2,5 | 0,0 | 28,0 | J2 T4 | J2 T4 | 0 |
| Feldmaus | 3 | 171286 | 25,6 | 26,5 | 13,8 | 0,3 | 4,9 | 0,0 | 7,5 | – | – | 0 |
| Eichhörnchen | 1 | 335338 | 15,2 | 12,8 | 9,4 | 0,1 | 0,5 | 0,0 | 2,8 | – | – | 0 |
| Eichhörnchen | 2 | 145846 | 17,3 | 11,3 | 7,4 | 0,1 | 0,4 | 0,0 | 3,4 | – | – | 0 |
| Eichhörnchen | 3 | 267112 | 16,0 | 13,0 | 9,9 | 0,1 | 0,5 | 0,0 | 2,5 | – | – | 0 |
| Stockente | 1 | 26753 | 15,0 | 19,1 | 9,8 | 0,8 | 0,5 | 0,0 | 8,0 | – | – | 0 |
| Stockente | 2 | 32599 | 13,8 | 15,5 | 9,5 | 0,6 | 0,6 | 0,0 | 4,8 | – | – | 0 |
| Stockente | 3 | 67854 | 12,7 | 11,6 | 5,1 | 0,5 | 1,1 | 0,0 | 4,9 | – | – | 0 |
| Dachs | 1 | 135338 | 8,2 | 2,1 | 1,3 | 0,4 | 0,4 | 0,0 | 0,0 | – | – | 0 |
| Dachs | 2 | 139230 | 8,5 | 1,8 | 1,4 | 0,0 | 0,4 | 0,0 | 0,0 | – | – | 0 |
| Dachs | 3 | 84276 | 9,7 | 8,4 | 7,4 | 0,7 | 0,3 | 0,0 | 0,0 | – | – | 0 |
| Waldkauz | 1 | 3524 | 10,2 | 25,0 | 25,0 | 0,0 | 0,0 | 0,0 | 0,0 | J4 T13 | J4 T13 | 0 |
| Waldkauz | 2 | 4235 | 9,2 | 23,6 | 23,6 | 0,0 | 0,0 | 0,0 | 0,0 | J2 T12 | J2 T12 | 0 |
| Waldkauz | 3 | 2935 | 11,6 | 27,9 | 27,9 | 0,0 | 0,0 | 0,0 | 0,0 | J2 T16 | J2 T16 | 0 |
| Baummarder | 1 | 12403 | 7,6 | 7,4 | 6,3 | 0,1 | 1,0 | 0,0 | 0,0 | – | – | 0 |
| Baummarder | 2 | 6472 | 8,2 | 16,1 | 15,1 | 0,3 | 0,6 | 0,0 | 0,0 | J5 T47 | J5 T47 | 0 |
| Baummarder | 3 | 7575 | 6,9 | 11,6 | 10,4 | 0,3 | 0,9 | 0,0 | 0,0 | – | – | 0 |
| Fuchs | 1 | 21954 | 8,8 | 8,0 | 6,6 | 0,5 | 1,0 | 0,0 | 0,0 | – | – | 0 |
| Fuchs | 2 | 11590 | 6,7 | 10,7 | 9,5 | 0,0 | 1,2 | 0,0 | 0,0 | – | – | 0 |
| Fuchs | 3 | 30887 | 9,6 | 8,5 | 7,2 | 0,7 | 0,6 | 0,0 | 0,0 | – | – | 0 |
| Wolf | 1 | 8230 | 9,4 | 13,9 | 13,5 | 0,4 | 0,0 | 0,0 | 0,0 | – | – | 0 |
| Wolf | 2 | 5280 | 8,7 | 18,4 | 18,4 | 0,0 | 0,0 | 0,0 | 0,0 | J3 T27 | J3 T27 | 0 |
| Wolf | 3 | 4741 | 7,6 | 16,0 | 15,8 | 0,0 | 0,2 | 0,0 | 0,0 | J4 T59 | J4 T59 | 0 |
| Fischotter | 1 | 7970 | 7,7 | 7,7 | 7,2 | 0,1 | 0,4 | 0,0 | 0,0 | – | – | 0 |
| Fischotter | 2 | 7027 | 6,7 | 11,8 | 11,4 | 0,0 | 0,4 | 0,0 | 0,0 | – | – | 0 |
| Fischotter | 3 | 6355 | 5,7 | 11,0 | 10,4 | 0,0 | 0,6 | 0,0 | 0,0 | – | – | 0 |

## Geburten und Tode je Jahreszeit

Summe über 5 Jahre und Seeds 1, 2, 3. Einzelwerte je Jahr und Seed stehen in der CSV.

| Art | Zeit | Geburten | Hunger | Durst | Alter | Kälte | gefressen |
|---|---|---|---|---|---|---|---|
| Feldhase | Frühling | 1676 | 394 | 6 | 60 | 0 | 436 |
| Feldhase | Sommer | 1116 | 106 | 46 | 81 | 0 | 326 |
| Feldhase | Herbst | 954 | 477 | 38 | 70 | 0 | 399 |
| Feldhase | Winter | 0 | 1888 | 37 | 94 | 0 | 580 |
| Reh | Frühling | 755 | 324 | 12 | 6 | 0 | 205 |
| Reh | Sommer | 447 | 29 | 32 | 10 | 0 | 139 |
| Reh | Herbst | 304 | 82 | 18 | 10 | 0 | 113 |
| Reh | Winter | 0 | 406 | 38 | 10 | 0 | 119 |
| Wildschwein | Frühling | 557 | 728 | 17 | 2 | 0 | 196 |
| Wildschwein | Sommer | 703 | 22 | 34 | 2 | 0 | 185 |
| Wildschwein | Herbst | 373 | 93 | 14 | 2 | 0 | 151 |
| Wildschwein | Winter | 777 | 442 | 59 | 4 | 0 | 125 |
| Feldmaus | Frühling | 1641 | 1915 | 73 | 142 | 0 | 1528 |
| Feldmaus | Sommer | 4117 | 41 | 0 | 267 | 0 | 1047 |
| Feldmaus | Herbst | 4426 | 177 | 1 | 691 | 0 | 823 |
| Feldmaus | Winter | 1109 | 4246 | 219 | 756 | 0 | 1012 |
| Eichhörnchen | Frühling | 3227 | 2198 | 6 | 63 | 0 | 431 |
| Eichhörnchen | Sommer | 5890 | 21 | 3 | 54 | 0 | 127 |
| Eichhörnchen | Herbst | 2769 | 225 | 32 | 119 | 0 | 467 |
| Eichhörnchen | Winter | 0 | 4420 | 26 | 138 | 0 | 1079 |
| Stockente | Frühling | 1090 | 191 | 0 | 20 | 0 | 192 |
| Stockente | Sommer | 620 | 38 | 42 | 11 | 0 | 60 |
| Stockente | Herbst | 0 | 52 | 16 | 32 | 0 | 106 |
| Stockente | Winter | 0 | 639 | 15 | 41 | 0 | 348 |
| Dachs | Frühling | 1081 | 636 | 13 | 26 | 0 | 0 |
| Dachs | Sommer | 2030 | 4 | 38 | 26 | 0 | 0 |
| Dachs | Herbst | 0 | 14 | 5 | 28 | 0 | 0 |
| Dachs | Winter | 0 | 341 | 54 | 56 | 0 | 0 |
| Waldkauz | Frühling | 82 | 70 | 0 | 0 | 0 | 0 |
| Waldkauz | Sommer | 27 | 59 | 0 | 0 | 0 | 0 |
| Waldkauz | Herbst | 0 | 110 | 0 | 0 | 0 | 0 |
| Waldkauz | Winter | 0 | 31 | 0 | 0 | 0 | 0 |
| Baummarder | Frühling | 127 | 207 | 0 | 5 | 0 | 0 |
| Baummarder | Sommer | 72 | 3 | 1 | 4 | 0 | 0 |
| Baummarder | Herbst | 0 | 0 | 1 | 7 | 0 | 0 |
| Baummarder | Winter | 0 | 45 | 3 | 8 | 0 | 0 |
| Fuchs | Frühling | 346 | 330 | 2 | 9 | 0 | 0 |
| Fuchs | Sommer | 222 | 8 | 11 | 9 | 0 | 0 |
| Fuchs | Herbst | 0 | 12 | 6 | 18 | 0 | 0 |
| Fuchs | Winter | 0 | 127 | 14 | 17 | 0 | 0 |
| Wolf | Frühling | 84 | 56 | 0 | 0 | 0 | 0 |
| Wolf | Sommer | 0 | 151 | 3 | 0 | 0 | 0 |
| Wolf | Herbst | 0 | 36 | 0 | 1 | 0 | 0 |
| Wolf | Winter | 75 | 40 | 0 | 0 | 0 | 0 |
| Fischotter | Frühling | 95 | 65 | 0 | 2 | 0 | 0 |
| Fischotter | Sommer | 49 | 7 | 0 | 2 | 0 | 0 |
| Fischotter | Herbst | 0 | 11 | 0 | 5 | 0 | 0 |
| Fischotter | Winter | 0 | 120 | 1 | 1 | 0 | 0 |

## Pflanzen je Jahreszeit

Summe der Dichte über alle Felder am Ende der Jahreszeit, dazu Fraß durch Tiere und Nettozuwachs (Wachstum minus natürliches Absterben). Mittel der Seeds.

| Pflanze | Jahr | Zeit | Bestand | Fraß | Nettozuwachs |
|---|---|---|---|---|---|
| Wiesengras | 1 | Frühling | 9592 | 1734 | +7799 |
| Wildblumen | 1 | Frühling | 2453 | 91 | +1728 |
| Wildgetreide | 1 | Frühling | 1075 | 2 | +586 |
| Schilf | 1 | Frühling | 1165 | 59 | +651 |
| Beerenstrauch | 1 | Frühling | 960 | 144 | +281 |
| Laubbaum | 1 | Frühling | 2399 | 208 | +546 |
| Nadelbaum | 1 | Frühling | 464 | 42 | +104 |
| Wiesengras | 1 | Sommer | 7962 | 2702 | +1072 |
| Wildblumen | 1 | Sommer | 2101 | 609 | +256 |
| Wildgetreide | 1 | Sommer | 1361 | 117 | +403 |
| Schilf | 1 | Sommer | 952 | 141 | -72 |
| Beerenstrauch | 1 | Sommer | 896 | 148 | +84 |
| Laubbaum | 1 | Sommer | 2044 | 205 | -150 |
| Nadelbaum | 1 | Sommer | 461 | 37 | +34 |
| Wiesengras | 1 | Herbst | 4686 | 2758 | -519 |
| Wildblumen | 1 | Herbst | 1035 | 488 | -578 |
| Wildgetreide | 1 | Herbst | 888 | 162 | -312 |
| Schilf | 1 | Herbst | 585 | 208 | -159 |
| Beerenstrauch | 1 | Herbst | 632 | 166 | -99 |
| Laubbaum | 1 | Herbst | 1581 | 268 | -196 |
| Nadelbaum | 1 | Herbst | 382 | 51 | -28 |
| Wiesengras | 1 | Winter | 2481 | 1494 | -711 |
| Wildblumen | 1 | Winter | 528 | 132 | -375 |
| Wildgetreide | 1 | Winter | 469 | 26 | -393 |
| Schilf | 1 | Winter | 285 | 134 | -166 |
| Beerenstrauch | 1 | Winter | 431 | 51 | -150 |
| Laubbaum | 1 | Winter | 1326 | 163 | -92 |
| Nadelbaum | 1 | Winter | 323 | 31 | -28 |
| Wiesengras | 2 | Frühling | 7267 | 618 | +5404 |
| Wildblumen | 2 | Frühling | 1200 | 17 | +689 |
| Wildgetreide | 2 | Frühling | 670 | 1 | +202 |
| Schilf | 2 | Frühling | 706 | 36 | +457 |
| Beerenstrauch | 2 | Frühling | 641 | 22 | +232 |
| Laubbaum | 2 | Frühling | 1726 | 75 | +475 |
| Nadelbaum | 2 | Frühling | 428 | 15 | +120 |
| Wiesengras | 2 | Sommer | 10219 | 834 | +3785 |
| Wildblumen | 2 | Sommer | 2817 | 166 | +1784 |
| Wildgetreide | 2 | Sommer | 1682 | 13 | +1024 |
| Schilf | 2 | Sommer | 1691 | 72 | +1058 |
| Beerenstrauch | 2 | Sommer | 1291 | 76 | +726 |
| Laubbaum | 2 | Sommer | 2544 | 74 | +891 |
| Nadelbaum | 2 | Sommer | 635 | 11 | +218 |
| Wiesengras | 2 | Herbst | 7934 | 1027 | -1258 |
| Wildblumen | 2 | Herbst | 1961 | 236 | -620 |
| Wildgetreide | 2 | Herbst | 1364 | 38 | -280 |
| Schilf | 2 | Herbst | 1547 | 108 | -36 |
| Beerenstrauch | 2 | Herbst | 1196 | 95 | -1 |
| Laubbaum | 2 | Herbst | 2441 | 118 | +15 |
| Nadelbaum | 2 | Herbst | 602 | 19 | -14 |
| Wiesengras | 2 | Winter | 4801 | 1050 | -2083 |
| Wildblumen | 2 | Winter | 976 | 134 | -851 |
| Wildgetreide | 2 | Winter | 697 | 21 | -645 |
| Schilf | 2 | Winter | 786 | 250 | -510 |
| Beerenstrauch | 2 | Winter | 788 | 81 | -327 |
| Laubbaum | 2 | Winter | 2017 | 154 | -270 |
| Nadelbaum | 2 | Winter | 485 | 33 | -84 |
| Wiesengras | 3 | Frühling | 8606 | 960 | +4766 |
| Wildblumen | 3 | Frühling | 1731 | 58 | +812 |
| Wildgetreide | 3 | Frühling | 1048 | 8 | +358 |
| Schilf | 3 | Frühling | 1146 | 156 | +516 |
| Beerenstrauch | 3 | Frühling | 1211 | 70 | +493 |
| Laubbaum | 3 | Frühling | 2640 | 134 | +757 |
| Nadelbaum | 3 | Frühling | 599 | 35 | +149 |
| Wiesengras | 3 | Sommer | 9198 | 1387 | +1979 |
| Wildblumen | 3 | Sommer | 2270 | 298 | +838 |
| Wildgetreide | 3 | Sommer | 1722 | 47 | +721 |
| Schilf | 3 | Sommer | 1714 | 196 | +764 |
| Beerenstrauch | 3 | Sommer | 1654 | 172 | +616 |
| Laubbaum | 3 | Sommer | 3059 | 185 | +604 |
| Nadelbaum | 3 | Sommer | 757 | 36 | +195 |
| Wiesengras | 3 | Herbst | 7138 | 1854 | -207 |
| Wildblumen | 3 | Herbst | 1523 | 352 | -394 |
| Wildgetreide | 3 | Herbst | 1365 | 124 | -234 |
| Schilf | 3 | Herbst | 1420 | 254 | -40 |
| Beerenstrauch | 3 | Herbst | 1449 | 220 | +15 |
| Laubbaum | 3 | Herbst | 2864 | 283 | +88 |
| Nadelbaum | 3 | Herbst | 718 | 60 | +20 |
| Wiesengras | 3 | Winter | 4205 | 1603 | -1329 |
| Wildblumen | 3 | Winter | 725 | 228 | -570 |
| Wildgetreide | 3 | Winter | 670 | 99 | -595 |
| Schilf | 3 | Winter | 620 | 387 | -413 |
| Beerenstrauch | 3 | Winter | 947 | 147 | -355 |
| Laubbaum | 3 | Winter | 2353 | 312 | -199 |
| Nadelbaum | 3 | Winter | 575 | 82 | -60 |
| Wiesengras | 4 | Frühling | 7845 | 943 | +4583 |
| Wildblumen | 4 | Frühling | 1379 | 49 | +703 |
| Wildgetreide | 4 | Frühling | 1052 | 14 | +396 |
| Schilf | 4 | Frühling | 960 | 121 | +460 |
| Beerenstrauch | 4 | Frühling | 1386 | 99 | +537 |
| Laubbaum | 4 | Frühling | 2900 | 208 | +756 |
| Nadelbaum | 4 | Frühling | 704 | 57 | +185 |
| Wiesengras | 4 | Sommer | 9243 | 1091 | +2488 |
| Wildblumen | 4 | Sommer | 2064 | 308 | +994 |
| Wildgetreide | 4 | Sommer | 1849 | 58 | +855 |
| Schilf | 4 | Sommer | 1714 | 139 | +893 |
| Beerenstrauch | 4 | Sommer | 1883 | 245 | +742 |
| Laubbaum | 4 | Sommer | 3368 | 277 | +745 |
| Nadelbaum | 4 | Sommer | 851 | 63 | +210 |
| Wiesengras | 4 | Herbst | 6992 | 1330 | -921 |
| Wildblumen | 4 | Herbst | 1322 | 312 | -430 |
| Wildgetreide | 4 | Herbst | 1383 | 78 | -388 |
| Schilf | 4 | Herbst | 1485 | 193 | -36 |
| Beerenstrauch | 4 | Herbst | 1547 | 271 | -65 |
| Laubbaum | 4 | Herbst | 2992 | 371 | -5 |
| Nadelbaum | 4 | Herbst | 730 | 99 | -22 |
| Wiesengras | 4 | Winter | 4322 | 1231 | -1438 |
| Wildblumen | 4 | Winter | 646 | 154 | -523 |
| Wildgetreide | 4 | Winter | 710 | 46 | -627 |
| Schilf | 4 | Winter | 737 | 294 | -454 |
| Beerenstrauch | 4 | Winter | 996 | 168 | -384 |
| Laubbaum | 4 | Winter | 2397 | 368 | -227 |
| Nadelbaum | 4 | Winter | 561 | 92 | -76 |
| Wiesengras | 5 | Frühling | 8390 | 822 | +4890 |
| Wildblumen | 5 | Frühling | 1264 | 47 | +665 |
| Wildgetreide | 5 | Frühling | 1154 | 8 | +452 |
| Schilf | 5 | Frühling | 1115 | 125 | +503 |
| Beerenstrauch | 5 | Frühling | 1564 | 115 | +683 |
| Laubbaum | 5 | Frühling | 3115 | 272 | +991 |
| Nadelbaum | 5 | Frühling | 733 | 60 | +232 |
| Wiesengras | 5 | Sommer | 9074 | 973 | +1657 |
| Wildblumen | 5 | Sommer | 1643 | 267 | +646 |
| Wildgetreide | 5 | Sommer | 1804 | 35 | +685 |
| Schilf | 5 | Sommer | 1732 | 129 | +745 |
| Beerenstrauch | 5 | Sommer | 1819 | 297 | +552 |
| Laubbaum | 5 | Sommer | 3277 | 346 | +509 |
| Nadelbaum | 5 | Sommer | 851 | 67 | +185 |
| Wiesengras | 5 | Herbst | 7829 | 1245 | 0 |
| Wildblumen | 5 | Herbst | 1150 | 278 | -215 |
| Wildgetreide | 5 | Herbst | 1501 | 59 | -245 |
| Schilf | 5 | Herbst | 1536 | 131 | -65 |
| Beerenstrauch | 5 | Herbst | 1607 | 328 | +116 |
| Laubbaum | 5 | Herbst | 3054 | 442 | +219 |
| Nadelbaum | 5 | Herbst | 816 | 100 | +65 |
| Wiesengras | 5 | Winter | 5030 | 1396 | -1403 |
| Wildblumen | 5 | Winter | 564 | 156 | -430 |
| Wildgetreide | 5 | Winter | 772 | 59 | -670 |
| Schilf | 5 | Winter | 892 | 155 | -489 |
| Beerenstrauch | 5 | Winter | 1061 | 154 | -392 |
| Laubbaum | 5 | Winter | 2435 | 416 | -202 |
| Nadelbaum | 5 | Winter | 655 | 113 | -48 |

## Teststand: 48×48 Felder, je Szenario 20 Durchgänge

Funktionstests: Wirkt die Mechanik (sehen → verfolgen → fangen → Hunger sinkt)? Keine Aussage über stabile Bestände.
Feste Jahreszeit, kein Wetter, keine Fortpflanzung, Wasser überall nah, Bewuchs wächst nicht nach. Winter: dünnes Gras (0,25) und volle Schneedecke.
Das Tier startet mit Hunger 0,6 und ohne Fettreserve; ohne Nahrung stirbt es nach wenigen Tagen. Fressen ohne passenden Bewuchs heißt: zieht auf Futtersuche umher. Nahrung in Hunger-Einheiten (1 = von ganz hungrig bis satt).

### Jäger

| Szenario | Zeit | sieht Beute (ab Tag) | verfolgt | fängt (ab Tag) | Hunger sinkt beim Fang | Zugriffe | Fänge | Erfolg | Ertrag je Tag | Verbrauch je Tag | Sättigung Ø | Suche / Verfolgung / Fressen / Schlaf | verhungert | verhungert je 1.000 Tiertage | Beute übrig Ø |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Waldkauz, 20 Feldmäuse, Wiese | Sommer | 100 % (0,0) | 100 % | 100 % (0,5) | 100 % | 203 | 94 | 46 % | 0,20 | 0,22 | 52 % | 26 % / 2 % / 4 % / 25 % | 10 % | 10,3 | 15,3 von 20 |
| Fuchs, 5 Feldhasen, Wiese | Sommer | 90 % (1,5) | 80 % | 20 % (2,1) | 100 % | 13 | 6 | 46 % | 0,05 | 0,15 | 26 % | 24 % / 6 % / 33 % / 21 % | 80 % | 154,2 | 4,7 von 5 |
| Fuchs, 10 Feldhasen, Wiese | Sommer | 100 % (0,4) | 100 % | 20 % (1,5) | 100 % | 20 | 4 | 20 % | 0,03 | 0,15 | 23 % | 20 % / 14 % / 32 % / 22 % | 90 % | 177,7 | 9,8 von 10 |
| Fuchs, 20 Feldhasen, Wiese | Sommer | 100 % (0,0) | 100 % | 65 % (1,0) | 100 % | 46 | 14 | 30 % | 0,07 | 0,15 | 38 % | 10 % / 14 % / 22 % / 24 % | 90 % | 119,2 | 19,3 von 20 |
| Fuchs, 40 Feldhasen, Wiese | Sommer | 100 % (0,0) | 100 % | 50 % (1,3) | 100 % | 53 | 14 | 26 % | 0,08 | 0,15 | 38 % | 6 % / 17 % / 22 % / 25 % | 70 % | 102,6 | 39,3 von 40 |
| Baummarder, 20 Eichhörnchen, Laubwald | Sommer | 100 % (0,3) | 95 % | 40 % (1,0) | 100 % | 59 | 18 | 31 % | 0,09 | 0,20 | 27 % | 25 % / 5 % / 38 % / 21 % | 85 % | 165,9 | 19,1 von 20 |
| Waldkauz, 20 Feldmäuse, Wiese | Winter | 100 % (0,0) | 100 % | 80 % (1,0) | 100 % | 398 | 49 | 12 % | 0,16 | 0,25 | 31 % | 28 % / 7 % / 3 % / 33 % | 75 % | 110,6 | 17,6 von 20 |
| Fuchs, 5 Feldhasen, Wiese | Winter | 85 % (0,9) | 80 % | 5 % (1,9) | 100 % | 11 | 1 | 9 % | 0,01 | 0,17 | 16 % | 0 % / 9 % / 63 % / 23 % | 100 % | 257,1 | 5,0 von 5 |
| Fuchs, 10 Feldhasen, Wiese | Winter | 100 % (0,4) | 100 % | 20 % (2,5) | 100 % | 20 | 5 | 25 % | 0,04 | 0,17 | 22 % | 0 % / 11 % / 54 % / 25 % | 95 % | 199,5 | 9,8 von 10 |
| Fuchs, 20 Feldhasen, Wiese | Winter | 100 % (0,1) | 100 % | 45 % (0,8) | 100 % | 42 | 11 | 26 % | 0,07 | 0,17 | 35 % | 0 % / 15 % / 33 % / 26 % | 90 % | 151,8 | 19,5 von 20 |
| Fuchs, 40 Feldhasen, Wiese | Winter | 100 % (0,0) | 100 % | 25 % (2,0) | 100 % | 49 | 9 | 18 % | 0,08 | 0,17 | 31 % | 0 % / 23 % / 30 % / 28 % | 80 % | 160,0 | 39,6 von 40 |
| Baummarder, 20 Eichhörnchen, Laubwald | Winter | 100 % (0,4) | 100 % | 30 % (1,4) | 100 % | 77 | 11 | 14 % | 0,06 | 0,23 | 20 % | 0 % / 7 % / 64 % / 22 % | 95 % | 216,6 | 19,5 von 20 |

### Pflanzenfresser bei abnehmendem Futter

| Szenario | Zeit | Sättigung Ø | Hunger am Ende Ø | Hunger über 0,9 ab Tag (Futterdichte dann) | Felder je Tag gegangen | verhungert | verhungert je 1.000 Tiertage | gelebt, Tage Ø |
|---|---|---|---|---|---|---|---|---|
| Reh, Wiesengras 0,6 | Sommer | 81 % | 0,32 | – | 11 | 0 % | 0,0 | 10,0 |
| Reh, Wiesengras 0,3 | Sommer | 81 % | 0,29 | – | 12 | 0 % | 0,0 | 10,0 |
| Reh, Wiesengras 0,2 | Sommer | 82 % | 0,23 | – | 14 | 0 % | 0,0 | 10,0 |
| Reh, Wiesengras 0,1 | Sommer | 8 % | 1,00 | 0,7 (0,10) | 48 | 100 % | 474,3 | 2,1 |
| Reh, Wiesengras 0,6 schwindet in 5 Tagen | Sommer | 59 % | 1,00 | 7,2 (0,00) | 26 | 100 % | 115,3 | 8,7 |
| Reh, Wiesengras 0,6 | Winter | 83 % | 0,26 | – | 10 | 0 % | 0,0 | 10,0 |
| Reh, Wiesengras 0,3 | Winter | 85 % | 0,26 | – | 11 | 0 % | 0,0 | 10,0 |
| Reh, Wiesengras 0,2 | Winter | 88 % | 0,30 | – | 13 | 0 % | 0,0 | 10,0 |
| Reh, Wiesengras 0,1 | Winter | 7 % | 1,00 | 0,6 (0,10) | 46 | 100 % | 497,3 | 2,0 |
| Reh, Wiesengras 0,6 schwindet in 5 Tagen | Winter | 59 % | 1,00 | 7,3 (0,00) | 25 | 100 % | 114,7 | 8,7 |

## Jäger: 2 Jahre, Welt 192×128, Seeds 1, 2, 3, ohne Zuwanderung

Je Tag heißt je lebendes Tier und Kalendertag. Nahrung in Hunger-Einheiten (1 = von ganz hungrig bis satt), verwertet = gestillter Hunger + angesetzte Reserve.

### Nahrungskette

| Art | Zeit | Tiere Ø | Beutetiere Ø | Zeit mit Beute in Sicht | neue Sichtungen je Tag | Wechsel zu Jagen je Tag | Verfolgungen je Tag | Zugriffe je Tag | Fänge je Tag | Erfolg je Zugriff | Beute verwertet je Tag (angeboten) | andere Nahrung je Tag | Verbrauch je Tag | Bilanz je Tag |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **Dachs** | **gesamt** | 166,9 | 560 | 3 % | 0,31 | 0,0 | 0,02 | 0,01 | 0,00 | 12 % | 0,00 (0,00) | 0,30 | 0,32 | -0,01 |
| Dachs | Frühling | 111,3 | 416 | 8 % | 0,97 | 0,2 | 0,02 | 0,01 | 0,00 | 19 % | 0,01 (0,00) | 0,27 | 0,31 | -0,03 |
| Dachs | Sommer | 171,8 | 514 | 1 % | 0,21 | 0,0 | 0,00 | 0,00 | 0,00 | 50 % | 0,00 (0,00) | 0,30 | 0,31 | 0,00 |
| Dachs | Herbst | 192,9 | 704 | 1 % | 0,14 | 0,0 | 0,01 | 0,00 | 0,00 | 25 % | 0,00 (0,00) | 0,31 | 0,32 | 0,00 |
| Dachs | Winter | 191,8 | 606 | 2 % | 0,19 | 0,1 | 0,05 | 0,03 | 0,00 | 9 % | 0,00 (0,00) | 0,32 | 0,34 | -0,02 |
| **Waldkauz** | **gesamt** | 29,5 | 560 | 58 % | 1,83 | 1,4 | 1,05 | 0,88 | 0,31 | 35 % | 0,15 (0,14) | 0,00 | 0,23 | -0,08 |
| Waldkauz | Frühling | 36,3 | 416 | 69 % | 2,10 | 1,2 | 0,97 | 0,84 | 0,34 | 41 % | 0,16 (0,15) | 0,00 | 0,23 | -0,06 |
| Waldkauz | Sommer | 41,7 | 514 | 48 % | 1,78 | 1,3 | 0,89 | 0,62 | 0,27 | 43 % | 0,13 (0,12) | 0,00 | 0,22 | -0,09 |
| Waldkauz | Herbst | 24,3 | 704 | 50 % | 1,45 | 1,3 | 0,79 | 0,68 | 0,30 | 44 % | 0,15 (0,13) | 0,00 | 0,23 | -0,07 |
| Waldkauz | Winter | 15,7 | 606 | 72 % | 1,95 | 2,3 | 2,06 | 1,96 | 0,35 | 18 % | 0,18 (0,16) | 0,00 | 0,24 | -0,06 |
| **Baummarder** | **gesamt** | 47,9 | 992 | 41 % | 3,88 | 0,5 | 0,42 | 0,31 | 0,09 | 28 % | 0,05 (0,04) | 0,11 | 0,20 | -0,04 |
| Baummarder | Frühling | 44,1 | 666 | 38 % | 3,35 | 0,6 | 0,29 | 0,21 | 0,05 | 26 % | 0,04 (0,03) | 0,10 | 0,20 | -0,05 |
| Baummarder | Sommer | 48,5 | 932 | 36 % | 4,31 | 0,1 | 0,11 | 0,07 | 0,02 | 29 % | 0,02 (0,01) | 0,17 | 0,19 | -0,01 |
| Baummarder | Herbst | 50,3 | 1342 | 46 % | 4,17 | 0,4 | 0,35 | 0,25 | 0,08 | 32 % | 0,05 (0,04) | 0,13 | 0,20 | -0,02 |
| Baummarder | Winter | 48,5 | 1030 | 44 % | 3,64 | 0,9 | 0,90 | 0,70 | 0,18 | 26 % | 0,09 (0,09) | 0,04 | 0,22 | -0,08 |
| **Fuchs** | **gesamt** | 75,5 | 1160 | 49 % | 2,71 | 0,4 | 0,29 | 0,16 | 0,04 | 22 % | 0,03 (0,03) | 0,09 | 0,15 | -0,02 |
| Fuchs | Frühling | 66,9 | 912 | 50 % | 2,51 | 0,6 | 0,28 | 0,13 | 0,03 | 24 % | 0,03 (0,02) | 0,07 | 0,14 | -0,04 |
| Fuchs | Sommer | 77,8 | 1255 | 49 % | 3,02 | 0,1 | 0,07 | 0,03 | 0,01 | 28 % | 0,01 (0,01) | 0,13 | 0,14 | 0,00 |
| Fuchs | Herbst | 79,8 | 1471 | 47 % | 2,79 | 0,2 | 0,19 | 0,10 | 0,03 | 26 % | 0,02 (0,02) | 0,11 | 0,14 | -0,01 |
| Fuchs | Winter | 77,6 | 1001 | 49 % | 2,50 | 0,6 | 0,61 | 0,38 | 0,08 | 20 % | 0,05 (0,06) | 0,06 | 0,16 | -0,04 |
| **Wolf** | **gesamt** | 40,9 | 742 | 51 % | 2,49 | 1,1 | 0,56 | 0,44 | 0,12 | 27 % | 0,10 (0,15) | 0,00 | 0,13 | -0,03 |
| Wolf | Frühling | 58,9 | 615 | 41 % | 2,45 | 1,1 | 0,49 | 0,37 | 0,10 | 27 % | 0,08 (0,13) | 0,00 | 0,13 | -0,04 |
| Wolf | Sommer | 44,2 | 888 | 46 % | 2,06 | 1,2 | 0,49 | 0,40 | 0,11 | 28 % | 0,08 (0,14) | 0,00 | 0,13 | -0,04 |
| Wolf | Herbst | 30,9 | 910 | 65 % | 2,74 | 0,9 | 0,67 | 0,56 | 0,15 | 26 % | 0,11 (0,18) | 0,00 | 0,13 | -0,01 |
| Wolf | Winter | 29,6 | 556 | 63 % | 2,99 | 0,9 | 0,69 | 0,51 | 0,14 | 27 % | 0,12 (0,17) | 0,00 | 0,14 | -0,02 |

### Zeit und Zustand

Hungrig = Hunger ab 0,5. Fressen enthält die Suche nach Pflanzen, auch wenn keine in Sicht sind. „Hungrig mit Beute in Sicht“ zeigt, womit ein hungriger Jäger diese Zeit verbringt.

| Art | Zeit | Suche | Verfolgung | Fressen | Trinken | Schlafen | Umherziehen | Sättigung Ø | Reserve Ø | Zeit hungrig (davon Beute in Sicht) | hungrig mit Beute in Sicht: jagt / schläft / trinkt / anderes | Geburten | Tode: Hunger / Durst / Alter / Kälte / gefressen |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **Dachs** | **gesamt** | 0 % | 0 % | 23 % | 6 % | 25 % | 46 % | 63 % | 43 % | 24 % (4 %) | 10 % / 24 % / 9 % / 57 % | 574 | 81 / 7 / 2 / 0 / 0 |
| Dachs | Frühling | 2 % | 0 % | 25 % | 6 % | 25 % | 42 % | 61 % | 41 % | 29 % (7 %) | 5 % / 20 % / 6 % / 70 % | 261 | 59 / 0 / 0 / 0 / 0 |
| Dachs | Sommer | 0 % | 0 % | 21 % | 6 % | 25 % | 48 % | 65 % | 44 % | 20 % (2 %) | 1 % / 17 % / 14 % / 68 % | 313 | 2 / 2 / 0 / 0 / 0 |
| Dachs | Herbst | 0 % | 0 % | 21 % | 5 % | 25 % | 48 % | 63 % | 45 % | 21 % (2 %) | 10 % / 22 % / 7 % / 61 % | 0 | 0 / 1 / 0 / 0 / 0 |
| Dachs | Winter | 0 % | 0 % | 26 % | 6 % | 25 % | 43 % | 61 % | 42 % | 26 % (5 %) | 16 % / 31 % / 11 % / 41 % | 0 | 20 / 4 / 2 / 0 / 0 |
| **Waldkauz** | **gesamt** | 18 % | 3 % | 4 % | 4 % | 26 % | 44 % | 53 % | 25 % | 46 % (38 %) | 16 % / 32 % / 6 % / 46 % | 109 | 269 / 0 / 0 / 0 / 0 |
| Waldkauz | Frühling | 10 % | 3 % | 5 % | 3 % | 26 % | 53 % | 57 % | 40 % | 36 % (53 %) | 13 % / 30 % / 4 % / 53 % | 82 | 69 / 0 / 0 / 0 / 0 |
| Waldkauz | Sommer | 24 % | 4 % | 4 % | 4 % | 25 % | 38 % | 53 % | 27 % | 51 % (29 %) | 27 % / 31 % / 5 % / 37 % | 27 | 59 / 0 / 0 / 0 / 0 |
| Waldkauz | Herbst | 25 % | 2 % | 4 % | 4 % | 25 % | 40 % | 51 % | 13 % | 50 % (25 %) | 12 % / 30 % / 6 % / 52 % | 0 | 110 / 0 / 0 / 0 / 0 |
| Waldkauz | Winter | 11 % | 4 % | 5 % | 5 % | 29 % | 46 % | 52 % | 7 % | 47 % (63 %) | 10 % / 37 % / 8 % / 45 % | 0 | 31 / 0 / 0 / 0 / 0 |
| **Baummarder** | **gesamt** | 2 % | 2 % | 26 % | 6 % | 26 % | 39 % | 58 % | 34 % | 35 % (37 %) | 12 % / 24 % / 5 % / 60 % | 138 | 225 / 3 / 4 / 0 / 0 |
| Baummarder | Frühling | 6 % | 1 % | 26 % | 6 % | 25 % | 35 % | 52 % | 31 % | 42 % (25 %) | 12 % / 20 % / 4 % / 63 % | 81 | 183 / 0 / 0 / 0 / 0 |
| Baummarder | Sommer | 0 % | 0 % | 20 % | 6 % | 25 % | 48 % | 64 % | 43 % | 21 % (37 %) | 6 % / 18 % / 6 % / 71 % | 57 | 3 / 1 / 0 / 0 / 0 |
| Baummarder | Herbst | 0 % | 1 % | 22 % | 5 % | 26 % | 44 % | 62 % | 41 % | 27 % (48 %) | 9 % / 22 % / 4 % / 65 % | 0 | 0 / 0 / 1 / 0 / 0 |
| Baummarder | Winter | 0 % | 4 % | 35 % | 7 % | 28 % | 27 % | 54 % | 23 % | 49 % (41 %) | 16 % / 29 % / 6 % / 50 % | 0 | 39 / 2 / 3 / 0 / 0 |
| **Fuchs** | **gesamt** | 2 % | 2 % | 19 % | 7 % | 26 % | 45 % | 60 % | 36 % | 32 % (44 %) | 11 % / 25 % / 6 % / 58 % | 230 | 233 / 7 / 5 / 0 / 0 |
| Fuchs | Frühling | 7 % | 2 % | 20 % | 7 % | 25 % | 39 % | 53 % | 30 % | 42 % (33 %) | 15 % / 22 % / 6 % / 57 % | 167 | 187 / 0 / 1 / 0 / 0 |
| Fuchs | Sommer | 0 % | 0 % | 14 % | 7 % | 25 % | 53 % | 66 % | 43 % | 20 % (53 %) | 4 % / 20 % / 7 % / 69 % | 63 | 7 / 2 / 1 / 0 / 0 |
| Fuchs | Herbst | 0 % | 1 % | 16 % | 6 % | 26 % | 51 % | 63 % | 41 % | 25 % (48 %) | 8 % / 23 % / 5 % / 64 % | 0 | 0 / 2 / 3 / 0 / 0 |
| Fuchs | Winter | 0 % | 3 % | 26 % | 7 % | 27 % | 37 % | 58 % | 28 % | 41 % (48 %) | 14 % / 30 % / 6 % / 50 % | 0 | 39 / 3 / 0 / 0 / 0 |
| **Wolf** | **gesamt** | 14 % | 3 % | 3 % | 7 % | 25 % | 48 % | 58 % | 25 % | 39 % (36 %) | 18 % / 32 % / 7 % / 44 % | 127 | 226 / 1 / 0 / 0 / 0 |
| Wolf | Frühling | 16 % | 2 % | 3 % | 7 % | 25 % | 47 % | 57 % | 33 % | 41 % (29 %) | 19 % / 32 % / 7 % / 43 % | 55 | 40 / 0 / 0 / 0 / 0 |
| Wolf | Sommer | 21 % | 2 % | 3 % | 8 % | 25 % | 42 % | 53 % | 22 % | 46 % (27 %) | 17 % / 31 % / 8 % / 43 % | 0 | 137 / 1 / 0 / 0 / 0 |
| Wolf | Herbst | 6 % | 3 % | 4 % | 7 % | 26 % | 54 % | 61 % | 21 % | 32 % (56 %) | 16 % / 32 % / 7 % / 45 % | 0 | 23 / 0 / 0 / 0 / 0 |
| Wolf | Winter | 7 % | 3 % | 4 % | 7 % | 26 % | 53 % | 62 % | 19 % | 31 % (52 %) | 18 % / 32 % / 7 % / 43 % | 72 | 26 / 0 / 0 / 0 / 0 |
