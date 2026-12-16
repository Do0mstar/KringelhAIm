# Phase 2: Wahrnehmung – Sehen, Hören, Sichtkegel (16.12.2026)

Branch `claude/phase2-wahrnehmung`, Entscheidungen: [ADR 0018](../adr/0018-wahrnehmung-mit-sinnen-je-lebewesen.md), Plan:
[plan-jaeger.md](../plan-jaeger.md). Grundsatz wie in Phase 1: Mechanik mit plausiblen Startwerten, nichts nachgestellt.
Referenzläufe (5 Jahre, Seeds 1–3, ohne Zuwanderung, dazu `jaeger` 2 Jahre und Teststand): vorher
[a47a460](referenz/2026-12-15-a47a460.md) (Tiere wie main nach PR 22), nachher [42b8f2e](referenz/2026-12-16-42b8f2e.md).
Der spätere Commit 06dce58 rechnet die Deckung nur noch bis zur Sichtweite; die Ergebnisse sind dieselben.

## Was gebaut ist

| | Vorher | Nachher |
|---|---|---|
| Daten je Art | `perception` (Umkreis für alles) | `sight`, `sightAngle`, `hearing`, `smell` (Sichtweiten = alte Werte) |
| Je Lebewesen | – | `Creature.Senses`: Artwert × Streuung ±10 %, `Practice` (Übung, 1), `Facing` (Blickrichtung) |
| Sehen | rundum, Tag und Nacht, durch Wald | nur im Kegel um die Blickrichtung; eigenes Feld und Nachbarn immer |
| Blickrichtung | – | beim Gehen Laufrichtung, im Stehen bei jeder zweiten Entscheidung eine neue (90–270° gedreht) |
| Deckung | nur beim Zugriff | jedes Feld dichter Wald auf dem Weg kostet ein Feld Sichtweite (Näherung über die inneren Nachbarn) |
| Licht | nur Wachheit | Tagtiere nachts ⅓, Dämmerungstiere 60 %, Nachttiere tags 80 % der Sichtweite |
| Hören | – | bewegte Tiere rundum: rennend bis `hearing`, gehend halb so weit, ruhend nicht; Wald dämpft nicht |
| Sichtbudget | – | Reichweite ∝ √(Artwinkel / eigener Winkel) |
| Vorrat und Artgenossen zählen | Umkreis `perception` | Umkreis der eigenen Tagsichtweite, rundum (wie vorher) |
| Förmlinge | `perception` 8 | Sicht 6, Kegel 180°, Gehör 5, gestreut, mit Übung; sehen vorerst rundum ohne Deckung und Licht |

Startwerte (Sicht / Kegel / Gehör): Feldhase 5/350°/6, Reh 6/320°/6, Wildschwein 5/300°/5, Feldmaus 3/300°/4,
Eichhörnchen 4/300°/4, Stockente 5/340°/4, Dachs 4/180°/5, Waldkauz 7/120°/12, Baummarder 5/160°/6, Fuchs 6/150°/9,
Wolf 8/150°/8, Fischotter 9/180°/5. Geruch ist angelegt (1–10), wirkt aber erst in Phase 4.

## Funktionstests (`SenseTests`, alle grün)

| Test | Prüft |
|---|---|
| `Jaeger_SiehtBeuteImKegel_NichtDahinter` | Fuchs sieht einen ruhenden Hasen 4 Felder vor sich, nicht hinter sich; umgedreht wieder |
| `Wald_VerkuerztDieSicht` | drei Felder dichter Wald dazwischen: Hase in 4 Feldern nicht mehr zu sehen |
| `Tagtier_SiehtNachtsWeniger_NachttierNicht` | Eichhörnchen sieht den Marder in 3 Feldern mittags, nachts nicht; Fuchs sieht nachts und tags |
| `RuhendeMaus_IstNichtHoerbar_LaufendeSchon_AuchDurchWald` | Waldkauz mit dem Rücken zur Maus im Wald: ruhend nicht, gehend in 5 Feldern ja, in 8 nur rennend |
| `Beute_BemerktDenRaeuber_MitDenselbenSinnen` | Hase übersieht einen ruhenden Fuchs im toten Winkel, hört ihn, wenn er rennt, sieht ihn seitwärts |
| `Sichtbudget_BreitererKegel_SiehtWenigerWeit` | doppelter Winkel: 70,7 % Reichweite; Fuchs mit 300° sieht den Hasen in 5 Feldern nicht mehr |
| `Streuung_IstJeSeedGleich_UndHoechstensZehnProzent` | gleicher Seed, gleiche Werte; anderer Seed, andere; alle in ±10 %, Übung 1 |
| `Foermlinge_HabenEigeneSinne_UndUebung` | jeder Förmling eigene Werte; Übung 1,2 ergibt 1,2-fache Reichweite |

