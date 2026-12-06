# Architektur

## Grundregel: Simulation und Präsentation sind getrennt

- `sim/Kringelheim.Sim` kennt Godot nicht. Das erzwingt der Compiler, weil das Projekt
  kein Godot-Paket referenziert. So bleibt der Kern testbar, headless lauffähig und schnell.
- `game/` liest den Zustand nur. Spielereingaben gehen später als Befehle an den Kern
  (z. B. `Simulation.Enqueue(command)`), nie als direkte Zustandsänderung.
- `SimulationHost` ist die einzige Brücke: besitzt die `Simulation`, treibt sie mit
  festem Zeitschritt an und sendet das Signal `Ticked`.

## Emergenz-Prinzipien

1. **Viele kleine Systeme** (`ISimSystem`), jedes mit einfachen, lokalen Regeln.
   Interessantes Verhalten entsteht aus deren Wechselwirkung.
2. **Deterministisch**: nur `SimRandom` (Seed) benutzen, nie `System.Random`, Uhrzeit
   oder Godot-Zufall. Jedes System bekommt per `Random.Fork(salt)` einen eigenen Strom.
3. **Fester Tick** (Standard 10/s), unabhängig von der Framerate. Die Darstellung
   interpoliert mit `Simulation.Alpha`.
4. **Prüfsumme** (`World.Checksum`) für Determinismus-Tests und später Replays.

## Wohin was kommt

| Neues …                          | Ort                                   |
|----------------------------------|---------------------------------------|
| Regel / Verhalten / Wirtschaft   | `sim/Kringelheim.Sim/<Bereich>/…System.cs` |
| Datentyp des Weltzustands        | `sim/Kringelheim.Sim/<Bereich>/`      |
| Darstellung eines Zustands       | `game/src/<Ding>View.cs`              |
| Modelle, Texturen, Sounds        | `game/assets/`                        |
| Test für eine Regel              | `sim/Kringelheim.Sim.Tests/`          |

## Läufe ohne Bildschirm

`tools/Kringelheim.Runner` startet die Standard-Simulation ohne Godot:

- `lauf`: Langzeitlauf über mehrere Seeds, mit und ohne Zuwanderung (`SimulationSetup.CreateStandard(..., migration: false)`).
  Gibt je Tier- und Pflanzenart Bestand, Aussterben und Todesursachen aus. Die Auswertung steckt in
  `sim/Kringelheim.Sim/Auswertung/LongRun.cs` und ist getestet.
- `leistung`: Zeit je Tick und je System gegen das Budget, siehe [leistung.md](leistung.md).

Offene Punkte und Messergebnisse stehen in [offene-punkte.md](offene-punkte.md).

## Entscheidungen

Siehe `docs/adr/` und das Glossar `CONTEXT.md` (Quelle: Projektordner kringelheim im Projekt).

## Ökosystem (Meilenstein 1: lebendige Welt ohne Dorf)

Systeme laufen je Tick in dieser Reihenfolge (`SimulationSetup.CreateStandard`):

1. **WeatherSystem**: würfelt jeden Morgen das Tageswetter. Regenwahrscheinlichkeit je Jahreszeit,
   verschoben durch eine träge Großwetterlage (`Spell`), aus der Dürren und Regenzeiten entstehen.
   Temperatur folgt der Jahreszeit; örtlich wird es je Schicht kälter (`EcologyState.LocalTemperature`).
2. **HydrologySystem**: Oberflächenwasser je Feld in Schichthöhen. Regen, Quellen und Schneeschmelze
   geben Wasser dazu; es fließt zum Nachbarn mit tieferer Wasseroberfläche, staut sich in Senken
   (Seen), überflutet und verdunstet. Das Meer nimmt alles auf. Terraforming ändert später nur Schichten.
3. **MoistureSystem**: Oberflächenwasser versickert in die Bodenfeuchte; Wärme und Pflanzen entziehen sie.
4. **VegetationSystem**: Bewuchs je Feld als Dichte je Art. Wenige allgemeine Regeln (Eignung,
   logistisches Wachstum mit Konkurrenz, Ausbreitung, Absterben durch Trockenheit, Überflutung, Frost).

Pflanzenarten sind **Daten** (`sim/Kringelheim.Sim/Daten/pflanzen.json`): eine neue Art braucht nur
einen Eintrag. `look` darin ist nur für die Darstellung. Tiere kommen als einzelne Individuen dazu.

