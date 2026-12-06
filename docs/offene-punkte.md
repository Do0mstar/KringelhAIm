# Offene Punkte

Neues hier eintragen, Erledigtes streichen. Stand: 06.12.2026.

Feedback der Testsession vom 06.12.2026: siehe [feedback-testsession-2026-12-06.md](feedback-testsession-2026-12-06.md). Erledigt: Bauen per Ziehen mit Vorschau, FPS-Anzeige (F3). Offen: Hochwasser (gemessen, siehe unten), Decken automatisch, Flüsse, Pfützen-Krankheit.

## Welt: Küste und Gebirge (06.12.2026, ADR 0012)

- **Langzeitlauf** ([Messung](messungen/2026-12-06-kueste-gebirge.md), 10 Jahre, Seeds 1–3): Auf 192×128 bleiben am
  Ende 11, 11 und 10 von 11 Arten (Insel 96×96: 10, 9, 8). Reh, Hase und Stockente sterben nie mehr ganz aus;
  Waldkauz, Baummarder, Fuchs und Wolf weiter in jedem Lauf zeitweise.
- **Schichtenzahl fürs Gebirge:** Mit 13 Schichten ist das Gebirge nur etwa 12 m hoch und steigt über rund 40 Zeilen
  sanft an, Felsstufen (zwei Schichten zwischen Nachbarn) gibt es kaum noch. Mehr Schichten (z. B. 25) hieße:
  Höhenbänder der Arten und der Ankunft von Anteilen (`Elevation`) auf Schichten umstellen.
- **Biome je Feld:** Bisher entstehen Lebensräume nur aus Höhe, Feuchte und Temperatur. Für weitere Biome
  (Moor, Heide, Steppe …) neue Landformen anlegen und klären, ob Arten zusätzlich ein Biom-Merkmal je Feld brauchen.
- **Flüsse:** Quellen liegen jetzt im Gebirge, das Land fällt zur Küste ab. Flussbetten, die sich durch Erosion
  selbst bilden und mäandern, sind noch offen (Wunsch aus der Testsession).
- **Hochwasser (gemessen, [Messung](messungen/2026-12-06-winterfutter.md)):**
  Nach Regen stehen 54–73 % der Felder auf Schicht 1 (in Seed 2 auch 82 % auf Schicht 2) ein bis zwei Wochen unter
  Wasser; in Seed 3 ist ein Drittel von Schicht 1 mehr als die Hälfte des Jahres nass. Ursachen: voller Regen bringt
  0,2 Schichthöhen je Tag (bei rund 1 m je Schicht etwa 200 mm), der gesättigte Boden gibt nichts an Grundwasser ab,
  und das flache Tiefland läuft nur langsam zum Meer ab. Nächste Schritte (Entscheidung offen): Regenmenge an den
  Maßstab anpassen, Versickerung ins Grundwasser, danach `lauf` vorher/nachher. Die Ankunft lag in allen Läufen trocken,
  meidet aber nur Felder, die gerade nass sind, nicht solche, die oft überflutet werden.

## Zuschauer-Viewer (Testversion, 06.12.2026)

Siehe [zuschauer.md](zuschauer.md). Offen: Häuser, Äcker und Stapel fehlen im Viewer noch; kein HTTPS (PIN geht
unverschlüsselt durchs Netz); für echten Internetbetrieb ein Vermittlungsserver statt offenem Port am Router.

## Ökosystem (Meilenstein 1)

- **Winterfutter (06.12.2026, [Messung](messungen/2026-12-06-winterfutter.md)):** Gehölze verlieren beim Fraß nur
  einen Teil ihres Bestands (`browseLoss`), ein Feld zählt als Futter, wenn es eine Mahlzeit hergibt (`MinMeal`),
  hungrige Tiere ohne Futter in Sicht ziehen in fester Richtung weiter (`Forage`), Feldmäuse sind unter Schnee
  geschützt (`underSnow`). Ohne Zuwanderung bleiben nach 5 Jahren (Seeds 1–5) im Mittel 5,8 statt 3,2 von 11 Arten.
  Die Pflanzenfresser verhungern nicht mehr zu Winterbeginn; Eichhörnchen fressen den Wald nicht mehr kahl.
- **Räuber und Beute gleichen sich nicht aus:** Waldkauz und Baummarder sterben ohne Zuwanderung in jedem Lauf aus
  (ab Jahr 1,2), die Feldmaus in 4 von 5 Läufen (66 % gefressen). Ohne Räuber laufen die Pflanzenfresser über und
  brechen ein (Seed 3, Herbst Jahr 4). Nächster Schritt: Jagderfolg gegen Vermehrung der Beute abgleichen
  (Sättigung der Jäger, Beute nur jagen, wenn hungrig genug, Tragfähigkeit vorausschauend auf den Winter).
  Ziel bleibt: ohne Zuwanderung über 20 Jahre die meisten Arten erhalten.