Angepasst: Zwei ältere Tests hingen an der Zufallsfolge (dünnes Gras: die Maus machte beim ersten Tick einen Schritt;
Flucht kostet: der Fuchs fing den Hasen mal früh). Jetzt prüfen sie dasselbe ohne diesen Zufall.

## Vorher/nachher (a47a460 → 42b8f2e)

Arten am Ende (Seed 1 / 2 / 3): 10 / 8 / 11 → **11 / 7 / 10** von 12.

| Art | überlebt | Mittel Ø | Max | Hunger-Anteil der Tode | Hunger-Tode | gefressen |
|---|---|---|---|---|---|---|
| Feldhase | 3/3 → **2/3** | 329 → 247 | 1098 → 1180 | 56 % → 57 % | 3191 → 2865 | 1822 → 1741 |
| Reh | 3/3 → 3/3 | 211 → 146 | 347 → 369 | 62 % → 54 % | 1151 → 841 | 529 → 576 |
| Wildschwein | 3/3 → 3/3 | 193 → 144 | 606 → 478 | 74 % → 62 % | 1896 → 1285 | 571 → 657 |
| Feldmaus | 2/3 → 2/3 | 579 → 465 | 2359 → 2480 | 52 % → 49 % | 7619 → 6379 | 4178 → 4410 |
| Eichhörnchen | 3/3 → 3/3 | 823 → 831 | 2535 → 2625 | 79 % → 73 % | 8031 → 6864 | 1467 → 2104 |
| Stockente | 3/3 → 3/3 | 320 → 141 | 1253 → 470 | 67 % → 51 % | 2071 → 920 | 553 → 706 |
| Dachs | 3/3 → 3/3 | 233 → 399 | 511 → 1083 | 87 % → 80 % | 1134 → 995 | 0 |
| Waldkauz | 0/3 → 0/3 | 11 → 12 | 94 → 99 | 100 % | 281 → 270 | 0 |
| Baummarder | 2/3 → 2/3 | 26 → 29 | 85 → 103 | 91 % → 90 % | 268 → 255 | 0 |
| Fuchs | 3/3 → 3/3 | 81 → 72 | 163 → 173 | 88 % → 85 % | 521 → 477 | 0 |
| Wolf | 1/3 → 1/3 | 19 → 20 | 79 → 80 | 99 % | 267 → 283 | 0 |
| Fischotter | 3/3 → 3/3 | 29 → 24 | 77 → 82 | 91 % → 95 % | 201 → 203 | 0 |

Alle Tode: Hunger 26631 → 21637, Durst 1185 → 936, Alter 4070 → 2909, gefressen 9120 → 10194; Geburten 41489 → 36841.
Pflanzenfresser finden Futter schlechter (Kegel, Dunkelheit, Wald) und werden weniger; Jäger erwischen etwas mehr.

### Jäger-Kette (`jaeger`, 2 Jahre, Mittel über alle Jahreszeiten)

| Art | Tiere Ø | Beute in Sicht (Zeit) | neue Sichtungen je Tag | Wechsel zu Jagen je Tag | Verfolgungen je Tag | Zugriffe je Tag | Fänge je Tag | Erfolg | Bilanz je Tag |
|---|---|---|---|---|---|---|---|---|---|
| **Waldkauz** | 27,8 → 29,5 | 54 % → 58 % | **0,47 → 1,83** | 1,4 → 1,4 | 0,83 → 1,05 | 0,72 → 0,88 | 0,26 → 0,31 | 36 % → 35 % | −0,08 → −0,08 |
| Baummarder | 41,8 → 47,9 | 59 % → 41 % | 1,66 → 3,88 | 0,5 → 0,5 | 0,41 → 0,42 | 0,28 → 0,31 | 0,07 → 0,09 | 25 % → 28 % | −0,04 → −0,04 |
| Fuchs | 77,3 → 75,5 | 52 % → 49 % | 1,11 → 2,71 | 0,3 → 0,4 | 0,26 → 0,29 | 0,15 → 0,16 | 0,03 → 0,04 | 22 % → 22 % | −0,03 → −0,02 |
| Wolf | 36,2 → 40,9 | 67 % → 51 % | 0,48 → 2,49 | 1,1 → 1,1 | 0,56 → 0,56 | 0,44 → 0,44 | 0,12 → 0,12 | 27 % → 27 % | −0,04 → −0,03 |

Lesart:
- „Neue Sichtungen“ zählen, wie oft Beute in Sicht kommt, nachdem keine da war. Mit dem Kegel geht Beute öfter aus dem
  Blick und kommt wieder; ein Teil des Anstiegs ist dieses Flackern, nicht mehr gefundene Beute. Die Zeit mit Beute in
  Sicht ist beim Waldkauz leicht gestiegen, bei den anderen Jägern gefallen (Kegel).