Zeit: 1 Tag = 500 Ticks (etwa 4 Minuten bei x1), 1 Jahreszeit = 15 Tage (siehe Abschnitt Zeitskala). `SimulationHost.WarmupDays` lässt die Welt
vor dem ersten Bild einige Tage laufen.

### Ergänzungen (Meilenstein 1, Stand 04.12.2026)

- **TemperatureSystem**: Temperatur je Feld aus Lufttemperatur, Tageslauf, Höhe und Wärmequellen
  (`EcologyState.HeatSources`, später Feuer). Wasser reagiert träger als Land. Pflanzen richten sich nach
  der geglätteten Tagesmitteltemperatur.
- **ErosionSystem**: abfließendes Wasser trägt nach Gefälle Erde ab (Bewuchs bremst), Sediment setzt sich in
  ruhigem Wasser ab. Bei ±1 Schicht ändert sich die Schicht; `TerrainGrid.Version` meldet das den Ansichten.
- **CreatureSystem** (ADR 0006/0007): jedes Tier ist ein `Creature` mit Hunger, Durst, Müdigkeit, Gesundheit.
  Alle ~10 Ticks nimmt es seine Umgebung wahr (`Perception`) und wählt per `IActionEvaluator` die Handlung mit dem
  höchsten Nutzen: umherziehen, fressen, trinken, schlafen, fliehen, jagen, Partner suchen. Arten in `Daten/tiere.json`.
  Allgemeine Regeln mit stabilisierender Wirkung: Junge nur gut genährt, mit genug Futter und ohne zu viele
  Artgenossen in Sicht (Revier); bei Kälte mehr Ruhe; im Winter wird an Gehölzen geknabbert.
- **Statistics**: Populationskurven je Tierart und Pflanzenart, Speicher halbiert sich bei Bedarf.
- Kalender: 500 Ticks je Tag, ein Jahr dauert bei 1× etwa 4 Stunden (seit 06.12.2026).

### Vielfalt und Stabilität (Stand 04.12.2026, abends)

- Gelände: Insel 96×96 mit 12 Landschichten (`TerrainGenerator.Flatness`, Glättung), breite Ebenen zum Bauen.
  `HydrologySystem.DigPonds` gräbt Teiche (etwa einer je 700 Felder), Quellen wachsen mit der Fläche mit.
- 11 Tierarten: Feldhase, Reh, Wildschwein, Feldmaus, Eichhörnchen, Stockente (schwimmt), Dachs (Allesfresser),
  Waldkauz, Baummarder, Fuchs, Wolf. `start` zählt je 2000 Landfelder.
- Regeln, die Zusammenbrüche abfedern:
  - **Fettreserve** (`Creature.Reserve`, `reserveDays`): satte Tiere fressen sich Vorrat an und zehren in mageren
    Zeiten davon.
  - **Fraßgrenze** (`grazeFloor` je Pflanzenart): Bäume und Sträucher werden nur angeknabbert, nicht kahlgefressen.
  - **Fraßverlust** (`browseLoss` je Pflanzenart): Gehölze geben Knospen, Früchte und Nüsse her und verlieren dabei
    nur einen Teil ihres Bestands (Laub- und Nadelbaum 0,25, Beerenstrauch 0,4); Gras wird ganz abgefressen (1).
  - **Mahlzeit statt fester Schwelle** (`CreatureSystem.MinMeal`): ein Feld gilt als Futter, wenn es ein Drittel
    Hunger stillen kann. Kleine Tiere werden von wenig satt, dünnes Wintergras reicht einer Maus, aber keinem Reh.
  - **Futtersuche** (`CreatureSystem.Forage`): ein hungriges Tier ohne Futter in Sicht zieht in fester Richtung
    weiter (`Creature.Heading`, Abbiegen mit `ForageTurn`), statt auf abgefressener Fläche umherzutappen.
  - **Schutz unter Schnee** (`underSnow` je Tierart, `SnowHide`): Feldmäuse leben im Winter in Gängen unter der
    Schneedecke; Jäger greifen dort seltener erfolgreich zu (`CreatureSystem.HuntChance`).
  - **Jagd mit Fehlschlägen**: ein Zugriff je Anlauf, Gehölz gibt der Beute Deckung (`CreatureSystem.Cover`),
    danach muss der Jäger sich erholen (`HuntCooldown`).
  - **Tragfähigkeit**: Junge nur, wenn die Nahrung in Sicht (`Perception.FoodSupply`) jeden Artgenossen
    ringsum `BreedFoodDays` Tage satt macht.
  - **Trinken am Ufer**: neben offenem Süßwasser kann ein Tier trinken, ohne hineinzuwaten.
  - **MigrationSystem**: ist eine Art fast verschwunden, kommt je Jahreszeit mit 50 % Chance eine kleine
    Gruppe vom Festland an. Zusammenbrüche werden so zu Zyklen statt zum Aussterben.
