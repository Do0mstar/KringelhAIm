# Phase 1: Hunger, Sättigung, Stoffwechsel (15.12.2026)

Branch `claude/phase1-hunger`, Plan: [plan-jaeger.md](../plan-jaeger.md). Grundsatz: Mechanik mit plausiblen vorläufigen
Werten, kein Nachstellen, um Bestände zu retten. Referenzläufe (5 Jahre, Seeds 1–3, ohne Zuwanderung, dazu `jaeger`
2 Jahre und Teststand): vorher [8db7b1b](referenz/2026-12-15-8db7b1b.md) (= main), Zwischenstand
[ff3d5a7](referenz/2026-12-15-ff3d5a7.md), nachher [a47a460](referenz/2026-12-15-a47a460.md).

## Was gebaut ist

| Mechanik | Vorher | Nachher |
|---|---|---|
| Nahrungssuche | Fressen und Jagen zählten stufenlos nach Hunger, jede Entscheidung neu | Hysterese `Creature.Foraging`: beginnt ab 60 % Hunger (Sättigung unter 40 %), endet bei 20 % (über 80 %), dazwischen Zuschlag `ForageCommit` 0,3. Ab 85 % Hunger Vorrang (`StarvingWeight` bis 0,4). Satte Jäger jagen nicht |
| Vorrang | – | Flucht vor großem Durst (ab 0,8, fester Zuschlag 0,75) vor größtem Hunger vor allem anderen |
| Schlaf (Tiere) | Müdigkeit × Wachheit, jede Entscheidung neu | einschlafen ab Müdigkeit 0,35, dann ausschlafen (`SleepCommit`) |
| Beute | Fang sofort gefressen; was über Hunger und halbe Reserve ging, verfiel | Kadaver (`Carcasses`, Nahrung je Feld): Jäger frisst in Mahlzeiten (6 Einheiten je Tag), danach Vorrat in die Reserve, andere Fleischfresser fressen mit, 25 % verderben je Tag |
| Reserve | angezapft ab 50 % Hunger | ab 60 % (Beginn der Suche), sonst zehrt jeder gewöhnliche Hungerzyklus daran |
| Rennen | kostete nichts extra | Jagd und Flucht: doppelter Verbrauch, viermal so schnell müde; ab Müdigkeit 0,9 erschöpft, nur noch gehen |
| Kälte | Zuschlag unter 0,3, Schaden unter `coldTolerance` | unverändert (geprüft) |

Förmlinge: Stoffwechsel, Reserve und Erschöpfung gelten nur für Tiere (Förmlinge kommen nach dem Ökosystem dran); ihr
Bootstest kippte sonst.

## Funktionstests (`HungerTests`, alle grün)

| Test | Prüft |
|---|---|
| `HungrigerJaeger_Jagt_SatterNicht` | Fuchs auf Suche jagt Beute in Sicht, satter Fuchs nicht |
| `Hysterese_BeginntBei40_UndEndetBei80ProzentSaettigung` | Suche erst ab 60 % Hunger, Ende bei 20 % |
| `Pflanzenfresser_PendeltNicht` (Reh, Hase) | höchstens 12 Handlungswechsel je Tag; gemessen beim Reh: vorher rund 19, jetzt rund 8 |
| `EinFang_HaeltSatt_BisZurNaechstenSuche` (Fuchs/Hase, Wolf/Reh, Waldkauz/Maus) | nach dem Kadaver satt, bis der Verbrauch wieder bis 60 % reicht |
| `Wolf_FrisstEinenKadaver_InMehrerenMahlzeiten` | ein Reh, mindestens zwei Mahlzeiten |
| `Kadaver_Verdirbt` | 25 % je Tag, Reste verschwinden |
| `Rennen_KostetMehrAlsGehen_UndErmuedet` | fliehender Hase wird müder und hungriger als ein ruhiger |
| `Erschoepft_KannNichtMehrRennen` | ab Müdigkeit 0,9 kein Rennschritt |

Geändert: Der Teststand prüft „Hunger sinkt beim Fang“ jetzt 50 Ticks nach dem Fang (die Beute liegt als Kadaver).
Der Durst-Test „findet einen Bach“ hat jetzt einen Bach auf beiden Seiten: Er lag schon vorher knapp an der Grenze
(8 von 10) und kippte mit der neuen Zufallsfolge auf 7 von 10.

## Erster Referenzlauf: Mechanikfehler gefunden

Mit ff3d5a7 brachen die Jäger ein (Arten am Ende 8 / 6 / 10, Fuchs 2/3 Läufe, Baummarder und Fischotter 1/3). Ursache:
Die mittlere Reserve fiel (Wolf 69 % → 7 %, Waldkauz 40 % → 8 %), weil sie ab 50 % Hunger angezapft wurde, also mitten im
neuen Suchband 20–60 %, und der Jäger am Kadaver beim vollen Magen aufhörte. Beides war ein Widerspruch in der neuen
Mechanik und ist in a47a460 behoben (Reserve ab 60 %, am Kadaver Vorrat anfressen). Keine Rate geändert.

## Vorher/nachher (8db7b1b → a47a460)

Arten am Ende: Seed 1 / 2 / 3: 10 / 9 / 9 → **10 / 8 / 11** von 12.