- **Waldkauz:** Das Gehör bringt ihm mehr Gelegenheiten (Zugriffe +22 %, Fänge +19 %), rettet ihn aber nicht: Er
  verbraucht 0,23 und bekommt 0,15 Hunger-Einheiten am Tag. Begrenzend ist jetzt nicht mehr das Finden, sondern wie oft
  er überhaupt jagt (1,4 Wechsel je Tag, nur auf Nahrungssuche) und der Erfolg je Zugriff (35 %). Das ist Phase 5
  (Waldkauz fliegt und stößt zu) bzw. Balancing (Phase 9), nicht nachgestellt.

## Leistung

`leistung` (192×128, 4 Tage): **1,29 → 1,50 ms je Tick (+16 %)**, je zwei Messungen hintereinander auf demselben Rechner.
Ursache: Ein Tier sucht jetzt bis zur größeren von Sicht- und Hörweite (Fuchs 6 → 9, Waldkauz 7 → 12, Feldmaus 3 → 4
Felder), dazu Deckung je Feld und der Winkel. Die Deckung wird nur bis zur Sichtweite gerechnet (06dce58, −2 %). Weiter
über dem Budget von 0,6 ms wie vorher ([leistung.md](../leistung.md)).

## Bildrate: 117 statt 143–149 FPS nach Phase 1?

Gemessen am 16.12. im selben Ordner (gleicher Import), `--messen`, 1280×720:

| Stand | Schalter | FPS | langsamstes 1 % | GPU ms | Dreiecke |
|---|---|---|---|---|---|
| ff3d5a7 (Phase 1) | `--nah --uhr=19` (Phase-1-Bild) | 136,1 | 126,0 | 2,99 | 5,70 Mio. |
| ff3d5a7 (Phase 1) | `--zoom=40 --uhr=12` (Durst-Bild) | 146,2 | 128,3 | 3,17 | 5,61 Mio. |
| 8db7b1b (Durst) | `--nah --uhr=19` | 139,3 | 126,4 | 2,91 | 5,70 Mio. |
| main 4d29804 | `--nah --uhr=19` | 144,7 | 127,0 | 2,91 | 5,57 Mio. |
| Phase 2 06dce58 | `--nah --uhr=19` | 142,6 / 155,3 | 107,0 / 115,5 | 2,90 / 2,44 | 5,52 / 4,20 Mio. |
| Phase 2 06dce58 | `--zoom=40 --uhr=12` | 147,6 | 94,8 | 3,12 | 5,44 Mio. |

**Ursache: die Messbedingung, nicht der Code.** Derselbe Stand ff3d5a7 mit denselben Schaltern und denselben 5,70 Mio.
Dreiecken lief am 15.12. mit 117–120 FPS (GPU 5,4 ms) und heute mit 136 FPS (GPU 3,0 ms). Am 15.12. war die Grafikkarte
also mit etwas anderem beschäftigt (vermutlich der gleichzeitig vorbereitete Referenzlauf oder der Import im zweiten
Worktree). Dazu kommen zwei kleinere Unterschiede: Die Durst-Bilder nutzten andere Schalter (`--zoom=40 --uhr=12`, rund
10 FPS mehr als `--nah --uhr=19`), und die Zahl der Bäume im Bild schwankt von Start zu Start (Phase 2 zweimal gemessen:
4,2 und 5,5 Mio. Dreiecke, 155 und 143 FPS), weil der Vorlauf in Echtzeit läuft. Bei gleicher Dreieckszahl liegen main
und Phase 2 gleichauf. Für künftige Vergleiche: vorher und nachher direkt hintereinander, im selben Ordner, mit denselben
Schaltern und je zwei Messungen.

## Godot

- Sichtkegel des gewählten Tiers: Taste V (Strahlen mit Licht und Deckung, Ring = Hörweite für rennende Tiere); das
  Infofenster nennt Sicht, Kegel und Gehör. Startschalter `--sichtkegel=<art>` für Bildprüfungen.
- Bilder neben dem Repo: `phase2-start-vorher.png`, `phase2-start-nachher.png`, `phase2-sichtkegel-fuchs.png`
  (21:44 Uhr, Fuchs mit Infofenster, Kegel am Waldrand verkürzt), `phase2-sichtkegel-waldkauz.png` (23 Uhr).

## Offen

- Förmlinge sehen rundum ohne Deckung und Licht; Kegel und Licht für sie, wenn sie drankommen.
- Wetter (Regen, Nebel) wirkt noch nicht auf Sicht und Gehör.
- „Rundumseher schrecken öfter grundlos auf“ als Nachteil breiter Kegel: Idee für Phase 6.
- Vererbung der Sinneswerte (Mittel der Eltern + kleine Abweichung): Phase 7; heute bekommt jedes Junge frische Werte.
- Ein Teil der Mehrkosten (+16 %) ließe sich durch ein Gitter bewegter Tiere sparen; erst, wenn Leistung dran ist.