- Testläufe über 8 Jahre (Seeds 1337 und 42): Räuber-Beute-Zyklen, die meisten Arten dauerhaft da;
  Eichhörnchen und Marder bleiben selten. Rechenzeit ca. 1,5 ms je Tick, x100 läuft daher langsamer.

## Bauen (Versuch zu ADR 0010, Stand 04.12.2026)

- `sim/Kringelheim.Sim/Bauen/`: `BuildSite` ist ein Bauplatz, ein gedrehtes Quadrat-Raster mit Bauzellen
  von halber Feldbreite. Böden und Decken je Bauzelle, Wände und Türen auf `GridEdge`-Kanten,
  `FindRooms` erkennt Räume (rundum Wand oder Tür, alles überdacht).
- `BuildingState` (in `World.Building`) legt Bauplätze an, ebnet die Felder darunter auf eine Schicht ein
  und merkt sich belegte Felder; dort wachsen keine Gehölze.
- `DemoBuildings` setzt zum Ansehen ein paar rechteckige Häuser (`SimulationHost.DemoBuildings`).
  Im Spiel springt die Taste H von Haus zu Haus.
- Maßstab: Schicht etwa 1 m (`HexMetrics.LayerStep` = 1/3 Einheit), Feld etwa 3 m (1 Einheit), Bauzelle 1,5 m,
  Geschoss zwei Schichten (`BuildSite.StoreyLayers`).
- Tiere meiden Häuser: `BuildingState.IsBlocked` sperrt ein Feld, wenn seine Mitte (oder ein Punkt nahe der
  Mitte) auf einer Bauzelle mit Boden liegt. Gilt für Laufen, Ansiedeln und Zuwanderung.
- Offen: Tiere gehen noch nicht durch Türen hinein; verschieden gedrehte
  Bauplätze stoßen noch nicht aneinander.
- Schnitt-Ansicht (`game/src/Views/Cutaway.cs`, `game/shaders/cutaway.gdshader`): In der inneren Hälfte des
  Bildes (Oval, 50 % breiter als hoch, `Cutaway.Widen`) wird alles oberhalb von 1,3 Schichten über dem Boden in der Bildmitte ausgeblendet (Dächer, obere
  Wandteile, Baumkronen), mit weichem Rand. Taste X schaltet ihn ab. Häuser und Gehölze nutzen dafür
  `Cutaway.Material`; das Gelände selbst wird nicht geschnitten.

## Tempo (Stand 05.12.2026)

- 96×96-Insel mit Häusern: etwa 0,7 ms je Tick (vorher 1,5). Bodenfeuchte und Pflanzen rechnen nur jeden
  5. Tick (mit fünffachem Zeitschritt, versetzt über `Phase`), Tiere nutzen je Art eine Nahrungskarte, die
  alle 25 Ticks neu entsteht, und eine zwischengespeicherte Liste trinkbarer Felder.
- `Simulation.Advance` hat ein Zeitbudget (`SimulationHost.FrameBudgetMs`, 10 ms je Bild). Was nicht passt,
  verfällt; das Bild bleibt flüssig, das Tempo sinkt etwas. Die Kopfzeile zeigt dann „erreicht x…“.

## Dorf (Meilenstein 2, Schritt 1: Förmlinge kommen an, Stand 05.12.2026)

- `sim/Kringelheim.Sim/Dorf/`: `Foermling` erweitert `Creature` (ADR 0006) um Name, Form, Merkmale (Mut, Fleiß,
  Geselligkeit), Getragenes und für die Spielfigur einen Gehbefehl. Werte, Namen, Ernte und Startvorräte stehen in
  `Daten/foermlinge.json`, Güter in `Daten/gueter.json`.
- `StackState` (`World.Stacks`): Stapel je Feld (ADR 0009). `VillageState` (`World.Village`): Förmlinge, Spielfigur,
  Lagerfelder, bekanntes Gebiet und Chronik. `VillageSystem` deckt um die Spielfigur auf, zählt die Vorräte im Lager
  und schreibt die Chronik (Jahreszeiten, Tode, Not, leeres Lager).
