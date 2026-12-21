# Phase 5: Befund Waldkauz (18.12.2026)

Frage (Plan Phase 5): Warum verhungert der Waldkauz, obwohl er gut die Hälfte der Zeit Beute sieht? Nur Befund, kein
Umbau und kein Tuning. Grundlage: main ca2ae66 (Phase 4), Welt 192×128, 2 Jahre, Seeds 1–3, ohne Zuwanderung.

- `jaeger --jahre 2 --seeds 1-3`: Nahrungskette je Jahreszeit (Auszug unten).
- Neu `jagdbefund --art eule --jahre 2 --seeds 1-3`: jede Entscheidung mit Beute in Sicht, jede Verfolgung, jeder
  Zugriff und der Tagesgang. Hängt über `IHuntWatcher` (`CreatureSystem.HuntWatch`) an, liest nur mit. Geprüft:
  Prüfsumme nach einem Jahr mit und ohne Zähler gleich (`8e1c5f710f390668`, Seed 1).
- Volle Ausgaben: [waldkauz/jagdbefund-eule.md](waldkauz/jagdbefund-eule.md), [waldkauz/jaeger.md](waldkauz/jaeger.md).

## Ergebnis in Kürze

Der Waldkauz fängt im Schnitt **0,33 Mäuse je Tag, braucht aber 0,51** (Verbrauch 0,23 Hunger-Einheiten je Tag, eine
Maus bringt 0,45). Eine Maus reicht also für gut zwei Tage, am Ertrag liegt es nicht. Es fehlt an Fängen, und zwar
in dieser Reihenfolge:

1. **Fehlgriffe sperren die Jagd.** Nur 36 % der Zugriffe treffen (Erfolgschance Ø 0,37 bei Geschick 0,5). Nach jedem
   Fehlgriff ruht er 0,15 Tage (`HuntRecovery`). Auf Nahrungssuche sind das 1,5 Fehlgriffe je Tag, also **rund 22 % der
   Suchzeit gesperrt**; 15 % aller Entscheidungen mit Beute in Sicht fallen in diese Sperre.
2. **Der Winter.** Im Winter treffen nur 20 % der Zugriffe (sonst 39–43 %), weil die Feldmaus unter dem Schnee lebt
   (`SnowHide` 0,8); 35 % aller Zugriffe gehen auf Felder mit Schnee. Es gibt im Winter nur 64 statt 250–320 Mäuse.
   100 der 273 Hungertoten sterben im Winter.
3. **Die Erfolgschance kennt die Beute nicht.** 65 % der Zugriffe treffen eine Maus, die schon flieht, 11 % eine
   schlafende; die Chance ist in allen Fällen dieselbe. Ein Überraschungsangriff bringt nichts, ein bemerkter kostet nichts.
4. **Gelände: klein.** 8 % der Verfolgungen hängen fest (Jäger steht 6 Ticks und mehr, Beute woanders), 7 % verlieren
   die Beute mit Wasser, Steilstufe oder Haus auf der Linie. Fliegen würde höchstens etwa 15 % mehr Zugriffe bringen.
5. **Tag und Nacht: keine Ursache.** Waldkauz und Feldmaus sind beide „Night“, aber zu jeder Stunde 58–79 % bzw.
   53–77 % wach; geschlafen wird nach Müdigkeit, nicht nach Uhrzeit. Tagsüber sieht er 80 % der Nachtweite. Zugriffe
   gibt es rund um die Uhr (306–546 je Stunde). Das ist ein eigener Befund (kein Tagesrhythmus), erklärt das Verhungern
   aber nicht.

Zur Frage „warum führt nur gut jede zweite Sichtung zu einem Zugriff“: 70 % der Entscheidungen mit Beute in Sicht fallen,
während er satt ist (Hunger unter 0,6, Nahrungssuche aus). Das ist so gewollt (Hysterese 0,6/0,2) und kein Verlust.
Entscheidend ist die Zeit auf Nahrungssuche: Dort schafft er **0,86 Fänge je Suchtag**. Damit die Rechnung aufgeht,
müsste er 59 % der Zeit suchen (0,51 ÷ 0,86); er sucht 38 %, stirbt also vorher. Netto gewinnt er beim Suchen
0,86 × 0,45 − 0,23 = +0,16 je Tag; von Hunger 0,6 bis 0,2 dauert das im Mittel 2,5 Tage. Zu wenig Puffer gegen Pech:
277 Suchen enden mit dem Tod, 2.645 satt.

## 1. Entscheidungen mit Beute in Sicht

24,4 Entscheidungen je Tier und Tag mit Beute in Sicht; Hunger dabei Median 0,37, Abstand Median 4 Felder.

| gewählt | Anteil | | nicht Jagen, weil | Anteil |
|---|---|---|---|---|
| Umherziehen | 52 % | | satt (keine Nahrungssuche) | 70 % |
| Schlafen | 28 % | | Erholung nach Fehlgriff | 15 % |
| Jagen | 8 % | | auf Suche, Fressen (Kadaver) gewinnt | 4 % |
| Fressen | 7 % | | auf Suche, Schlafen gewinnt | 3 % |
| Trinken | 5 % | | auf Suche, Trinken gewinnt | 0 % |

