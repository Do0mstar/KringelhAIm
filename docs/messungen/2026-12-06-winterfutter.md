# Winterfutter: Langzeitlauf vorher/nachher (06.12.2026)

Welt Küste/Gebirge 192×128, Zuwanderung **aus**. Vorher: main (137ffa5). Nachher: dieser Zweig.
Ereignis-Log der Läufe mit `lauf … --log <ordner>`, ausgewertet nach Todesursache, Jahreszeit und Art.

## Was im Log stand

- **Eichhörnchen** verhungerten ab Hochsommer, nicht erst im Winter: Sie fraßen die Bäume selbst ab (Fraß zog die
  Dichte des Baums 1:1 ab). Der Laubbaum fiel von 2100 auf 730, im Spätherbst sahen nur noch 5 % der Eichhörnchen
  ein Feld mit Futter.
- **Feldmäuse** verhungerten zu Winterbeginn, obwohl noch 4000 Einheiten Wiesengras standen: Die feste Schwelle
  `MinFood` (0,15) verlangte für eine Maus mehr als einen ganzen Magen voll, dünnes Wintergras zählte nicht als Futter.
  Wer kein Futter sah, tappte zufällig umher (60 % verweilen) und kam von der abgefressenen Fläche nicht weg.
- Was überlebte, fraßen Waldkauz, Fuchs und Marder im Winter weg (Feldmaus: 66 % „gefressen“).

## Zwischenstände (3 Jahre, Seeds 1–3, Arten am Ende)

| Stand | Seed 1 | Seed 2 | Seed 3 |
|---|---|---|---|
| vorher (main) | 5 | 6 | 5 |
| + Gehölze verlieren beim Fraß nur einen Teil (`browseLoss`) | 4 | 6 | 7 |
| + Futterschwelle nach Mahlzeit (`MinMeal`) | 7 | 7 | 7 |
| + Futtersuche in fester Richtung (`Forage`) | 7 | 7 | 7 |
| + Mäuse unter Schnee geschützt (`underSnow`) | 8 | 7 | 7 |
| + Herbst-Fettansatz ×3 (verworfen) | 6 | 4 | 8 |

## Vorher (5 Jahre, Seeds 1–5)

Arten am Ende erhalten: Seed 1: 4/11, Seed 2: 4/11, Seed 3: 1/11, Seed 4: 3/11, Seed 5: 4/11

| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 5/5 | 557 | 432 | 1 | 1677 | 499 | nie | 0 | Hunger 41 % |
| Reh | 4/5 | 186 | 85 | 0 | 313 | 41 | 1×, ab Jahr 4,0 | 13 | Hunger 43 % |
| Wildschwein | 2/5 | 111 | 56 | 0 | 211 | 20 | 3×, ab Jahr 3,1 | 47 | Hunger 50 % |
| Feldmaus | 1/5 | 743 | 121 | 0 | 1372 | 83 | 4×, ab Jahr 0,9 | 173 | gefressen 61 % |
| Eichhörnchen | 0/5 | 223 | 43 | 0 | 415 | 0 | 5×, ab Jahr 0,8 | 241 | Hunger 60 % |
| Stockente | 3/5 | 149 | 63 | 0 | 444 | 31 | 2×, ab Jahr 4,0 | 21 | Durst 47 % |
| Dachs | 1/5 | 74 | 58 | 0 | 209 | 0 | 4×, ab Jahr 3,1 | 56 | Hunger 78 % |
| Waldkauz | 0/5 | 56 | 9 | 0 | 96 | 0 | 5×, ab Jahr 1,1 | 210 | Hunger 97 % |
| Baummarder | 0/5 | 46 | 6 | 0 | 79 | 0 | 5×, ab Jahr 0,9 | 243 | Hunger 59 % |
| Fuchs | 0/5 | 56 | 15 | 0 | 126 | 0 | 5×, ab Jahr 1,1 | 201 | Hunger 66 % |
| Wolf | 0/5 | 46 | 10 | 0 | 51 | 0 | 5×, ab Jahr 1,4 | 154 | Hunger 79 % |

| Pflanze | Start Ø | Min Ø | Ende Ø | Ende in % vom Start | unter 1 % gefallen (Läufe, erstes Jahr) |
|---|---|---|---|---|---|
| Wiesengras | 3635 | 1630 | 3281 | 91 % | nie |
| Wildblumen | 816 | 92 | 124 | 15 % | nie |
| Wildgetreide | 490 | 54 | 68 | 14 % | nie |
| Schilf | 476 | 94 | 349 | 65 % | nie |
| Beerenstrauch | 801 | 162 | 317 | 39 % | nie |
| Laubbaum | 2081 | 703 | 1250 | 60 % | nie |
| Nadelbaum | 499 | 342 | 714 | 148 % | nie |



## Nachher (5 Jahre, Seeds 1–5)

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



## Gegenprobe mit Zuwanderung (3 Jahre, Seeds 1–3)

Vorher:

Arten am Ende erhalten: Seed 1: 8/11, Seed 2: 11/11, Seed 3: 9/11

| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 3/3 | 535 | 361 | 53 | 1153 | 493 | nie | 0 | Durst 39 % |
| Reh | 3/3 | 178 | 91 | 23 | 292 | 64 | nie | 0 | Durst 37 % |
| Wildschwein | 3/3 | 107 | 70 | 20 | 184 | 87 | nie | 0 | Hunger 37 % |
| Feldmaus | 3/3 | 714 | 291 | 0 | 1124 | 479 | 1×, ab Jahr 0,9 | 5 | gefressen 63 % |
| Eichhörnchen | 3/3 | 214 | 85 | 0 | 411 | 23 | 3×, ab Jahr 0,9 | 41 | Hunger 66 % |
| Stockente | 3/3 | 143 | 81 | 5 | 444 | 37 | nie | 0 | Durst 59 % |
| Dachs | 3/3 | 71 | 89 | 6 | 158 | 52 | nie | 0 | Hunger 73 % |
| Waldkauz | 2/3 | 54 | 17 | 0 | 78 | 5 | 3×, ab Jahr 1,1 | 47 | Hunger 95 % |
| Baummarder | 2/3 | 45 | 12 | 0 | 76 | 2 | 3×, ab Jahr 0,9 | 52 | Hunger 52 % |
| Fuchs | 1/3 | 54 | 24 | 0 | 121 | 3 | 3×, ab Jahr 1,1 | 49 | Hunger 61 % |
| Wolf | 2/3 | 45 | 17 | 0 | 51 | 2 | 1×, ab Jahr 1,9 | 18 | Hunger 79 % |

Nachher:

Arten am Ende erhalten: Seed 1: 11/11, Seed 2: 11/11, Seed 3: 11/11

| Art | überlebt | Start Ø | Mittel Ø | Min | Max | Ende Ø | ausgestorben (Läufe, erstes Jahr) | Tage bei 0 Ø | häufigste Todesursache |
|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 3/3 | 535 | 349 | 33 | 1179 | 170 | nie | 0 | gefressen 40 % |
| Reh | 3/3 | 178 | 128 | 9 | 296 | 101 | nie | 0 | Durst 46 % |
| Wildschwein | 3/3 | 107 | 80 | 12 | 192 | 73 | nie | 0 | Durst 36 % |
| Feldmaus | 3/3 | 714 | 461 | 0 | 1584 | 708 | 1×, ab Jahr 1,1 | 3 | gefressen 64 % |
| Eichhörnchen | 3/3 | 214 | 357 | 0 | 1338 | 248 | 1×, ab Jahr 0,9 | 7 | Hunger 71 % |
| Stockente | 3/3 | 143 | 116 | 9 | 486 | 26 | nie | 0 | Durst 42 % |
| Dachs | 3/3 | 71 | 126 | 64 | 209 | 135 | nie | 0 | Durst 51 % |
| Waldkauz | 3/3 | 54 | 25 | 0 | 101 | 2 | 3×, ab Jahr 1,2 | 22 | Hunger 100 % |
| Baummarder | 3/3 | 45 | 26 | 1 | 77 | 9 | nie | 0 | Durst 57 % |
| Fuchs | 3/3 | 54 | 47 | 10 | 112 | 20 | nie | 0 | Durst 62 % |
| Wolf | 3/3 | 45 | 21 | 1 | 59 | 7 | nie | 0 | Hunger 59 % |

## Bewertung

- Im Mittel bleiben nach 5 Jahren 5,8 statt 3,2 von 11 Arten. Mit Zuwanderung sind nach 3 Jahren alle 11 Arten da (vorher 8, 11, 9). Wildschwein, Stockente, Dachs und Eichhörnchen
  halten sich jetzt meist; Eichhörnchen sterben nur noch in 2 von 5 Läufen aus (vorher 5 von 5).
- Waldkauz und Baummarder sterben weiter in jedem Lauf aus, die Feldmaus in 4 von 5. Das ist jetzt das
  Räuber-Beute-Gleichgewicht (nächster Schritt), nicht mehr das Winterfutter.
- Ohne Räuber laufen die Pflanzenfresser über: Seed 3 verliert im Herbst von Jahr 4 fast alle Pflanzenfresser
  (Überbestand, trockener Herbst). Eichhörnchen schwanken stark (bis 1338 Tiere), der Laubbaum endet bei 53 % statt 60 %.
- Durst ist im ersten Sommer die häufigste Todesursache (Feldhase, Reh, Stockente), unabhängig von dieser Änderung.

## Hochwasser im Küsten-Tiefland (Seed 1337: 1 Jahr, Seeds 1–3: 2 Jahre)

Anteil der Landfelder je Schicht mit mehr als 0,15 Schichthöhen Wasser, nach Regentagen:

| Seed | Schicht 1 (Felder) | Spitze Schicht 1 | Spitze Schicht 2 | Schicht 1 mehr als die Hälfte der Tage unter Wasser |
|---|---|---|---|---|
| 1337 | 6705 | 54 % | 22 % | 6 % |
| 1 | 6974 | 72 % | 38 % | 6 % |
| 2 | 3844 | 73 % | 82 % | 26 % (Schicht 2: 22 %) |
| 3 | 6564 | 68 % | 37 % | 35 % |

Nach einem Regen steht das Tiefland ein bis zwei Wochen unter Wasser. Gründe im Modell: voller Regen bringt
0,2 Schichthöhen je Tag (bei rund 1 m je Schicht etwa 200 mm, ein Unwetter), der Boden nimmt nur bis zur Sättigung
auf und gibt nichts an Grundwasser ab, und auf dem flachen Tiefland fließt Wasser nur langsam zum Meer.
Der Ankunftsort lag in allen vier Läufen trocken (er meidet nur Felder, die bei der Ankunft nass sind).

## Leistung

`leistung --tage 4` (Seed 1337, 4 Kerne): vorher 1,41 ms, nachher 1,24 ms je Tick, CreatureSystem 0,66 bzw. 0,68 ms.
Im Rahmen des Rauschens unverändert.