- Verhalten der Förmlinge in `CreatureSystem.Foermlinge.cs`, Nutzen in `UtilityEvaluator`: aus Stapeln essen
  (lieber frisch vom Strauch nebenan), Beeren sammeln, wenn das Lager knapp ist (Fleiß), herumliegende Stapel ins
  Lager tragen, im Winter jagen. Eine angefangene Handlung bekommt einen kleinen Bonus, damit niemand zwischen
  Essen und Trinken hin und her pendelt. Förmlinge suchen Wege mit A* (um Wasser, Steilstufen und Häuser herum).
- `Arrival`: nach dem Vorlauf (2 Jahre, Ladebildschirm `Boot.tscn` / `WorldBuilder`) kommen Spielfigur und 5 Förmlinge
  an einem flachen Ort mit Wasser und Beeren an; das Ankunftsfeld wird das erste Lager.
- Spiel: `VillagerView` (Formen, Getragenes, Gedankenblasen, Rhombus über der Spielfigur), `StackView` (Haufen und
  Lagerrahmen), `FogView` (Nebel über dem Unbekannten, im gemeinsamen Shader). Rechtsklick schickt die Spielfigur,
  L setzt Lager, P springt zur Spielfigur, K zeigt die Chronik, Klick auf einen Förmling öffnet das Infofenster.
- Startoptionen: `-- --schnell` (kurzer Vorlauf), `-- --haus` (Probehäuser), `-- --beobachter` (ohne Ankunft).
- Offen: Ohne Äcker (Schritt 4) reichen Beeren und Jagd nur knapp über den ersten Winter; im zweiten Jahr verhungern
  die Förmlinge meist. Jagdbeute wird sofort gegessen, Vorräte verderben noch nicht.

## Äcker (Meilenstein 2, vorgezogen, Stand 05.12.2026)

- `Dorf/FarmPlot.cs`: ein Acker ist ein Bauplan auf einem Feld mit Pflanzenart und Dringlichkeit 1–3. Stufen:
  geplant → gerodet → gesät. `VillageState.PlanFarm/RemoveFarm/CycleUrgency`; nur im bekannten Gebiet, nicht auf
  Lager, Wasser oder Häusern.
- Arbeit ist die Handlung `Work` (ADR 0007): bewertet nach Dringlichkeit und Fleiß, kein Befehl. `ChooseWork` wählt
  den dringlichsten, nahen Acker, an dem noch niemand arbeitet. Roden dauert länger bei Gehölz und lässt Holz liegen.
  Saatgut kommt aus Stapeln (eigenes Saatgut oder das Erntegut der Art, z. B. Korn) oder von wilden Flecken der Art
  (ab 25 % Dichte). Gesät wird erst, wenn es warm genug zum Keimen ist; ohne Saatgut wartet der Acker einen Tag.
- `FarmSystem` jätet gesäte Äcker und lässt die Saat durch Pflege zusätzlich wachsen (Wärme × Feuchte, Pflege hält
  mindestens 35 %). Geht die Saat ein (Frost, Dürre), wird der Acker wieder „gerodet“ und neu gesät. Geerntet wird
  wie bei wilden Pflanzen. Neue Pflanze: `wildgetreide` (Korn).
- Spiel: Taste G (Acker-Modus), Linksklick plant oder hebt auf, Umschalt+Klick Dringlichkeit, Tab Pflanze. Feldinfo
  zeigt, wie gut die Pflanze dort gedeiht. `FarmView`: Rahmen (geplant), brauner Boden (gerodet), Furchen (gesät),
  Pflöcke für die Dringlichkeit. Startoption `-- --aecker` legt zum Ansehen zehn Äcker an.
- Offen: Felder am Wasser sind oft zu nass, im Hochsommer zu trocken; Erträge im ersten Jahr klein.

## Bauen (Meilenstein 2, Schritt 2, Stand 06.12.2026)

- `Bauen/BuildSite.cs`: ein Bauplatz hat Ursprung, Drehung und Schicht, aber keine feste Größe mehr. Bauteile liegen
  sparsam in Wörterbüchern (`Floors`, `Roofs`, `Walls`, `Doors`, je mit Material), Koordinaten dürfen negativ sein.
  `Footprint` = alle berührten Bauzellen. `PartKey` benennt ein Bauteil (Art, Zelle oder Kante).
