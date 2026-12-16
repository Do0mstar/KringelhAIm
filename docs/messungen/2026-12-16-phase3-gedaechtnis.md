# Phase 3: Gedächtnis – Ortsgedächtnis und Kurzzeitgedächtnis (16.12.2026)

Branch `claude/phase3-gedaechtnis`, Entscheidungen: [ADR 0019](../adr/0019-ortsgedaechtnis-und-kurzzeitgedaechtnis.md),
Plan: [plan-jaeger.md](../plan-jaeger.md). Nichts nachgestellt. Referenzläufe (5 Jahre, Seeds 1–3, ohne Zuwanderung,
dazu `jaeger` 2 Jahre und Teststand): vorher [42b8f2e](referenz/2026-12-16-42b8f2e.md) (Tiere wie main nach PR 23; die
Läufe sind bitgleich wiederholbar, ein zweiter Lauf ergäbe dieselben Zahlen), nachher [abb2dcf](referenz/2026-12-16-abb2dcf.md).

## Was gebaut ist

| | Vorher | Nachher |
|---|---|---|
| Gedächtnis | bis zu 4 Trinkstellen (`WaterPlaces`) | `Creature.Places`: Wasser, Futter, Jagd, Gefahr; je Gegend und Art des Ortes eine Stelle |
| Plätze | fest 4 Wasser | `memory` je Art in tiere.json (meist 4/4/0/2, Jäger 4 Jagd, Förmlinge 8/8/6/4), je Tier ±10 % |
| Futter | ohne Futter in Sicht ziellose Suche | zum besten gemerkten Futterort; leer vorgefunden: halber Wert, wächst in 10 Tagen nach |
| Jagd | ohne Beute in Sicht umherziehen | zur letzten Stelle der Beute (eine Stunde lang), sonst zum besten Jagdort (Halbwertszeit 3 Tage) |
| Beute | Flucht nur vor gesehenem Räuber | eine Stunde lang weg von der letzten Stelle des Räubers (halb so dringend) |
| Gefahr | – | Gefahrenorte (Artgenosse gefressen, knapp entkommen), wirken erst in Phase 6 |
| Erbe | Trinkstellen der Mutter | alle Orte der Mutter, so viele das Junge fassen kann |

Wasser verhält sich wie vorher; die Durst-Tests sind unverändert grün. Ein Durst-Test („Wasser in Sicht wird erkannt“)
läuft jetzt mittags: Die Stockente sah das Wasser in 3 Feldern um Mitternacht als Tagtier nicht (Phase 2) und lief weg.
Das war schon seit Phase 2 so und fiel erst mit der neuen Zufallsfolge auf.

## Funktionstests (`MemoryTests`, alle grün)

| Test | Prüft |
|---|---|
| `Tier_MerktSichFutter_UndKehrtHungrigDorthinZurueck` | Reh sieht eine Wiese, kommt 14 Felder weit weg hungrig in 60 Ticks mindestens 5 Felder näher |
| `LeerVorgefundenerOrt_SinktImErtrag_StattVergessen` | leer vorgefunden: Ertrag 0,8 → 0,4, nach 20 Tagen wieder über 0,75 |
| `AlterJagdort_VerliertGegenFrischen` | 6 Tage alter Fangort verliert gegen einen frischen Sichtungsort; gleich alt gewinnt der ergiebigere |
| `Jaeger_VerfolgtBeuteAusDemBlick_AnIhreLetzteStelle` | Fuchs jagt weiter ein Feld hinter die letzte Stelle des Hasen; nach einer Stunde vergessen |
| `Junge_ErbenDieOrteDerMutter` | Futter- und Gefahrenorte der Mutter |
| `Kapazitaet_WirdEingehalten_DieAeltestenFallenHeraus` | 3 Plätze, 6 Orte: die drei jüngsten bleiben; je Gegend einer |
| `Gedaechtnis_IstJeSeedGleich_UndStreut` | gleicher Seed, gleiche Plätze und Orte; 4 ± 10 % ergibt 3 bis 5 |
| `Foermlinge_HabenMehrPlaetze` | Förmlinge 7–9 Wasser- und Futterorte |

## Vorher/nachher (42b8f2e → abb2dcf)

Arten am Ende (Seed 1 / 2 / 3): 11 / 7 / 10 → **10 / 10 / 10** von 12.

