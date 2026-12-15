# Diagnose: Woran scheitern die Jäger? (15.12.2026)

Welche Arten geraten zuerst unter Druck, zu welcher Jahreszeit und wodurch? Zahlen aus dem Referenzlauf
[a564eb1](referenz/2026-12-15-a564eb1.md) (`lauf` 5 Jahre, `jaeger` 2 Jahre, Seeds 1–3, ohne Zuwanderung) und dem
`teststand` (20 Durchgänge je Szenario). Kein Parameter wurde geändert; die Befunde zeigen, was die Phasen 1–6 in
[plan-jaeger.md](../plan-jaeger.md) lösen müssen.

## Ergebnis

| Art | Hauptproblem | Daneben | Zuerst unter Druck |
|---|---|---|---|
| Waldkauz | **Wahrnehmung/Suche:** hungrig, aber keine Beute in Sicht | Winter: Fang; einzige Beute bricht weg | Sommer Jahr 1, weg ab Jahr 1,4 |
| Wolf | **Wahrnehmung/Suche**, wie der Waldkauz | halbe Beute verfällt; Durst | Sommer und Herbst, weg ab Jahr 1,6 |
| Baummarder | **Durst im Sommer**, nicht Hunger | Fang: holt Beute kaum ein | Sommer, weg ab Jahr 4,0 |
| Fuchs | **Durst im Sommer**; überlebt in allen Läufen | Fang: holt Beute kaum ein | Sommer |

Die bisherige Annahme „Waldkauz und Baummarder verhungern fast immer“ stimmt ohne Zuwanderung nur für den Waldkauz
(88 % Hunger). Der Baummarder verdurstet (79 % der Tode).

## Die Zahlen

Je lebendes Tier und Kalendertag, Nahrung in Hunger-Einheiten (1 = von ganz hungrig bis satt), Mittel über 2 Jahre.

| | Waldkauz | Baummarder | Fuchs | Wolf |
|---|---|---|---|---|
| Beutesichtungen je Tag (Zeit mit Beute in Sicht) | 0,39 (60 %) | 2,04 (46 %) | 1,51 (48 %) | 0,57 (55 %) |
| **Hungrige Zeit, in der Beute in Sicht ist** | **16 %** | 48 % | 55 % | **16 %** |
| Verfolgungen je Tag | 1,34 | 0,51 | 0,43 | 1,23 |
| Zugriffe je Tag | 1,16 | 0,26 | 0,18 | 0,79 |
| Erfolg je Zugriff | 36 % | 24 % | 19 % | 27 % |
| Fänge je Tag | 0,41 | 0,06 | 0,03 | 0,21 |
| Beute verwertet (angeboten) | 0,16 (0,19) | 0,03 (0,03) | 0,02 (0,02) | 0,11 (0,23) |
| Pflanzen je Tag | – | 0,15 | 0,11 | – |
| Verbrauch je Tag | 0,22 | 0,20 | 0,14 | 0,13 |
| **Bilanz je Tag** | **−0,06** | −0,02 | −0,01 | −0,02 |
| Zeit: Suche / Verfolgung / Fressen | 14 / 4 / 0 % | 1 / 3 / 24 % | 1 / 3 / 19 % | 16 / 7 / 0 % |
| Mittlere Sättigung / Reserve | 68 / 52 % | 81 / 43 % | 82 / 45 % | 68 / 74 % |
| Tode Hunger / Durst / Alter | 260 / 34 / 0 | 42 / 170 / 5 | 40 / 280 / 11 | 77 / 79 / 0 |

Die Bilanz enthält nicht die Reserve, mit der Tiere starten oder geboren werden. Deshalb kann sie leicht negativ sein,
ohne dass alle verhungern. Die Todeszahlen stammen aus diesen 2 Jahren, die 79 % oben aus dem 5-Jahres-Lauf.

## Je Art

**Waldkauz: Wahrnehmungsproblem.** Wo Mäuse sind, klappt die ganze Kette: Im Teststand fangen im Sommer alle
Waldkäuze, der erste Fang kommt nach 0,2 Tagen, die Sättigung liegt bei 75 %. In der Welt sind sie 35 % der Zeit
hungrig, und davon ist nur zu 16 % Beute in Sicht, im Sommer zu 7 %. Vermutlich sitzen einige bei den Mäusen und sind satt, die anderen
finden keine. Zwei Regeln passen dazu: Ein suchender Jäger läuft zufällig umher und verweilt in 60 % der Schritte
(`Wander`), während hungrige Pflanzenfresser zügig in eine Richtung ziehen (`Forage`). Und er vergisst Beute, sobald sie
außer Sicht ist. Im Winter kommt ein Fangproblem dazu: Der Erfolg je Zugriff fällt von 45 % auf 19 %, weil Mäuse
unter dem Schnee geschützt sind. In Jahr 2 fehlt in Seed 1 und 2 außerdem die Beute selbst: Die Feldmaus stirbt dort
schon in Jahr 1,2 bis 1,4 aus, und der Waldkauz hat keine andere Nahrung.