- **Durst im ersten Sommer** ist auf der Küste-Gebirge-Welt die häufigste Todesursache (Feldhase, Reh, Stockente):
  rund 3500 Tiere in Jahr 1, Sommer (Seeds 1–3). Prüfen, ob Trinkstellen im Sommer austrocknen oder zu weit weg liegen.
- **Zeitskala 15 Tage je Jahreszeit (06.12.2026):** Mit der Lebensuhr (`Calendar.LifeScale`) liegt der Langzeitlauf
  (5 Jahre, Seeds 1–3, Zuwanderung an) nahe am alten Stand: am Ende 11, 11 und 8 von 11 Arten (vorher 10, 11, 11),
  Tierbestände im Mittel ähnlich. Krautige Pflanzen und Beeren enden etwas tiefer (Wildblumen 26 % statt 42 %,
  Beeren 56 % statt 86 %). Noch prüfen: Sammeln der Förmlinge und Wetter laufen im Tagestakt und zehren über eine
  längere Jahreszeit mehr.
- **Waldkauz und Baummarder** sind auch mit Zuwanderung meist bei 0 bis 2 Tieren (über 210 Tage je Lauf ganz weg),
  sie verhungern fast immer.
- **Wildblumen und Schilf** gehen auf 10 % und 26 % ihres Startbewuchses zurück, Schilf fällt in 1 von 5 Läufen
  zeitweise unter 1 %. Wiesengras, Laub- und Nadelbäume nehmen dagegen zu.

## Wind (ADR 0011)

- **Wind je Feld hat noch keine Folgen in der Simulation** (nur Darstellung und Feld-Info). Nächste Schritte: Verdunstung in `MoistureSystem`/`HydrologySystem` mit
  Penman-Windfaktor (etwa 1 + 0,54 · u₂), Sturmschaden an reifem Getreide und Ästen, Schneewehen im Lee, Samenflug in
  Windrichtung, gefühlte Kälte für Förmlinge. Danach `lauf` vorher/nachher vergleichen.
- **Keine Hauptwindrichtung:** Die Richtung wandert zufällig. Für Luv/Lee-Regen (Regenschatten) braucht das Wetter
  eine Vorzugsrichtung.
- **Windkarte im Spiel fehlt** (Overlay zum Prüfen von Windschatten und Kuppen).

## Leistung

- **Welt jetzt 192×128:** Ein Tick kostet auf dem Cloud-Rechner (4 Kerne) jetzt 1,1–1,3 ms statt 2,6 ms, flüssig bis
  etwa x45–50 statt x23; Verhalten bitgleich. Budget für x100 ist 0,6 ms. Größter Posten sind die Tiere (die Hälfte),
  sie rechnen nacheinander. Weiter nur mit kleinen Verhaltensänderungen, Ansätze in [leistung.md](leistung.md).
  Vor den Förmlingen angehen.

## Dorf und Äcker (Meilenstein 2)

- **Äcker tragen im ersten Jahr kaum.** Probe 96×96, 12 Äcker Wildgetreide nah am Lager: Saatgut zu finden dauert
  rund 12 Tage, gesät wird erst im Sommer; die Felder am Wasser sind nach dem Roden oft zu nass (Feuchte 100 %) und
  im Hochsommer zu trocken. Bis zum Winter bleibt fast nichts über der Erntegrenze, das Dorf verhungert weiter im
  ersten oder zweiten Winter. Ansätze: Saatgut in den Startvorrat, Erntegrenze für Äcker senken, Feuchte nach dem
  Roden dämpfen, Vorräte länger halten.

## Bauen (Versuch zu ADR 0010)

- **Wege durch Türen sind angenähert.** Förmlinge gehen von Feldmitte zu Feldmitte; ein Weg darf eine Wand kreuzen,
  wenn höchstens 0,6 daneben eine Tür ist. Bei ungünstiger Lage kann ein Raum unerreichbar bleiben.
- **Einebnen erzeugt keine Erde.** Abgetragene Schichten verschwinden, aufgeschüttete kommen aus dem Nichts
  (Terraforming mit Erde als Stapel folgt).
- **Abriss gibt kein Material zurück**, Geschosse, Treppen und Möbel fehlen noch.
- Unterschiedlich gedrehte Bauplätze können nicht direkt aneinanderstoßen (gewollt: eine Bauzelle Abstand).
- Häuser sind innen leer, man sieht nur den Boden.

## Darstellung

- Der Schnitt in der Bildmitte blendet nur Häuser und Bäume aus, nicht das Gelände. Ein Hügel vor dem Haus
  verdeckt weiterhin die Sicht.