| Art | überlebt | Mittel Ø | Max | häufigste Todesursache | Hunger-Tode | gefressen |
|---|---|---|---|---|---|---|
| Feldhase | 2/3 → **3/3** | 247 → 416 | 1180 → 1219 | Hunger 57 % → gefressen 44 % | 2865 → 2825 | 1741 → 3110 |
| Reh | 3/3 → 3/3 | 146 → 213 | 369 → 439 | Hunger 54 % → gefressen 49 % | 841 → 709 | 576 → 874 |
| Wildschwein | 3/3 → 3/3 | 144 → 209 | 478 → 617 | Hunger 62 % → 61 % | 1285 → 1479 | 657 → 815 |
| Feldmaus | 2/3 → **0/3** | 465 → 104 | 2480 → 897 | Hunger 49 % → gefressen 80 % | 6379 → 827 | 4410 → 4201 |
| Eichhörnchen | 3/3 → 3/3 | 831 → 838 | 2625 → 2834 | Hunger 73 % → 59 % | 6864 → 5442 | 2104 → 3283 |
| Stockente | 3/3 → 3/3 | 141 → 342 | 470 → 790 | Hunger 51 % → gefressen 51 % | 920 → 1188 | 706 → 1893 |
| Dachs | 3/3 → 3/3 | 399 → 314 | 1083 → 775 | Hunger 80 % → 77 % | 995 → 756 | 0 |
| Waldkauz | 0/3 → 0/3 | 12 → 14 | 99 → 111 | Hunger 100 % → 99 % | 270 → 308 | 0 |
| Baummarder | 2/3 → **3/3** | 29 → 49 | 103 → 119 | Hunger 90 % → 74 % | 255 → 258 | 0 |
| Fuchs | 3/3 → 3/3 | 72 → 107 | 173 → 236 | Hunger 85 % → 78 % | 477 → 464 | 0 |
| Wolf | 1/3 → **3/3** | 20 → 31 | 80 → 85 | Hunger 99 % → 94 % | 283 → 297 | 0 |
| Fischotter | 3/3 → 3/3 | 24 → 33 | 82 → 77 | Hunger 95 % → 74 % | 203 → 137 | 0 |

Alle Tode: Hunger 21637 → 14690, Durst 936 → 1240, Alter 2909 → 2155, gefressen 10194 → 14176; Geburten 36841 → 34959.

Lesart: Pflanzenfresser finden Futter wieder und werden mehr; Jäger werden mehr und satter; bei Hase, Reh und Ente ist
jetzt Gefressenwerden die häufigste Todesursache statt Hunger. Die **Feldmaus stirbt in allen drei Läufen aus**, 80 %
ihrer Tode sind Gefressenwerden: Vier Jägerarten (Dachs, Waldkauz, Baummarder, Fuchs) merken sich, wo sie Mäuse fanden.
Nicht nachgestellt; das ist eine Frage für Phase 6 (Flucht, Gefahrenorte) und das Balancing.

### Durst

Wasserregeln unverändert, Durst-Tests grün. Im Referenzlauf (5 Jahre) stiegen die Durst-Tode 936 → 1240, bei deutlich mehr
Pflanzenfressern (Hase +68 %, Reh +46 %, Ente +143 %). Der Runner-Modus `durst` (2 Jahre, Seeds 1–3) zeigt insgesamt
weniger Durst-Tode (348 → 289), im Sommer aber mehr (84 → 109, davon 91 % bei Tieren, die kein Wasser kannten). Je Tier
also kaum verändert; im Blick behalten (offene Punkte).

### Jäger-Kette (`jaeger`, 2 Jahre, Mittel über alle Jahreszeiten)

