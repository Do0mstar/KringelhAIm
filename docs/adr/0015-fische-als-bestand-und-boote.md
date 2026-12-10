# Fische als Bestand je Feld, Boote als gebautes Ding

Adrian möchte Fische und Boote im Spiel (Wunsch vom 09.12.2026). Abgestimmt im Thread „Fische und Boote einführen“,
alle sieben Vorschläge angenommen.

## Festlegungen

- **Fische sind ein Bestand je Feld**, wie der Bewuchs (ADR 0004): je Fischart eine Dichte 0..1 je Feld
  (`EcologyState.Fish`, `FishPopulation`). Einzelne Fische wie die Rehe wären bei Tausenden Wasserfeldern zu teuer.
  Arten stehen als Daten in `Daten/fische.json` (ADR 0003), die Regeln in `FishSystem`.
- **Gewässerarten:** Bach (Abfluss über `EcologyState.StreamDischarge`), stehendes Wasser (Teich, See, Senke) und Meer
  (Schicht 0). Jede Art nennt ihre Gewässer, eine Mindesttiefe und ein Höhenband.
- **Mindesttiefe 30 cm**, genau dort, wo Nichtschwimmer nicht mehr waten können (`CreatureSystem.WadeDepth`).
  Der Hecht braucht 40 cm.
- **Erste Arten:** Bachforelle (Bäche und klare Teiche; Bäche sind nur bei Hochwasser 30 cm tief, darum auch stehendes Wasser), Hecht (Teiche und Flüsse im Tiefland, frisst
  Forellen), Hering (Meer, große Bestände).
- **Regeln:** logistisches Wachstum nach Wärme, Zuwanderung aus Nachbarfeldern (Fische schwimmen), Räuber fressen
  Beute im selben Feld und wachsen davon. Wird das Wasser zu flach, schwimmt der größte Teil ins tiefste passende
  Nachbarfeld, der Rest stirbt. Leere Gewässer an Mündungen und am Kartenrand bekommen ab und zu neue Fische,
  abseits davon selten (Laich, den Wasservögel verschleppen). Raten in Lebenstagen wie der Bewuchs.
- **Fischgründe** (Wunsch Adrian, 10.12.2026: „überall Fische wirkt nicht natürlich“): Nicht jedes Gewässer trägt
  gleich viel. Ein glattes Rauschen aus Seed und Art (Rasterweite 9 Felder) legt je Feld eine Tragfähigkeit fest
  (`patchiness`: Forelle 0,5, Hecht 0,6, Hering 1 = etwa ein Viertel des Meers). Heringsgründe ziehen 4 Felder je
  Jahreszeit weiter (`drift`, Schwärme). Die Anzeige zeigt dünne Bestände kaum.
- **Wer Fisch frisst:** `Diet.Fish` nennt Fischarten mit Vorliebe. Ein Lebewesen fischt im eigenen Feld oder vom Ufer
  aus im Nachbarfeld. Stockente (wenig) und der neue **Fischotter** (nur Fisch, schwimmt) fischen; die Förmlinge
  angeln (`foermlinge.json`, `harvest`) und bringen das neue Gut **Fisch** ins Lager. Unter einer Fanggrenze je Art
  (`catchFloor`) wird nicht gefischt, damit der Bestand nachwächst.
- **Boote** (zweite Stufe, nach dem Test der Fische): Förmlinge bauen sie an einem Bauplatz am Ufer aus Holz, mit
  Bauplan wie ein Haus. Ein Boot liegt danach als Ding in der Welt, das ein Förmling benutzt. Zuerst Einbaum oder
  Floß zum Fischen auf Seen und an der Küste, danach Waren über Flüsse und See fahren und neue Ufer erreichen.
  Gesteuert nur von Förmlingen nach Nutzen (ADR 0007); ob die Spielfigur selbst ins Boot steigt, entscheiden wir
  später.

## Boote, erste Stufe (umgesetzt)

- **Planen:** Taste N, Linksklick auf ein bekanntes Uferfeld neben befahrbarem Wasser (Meer oder Süßwasser ab
  30 cm). Das Feld wird zum **Liegeplatz** (`Boat.Dock`). Strg+Klick ändert die Dringlichkeit, Klick nimmt das Boot
  zurück (Holz bleibt liegen).
- **Bauen:** wie ein Bauteil (`IMaterialOrder`): 8 Holz heranschaffen (Stapel oder Bäume), dann einen Tag Arbeit.
  Boote stehen bei der Arbeitswahl gleichberechtigt neben Äckern und Bauteilen.
- **Fischen:** neue Handlung `Fish`. Lohnt sich wie Sammeln, wenn das Lager knapp ist, und etwas mehr, wenn vom
  freien Boot aus mehr Fisch erreichbar ist als Nahrung am Sammelplatz. Der Förmling geht zum Liegeplatz, steigt
  ein, fährt bis zu 10 Felder über Wasser zum besten Fischgrund (Breitensuche), fischt mit dem Netz (2 Dichte je Tag,
  Angel 0,6) und fährt voll, durstig, müde oder hungrig ohne Fang zurück. Im Boot zählen nur Fischen und Essen aus
  dem Fang. Stirbt er draußen, liegt das Boot wieder am Liegeplatz (vereinfacht).
- **Ein Boot, ein Förmling.** Waren fahren und neue Ufer erreichen ist die nächste Stufe.

## Konsequenzen

- Fische gibt es nur, wo Wasser dauerhaft tief genug steht. Bäche halten heute höchstens etwa 30 cm über dem Bett
  (Uferkante, ADR 0014); für Forellen und Hechte in Flüssen müssen große Bäche tiefer und breiter werden
  (`docs/offene-punkte.md`). Messung: `lauf`-Runner im Modus `fische`.
- Die Nahrungskarte der Tiere zählt Fisch im eigenen Feld und den Nachbarn. Das kostet nur bei Arten mit `Diet.Fish`
  etwas.
- Das Meer (Schicht 0) betritt kein Lebewesen. Heringe sind nur vom Ufer aus und später mit Booten erreichbar.