Auf Nahrungssuche (38 % der Zeit): Jagen 48 %, Schlafen 29 %, Fressen 8 %, Umherziehen 8 %, Trinken 6 %. Dabei
2,36 Zugriffe und 0,86 Fänge je Suchtag.

## 2. Verfolgungen und Zugriffe

1,40 Verfolgungen je Tag, Ø 11,9 Ticks, Startabstand Median 4 Felder, bis zum Zugriff Median 6 Ticks.

| Ende der Verfolgung | Anteil |
|---|---|
| Zugriff | 63 % |
| andere Beute als Ziel | 19 % |
| Beute aus der Wahrnehmung (davon 1.070 von 1.222 mit Hindernis auf der Linie) | 8 % |
| Handlung gewechselt (Schlafen 4 %, Fressen 2 %, sonst 1 %) | 7 % |
| Beute anderweitig tot | 3 % |

10.520 Zugriffe, 3.831 Fänge (36 %). Ø Deckung am Feld der Beute 0,19; 31 % der Zugriffe in Deckung über 0,2;
35 % auf Schnee. Beute beim Zugriff: 65 % auf der Flucht, 11 % schlafend.

## 3. Energie und Jahreszeiten (Auszug `jaeger`)

| Zeit | Tiere Ø | Mäuse Ø | Beute in Sicht | Zugriffe/Tag | Fänge/Tag | Erfolg | verwertet/Tag | Verbrauch/Tag | Bilanz | Hungertote |
|---|---|---|---|---|---|---|---|---|---|---|
| gesamt | 31,9 | 233 | 54 % | 0,91 | 0,33 | 36 % | 0,16 | 0,23 | −0,07 | 273 |
| Frühling | 36,8 | 317 | 69 % | 0,94 | 0,37 | 39 % | 0,17 | 0,23 | −0,06 | 53 |
| Sommer | 42,1 | 301 | 47 % | 0,71 | 0,30 | 43 % | 0,15 | 0,22 | −0,08 | 52 |
| Herbst | 30,3 | 249 | 52 % | 0,88 | 0,37 | 42 % | 0,17 | 0,23 | −0,06 | 68 |
| Winter | 18,6 | 64 | 43 % | 1,33 | 0,26 | 20 % | 0,13 | 0,24 | −0,11 | 100 |

Eine Maus: `preyNutrition` 0,3 Lebenstage ÷ `LifeScale` = 0,45 Hunger-Einheiten. Verbrauch 0,23 je Tag
(`hungerRate` 0,25, im Schlaf weniger). Nötig 0,51 Fänge je Tag, gefangen 0,33.

## 4. Tagesgang (Auszug `jagdbefund`)

| Stunde | Jäger wach | jagt | Maus wach | Zugriffe | Fänge |
|---|---|---|---|---|---|
| 00 | 78 % | 23 % | 72 % | 440 | 158 |
| 04 | 79 % | 22 % | 70 % | 463 | 171 |
| 07 | 58 % | 6 % | 54 % | 306 | 111 |
| 12 | 78 % | 18 % | 72 % | 399 | 134 |
| 16 | 77 % | 21 % | 65 % | 432 | 143 |
| 20 | 78 % | 25 % | 74 % | 492 | 207 |

## Vorschlag: Was Phase 5 dafür braucht

Nach Wirkung geordnet, alles als Wahrnehmung oder Artdaten, kein Nachstellen von Zahlen:

1. **Überraschung beim Zugriff.** Die Erfolgschance hängt davon ab, ob die Beute den Jäger wahrgenommen hat: ein
   unbemerkter Zugriff (Ansitz, lautloser Flug) trifft besser, einer auf fliehende Beute schlechter. Passt zu ADR 0020
   (die Beute reagiert nur auf Wahrgenommenes) und gilt für alle Jäger.
2. **Jagen nach Gehör.** Ein Jäger mit gutem Gehör (Waldkauz `hearing` 12) ortet Beute unter dem Schnee; die
   Schnee-Deckung wirkt dann schwächer. Das trifft genau den Winter.
3. **Erholung nach dem Fehlgriff als Artwert** statt fest 0,15 Tage für alle: Ein Ansitzjäger fliegt auf den nächsten
   Ansitz und versucht es bald wieder, ein Hetzjäger (Wolf) ist länger erschöpft.
4. **Fliegen** (Bewegungsmodell, braucht ADR): ignoriert Wasser, Steilstufen und Häuser. Bringt laut Befund höchstens
   etwa 15 % mehr Zugriffe; für den Waldkauz allein nicht genug, für den Marder (Klettern) eigene Messung.
5. **Tagesrhythmus** (eigener offener Punkt, nicht Phase-5-Pflicht): Schlaf folgt nur der Müdigkeit; nacht- und
   tagaktive Arten sind rund um die Uhr wach.

Punkte 1–3 zuerst als ADR zusammen mit dem Bewegungsmodell (4) entscheiden, dann bauen und mit `jagdbefund` und
`jaeger` vorher/nachher messen.