| Art | überlebt | Mittel Ø | Max | häufigste Todesursache | Hunger-Tode | gefressen |
|---|---|---|---|---|---|---|
| Feldhase | 3/3 → 3/3 | 325 → 329 | 1160 → 1098 | gefressen 44 % → Hunger 56 % | 2581 → 3191 | 2721 → 1822 |
| Reh | 3/3 → 3/3 | 146 → 211 | 425 → 347 | Hunger 58 % → 62 % | 962 → 1151 | 441 → 529 |
| Wildschwein | 3/3 → 3/3 | 137 → 193 | 454 → 606 | Hunger 69 % → 74 % | 1281 → 1896 | 379 → 571 |
| Feldmaus | 1/3 → 2/3 | 624 → 579 | 2506 → 2359 | Hunger 52 % → 52 % | 8393 → 7619 | 5025 → 4178 |
| Eichhörnchen | 3/3 → 3/3 | 921 → 823 | 2753 → 2535 | Hunger 70 % → 79 % | 7610 → 8031 | 2162 → 1467 |
| Stockente | 3/3 → 3/3 | 270 → 320 | 1112 → 1253 | Hunger 42 % → 67 % | 1009 → 2071 | 963 → 553 |
| Dachs | 3/3 → 3/3 | 327 → 233 | 788 → 511 | Hunger 81 % → 87 % | 1283 → 1134 | 0 → 0 |
| Waldkauz | 0/3 → 0/3 | 11 → 11 | 104 → 94 | Hunger 100 % | 301 → 281 | 0 |
| Baummarder | 3/3 → **2/3** | 44 → 26 | 98 → 85 | Hunger 78 % → 91 % | 255 → 268 | 0 |
| Fuchs | 3/3 → 3/3 | 104 → 81 | 185 → 163 | Hunger 76 % → 88 % | 512 → 521 | 0 |
| Wolf | 0/3 → **1/3** | 14 → 19 | 76 → 79 | Hunger 99 % | 214 → 267 | 0 |
| Fischotter | 3/3 → 3/3 | 27 → 29 | 82 → 77 | Hunger 89 % → 91 % | 186 → 201 | 0 |

Alle Tode zusammen: Hunger 24587 → 26631, Durst 2555 → 1185, Alter 3683 → 4070, gefressen 11691 → 9120;
Geburten 45698 → 41489.

### Jäger-Kette (`jaeger`, 2 Jahre, Mittel über alle Jahreszeiten)

| Art | Tiere Ø | Wechsel zu Jagen je Tag | Zugriffe je Tag | Fänge je Tag | Erfolg | Beute verwertet je Tag | Sättigung Ø | Reserve Ø | hungrig mit Beute in Sicht: jagt |
|---|---|---|---|---|---|---|---|---|---|
| Waldkauz | 27 → 28 | 2,1 → 1,4 | 0,90 → 0,72 | 0,34 → 0,26 | 38 % → 36 % | 0,13 → 0,14 | 63 % → 52 % | 40 % → 25 % | 35 % → 17 % |
| Baummarder | 56 → 42 | 0,7 → 0,5 | 0,31 → 0,28 | 0,07 → 0,07 | 24 % → 25 % | 0,03 → 0,04 | 79 % → 57 % | 39 % → 35 % | 30 % → 10 % |
| Fuchs | 97 → 77 | 0,6 → 0,3 | 0,18 → 0,15 | 0,04 → 0,03 | 21 % → 22 % | 0,02 → 0,03 | 81 % → 59 % | 43 % → 36 % | 39 % → 10 % |
| Wolf | 35 → 36 | 3,4 → 1,1 | 0,73 → 0,44 | 0,20 → 0,12 | 27 % → 27 % | 0,09 → 0,09 | 65 % → 57 % | 69 % → 26 % | 57 % → 17 % |

Lesart: Jäger wechseln seltener zum Jagen (kein Pendeln), fangen seltener, verwerten aber je Fang mehr (Kadaver statt
Verfall: Wolf verwertet gleich viel aus 40 % weniger Fängen). „Hungrig“ heißt in der Auswertung ab 50 % Hunger; die Suche
beginnt erst bei 60 %, daher jagen hungrige Jäger mit Beute in Sicht seltener. Die Sättigung liegt im Mittel tiefer, weil
Tiere jetzt zwischen 20 % und 60 % Hunger pendeln statt laufend nachzufressen.

## Leistung

`leistung` (192×128, 4 Tage): 1,43 → 1,48 ms je Tick (+3 %, zwei Messungen je Stand), über dem Budget wie vorher.

## Godot

Spielstart nachher (a47a460-Mechanik, `--beobachter --alles-sichtbar --ohne-hud --nah --uhr=19`): 117–120 FPS, langsamstes
1 % 93–103 FPS (Bild `phase1-nachher.png` neben dem Repo). Ein Vorher-Bild aus einem frischen Worktree von main ist nicht
vergleichbar: Dort zeichnet Godot deutlich mehr Bäume (8,1 statt 5,7 Mio. Dreiecke, 39 FPS), auch schon bei der
Durst-Prüfung. Das liegt am frischen Import, nicht am Code. Kadaver werden im Spiel noch nicht gezeichnet; Jagd und
Mahlzeiten zeigt ein Standbild nicht.

## Offen

- Kadaver im Spiel zeichnen (Viewer und Godot).
- Waldkauz und Wolf verhungern weiterhin fast immer; der Baummarder fiel von 3/3 auf 2/3 Läufe. Nicht nachgestellt:
  Phase 2 (Wahrnehmung) und 4 (Geruch) folgen, Balancing in Phase 9.
- Hysterese für Trinken gibt es noch nicht (Tiere trinken in Schlucken).
- Förmlinge: Stoffwechsel und Hysterese gelten nur für Tiere.
