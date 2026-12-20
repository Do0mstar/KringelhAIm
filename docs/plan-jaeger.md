# Plan: Tier-Mechanik, dann gemeinsames Balancing (Stand 15.12.2026)

> Leitfrage: **Welche Arten geraten zuerst unter Druck, zu welcher Jahreszeit und wodurch?**

Anlass: Waldkauz und Wolf sterben ohne Zuwanderung in fast jedem Lauf aus, der Baummarder in zwei von dreien. Entscheidung Adrian
(15.12.2026): Erst alle Mechaniken vollständig bauen, danach **ein** gemeinsames Balancing, aber von Anfang an
messen. Automatische Optimierung (Optuna o. ä.) ist zurückgestellt. Alles in der C#-Werkzeugkette
(`tools/Kringelheim.Runner`).

## Grundregeln

- **Funktionstest und Balancing trennen.**
  - Funktionstest: Wirkt die Mechanik wie vorgesehen? Beispiel: Ein Waldkauz ist nach einem Fang weniger hungrig.
    Geprüft im Teststand und in `sim/Kringelheim.Sim.Tests`.
  - Balancing: Läuft das ganze Ökosystem mit diesen Werten auf Dauer stabil? Erst ab Phase 9.
- **Bis Phase 9 nur plausible vorläufige Werte.** Keine Zahl nachstellen, um einen Bestand zu retten.
- **Nach jeder größeren Änderung der Mechanik ein Referenzlauf** (`referenz`, immer gleich), automatisch archiviert in
  [messungen/referenz](messungen/referenz/README.md).
- **Eine Mechanik je Schritt**, sonst lässt sich eine Folge keiner Ursache zuordnen.
- Neue Rechenarbeit mit `leistung` gegen das Budget in [leistung.md](leistung.md) prüfen.
- Neue große Themen (Geruch, Fliegen) erst als ADR klären, dann bauen.

## Phasen

| Phase | Aufgabe | Was es im Code schon gibt |
|---|---|---|
| 0 Teststand | Mechanik in Sekunden statt Jahren prüfen | **fertig:** `Auswertung/Teststand`, Runner-Modus `teststand` |
| 1 Hunger, Sättigung, Energiestoffwechsel | Plausible Zyklen statt Pendeln, Verbrauch nach Tätigkeit | **gebaut 15.12.:** Hysterese (`Foraging`), Kadaver, Rennen kostet. Vorher: Jagdwert = `Urgency(Hunger)` ohne Hysterese; Fettreserve (`Reserve`, `reserveDays`); `HuntCooldown` nach Fehlschlag; Verbrauch steigt bei Kälte und halbiert sich im Schlaf, Rennen kostet nichts extra; Förmlinge haben einen Bonus für die laufende Handlung (`Commitment`), Tiere nicht |
| 2 Wahrnehmung: Sehen, Hören, Riechen | Sinne getrennt, mit Sichtbehinderung | **gebaut 16.12. (ADR 0018):** Sichtkegel, Deckung, Licht, Gehör, Sinne je Tier mit Streuung; Riechen angelegt. Vorher: Ein Umkreis je Art (`perception`) für alles; Aktivitätszeit (`activity`, `Wakefulness`) wirkt auf die Entscheidung, nicht auf die Sicht; Deckung senkt nur den Jagderfolg |
| 3 Kurz- und Langzeitgedächtnis | Verlorene Beute und ergiebige Gebiete merken | **gebaut 16.12. (ADR 0019):** Ortsgedächtnis (Wasser, Futter, Jagd, Gefahr), Kurzzeitgedächtnis eine Stunde. Vorher: Nur Wasser (bis zu 4 Trinkstellen, `WaterPlaces`) und eine Laufrichtung bei der Futtersuche (`Heading`) |
| 4 Wind, Geruchstransport, Geruchsspuren | Geruchsfeld auf dem Sechseck-Raster, zuschaltbare Ansicht in Godot | **gebaut 17.12. (ADR 0021):** Geruchsfeld je Art, Mensch und Aas, Duftspur am Boden, Transport mit dem Wind je Feld, Regen wäscht aus; Witterung für Jäger, Beute und Aasfresser; Overlay Taste R. Vorher: Wind je Feld (ADR 0011) ohne Folgen in der Simulation, `smell` ohne Wirkung |
| 5 Artspezifische Verhaltensweisen | Waldkauz hört, sieht und fliegt; Marder riecht und klettert; Reviermarken | Arten als Daten (ADR 0003); Bewegungsmodell „fliegend“ fehlt, braucht ADR; Geruchsfeld (ADR 0021) trägt Duftmarken |
| 6 Fluchtverhalten und Gefahrenwahrnehmung | Flucht mit Ausdauer, Deckung und Ausgang; Alarmgeruch (wenn es sich lohnt) | `Flee`: weg vom nächsten Fressfeind in Sicht, halbe Schrittzeit; seit Phase 1 ermüdet Rennen, erschöpft nur noch gehen |
| 7 Fortpflanzung und Populationsmechaniken | Vermehrung mit Blick auf Nahrung und Winter; Paarungsbereitschaft als Geruch | `MateScore`: gut genährt, Revier, Nahrung in Sichtweite (`BreedFoodDays`), Brutzeiten je Art |
| 8 Statistik und Empfindlichkeitsanalyse | Werte je Lauf überschreiben, messen, was wirkt | Vorstufe da: `referenz` (Bilanz je Art und Jahreszeit, CSV), `jaeger` (Nahrungskette je Jägerart); Läufe sind bitgleich wiederholbar |
| 9 Gemeinsames Balancing | Alle Werte zusammen einstellen | – |
| 10 Langzeitvalidierung | 20 Jahre und mehr, andere Seeds | `lauf --jahre 20 --zuwanderung aus` |

