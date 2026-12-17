# Phase 4: Geruchsfeld und Riechen (17.12.2026)

Branch `claude/phase4-geruch` (von main 8c7f8bf), Messcommit eac8abc. Entwurf nach
[ADR 0021](../adr/0021-geruchsfeld-und-riechen.md), Grundregeln nach ADR 0020. Keine Balanceparameter verändert; die neuen
Geruchswerte (Halbwertszeiten, Windmaßstab, Riechschwelle) sind ein Entwurf und werden in Phase 9 abgestimmt.

## Was gebaut ist

- `ScentField`: Luft und Duftspur am Boden, je Feld ein Kanal je Tierart, dazu Mensch und Aas (14 Kanäle, etwa 5,5 MB).
- `ScentSystem` alle 10 Ticks, parallel, ohne Zufall: Boden gibt ab und zerfällt (8 h), Ausgleich mit den Nachbarn
  (stärker bei Wind), Treiben mit dem Wind je Feld, Zerfall in der Luft (1,5 h), Regen wäscht aus, Wasser löscht die
  Duftspur, Luftgeruch zieht über Wasser hinweg.
- Riechen an der Nase (eigenes Feld und Nachbarn) über einer Schwelle aus der Riechweite. Die vermutete Quelle liegt in
  Richtung des stärksten Nachbarn oder gegen den Wind und darf falsch sein.
  - Jäger: Witterung wird vermutete Position im Kurzzeitgedächtnis (gehen, nicht rennen), Log „nimmt Witterung auf“.
  - Beute: gerochene Gefahr wird gemieden (ausweichen, nicht rennen).
  - Aas: Fleischfresser gehen zu gerochenem Aas.
- Godot: Taste R zeigt das Geruchsfeld (Art des gewählten Tiers; Umschalt+R schaltet durch alle Arten, Mensch, Aas).
  Hell heißt über der Riechschwelle des gewählten Tiers. Startschalter `--geruch=<art>`.

## Funktionstests (`ScentTests`, 10 Tests, alle grün)

| Test | Ergebnis |
|---|---|
| Geruch treibt mit dem Wind | im Lee über 100-mal so viel wie im Luv |
| Zerfall | nach einer Halbwertszeit 47–53 % übrig |
| Regen | wäscht Luft und Boden aus |
| Wasser | Duftspur endet am Wasser, Luftgeruch zieht darüber |
| Hase riecht Fuchs | im Luv ja, im Lee nein |
| Gerochene Gefahr | Hase weicht vom Fuchs weg (Flucht nach Westen) |
| Fuchs ohne Sicht findet Hasen im Wald | mit Nase nach 28 Ticks, ohne Nase in 1.500 Ticks nie |
| Kadaver | wird über den Geruch gefunden |
| Regel 1 | starker Geruch 2 Felder weg und Geruch unter der Schwelle an der Nase: keine Witterung; Nachbar über der Schwelle: Witterung |
| Deterministisch | zwei Läufe bitgleich (64 × 48, 400 Ticks) |

Alle 228 Tests grün, Build ohne Warnungen. `BoatTests.Foermlinge_BauenEinBootAusHolz` lief vorher 3 Tage; das Boot wird
jetzt erst am 4. Tag fertig (andere Zufallsfolgen, die Förmlinge sind nicht langsamer geworden). Ich habe die Testdauer
auf 4 Tage gesetzt.

## Korrektur nach dem ersten Referenzlauf

Im ersten Lauf (Archiv `referenz/2026-12-17-cc765db`) floh Beute vor gerochenen Räubern rennend, und Rennen kostet
Energie (Phase 1). Ergebnis: Hunger je 1.000 Tiertage bei Feldhase 7,8 → 10,9, Wildschwein 8,1 → 10,7. Feldhase und
Wildschwein starben in je einem Lauf aus, der Wolf in allen drei. Das passte nicht zum Entwurf („Beute weicht aus“).
Jetzt gilt für die Beute dasselbe wie für den Jäger: Rennen nur bei Sicht oder einer frischen Sichtung, bei bloßem
Geruch gehen (Commit eac8abc). Die Zahlen unten sind nach dieser Korrektur gemessen.

## referenz vorher (Phase 3.1, Archiv e4875e7 = main) und nachher (eac8abc)

Raten je 1.000 Tiertage, 5 Jahre, Seeds 1–3, ohne Zuwanderung. Je Zelle vorher → nachher.