| Art | Tiere Ø | Beute in Sicht (Zeit) | neue Sichtungen je Tag | Wechsel zu Jagen je Tag | Verfolgungen je Tag | Zugriffe je Tag | Fänge je Tag | Erfolg | Sättigung Ø | Bilanz je Tag |
|---|---|---|---|---|---|---|---|---|---|---|
| **Waldkauz** | 29,5 → 34,5 | 58 % → 55 % | 1,83 → 1,96 | 1,4 → 1,4 | 1,05 → 1,15 | 0,88 → 0,94 | 0,31 → 0,32 | 35 % → 34 % | 53 % → 54 % | −0,08 → −0,07 |
| Baummarder | 47,9 → 56,9 | 41 % → 35 % | 3,88 → 3,74 | 0,5 → 0,4 | 0,42 → 0,38 | 0,31 → 0,25 | 0,09 → 0,08 | 28 % → 30 % | 58 % → 62 % | −0,04 → −0,03 |
| Fuchs | 75,5 → 86,9 | 49 % → 51 % | 2,71 → 3,12 | 0,4 → 0,3 | 0,29 → 0,31 | 0,16 → 0,13 | 0,04 → 0,04 | 22 % → 27 % | 60 % → 61 % | −0,02 → −0,02 |
| **Wolf** | 40,9 → 43,5 | 51 % → 54 % | 2,49 → 2,69 | 1,1 → 0,9 | 0,56 → 0,62 | 0,44 → 0,46 | 0,12 → 0,13 | 27 % → 27 % | 58 % → 59 % | −0,03 → −0,03 |

In den ersten zwei Jahren wenig Unterschied je Tier; die Wirkung zeigt sich über fünf Jahre (Wolf in allen drei Läufen,
Bestände der Jäger höher). Der Waldkauz bleibt im Minus: Er jagt zu selten und trifft zu selten (Phase 5).

## Leistung

`leistung` (192×128, 4 Tage), je zweimal direkt hintereinander: **1,59 → 1,63 ms je Tick (+3 %)** (vorher 1,593 / 1,577,
nachher 1,661 / 1,599). Die Grundlast des Rechners lag heute höher als bei der Phase-2-Messung (1,29 ms); verglichen wird
nur innerhalb derselben Sitzung. Die Hör-Suche aus Phase 2 ist nicht billiger geworden: Ohne Verhaltensänderung ging das
nicht schnell genug (offener Punkt).

## Bildrate

Im selben Ordner, je zweimal direkt hintereinander, `--beobachter --alles-sichtbar --ohne-hud --nah --uhr=19`:

| Stand | FPS | langsamstes 1 % | Bild ms | GPU ms | Dreiecke | CreatureView je Bild |
|---|---|---|---|---|---|---|
| main 8dd867c | 143,5 / 146,2 / 142,6 | 121 / 129 / 135 | 6,97 / 6,84 / 7,01 | 2,97 | 5,52 Mio. | 4,13 ms |
| Phase 3 5854473 | 133,3 / 134,0 / 133,0 | 96 / 102 / 91 | 7,50 / 7,46 / 7,52 | 2,99 | 5,57 Mio. | 4,54 ms |

Die Bildrate sinkt um rund 7 % (0,5 ms je Bild), die Grafikkarte ist es nicht (GPU gleich). Die Simulation kostet im
Spiel 0,02 ms mehr je Bild; der Rest liegt in `CreatureView` (Tiere zeichnen), die schon vorher mit 4,1 ms über die Hälfte
der Bildzeit brauchte. Die Tierzahlen beim Start sind ähnlich; die genaue Ursache ist noch offen. `CreatureView` ist dafür
jetzt in `--messen` als eigener Abschnitt sichtbar.

## Godot

- Taste **O** zeigt die gemerkten Orte des gewählten Lebewesens: Ring auf dem Feld und Linie vom Tier, Wasser blau, Futter
  grün, Jagd rot, Gefahr violett, blasser, je weniger der Ort noch wert ist. M ist im Bau-Modus schon belegt (Material).
  Das Infofenster zählt die Orte je Art. Startschalter `--orte=<art>`.
- Bilder neben dem Repo: `phase3-orte-fuchs.png` (3 Wasser, 4 Futter, 4 Jagd), `phase3-orte-reh.png` (3 Wasser, 4 Futter,
  1 Gefahr), `phase3-start-vorher.png`, `phase3-start-nachher.png`.

## Offen

- Feldmaus stirbt in allen Läufen aus (gefressen); Gefahrenorte wirken erst in Phase 6.
- Durst-Tode im Sommer und im 5-Jahres-Lauf leicht höher bei mehr Tieren; beobachten.
- Hör-Suche billiger machen (Phase 2 +16 %) ohne Verhaltensänderung; `CreatureView` kostet 4–4,5 ms je Bild.
- Vererbung der Plätze (Phase 7); Förmlinge nutzen Futter- und Jagdorte nur, wenn sonst kein Ziel da ist.