Was die Jäger heute scheitern lässt, steht mit Zahlen in
[messungen/2026-12-15-jaeger-diagnose.md](messungen/2026-12-15-jaeger-diagnose.md).

### Phase 0: Teststand (fertig)

48×48 Felder eben, ein Tier mit Beute oder Futter. Feste Jahreszeit und kein Wetter, auf Wunsch feste Tageszeit, keine
Fortpflanzung, Bewuchs wächst nicht nach, Wasser überall nah. Szenarien je Sommer und Winter: Waldkauz mit 20
Feldmäusen, Fuchs mit 5/10/20/40 Feldhasen, Baummarder mit 20 Eichhörnchen, Reh bei abnehmendem Futter.
Jede neue Mechanik bekommt hier ein Szenario oder einen Test. Schalter: `World.FixedSeason`, `World.FixedTimeOfDay`,
`WeatherSystem.Fixed`, `CreatureSystem.BreedingEnabled`; im normalen Spiel alle aus.

### Vorstufe: Sommerdurst (15.12.2026, erledigt)

Vor Phase 1 nachgezogen, weil Durst bei fünf Arten die häufigste Todesursache war. Tiere merken sich bis zu vier
Trinkstellen (Vorgriff auf Phase 3, nur für Wasser), suchen gerichtet und talwärts, großer Durst geht vor Fressen und
Schlafen. Durst-Tode im Referenzlauf 12006 → 3056. Funktionstests: `ThirstTests`, Messung: Runner-Modus `durst`,
Bericht: [messungen/2026-12-15-durst-sommer.md](messungen/2026-12-15-durst-sommer.md).

### Phase 1: Hunger, Sättigung, Stoffwechsel (15.12.2026, gebaut)

| Sättigung | Verhalten |
|---|---|
| unter 40 % | Nahrungssuche beginnen |
| 40–80 % | Zustand beibehalten |
| über 80 % | Nahrungssuche beenden |
| unter 15 % | Nahrung hat Vorrang |

Umgesetzt als `Creature.Foraging` (Grenzen `CreatureSystem.ForageStart`/`ForageStop`, Vorrang `StarvingFrom`), gilt für
Fressen und Jagen; satte Jäger jagen nicht. Großer Durst ab 0,8 und Flucht gehen weiter vor. Dazu:

- **Schlaf** mit derselben Idee: einschlafen ab Müdigkeit 0,35, dann ausschlafen. Vorher pendelten Tiere zwischen
  Schlafen und Fressen (Reh rund 19 Wechsel am Tag, jetzt rund 8).
- **Kadaver** (`Carcasses`, Nahrung je Feld): Die Beute bleibt liegen, der Jäger frisst in mehreren Mahlzeiten daran,
  andere Fleischfresser fressen mit, 25 % verderben je Tag. Noch nicht im Spiel gezeichnet.
- **Stoffwechsel:** Rennen (Jagd, Flucht) kostet doppelt Nahrung und ermüdet viermal so schnell; erschöpft (ab 0,9)
  geht ein Tier nur noch. Kälte kostete schon vorher mehr (Zuschlag unter 0,3, Schaden unter `coldTolerance`).

Funktionstests: `HungerTests`. Messung: [messungen/2026-12-15-phase1-hunger.md](messungen/2026-12-15-phase1-hunger.md).

### Phase 2: Wahrnehmung (16.12.2026, gebaut)

Entscheidungen in [ADR 0018](adr/0018-wahrnehmung-mit-sinnen-je-lebewesen.md): Sinne als Daten je Art (`sight`,
`sightAngle`, `hearing`, `smell`), eigene Werte je Lebewesen (±10 %, Übung), Sichtkegel um die Blickrichtung, Deckung
kostet Sichtweite, Licht nach Aktivitätszeit, Gehör rundum für bewegte Tiere, Sichtbudget (doppelter Winkel ≈ 70 %
Reichweite). Funktionstests `SenseTests`, Messung [messungen/2026-12-16-phase2-wahrnehmung.md](messungen/2026-12-16-phase2-wahrnehmung.md).
Waldkauz: mehr Zugriffe und Fänge (+20 %), verhungert aber weiter; begrenzend ist jetzt, wie oft er jagt und trifft.

Für später notiert:
- **Phase 6:** Breiter Kegel als Nachteil: Rundumseher schrecken öfter grundlos auf (Fehlalarm kostet Fressen und Kraft).
- **Phase 7:** Sinneswerte vererben: Mittel der Eltern plus kleine Abweichung (`Senses` ist dafür schon je Lebewesen da;
  heute bekommt ein Junges frische Werte um den Artwert).
- **Förmlinge:** Kegel, Licht und Deckung, wenn sie drankommen; Übung (`Senses.Practice`) durch Training steigern.

### Phase 3: Gedächtnis (16.12.2026, gebaut)

Umgesetzt nach der Skizze unten, Entscheidungen in [ADR 0019](adr/0019-ortsgedaechtnis-und-kurzzeitgedaechtnis.md):
`Creature.Places` mit `Place(Kind, Field, Seen, Yield, Peak)`, Plätze je Art (`memory`, je Tier gestreut), Futterorte
wachsen nach, Jagdorte verlieren an Wert, leer vorgefunden sinkt der Ertrag; Kurzzeitgedächtnis eine Stunde für Beute
und Räuber; Gefahrenorte angelegt. Funktionstests `MemoryTests`, Messung
[messungen/2026-12-16-phase3-gedaechtnis.md](messungen/2026-12-16-phase3-gedaechtnis.md): Arten am Ende 11/7/10 →
10/10/10, Wolf in allen Läufen, Feldmaus stirbt aus (gefressen).

**Phase 3.1 Korrekturen (16.12.2026):** Nach den Grundregeln für Verhalten
([ADR 0020](adr/0020-grundregeln-fuer-verhalten.md): nur Wahrgenommenes, fehlbare Erinnerung, nachvollziehbares
Scheitern) korrigiert: Kurzzeitgedächtnis als Momentaufnahme ohne Verweis aufs Tier (der Jäger verliert die Spur erst
an der vermuteten Stelle), leerer Ort je Besuch nur einmal abgewertet, Kadaver nicht doppelt gelistet, Rennen nur bei
frischer Spur, Gefahrenorte und trockene Trinkstellen nur nach echter Wahrnehmung (`Perceives`). Tests `Phase31Tests`,
Messung [messungen/2026-12-16-phase3-1-korrekturen.md](messungen/2026-12-16-phase3-1-korrekturen.md). Was noch nicht
nach Regel 1 geht, steht mit Phase in `offene-punkte.md`.