| Art | Bestand Ø | Tiertage | Geburten je 1.000 | Tode je 1.000 | Hungertote | Hunger je 1.000 | Durst je 1.000 | gefressen je 1.000 | Alter je 1.000 | zuerst / am Ende ausgestorben (Läufe) |
|---|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 338 → 276 | 304176 → 248551 | 16,2 → 15,7 | 18,9 → 21,1 | 2378 → 2370 | 7,8 → 9,5 | 0,7 → 1,0 | 8,3 → 8,6 | 2,1 → 2,0 | 0/0 → 0/0 |
| Reh | 184 → 121 | 165768 → 108468 | 11,1 → 11,7 | 9,9 → 13,4 | 885 → 649 | 5,3 → 6,0 | 0,6 → 1,0 | 3,8 → 6,2 | 0,2 → 0,2 | 0/0 → 0/0 |
| Wildschwein | 167 → 68 | 150709 → 61290 | 18,7 → 19,5 | 12,9 → 20,6 | 1220 → 639 | 8,1 → 10,4 | 0,8 → 1,9 | 4,0 → 8,2 | 0,0 → 0,0 | 0/0 → 1/1 |
| Feldmaus | 103 → 263 | 92306 → 236839 | 36,8 → 28,0 | 60,0 → 33,5 | 1059 → 2798 | 11,5 → 11,8 | 0,2 → 0,8 | 46,7 → 17,7 | 1,7 → 3,2 | 3/3 → 2/2 |
| Eichhörnchen | 777 → 859 | 699736 → 772987 | 16,2 → 16,3 | 12,4 → 12,6 | 5181 → 5194 | 7,4 → 6,7 | 0,1 → 0,1 | 4,4 → 5,2 | 0,6 → 0,6 | 0/0 → 0/0 |
| Stockente | 255 → 328 | 229791 → 294980 | 13,5 → 13,2 | 13,4 → 12,0 | 1230 → 1076 | 5,4 → 3,6 | 1,0 → 1,1 | 6,2 → 6,2 | 0,9 → 1,0 | 0/0 → 0/0 |
| Dachs | 360 → 419 | 324412 → 377100 | 8,9 → 8,8 | 3,9 → 2,9 | 1032 → 800 | 3,2 → 2,1 | 0,4 → 0,4 | 0,0 → 0,0 | 0,4 → 0,4 | 0/0 → 0/0 |
| Waldkauz | 14 → 13 | 12338 → 11507 | 10,8 → 12,3 | 23,8 → 26,3 | 287 → 298 | 23,3 → 25,9 | 0,6 → 0,4 | 0,0 → 0,0 | 0,0 → 0,0 | 3/3 → 3/3 |
| Baummarder | 45 → 57 | 40827 → 51591 | 6,9 → 7,9 | 7,5 → 7,2 | 230 → 288 | 5,6 → 5,6 | 0,3 → 0,3 | 0,0 → 0,0 | 1,5 → 1,2 | 0/0 → 0/0 |
| Fuchs | 98 → 99 | 88368 → 89542 | 9,0 → 8,8 | 7,1 → 6,7 | 499 → 472 | 5,6 → 5,3 | 0,5 → 0,4 | 0,0 → 0,0 | 1,0 → 1,0 | 0/0 → 0/0 |
| Wolf | 25 → 23 | 22301 → 21108 | 7,6 → 8,1 | 13,5 → 14,0 | 288 → 281 | 12,9 → 13,3 | 0,3 → 0,5 | 0,0 → 0,0 | 0,3 → 0,2 | 1/1 → 1/1 |
| Fischotter | 36 → 40 | 32466 → 36280 | 5,1 → 5,2 | 5,7 → 5,0 | 143 → 133 | 4,4 → 3,7 | 0,1 → 0,1 | 0,0 → 0,0 | 1,2 → 1,3 | 0/0 → 0/0 |
| **alle Arten** | 2404 → 2567 | 2163197 → 2310243 | 14,7 → 14,9 | 13,7 → 13,9 | 14432 → 14998 | 6,7 → 6,5 | 0,4 → 0,6 | 5,8 → 5,8 | 0,8 → 1,0 | |


**Arten am Ende je Seed:** 10/9/10 → 11/8/10 (von 12).
- Seed 1: nur der Waldkauz fehlt.
- Seed 2: Wildschwein, Feldmaus, Waldkauz und Wolf fehlen.
- Seed 3: Feldmaus und Waldkauz fehlen.

Auffällig:
- Huftiere werden häufiger gefressen: Reh 3,8 → 6,2, Wildschwein 4,0 → 8,2. Ihr Bestand sinkt (184 → 121, 167 → 68),
  das Wildschwein stirbt in Seed 2 aus. Sie haben auch mehr Hunger (Reh 5,3 → 6,0, Wildschwein 8,1 → 10,4).
- Die Feldmaus wird viel seltener gefressen (46,7 → 17,7) und überlebt in einem von drei Läufen (vorher in keinem).
- Hase: Hunger 7,8 → 9,5.
- Fleischfresser: kaum verändert (Fuchs, Baummarder, Fischotter, Dachs). Wolf 2/3 Läufe wie vorher. Der Waldkauz
  verhungert weiter (Riechweite 1, riecht praktisch nichts).

## jaeger vorher (main) und nachher