- `Bauen/BuildPlan.cs`, `BuildingState`: Baupläne mit Dringlichkeit 1–3. `PlanWall` (erste Wand legt Lage und
  Drehung fest, auf 15° gerundet; weitere Wände folgen dem Raster), `PlanCells` (Böden, Decken im Rechteck),
  `PlanPart`, `Remove`, `CycleUrgency`. Abgelehnt wird, was Unbekanntes, Wasser, Lager oder Äcker berührt, mehr als
  3 Schichten einebnen müsste oder einem anderen Bauplatz näher als eine Bauzelle kommt.
- Materialien in `Daten/materialien.json` (`MaterialCatalog`): Kosten und Arbeitstage je Bauteil, Fundort in der
  Natur (Holz: Gehölz fällen, Lehm: feuchter Boden, Stein: Höhe oder Felsstufe), Wärme/Haltbarkeit/Brand für später.
- Förmlinge (`CreatureSystem.Bauen.cs`): Bauteile sind Arbeit wie Äcker (`ChooseWork`). Schritte: einebnen (eine
  Schicht je 0,2 Tage), Material aus Stapeln oder Fundorten holen und heranbringen, bauen. Gehölz unter dem Bauteil
  weicht und lässt Holz liegen. Ohne Material wartet der Bauplan einen Tag.
- Wege: `BuildingState.Crossing(feld, richtung)` sagt, ob der Weg zwischen zwei Feldmitten eine Wand oder Tür
  schneidet. Wände versperren allen; Türen (und Wände bis 0,6 neben einer Tür) lassen nur Förmlinge durch.
  Tiere betreten zusätzlich keine Felder mit Boden.
- Spiel: Taste B (Bau-Modus): Ziehen plant, Tab Bauteil, M Material, U Dringlichkeit, Umschalt+Klick entfernt,
  Strg+Klick ändert die Dringlichkeit. `BuildingView` zeigt Baupläne durchscheinend; Wände wachsen mit dem
  herangetragenen Material. Startoption `-- --bauen` plant zum Ansehen ein kleines Haus.
- Ziehen als Grundsteuerung (Testsession 06.12.2026, `Observer.Drag.cs`): Drücken setzt den Start, beim Ziehen zeigt
  eine Vorschau grün, was geht, und rot, was nicht; Loslassen platziert. Esc, Rücktaste oder Rechtsklick brechen ab,
  Umschalt+Ziehen entfernt, Strg+Klick ändert die Dringlichkeit. Gilt für Bauteile (B) und Äcker (G).
  Sim-Seite: `BuildingState.Preview` (ohne Nebenwirkung, auch für neue Bauplätze) und `Commit`.
  F3 blendet die Bildrate ein. Startoptionen für Bildprüfungen: `-- --vorschau` (laufendes Ziehen), `-- --fps`.

## Zeitskala (Stand 06.12.2026)

- Wunsch Adrian: Jahre sollen nicht dahinfliegen, eher Tage erleben. Ein Tag dauert bei x1 etwa 4 Minuten
  (500 Ticks, `WorldBuilder.TicksPerSecond` ≈ 2,1), eine Jahreszeit hat 15 Tage, ein Jahr etwa 4 Stunden.
  Tempo: 1 → x1, 2 → x4, 3 → x20, 4 → schnellstes.
- **Lebensuhr** (`Calendar.LifeScale`, `LifeFraction`): Was im Takt der Jahreszeiten läuft, rechnet in Lebenstagen
  (1 Jahr = 40 Lebenstage): Pflanzenwachstum und -absterben, Aussaat, Äcker, Alter, Reife, Tragzeit, Erholung nach der
  Geburt. Tagesbedürfnisse (Hunger, Durst, Schlaf, Arbeit, Wetter, Wasser) laufen in Kalendertagen. Damit ein Tier am
  Tag gleich satt wird, aber übers Jahr nicht mehr wegfrisst, nimmt ein Bissen nur den Anteil eines Lebenstags vom
  Bewuchs, und eine Beute reicht entsprechend länger. So hält das Gleichgewicht, wenn die Jahreszeiten länger werden.
- Stimmung: `DayNightLight` färbt Sonne, Himmel und Umgebungslicht bei Auf- und Untergang warm, nachts kühl.
  `WeatherSystem` führt stündlich Wind (Richtung, Stärke; eigener Zufallsstrom) und Morgennebel (`Mist`: windstill,
  feucht, kühl, am stärksten gegen 6 Uhr, bis etwa 10 Uhr weg). Der Wind ist ein globaler Shader-Parameter, der
  Kronen und Stämme im `cutaway`-Shader wiegen lässt; Nebel sind vier dünne Schichten knapp über dem Meer
  (`mist.gdshader`), die am Gelände weich ausblenden, so liegt er nur über Wasser und in Senken.
  Bildprüfung: `--uhr=H` setzt die Startstunde, `--nebel` zeigt den Nebel voll.
