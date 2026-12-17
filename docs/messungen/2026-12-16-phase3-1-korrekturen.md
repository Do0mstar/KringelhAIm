# Phase 3.1: Korrekturen nach Grundregel 1 (16.12.2026)

Branch `claude/phase3-1-korrekturen`, Commit e4875e7. Anlass: Adrians Review der PRs 22–24 und die drei Grundregeln für
Verhalten ([ADR 0020](../adr/0020-grundregeln-fuer-verhalten.md)). Keine Balanceparameter geändert.

## Fehler und Korrekturen

Je Fehler zuerst ein Funktionstest in `Phase31Tests`, der auf main rot war, dann die Korrektur.

| | Fehler | Korrektur | Test |
|---|---|---|---|
| 🔴1 | Kurzzeitgedächtnis hielt das Tier selbst (`LastPrey.Who is { Alive: true }`): Der Jäger wusste vom Tod außer Sicht | `Sighting(Field, From, Tick)` als Momentaufnahme ohne Verweis; der Jäger geht zur vermuteten Stelle und verliert die Spur erst dort (Log „verliert die Spur“) | `BeuteStirbtAusserSicht_…` (rot), `RaeuberStirbtAusserSicht_…` (Regel 1 für die Flucht) |
| 🔴2 | Leerer Ort wurde bei jeder Prüfung halbiert, auch ohne wegzugehen | Je Art des Ortes einmal je Besuch (`CheckedPlace`, frei, sobald das Tier mehr als ein Feld weg ist) | `LeererFutterplatz_WirdJeBesuchNurEinmalAbgewertet` (rot) |
| 🔴3 | Kadaverfeld doppelt in der Liste, wenn ein neuer Kadaver auf ein leer gefressenes Feld kam | `bool[] _listed` je Feld | `Kadaver_GanzAufgefressen_…` (rot: 2 Einträge) |
| 🟠5 | Rennen, wenn ein gemerkter Jagdort zufällig auf der Vorhersage einer alten Sichtung lag | `Chasing` wird beim Entscheiden gesetzt (frische Spur), `Act` rennt nur dann | `AlterJagdortAufDerVorhersage_…` (rot) |
| 🟠4 | Gefahrenort beim Riss und trockene Trinkstelle nur nach Abstand ≤ Sichtweite | `Perceives(world, o, field, tod, loud)` nach denselben Regeln wie `Perceive` (Licht, Kegel, Deckung, Gehör für Laute); Trinkstellen über `Perception.SeenPlaces` | `Gefahrenort_NurBeiEchterWahrnehmungDesRisses` (rot), `TrockeneTrinkstelle_…` (rot) |

🟠4 war klein genug, deshalb gleich mit erledigt (statt vor Phase 6). 214 Tests grün, Build ohne Warnungen.

## Messung: referenz vorher (main, Archiv 9fe3620) und nachher (e4875e7)

Raten je 1.000 Tiertage (Modus `vergleich` aus `claude/raten-messen`), 5 Jahre, Seeds 1–3, ohne Zuwanderung.
Je Zelle vorher → nachher.