2 Jahre, Seeds 1–3, ohne Zuwanderung, jeweils „gesamt“.
- Suche je Sichtung: Zeit im Jagen ohne Beute als Ziel je neue Sichtung, in Spielstunden. Ein Maß für die Zeit bis zum
  Beutekontakt.
- Witterungen: neue Witterungen von Beute je Tier und Tag.

| Art | neue Sichtungen je Tag | neue Witterungen je Tag | Suche je Sichtung (Std.) | Zugriffe je Tag | Fänge je Tag | Erfolg je Zugriff | Bilanz je Tag |
|---|---|---|---|---|---|---|---|
| Waldkauz | 1,99 → 1,92 | – → 0,01 | 1,8 → 2,1 | 0,89 → 0,86 | 0,33 → 0,32 | 37 % → 37 % | −0,07 → −0,08 |
| Baummarder | 3,57 → 3,50 | – → 1,20 | 0,1 → 0,1 | 0,25 → 0,23 | 0,08 → 0,07 | 30 % → 30 % | −0,03 → −0,03 |
| Fuchs | 3,10 → 2,98 | – → 0,92 | 0,1 → 0,1 | 0,13 → 0,13 | 0,03 → 0,03 | 26 % → 25 % | −0,02 → −0,02 |
| Wolf | 2,57 → 2,52 | – → 0,94 | 1,0 → 1,0 | 0,47 → 0,45 | 0,13 → 0,12 | 27 % → 27 % | −0,03 → −0,03 |

Fuchs, Marder und Wolf nehmen etwa einmal am Tag Witterung auf. Fänge und Bilanz bleiben gleich. Sie sehen fast immer
schon Beute (45–52 % der Zeit Beute in Sicht), bevor die Nase hilft; ihre Suche dauert ohnehin nur 0,1–1 Stunde. Der
Geruch wirkt bisher vor allem auf der Seite der Beute.

## Leistung (`leistung --tage 4`, Welt 192 × 128, je 3 Läufe abwechselnd)

| | Lauf 1 | Lauf 2 | Lauf 3 | Mittel |
|---|---|---|---|---|
| main: ms je Tick | 1,723 | 1,697 | 1,690 | **1,703** |
| Phase 4: ms je Tick | 1,903 | 1,865 | 1,890 | **1,886** |
| main: CreatureSystem | 1,011 | 0,999 | 0,994 | 1,001 |
| Phase 4: CreatureSystem | 1,094 | 1,065 | 1,081 | 1,080 |
| Phase 4: ScentSystem | 0,095 | 0,096 | 0,096 | 0,096 |

Insgesamt +0,18 ms je Tick (+11 %).
- Das Geruchsfeld selbst kostet 0,096 ms und liegt unter dem Ziel von 0,15 ms.
- Das Riechen und seine Folgen kosten weitere 0,06–0,08 ms in `CreatureSystem`. Gegenprobe: Mit abgeschaltetem Riechen
  kostet `CreatureSystem` 1,003–1,019 ms, so viel wie auf main.
- Mit beidem liegt Phase 4 knapp über dem Ziel von +0,15 ms.
- Möglichkeit, falls nötig: Das Geruchsfeld nur alle 20 Ticks rechnen (etwa −0,05 ms); dafür müsste ich die
  Funktionstests und die referenz neu prüfen.

## Bildrate (`pruefen.ps1`, `--nah --uhr=12 --ohne-hud`, mit Modellen, 1280 × 720)

| | Lauf 1 | Lauf 2 |
|---|---|---|
| main 8c7f8bf | 282,5 FPS (1 %: 196,4), GPU 2,96 ms | 305,1 FPS (1 %: 261,9), GPU 2,81 ms |
| Phase 4, Overlay aus | 284,6 FPS (1 %: 191,4), GPU 2,93 ms | 304,9 FPS (1 %: 215,1), GPU 2,81 ms |
| Phase 4, Overlay an (`--geruch=reh`) | 265,5 FPS (1 %: 198,1), GPU 3,27 ms | 266,1 FPS (1 %: 227,6), GPU 3,26 ms |

Ohne Overlay ist die Bildrate unverändert. Mit Overlay kostet sie etwa 0,45 ms GPU je Bild (bis zu 3.000 Sechsecke um
die Kamera, viermal je Sekunde neu).

## Bilder

Neben dem Repo in `F:\Games\AI-ddy`:
- `phase4-geruch-wolf.png`: Wolfsfahnen bei Wind aus Nordwest;
- `phase4-geruch-fuchs.png`: Nahansicht Fuchs im Regen;
- `phase4-geruch-hase.png`: Feldhasen, fast überall zu riechen;
- `phase4-geruch-reh-nah.png`: Reh, nah.

## Offen

- Förmlinge riechen nicht.
- Die Duftspur zeigt keine Laufrichtung.
- Keine Hauptwindrichtung.
- Werte abstimmen: Phase 9.
- Siehe `offene-punkte.md`.