**Wolf: Wahrnehmungsproblem mit Verschwendung.** Gleiches Bild: 32 % der Zeit hungrig, nur zu 16 % davon mit Beute in
Sicht. Dazu verfällt die Hälfte des Fangs (0,23 angeboten, 0,11 verwertet). Ein Reh liefert 1,5 Einheiten auf einmal,
Platz ist nur für den Hunger und den Rest der Reserve. Er frisst nicht an einem Riss weiter und teilt nicht. Genauso
viele Wölfe verdursten.

**Baummarder: Durst, dazu ein Fangproblem.** 147 der 313 Tode in 5 Jahren sind Durst im Sommer. Vom Jagen lebt er kaum:
Fünf Sechstel seiner Nahrung sind Beeren. Nur jede zweite Verfolgung endet in einem Zugriff. Er rennt genauso schnell
wie das Eichhörnchen (`stepTicks` 7 gegen 7), und die Flucht kennt keine Ermüdung. Im Teststand verfolgt er 37 % der
Zeit, trotzdem fangen im Sommer nur 45 % überhaupt etwas.

**Fuchs: Durst, dazu ein Fangproblem.** Wie der Marder: 264 der 635 Tode in 5 Jahren sind Durst im Sommer. Beeren decken
den größten Teil des Bedarfs, deshalb überlebt er. Im Teststand ohne Beeren hilft ihm mehr Beute nicht: Bei 5, 10, 20
und 40 Hasen fangen im Sommer 20, 30, 35 und 20 % der Füchse etwas, und 65 bis 85 % verhungern. Bei 40 Hasen rennt er 61 % der Zeit
hinterher. Fuchs und Hase sind gleich schnell (`stepTicks` 8 gegen 8).

Ein reines Entscheidungsproblem ist bei keiner Art der Hauptgrund. Auffällig ist aber, dass hungrige Jäger mit Beute in
Sicht nur 26 bis 44 % dieser Zeit jagen und 25 bis 30 % schlafen.

## Was daraus für die Phasen folgt

| Phase | Aufgabe aus der Diagnose |
|---|---|
| 1 Hunger und Energie | Vorrang der Jagd vor dem Schlaf bei starkem Hunger; großer Fang in mehreren Mahlzeiten; Rennen kostet Energie |
| 2 Wahrnehmung | Der Waldkauz hört weiter, als er sieht; Suche in einer Richtung statt auf der Stelle |
| 3 Gedächtnis | Ergiebige Jagdgebiete und verlorene Beute merken |
| 6 Flucht | Ausdauer und Ermüdung für Jäger und Beute, sonst entscheidet allein `stepTicks` |
| offen | Durst im Sommer ist kein Jägerproblem, er trifft auch Feldhase, Reh und Stockente. Branch `job/011-durst-verhalten` ist noch ungemergt |

## Grenzen der Messung

- Die Wahrnehmung wird nur bei jeder Entscheidung erneuert (alle 10 bis 13 Ticks), kürzere Sichtungen fehlen.
- Im Teststand steht nur ein Jäger, der Bewuchs wächst nicht nach, und Deckung gibt es nur im Laubwald.
- Suche ohne Beute erscheint bei Fuchs, Marder und Dachs teils als Fressen, weil sie auch nach Beeren suchen.
- Die Ursachen „Zufallssuche“ und „gleiches Tempo“ folgen aus Code und Zahlen, sind aber noch nicht durch einen
  Gegenversuch belegt. Den liefert die jeweilige Phase.

## Nebenbefund: Läufe waren nicht immer wiederholbar

Der erste Archivlauf wich vom Ausgangsstand ab (Seed 1 und 2; in Seed 1 starb der Wolf ganz aus). Grund war ein alter Fehler in
`FieldParallel`: Ein verspäteter Helfer konnte ein Stück der nächsten Runde holen, das dann doppelt gerechnet wurde.
Behoben in a564eb1, mit Test. Ältere Messungen unter `docs/messungen` können davon leicht betroffen sein.