Für später notiert:
- **Phase 6:** Gefahrenorte wirken (meiden, wachsamer sein); Beute braucht Schutz gegen Jäger mit Ortsgedächtnis (Feldmaus).
- **Phase 7:** Plätze im Gedächtnis vererben wie die Sinneswerte (Mittel der Eltern plus kleine Abweichung).

**Ortsgedächtnis (Gedanke Adrian, 15.12.2026):** Lässt sich das Trinkstellen-Gedächtnis zu einem allgemeinen
Ortsgedächtnis für Wasser, Futterstellen und Jagdgebiete verallgemeinern? In Phase 1 nichts dafür gebaut. Skizze:

- Heute: `Creature.WaterPlaces`, Liste von Feldern, eine Stelle je Gegend (Sichtweite), höchstens 4, gelöscht, wenn sie
  in Sicht trocken ist; Junge erben sie.
- Allgemein: je Tier eine kleine Liste `Place(Kind, Field, Seen, Yield)` mit `Kind` = Wasser, Futter, Jagd;
  `Seen` = Tick der letzten Beobachtung, `Yield` = was es dort gab (Wasser ja/nein, Futter in Hunger-Einheiten,
  Fänge je Besuch). Höchstens N je Art, eine je Gegend und Art des Ortes.
- Wahl: der nächste Ort mit Ertrag, abgewertet nach Alter der Erinnerung (Futter wächst nach, Beute zieht weiter).
  Leer vorgefunden: Ertrag senken statt sofort löschen.
- Die heutigen Regeln (eine je Gegend, vergessen, wenn sichtbar leer, Erbe an Junge) gelten unverändert für alle Arten von Orten.

### Phase 4: Geruchsfeld (17.12.2026)

Gebaut nach [ADR 0021](adr/0021-geruchsfeld-und-riechen.md): `ScentField` (Luft und Duftspur am Boden, ein Kanal je
Tierart, dazu Mensch und Aas) und `ScentSystem` alle 10 Ticks (Quellen nach Körpermasse, Ausgleich mit Böen, Treiben
mit dem Wind je Feld, Zerfall 1,5 h, Regen wäscht aus, Wasser löscht die Duftspur). Riechen nur an der Nase über einer
Schwelle aus der Riechweite; Witterung von Beute wird vermutete Position im Kurzzeitgedächtnis (gehen, nicht rennen),
gerochene Gefahr wird gemieden (ausweichen, nicht rennen), gerochenes Aas lockt. Tests `ScentTests`, Messung
[messungen/2026-12-17-phase4-geruch.md](messungen/2026-12-17-phase4-geruch.md).

### Phase 5: Artspezifische Verhaltensweisen – Befund Waldkauz (16.12.2026)

Nach Phase 3 (`jaeger`, 2 Jahre, Seeds 1–3): Der Waldkauz sieht 55 % der Zeit Beute, hat 1,96 neue Sichtungen, 0,94
Zugriffe und 0,32 Fänge je Tag, Bilanz −0,07 je Tag; er verhungert in allen Läufen (Hungertote je 1.000 Tiertage
25,2 → 24,8, praktisch unverändert). Am Sehen liegt es nicht mehr. In Phase 5 untersuchen: **Jagdentscheidung** (warum
nur gut jede zweite Sichtung zu einem Zugriff führt), **Jagderfolg** (ein Drittel der Zugriffe trifft) und
**Energieertrag** je Fang (reicht eine Maus für den Bedarf?). Gefahrenorte bleiben Phase 6.

Befund 18.12.2026 ([messungen/2026-12-18-phase5-waldkauz.md](messungen/2026-12-18-phase5-waldkauz.md)): Eine Maus reicht
für gut zwei Tage; es fehlen Fänge (0,33 statt 0,51 je Tag). Ursachen: Fehlgriffe sperren rund 22 % der Suchzeit, im
Winter treffen nur 20 % (Maus unter Schnee), die Erfolgschance kennt Überraschung nicht. Gelände höchstens 15 %,
Tag/Nacht keine Ursache. Vorschlag: Überraschung beim Zugriff, Jagen nach Gehör, Erholung als Artwert, dann Fliegen.