| Art | Bestand Ø | Tiertage | Geburten je 1.000 | Tode je 1.000 | Hungertote | Hunger je 1.000 | Durst je 1.000 | gefressen je 1.000 | Alter je 1.000 | zuerst / am Ende ausgestorben (Läufe) |
|---|---|---|---|---|---|---|---|---|---|---|
| Feldhase | 416 → 338 | 374771 → 304176 | 16,5 → 16,2 | 19,0 → 18,9 | 2825 → 2378 | 7,5 → 7,8 | 1,0 → 0,7 | 8,3 → 8,3 | 2,2 → 2,1 | 0/0 → 0/0 |
| Reh | 213 → 184 | 191393 → 165768 | 10,9 → 11,1 | 9,3 → 9,9 | 709 → 885 | 3,7 → 5,3 | 0,7 → 0,6 | 4,6 → 3,8 | 0,3 → 0,2 | 0/0 → 0/0 |
| Wildschwein | 209 → 167 | 188303 → 150709 | 16,9 → 18,7 | 12,9 → 12,9 | 1479 → 1220 | 7,9 → 8,1 | 0,6 → 0,8 | 4,3 → 4,0 | 0,1 → 0,0 | 0/0 → 0/0 |
| Feldmaus | 104 → 103 | 93789 → 92306 | 32,9 → 36,8 | 55,7 → 60,0 | 827 → 1059 | 8,8 → 11,5 | 0,1 → 0,2 | 44,8 → 46,7 | 2,0 → 1,7 | 3/3 → 3/3 |
| Eichhörnchen | 838 → 777 | 754017 → 699736 | 15,9 → 16,2 | 12,3 → 12,4 | 5442 → 5181 | 7,2 → 7,4 | 0,1 → 0,1 | 4,4 → 4,4 | 0,6 → 0,6 | 0/0 → 0/0 |
| Stockente | 342 → 255 | 308135 → 229791 | 13,5 → 13,5 | 12,0 → 13,4 | 1188 → 1230 | 3,9 → 5,4 | 1,1 → 1,0 | 6,1 → 6,2 | 0,9 → 0,9 | 0/0 → 0/0 |
| Dachs | 314 → 360 | 282403 → 324412 | 8,8 → 8,9 | 3,5 → 3,9 | 756 → 1032 | 2,7 → 3,2 | 0,3 → 0,4 | 0,0 → 0,0 | 0,5 → 0,4 | 0/0 → 0/0 |
| Waldkauz | 14 → 14 | 12420 → 12338 | 12,1 → 10,8 | 25,0 → 23,8 | 308 → 287 | 24,8 → 23,3 | 0,2 → 0,6 | 0,0 → 0,0 | 0,0 → 0,0 | 3/3 → 3/3 |
| Baummarder | 49 → 45 | 44525 → 40827 | 7,5 → 6,9 | 7,9 → 7,5 | 258 → 230 | 5,8 → 5,6 | 0,6 → 0,3 | 0,0 → 0,0 | 1,5 → 1,5 | 0/0 → 0/0 |
| Fuchs | 107 → 98 | 96162 → 88368 | 9,2 → 9,0 | 6,2 → 7,1 | 464 → 499 | 4,8 → 5,6 | 0,5 → 0,5 | 0,0 → 0,0 | 0,9 → 1,0 | 0/0 → 0/0 |
| Wolf | 31 → 25 | 28322 → 22301 | 8,6 → 7,6 | 11,2 → 13,5 | 297 → 288 | 10,5 → 12,9 | 0,4 → 0,3 | 0,0 → 0,0 | 0,2 → 0,3 | 0/0 → 1/1 |
| Fischotter | 33 → 36 | 30136 → 32466 | 5,0 → 5,1 | 6,2 → 5,7 | 137 → 143 | 4,5 → 4,4 | 0,1 → 0,1 | 0,0 → 0,0 | 1,5 → 1,2 | 0/0 → 0/0 |
| **alle Arten** | 2672 → 2404 | 2404376 → 2163197 | 14,5 → 14,7 | 13,4 → 13,7 | 14690 → 14432 | 6,1 → 6,7 | 0,5 → 0,4 | 5,9 → 5,8 | 0,9 → 0,8 | |



- **Arten am Ende:** 10/10/10 → 10/9/10. Der Wolf stirbt in Seed 2 spät aus (Jahr 4,8, Hunger).
- **Hunger je 1.000 Tiertage** insgesamt 6,1 → 6,7 (+10 %), Bestand Ø 2.672 → 2.404. Am deutlichsten Reh 3,7 → 5,3,
  Stockente 3,9 → 5,4, Wolf 10,5 → 12,9, Feldmaus 8,8 → 11,5. Waldkauz 24,8 → 23,3, Fischotter und Baummarder gleich.
- **Lesart:** Die Tiere wissen weniger als vorher (kein Wissen über Tode außer Sicht, Trinkstellen und Gefahren nur
  noch, wenn wirklich gesehen; Orte werden langsamer abgewertet, also länger falsch erinnert). Dass sie dadurch etwas
  öfter verhungern, ist die erwartete Richtung von Grundregel 1 und 2; nachgestellt wird nichts, Balancing kommt in
  Phase 9.
- **Jäger** (2 Jahre): praktisch unverändert. Waldkauz 55 % → 54 % Zeit mit Beute in Sicht, Zugriffe 0,94 → 0,89,
  Fänge 0,32 → 0,33 je Tag, Bilanz −0,07. Wolf Verfolgungen 0,62 → 0,59, Fänge 0,13.
- **Teststand** Fuchs/5 Feldhasen: Sommer 4,8 → 4,7 Hasen übrig, Winter unverändert.

Archiv: [referenz/2026-12-16-e4875e7.md](referenz/2026-12-16-e4875e7.md) (Weltprüfsummen ändern sich, wie zu erwarten).

## Leistung

`leistung --tage 4`, je dreimal, abwechselnd:

| | vorher (main) | nachher |
|---|---|---|
| Zeit je Tick | 1,52 / 1,56 / 1,52 ms | 1,62 / 1,63 / 1,61 ms |
| CreatureSystem | 0,89 / 0,91 / 0,90 ms | 0,98 / 0,99 / 0,98 ms |

+6 % je Tick. Der Abgleich der Trinkstellen in der Wahrnehmung ist es nicht (ausgeschaltet gleich teuer). Vermutlich
Verhalten: Jäger laufen jetzt zu vermuteten Stellen, statt die Spur sofort aufzugeben. Nicht weiter untersucht.

## Noch nicht nach Grundregel 1

Mit Phase in [offene-punkte.md](../offene-punkte.md): Vorrat und Gedränge rundum ohne Sicht (Phase 7), Verfolgen
zwischen zwei Entscheidungen am echten Standort (Phase 6), Paarung liest innere Zustände des Partners (Phase 7),
Kadaver per Geruch (Phase 4), Förmlinge mit Dorfwissen (so gewollt).