- **WindSystem** (ADR 0011, Stand 06.12.2026): Wind je Feld in m/s in 2 m Höhe (`EcologyState.Wind`), stündlich aus
  dem Wetterwind (`WindStrength` 1 = 25 m/s in 10 m über Gras). Faktoren: Rauigkeit nach Log-Profil (Bewuchs mit
  `height` aus `pflanzen.json`, Wasser, Häuser), Windschatten als Schattenlinie 1:15 hinter Gelände, Gehölzen und
  Häusern, Kuppenfaktor, Tagesgang. Die Faktoren stehen für 12 Richtungen in Tabellen (neu bei Gelände- oder
  Hausänderung, sonst täglich, etwa 2 ms auf 96×96). Kosten im Mittel etwa 0,007 ms je Tick. Den Wind in m/s liest bisher nur das Log, den Anteil `WindExposure` die Darstellung.

## Ereignis-Log (Stand 06.12.2026)

- Wunsch Adrian: nachvollziehen, warum etwas passiert, mit rollenden Logs, damit die Platte nicht vollläuft.
- `World.Log` (`Core/EventLog.cs`) nimmt Zeilen nach Thema an (`LogTopic`: Bilanz, Wetter, Wasser, Tiere, Arten, Dorf,
  Entscheidung, Bau, Acker; einzeln abschaltbar). Ohne Ziel (`Sink`) ist es aus; Aufrufer prüfen `Log.On(thema)`, bevor
  sie Text bauen. Das Log liest nur, die Welt läuft mit und ohne Log gleich (Test `LogTests`).
- Zeilenform: `J1 Winter T02 06:30 #23150 [Tiere] Feldhase #71 verhungert · Alter …, Hunger …, Feld …, tat Eat`.
- Einzelereignisse schreiben die Systeme selbst: Tode mit Ursache, Jäger und Zustand (`CreatureSystem.Kill`), jeder
  Wechsel der Handlung eines Förmlings mit den drei besten Nutzenwerten und dem, was er sieht (`LogDecision`),
  Zuwanderung, Baupläne und fertige Bauteile, Äcker geplant, gerodet, gesät, eingegangen. `Auswertung/LogSystem`
  (läuft zuletzt) schreibt morgens Wetter und Tagesbilanz (Bestand je Art mit Geburten/Toden seit gestern, Bewuchs,
  Dorf), Aussterben und Wiederkehr von Arten, stündlich deutliche Änderungen beim Hochwasser, und spiegelt die Chronik.
- `Core/RollingFileLog`: schreibt `name.log`; über der Größengrenze und bei jeder neuen Sitzung rückt die Datei zu
  `name.1.log` auf, die älteste fällt weg. Im Spiel: `user://logs` (unter Windows
  `%APPDATA%\Godot\app_userdata\Kringelheim\logs`), 8 Dateien à 4 MB, also höchstens 32 MB; alle 2 s auf die Platte;
  `-- --log=aus` schaltet es ab. Im Langzeit-Werkzeug: `lauf … --log <ordner>` schreibt je Lauf eigene Dateien.
  Kosten: im Langzeitlauf nicht messbar (1 Jahr, Seed 1: 26 s mit, 27 s ohne Log), etwa 9 KB je Spieltag.

### Wind und Förmlinge (Nachtrag 06.12.2026, Feedback Adrian)

- Förmlinge gehen schneller: `stepTicks` 9 → 6 (etwa 3 s je Feld bei x1).
- Wind gleitet: `WeatherSystem` wählt stündlich nur ein Ziel (Stärke, Richtung), der Wind folgt jeden Tick mit
  einer Zeitkonstante von etwa zwei Stunden. Böen macht die Darstellung: im `cutaway`-Shader ziehen breite
  Böenfronten mit dem Wind über die Insel, quer dazu unterschiedlich stark; die Schwingfrequenz bleibt fest,
  damit nichts springt.
- Gelände lenkt den Wind: `WindSystem` (ADR 0011, siehe oben) füllt stündlich auch `EcologyState.WindExposure`
  (Anteil je Feld, 1 = offene Wiese; Wasser und Kuppen mehr, Wald, Lee und Senken weniger). Die Pflanzen bekommen
  den Wert als `INSTANCE_CUSTOM.x` ihres MultiMesh. Das Feld-Info zeigt "Wind hier". Das frühere `WindField` ist entfallen.