Umfang von Adrian am 18.12.2026 freigegeben; Entwurf [ADR 0022](adr/0022-jagdweisen-fliegen-tagesrhythmus-reviermarken.md)
(Überraschung, Gehör unter Schnee, Jagdweise und Erholung, Fliegen, Tagesrhythmus, Reviermarken). Klettern nicht in
Phase 5, erst ein Befund zum Marder.

### Phase 6: Fluchtverhalten und Gefahrenwahrnehmung (Entwurf 20.12.2026)

Entwurf [ADR 0024](adr/0024-fluchtverhalten-und-gefahrenwahrnehmung.md), baut auf Phase 5 auf: zwischen zwei
Entscheidungen nur noch Wahrgenommenes (Verfolgen und Flucht), Flucht mit Ausdauer, Deckung und Ausgang, Wachsamkeit
statt Fehlalarm, Gefahrenorte meiden und verfallen lassen, Beute meidet Raubtiermarken, zuletzt Alarmgeruch nur, wenn
die Messung einen Nutzen zeigt. Reihenfolge 1 → 2 → 3 → 4 → 5, dann über 6 entscheiden. Offene Fragen a–i stehen im ADR.

### Pheromone (Adrian, 18.12.2026)

Pheromone sind weitere Kanäle im Geruchsfeld (ADR 0021), die ein Signal tragen statt „wer ist hier“. Je Kanal etwa
5–7 % der Kosten des Geruchsfelds (rund 0,005 ms je Tick).

- **Phase 5: Reviermarken** (Fuchs, Wolf, Dachs, Marder): Duftmarken nur am Boden, ohne Wind, Halbwertszeit Tage statt
  Stunden. Artgenossen meiden fremde Reviere; Beute meidet Räuberreviere erst in Phase 6 (ADR 0022, f). Verteilt die Tiere über die Karte statt an
  guten Stellen zu ballen.
- **Phase 7: Paarungsbereitschaft** als Brunft-Geruch je Art, nur in der Paarungszeit. Das Männchen riecht, ob ein
  Weibchen bereit ist, und folgt der Fahne. Löst den offenen Punkt zu Grundregel 1 (heute liest der Partner-Check
  `IsPregnant` des anderen Tieres).
- **Phase 6, wenn es sich lohnt: Alarmgeruch.** Ein fliehendes Tier hinterlässt Angstgeruch, Artgenossen werden wachsam.

### Phase 8: Statistik und Empfindlichkeit

- Werte je Lauf überschreiben; jeden Parametersatz mit Seeds und Commit speichern.
- Empfindlichkeit **je Seed gegen die eigene Referenz** rechnen, dann Median und Spannweite angeben. Ist der
  Referenzwert 0, die absolute Differenz nehmen.
- Für die zwei auffälligsten Parameter eine 3×3-Matrix (90/100/110 %).
- Diagnose mit schrittweise zugeschalteten Ebenen: nur Vegetation, dazu Pflanzenfresser, dazu Räuber.
- Startbestand halb, einfach, doppelt: Zeigt der Endbestand die Tragfähigkeit oder nur die Startpopulation?
- Ergebnisse als CSV, Versuche nach der [Vorlage](messungen/protokoll-vorlage.md) festhalten.

### Phase 9: Gemeinsames Balancing

- **Ziele vorher festlegen:** Welche Arten sollen dauerhaft bleiben, wo sind örtliche Ausfälle erwünscht?
- Überleben, Trend, Winterminimum und Erholung getrennt bewerten, nicht in einer einzigen Zahl verstecken.
- Zuerst Zufallssuche als Vergleich; Optuna nur, wenn es sie schlägt.
- Früh verworfene Kandidaten stichprobenhaft trotzdem lang laufen lassen.
- Harter Winter mit anschließender Erholungszeit als eigener Prüffall.
- Endbewertung immer im vollständigen Ökosystem.
