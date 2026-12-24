# Kringelheim

Ein PC-Spiel, in dem der Spieler einen einzelnen Förmling in einer steinzeitlichen, lebendigen Welt steuert, mit ihm Gebäude und Warenketten plant und andere Förmlinge zum Mitmachen gewinnt ([Spielvision](docs/spielvision.md)). Darunter läuft eine emergente Simulation, darüber liegt eine 2,5D-Optik mit Höhe in Schichten.

## Grundregeln

Für jedes Lebewesen (Tier, Förmling) gilt ([ADR 0020](docs/adr/0020-grundregeln-fuer-verhalten.md)):

1. Ein Lebewesen darf nur auf Informationen reagieren, die es tatsächlich wahrgenommen oder gelernt hat.
2. Erinnerungen dürfen falsch, unvollständig und veraltet sein.
3. Verhalten darf scheitern, solange die Ursache nachvollziehbar ist.

## Sprache

### Welt

**Welt**:
Der simulierte, begrenzte Landstrich mit Pflanzen, Tieren, Wetter und Jahreszeiten, in dem die Dörfer liegen: im Norden Gebirge, im Süden Küste und Meer, an den Seiten geht das Land weiter. Jeder Spielstand erzeugt sie neu aus einem Seed.
_Vermeiden_: Map, Level, Umgebung, Karte, Insel

**Landform**:
Ein Baustein, aus dem die Welt beim Erzeugen zusammengesetzt wird, etwa Hügelland, Gebirge oder Küste; jede trägt zur Höhe der Felder bei. Neue Biome kommen als neue Landformen dazu.
_Vermeiden_: Biom-Generator, Feature, Region

**Feld**:
Eine sechseckige Säule der Welt, etwa 3 m breit; jedes Feld hat eine Höhe in Schichten.
_Vermeiden_: Tile, Kachel, Zelle, Hex

**Schicht**:
Eine diskrete Höhenstufe der Welt, etwa 1 m hoch; Gelände und Bauwerke stehen immer auf einer ganzen Schicht.
_Vermeiden_: Ebene, Level, Stockwerk

**Wasserstand**:
Die Menge offenen Wassers auf einem Feld in m, die bergab zu tieferen Nachbarfeldern fließt.
_Vermeiden_: Wasserlevel, Pegel, Flüssigkeit

**Feuchtigkeit**:
Das im Boden eines Feldes gespeicherte Wasser, aus dem der Bewuchs lebt.
_Vermeiden_: Nässe, Bodenwasser

**Grundwasser**:
Das Wasser unter dem Boden eines Feldes, in m; nimmt auf, was durch den nassen Boden sickert, und fließt langsam unterirdisch ab (ADR 0013).
_Vermeiden_: Tiefenwasser, Speicher

**Hochwasser**:
Ein Landfeld mit mehr als etwa 0,15–0,2 m Wasserstand. Wie oft ein Feld überflutet ist, merkt sich die Welt; die Ankunft meidet solche Felder.
_Vermeiden_: Flut (für das Meer), Überschwemmungsgebiet

**Wind**:
Die Luftbewegung über einem Feld in 2 m Höhe, in m/s; folgt dem Wetterwind, gebremst durch Bewuchs, Häuser und Windschatten, verstärkt auf Kuppen.
_Vermeiden_: Luftzug, Brise (als Fachbegriff)

**Windschatten**:
Der beruhigte Bereich hinter einem Hindernis (Hügel, Gehölz, Haus), etwa bis zur 15-fachen Hindernishöhe.
_Vermeiden_: Lee-Zone, Windschutzgebiet

**Geruchsfeld**:
Wie stark es auf einem Feld nach einer Tierart, nach Mensch (Förmlinge) oder nach Aas riecht, getrennt für die Luft und den Boden ([ADR 0021](docs/adr/0021-geruchsfeld-und-riechen.md)). Treibt mit dem Wind, breitet sich aus, zerfällt, Regen wäscht aus.
_Vermeiden_: Duftkarte, Geruchsmap

**Duftspur**:
Der Geruch, den ein Tier mit jedem Schritt am Boden hinterlässt. Hält länger als Geruch in der Luft und gibt ihn langsam an die Luft ab; endet an Wasser.
_Vermeiden_: Fährte (als Fachbegriff), Spur (allein: so heißt die vermutete Stelle im Kurzzeitgedächtnis)

**Witterung**:
Was ein Tier an seiner Nase riecht (eigenes Feld und Nachbarfelder) und über seiner Riechschwelle liegt, mit einer vermuteten Richtung und Entfernung der Quelle. Witterung von Beute führt den Jäger, Witterung von Gefahr lässt Beute ausweichen. Die Vermutung darf falsch sein.
_Vermeiden_: Geruchssinn (für das Wahrgenommene), Scent

**Reviermarke** ([ADR 0022](docs/adr/0022-jagdweisen-fliegen-tagesrhythmus-reviermarken.md)):
Geruch, den ein markierendes Tier gezielt am Boden setzt; eigener Kanal je Art im Geruchsfeld, hält Tage. Artgenossen meiden fremde Marken. Ob eine Marke fremd ist, schätzt das Tier aus seinem Revierzentrum, die Schätzung darf falsch sein. Beute meidet Raubtiermarken ([ADR 0024](docs/adr/0024-fluchtverhalten-und-gefahrenwahrnehmung.md)).
_Vermeiden_: Revier (allein, für die Marke), Pheromon (als Fachbegriff im Code)

**Jagdweise** (ADR 0022):
Wie ein Jäger an die Beute herangeht: Ansitz (lautlos, aus kurzer Entfernung), Pirsch (gehend heran, rennt zuletzt) oder Hetze (rennt sofort). Bestimmt, wie oft die Beute ihn vorher bemerkt.

**Überraschung** (ADR 0022):
Hat die Beute den Jäger vor dem Zugriff nicht wahrgenommen oder schläft sie, trifft der Zugriff besser; flieht sie schon, schlechter.

**Schlafdruck** (ADR 0022):
Müdigkeit zusammen mit der Tageszeit der Art: In der Ruhezeit schläft ein Tier schon bei wenig Müdigkeit ein und döst, bis seine Aktivzeit kommt; großer Hunger, Durst oder Gefahr wecken es.
_Vermeiden_: Schlafbedürfnis (das ist die Müdigkeit allein)

**Flucht** ([ADR 0024](docs/adr/0024-fluchtverhalten-und-gefahrenwahrnehmung.md)):
Wie ein Beutetier einem wahrgenommenen oder erinnerten Räuber ausweicht: mit Ausdauer (rennen nur bei Nähe oder Annäherung), zur Deckung und mit Ausgang statt in die Sackgasse. Fliehen ist eine Handlung, kein Zustand.
_Vermeiden_: Panik, Fluchtmodus

**Wachsamkeit** (ADR 0024):
Was ein Beutetier tut, wenn ein Räuber in Sicht ist, aber fern bleibt und sich nicht nähert: stehen bleiben, hinsehen, nicht fressen. Kostet Zeit, nicht Kraft; erst Nähe oder Annäherung löst Flucht aus.
_Vermeiden_: Alarm, Aufmerksamkeit (als Handlung)

**Alarmgeruch** (ADR 0024):
Geruch, den ein fliehendes Tier abgibt; Artgenossen in der Nähe riechen ihn an der Nase und werden wachsam. Eigener Kanal im Geruchsfeld, wird nur gebaut, wenn die Messung einen Nutzen zeigt.
_Vermeiden_: Angstpheromon, Duftalarm

**Temperatur**:
Die Wärme eines Feldes, abhängig von Jahreszeit, Tageszeit, Höhe, nahen Feuern und umschließenden Räumen.
_Vermeiden_: Hitze, Klima, Kälte

**Erosion**:
Das langsame Abtragen von Erde durch fließendes Wasser, das Schichten eines Feldes verändert.
_Vermeiden_: Abtragung, Verwitterung

**Feinhöhe**:
Die Lage eines Feldes innerhalb seiner Schicht (0..1), aus dem rohen Höhenverlauf; gibt Ebenen ein Gefälle.
_Vermeiden_: Neigung, Tilt

**Abflussrichtung**:
Der Nachbar, in den das Wasser eines Feldes abfließt, auf Ebenen zum nächsten Ausgang (Meer, Kartenrand).
_Vermeiden_: Abflussvektor, Fließrichtung

**Bach**:
Ein Feld, durch das dauerhaft viel Wasser fließt (Abfluss je Tag über einer Schwelle); viele Bachfelder hintereinander bilden einen Fluss.
_Vermeiden_: Strom, Rinnsal

**Fisch**:
Eine Fischart als Bestand je Feld (Dichte 0..1), wie der Bewuchs keine einzelnen Lebewesen; lebt in Bach, stehendem Wasser oder Meer ab einer Mindesttiefe (ADR 0015).
_Vermeiden_: Fischschwarm, Fischobjekt

**Gewässerart**:
Bach, stehendes Wasser (Teich, See, Senke) oder Meer; danach richtet sich, welche Fische auf einem Feld leben können.
_Vermeiden_: Wassertyp, Biom

**Angeln**:
Ein Förmling fängt Fisch im eigenen Feld oder vom Ufer aus im Nachbarfeld und trägt ihn als Stapel ins Lager.
_Vermeiden_: Fischen gehen, Fangen (als Fachbegriff)

**Boot**:
Ein von Förmlingen am Ufer aus Holz gebautes Ding (Einbaum), mit dem sie über tiefes Wasser zu den Fischen fahren und mit dem Netz fischen; später auch Waren fahren (ADR 0015).
_Vermeiden_: Schiff, Fahrzeug

**Liegeplatz**:
Das Uferfeld, auf dem ein Boot geplant und gebaut wurde; dort steigen Förmlinge ein und aus.
_Vermeiden_: Hafen, Anleger, Dock

**Art**:
Eine Pflanzen-, Fisch- oder Tiersorte der Welt, vollständig durch ihre Eigenschaften beschrieben.
_Vermeiden_: Spezies, Typ, Klasse

**Bewuchs**:
Die Pflanzen eines Feldes, beschrieben als Anteile und Anzahlen je Art statt als einzelne Pflanzen.
_Vermeiden_: Vegetation, Flora, Pflanzendecke

**Lebewesen**:
Ein einzelnes, sich bewegendes Wesen mit Bedürfnissen, das selbst entscheidet; jedes Tier und jeder Förmling ist ein Lebewesen.
_Vermeiden_: Kreatur, Agent, Entity, Einheit

**Bedürfnis**:
Ein Mangel eines Lebewesens, der mit der Zeit wächst und sein Handeln antreibt, etwa Hunger, Durst oder Energie.
_Vermeiden_: Need, Wert, Status

**Merkmal**:
Eine angeborene, vererbbare Eigenschaft eines Lebewesens (etwa Mut, Fleiß, Ehrgeiz), die gewichtet, wie es Handlungen bewertet.
_Vermeiden_: Trait, Charakterzug, Attribut, Stat

**Handlung**:
Etwas, das ein Lebewesen als Nächstes tun kann, etwa fressen, trinken, fliehen, schlafen oder bauen; es wählt jeweils die Handlung mit dem höchsten Nutzen.
_Vermeiden_: Aktion, Task, Job, Verhalten

**Sinneswerte**:
Wie weit und wie breit ein einzelnes Lebewesen sieht, wie weit es hört und riecht: der Wert seiner Art mit eigener Streuung, später vererbt (ADR 0018).
_Vermeiden_: Perception, Wahrnehmungsradius, Stats

**Sichtkegel**:
Der Ausschnitt um die Blickrichtung, in dem ein Lebewesen sieht; Beutetiere fast rundum, Jäger nach vorn. Hören geht rundum.
_Vermeiden_: Field of View, FOV, Sichtfeld

**Blickrichtung**:
Wohin ein Lebewesen schaut: beim Gehen in Laufrichtung, im Stehen wechselnd, wenn es sich umschaut.
_Vermeiden_: Facing, Ausrichtung, Heading (das ist die Suchrichtung bei der Futtersuche)

**Sichtbudget**:
Die je Art feste Fläche des Sichtkegels: Wer breiter sieht, sieht weniger weit.
_Vermeiden_: Sichtpunkte, Kosten

**Deckung**:
Wie dicht Gehölz auf einem Feld steht (0..1); sie verkürzt die Sicht durch das Feld und schützt Beute beim Zugriff.
_Vermeiden_: Cover (im Code `Cover`), Sichtschutz

**Übung**:
Ein Wert je Lebewesen (Start 1), der seine Sinne verstärkt; für Förmlinge später durch Training steigerbar.
_Vermeiden_: Skill, Erfahrung, Level

**Ortsgedächtnis**:
Was ein Lebewesen über Orte weiß, die es gerade nicht wahrnimmt: Wasser, Futter, Jagd und Gefahr, je Gegend eine Stelle, die Mutter vererbt es (ADR 0019).
_Vermeiden_: Karte, Wissen, Memory

**Gemerkter Ort**:
Ein Eintrag im Ortsgedächtnis: welches Feld, wann zuletzt gesehen und wie ergiebig; Futterorte werden mit der Zeit wieder attraktiv, Jagdorte verlieren an Wert.
_Vermeiden_: Wegpunkt, Marker, POI

**Kurzzeitgedächtnis**:
Eine Stunde lang die letzte Position und Richtung von Beute oder Räuber, die aus der Wahrnehmung verschwunden sind.
_Vermeiden_: Tracking, Verfolgung (das ist die Handlung)

**Gefahrenort**:
Ein gemerkter Ort, an dem ein Artgenosse gefressen wurde oder das Lebewesen selbst knapp entkam; wirkt ab Phase 6: meiden, wachsamer in der Nähe, verfällt mit der Zeit ([ADR 0024](docs/adr/0024-fluchtverhalten-und-gefahrenwahrnehmung.md)).
_Vermeiden_: Danger Zone, Sperrgebiet

**Tier**:
Ein Lebewesen einer Tierart.
_Vermeiden_: Kreatur, Mob

**Krankheit**:
Ein ansteckender Zustand eines Lebewesens, der immer eine Ursache in der Welt hat (verdorbene Nahrung, schmutziges Wasser, Unterkühlung) und auf Lebewesen in der Nähe überspringen kann.
_Vermeiden_: Seuche, Plage, Debuff

**Raubtier**:
Ein Tier des Ökosystems, das andere Tiere jagt und Förmlingen gefährlich werden kann.
_Vermeiden_: Monster, Feind, Mob

### Dorf

**Dorf**:
Eine Gemeinschaft aus Förmlingen und ihren Bauwerken; es gibt mehrere Dörfer in der Welt.
_Vermeiden_: Stadt, Siedlung, Kolonie

**Heimatdorf**:
Das Dorf, zu dem die Spielfigur gehört und das sie am Leben halten will.
_Vermeiden_: Spielerdorf, eigenes Dorf

**Nachbardorf**:
Jedes andere Dorf; seine Förmlinge entscheiden selbst, ob sie handeln, sich anfreunden oder rauben.
_Vermeiden_: Feinde, Räuber, KI-Dorf

**Beziehung**:
Was ein Förmling für einen anderen empfindet, als Beziehungsstern, je Richtung für sich (ADR 0029). Zwischen Dörfern heißt es Dorfbeziehung.
_Vermeiden_: Ansehen, Reputation, Beziehungswert

**Dorfbeziehung**:
Die Haltung zweier Dörfer zueinander, aus der Handel, Freundschaft oder Raub entstehen.
_Vermeiden_: Diplomatie, Fraktionsruf

**Beziehungsstern**:
Die sechs Empfindungen Romantik, Zuneigung, Vertrauen, Verbundenheit, Fürsorge und Respekt eines Förmlings zu einem anderen.
_Vermeiden_: Beziehungswert, Sympathiepunkte

**Begegnung**:
Etwas, das zwischen Förmlingen passiert, mit Ort, Zeit, Beteiligten und Ausgang; sie geschieht genau einmal.
_Vermeiden_: Interaktion, Event

**Gespräch**:
Zwei Förmlinge wenden sich einander zu und reden über ein Thema; einer spricht an, der andere geht darauf ein oder nicht (`Talk`).
_Vermeiden_: Dialog, Chat

**Erlebnis**:
Was einem Förmling von einer Begegnung bleibt: Person, Grund, Stärke und Zeitpunkt. Es verblasst und ändert die Empfindungen; zwei können dieselbe Begegnung verschieden erleben.
_Vermeiden_: Erinnerungspunkt, Modifikator, Buff

**Chemie**:
Eine feste Neigung je Paar, die den Start der Zuneigung verschiebt; man sieht sie nie als Wert.
_Vermeiden_: Kompatibilität

**Vertrautheit**:
Wie gut ein Förmling einen anderen einschätzen kann, unabhängig davon, ob er ihn mag.
_Vermeiden_: Bekanntheit

**Vorliebe**:
Etwas, das ein Förmling liebt oder hasst, etwa Feuer, Fisch oder Regen.
_Vermeiden_: Trait, Geschmack

**Tagtraum**:
Ein Förmling schaut ins Leere und bekommt wenig mit; man erkennt es an Blick und Traumblase.
_Vermeiden_: Idle, abwesend

**Bildblase**:
Eine Blase mit einem Gesicht und einem Zeichen für Gefühle und Träume; Not wie Hunger steht weiter als Text in der Gedankenblase.
_Vermeiden_: Emote, Icon-Bubble

**Förmling**:
Ein Lebewesen, das zu einem Dorf gehört und zusätzlich bauen, Beziehungen pflegen und Ämter tragen kann; sichtbar als einfache Form (Kreis, Dreieck, Quadrat), die rein optisch ist.
_Vermeiden_: Formling, Shapie, Bewohner, Siedler, Villager, NPC

**Stapel**:
Eine Menge eines Guts (etwa Holz, Stein, Beeren), die an einem Ort in der Welt liegt und getragen werden kann.
_Vermeiden_: Ressource, Item, Inventar, Vorrat

**Lager**:
Ein Raum oder Feld, das der Architekt zum Ablegen von Stapeln bestimmt.
Steht es unter Wasser, zieht das Dorf mit ihm um; ein Lager ohne Feuerstelle in der Nähe ist dann ein **Notlager** (ADR 0030).
_Vermeiden_: Speicher, Depot, Lagerhaus

**Sammelziel**:
So viel eines Guts (etwa Äste, Feldsteine) soll im Lager liegen. Fehlt etwas, sammeln Förmlinge es von sich aus in der Natur oder von herumliegenden Stapeln und tragen es ins Lager; ein Angebot an Arbeit wie ein Bauplan, kein Befehl.
_Vermeiden_: Vorrat, Quote, Auftrag

**Zuhause**:
Das Bett und mit der Zeit der Raum oder das Haus, das ein Förmling für sich beansprucht.
_Vermeiden_: Wohnung, Unterkunft, Besitz

**Chronik**:
Das Tagebuch des Dorfs, in dem Geburten, Tode, Streit, Wünsche und andere Ereignisse festgehalten werden.
_Vermeiden_: Log, Ereignisprotokoll, Verlauf

**Wunsch**:
Ein Anliegen, das ein Förmling von sich aus äußert (etwa ein größeres Haus oder ein Fest) und dessen Erfüllung seine Stimmung hebt.
_Vermeiden_: Quest, Auftrag, Ziel, Mission

**Gebäude**:
Ein vom Spieler aus Blöcken gebauter Bau, der alle Bauregeln seines Gebäudetyps erfüllt; erst dann nimmt er seine Arbeit auf ([ADR 0023](docs/adr/0023-gebaeude-nach-bauregeln-aus-bloecken.md)).
_Vermeiden_: Building, Fertiggebäude, Haus (für jeden Bau)

**Gebäudetyp**:
Die Vorlage für eine Art Gebäude (etwa Windschutz, Hütte, Räuchergestell) mit Bauraum, Pflichtformen, Mindest- und Höchstvolumen und Rezept; als Daten. Baubar, wenn der Förmling ihn kennt.
_Vermeiden_: Bauplan (das ist ein einzelner geplanter Block), Blueprint, Gebäudeklasse

**Bauregel**:
Eine Bedingung eines Gebäudetyps, die der Bau erfüllen muss: Größe in Feldern, Pflichtformen, Mindest- und Höchstvolumen, später etwa Tür oder Dach.
_Vermeiden_: Anforderung, Constraint, Check

**Bauraum**:
Der feste Kasten, in dem ein Gebäude gebaut wird: eine Grundstücksform aus ganzen Feldern plus eine Höchsthöhe.
_Vermeiden_: Baugrenze, Bounding Box, Bauplatz (das alte Bauraster)

**Grundstück**:
Die Felder unter einem Bauraum; für Wasser, Wege und Tiere gelten sie als belegt.
_Vermeiden_: Parzelle, Bauplatz, Footprint

**Block**:
Ein Bauelement aus einer Grundform (Würfel, Halbwürfel, Keil, Zylinder, Kugel, Kegel) und einem Material, im 0,5-m-Raster auf die gewünschte Größe gezogen; das Material gibt Gewicht, Festigkeit, Wärme und Kosten, und der Block kann kippen.
_Vermeiden_: Voxel, Brick, Bauteil (alt)

**Formraster**:
Das 0,5-m-Raster, in dem Blöcke gezogen werden: Würfel mit 0,5 m Kante, an der Mitte des Bauraum-Felds aufgehängt und an der Welt ausgerichtet, 32 Zellen je Feld ([ADR 0025](docs/adr/0025-formraster-auf-dem-sechseckfeld.md)).
_Vermeiden_: Bauraster (das alte, gedrehte Raster der Bauplätze), Voxelgitter

**Pflichtform**:
Eine Form mit Funktion, die ein Gebäudetyp verlangt, etwa Feuerstelle, Schlafplatz oder Schornstein in der Schmiede.
_Vermeiden_: Möbel (alt), Funktionsobjekt

**Deko-Block**:
Ein Block ohne Funktion, der ein Gebäude schmückt.
_Vermeiden_: Verzierung, Cosmetic

**Frei Gebautes**:
Was der Spieler aus Steinen, Stöcken, Ästen und Blättern hingelegt und mit „Fertig“ stehen gelassen hat, auf einem oder mehreren Feldern (ADR 0026).
_Vermeiden_: Konstruktion, Craft, Bauwerk

**Platz**:
Eine Stelle in frei Gebautem, die das Spiel an ihrer Form erkannt hat und an der ein Förmling etwas tun kann: Feuerstelle, Bett oder Trockengestell.
_Vermeiden_: Station, Arbeitsplatz, Gebäude, Spot

**Bett**:
Ein Platz aus dicht liegenden Blättern, so lang wie ein Förmling; ein Dach darüber hält es trocken, Wände halten den Wind ab.
_Vermeiden_: Schlafplatz (alter Name des Versuchs), Lager (das ist der Vorrat)

**Freude**:
Wie viel Spaß ein Förmling zuletzt hatte: am Feuer, in einem guten Bett, beim Feuermachen und Fischaufhängen, bei gutem Essen. Wer Freude hat, packt lieber und schneller an und ermüdet langsamer; sie klingt über Tage ab. Wo es ihm gefallen hat, geht er lieber wieder hin.
_Vermeiden_: Moral, Glück, Mood

**Trockengestell**:
Ein Platz aus einer etwa waagrechten Stange auf zwei Stützen, an der Fisch hängt, bis er trocken ist.
_Vermeiden_: Räucherofen, Fischständer

**Feuer**:
Ein Feuer auf einem fertigen Bauraum oder einer frei gebauten Feuerstelle: Brennstoff in Ast-Einheiten (einer hält etwa 20 Minuten), Stärke als Wärmequelle
am Feld; ohne Brennstoff glüht es kurz und geht aus. Nachlegen tun die Spielfigur und an frei gebauten Feuerstellen auch die Förmlinge.
_Vermeiden_: Flamme, Feuerstelle (das ist der Bau, nicht das Feuer), Lagerfeuer (alter Name aus dem Plan)

**Rezept**:
Was am brennenden Feuer aus einer Rohware wird, 1:1 mit fester Zeit je Einheit (`rezepte.json`), etwa Fisch braten.
Das Ergebnis ist **gegart** und sättigt mehr als die Rohware.
_Vermeiden_: Kochrezept, Crafting

**Treffpunkt**:
Das brennende Feuer, an dem sich Förmlinge abends von selbst einfinden, um sich zu wärmen; dort wächst ihre **Freude**. Sie gehen nur zu einem Feuer, das sie gesehen haben.
_Vermeiden_: Social Hub, Lagerplatz

**Statik**:
Ob ein Bau steht: Liegt der Schwerpunkt eines Teils außerhalb seiner Auflage, kippt er samt allem darauf. Rechnet die Simulation, Godot zeigt nur.
_Vermeiden_: Physik (allein), Stabilität

**Vorkommen**:
Ein Rohstoff im Boden eines Feldes mit Menge (Feldstein, Feuerstein, Lehm, Ton, Schilf, Kräuter), im Gelände sichtbar; manche wachsen nach, andere erschöpfen sich.
_Vermeiden_: Ressource, Lagerstätte, Node

**Rezept**:
Was ein Bauobjekt aus welchen Stapeln macht, etwa Fisch am Feuer garen oder räuchern; als Daten.
_Vermeiden_: Produktion, Recipe, Kette (das ist die Folge mehrerer Rezepte)

**Warenkette**:
Mehrere Rezepte hintereinander vom Vorkommen bis zum Bedürfnis, etwa Fisch → geräuchert → Wintervorrat.
_Vermeiden_: Produktionskette, Wirtschaftskreislauf

**Eigenes Bett**:
Ein Bett, das sich ein Förmling nach einer guten Nacht genommen hat; er kehrt dorthin zurück und schmückt es (`Spot.Owner`, ADR 0028).
_Vermeiden_: zugewiesenes Bett, Bettenbelegung

**Angelsteg**:
Frei Gebautes, auf dem man vom Ufer trocken bis über mindestens 30 cm tiefes Wasser kommt, automatisch erkannt (`SpotKind.Jetty`); am Ende angelt ein Förmling (ADR 0027).
_Vermeiden_: Pier, Anlegestelle (das ist der Liegeplatz der Boote)

**Zaun**:
Frei Gebautes in Kniehöhe ohne Lücke über 45 cm: Pfosten, Stangen oder aufgeschichtete Steine. Kein eigenes Bauteil.
_Vermeiden_: Wand (das ist das alte Bauteil), Barriere

**Gehege**:
Eine frei gebaute, geschlossen umzäunte Fläche, automatisch erkannt (`SpotKind.Pen`); hält Nutztiere drin und Wild draußen. Förmlinge quetschen sich durch den Zaun, ein Tor braucht es nicht.
_Vermeiden_: Koppel, Pferch, Zone

**Nutztier**:
Ein Wildtier, das sich fangen und im Gehege halten lässt (`livestock` in tiere.json: Wildschwein, Stockente, Feldhase). Es lebt vom **Trog**, den die Förmlinge füllen, und vom Gras im Gehege.
_Vermeiden_: Vieh, Haustier

**Bauteil**:
Das alte Bauelement (Wand, Decke, Boden) des freien Bauens nach ADR 0008/0010; ruht hinter einem Startschalter, abgelöst durch Block und Gebäude (ADR 0023).
_Vermeiden_: Gebäude, Modul, Piece

**Material**:
Der Stoff, aus dem ein Bauteil besteht (etwa Holz, Lehm, Stein), mit eigener Wärme, Haltbarkeit, Brandgefahr und eigenem Arbeitsaufwand.
_Vermeiden_: Rohstoff, Ressource, Textur

**Bauraster**:
Ein feines Quadrat-Raster, auf dem Bauteile stehen; es liegt unabhängig vom Sechseck-Gelände und wird je Bauplatz frei gedreht.
_Vermeiden_: Grid, Gitter, Baugitter

**Bauzelle**:
Ein Quadrat des Baurasters, eine halbe Feldbreite (etwa 1,5 m) groß; Böden und Decken gehören zu Bauzellen.
_Vermeiden_: Kachel, Tile, Zelle, Kästchen

**Bauplatz**:
Ein beliebig gedrehter Ausschnitt des Baurasters, auf dem gebaut wird; er entsteht mit der ersten Wand, die seine Lage und Drehung festlegt, und wächst mit jedem weiteren Bauteil. Alle Felder darunter liegen auf derselben Schicht.
_Vermeiden_: Grundstück, Parzelle, Baustelle

**Einebnen**:
Das Angleichen aller Felder unter einem Bauplatz auf eine Schicht, bevor dort gebaut werden kann.
_Vermeiden_: Planieren, Glätten, Flatten

**Wand**:
Ein Bauteil, das auf der Kante zwischen zwei Bauzellen steht.
_Vermeiden_: Mauer, Block

**Tür**:
Ein Bauteil auf einer Kante wie eine Wand, das Förmlinge öffnen und verriegeln können, Tiere aber nicht; offen lässt es Wärme entweichen.
_Vermeiden_: Durchgang, Öffnung, Tor

**Geschoss**:
Eine Etage eines Bauwerks, genau zwei Schichten (etwa 2 m) hoch; die Decke eines Geschosses ist der Boden des nächsten.
_Vermeiden_: Stockwerk, Etage, Ebene

**Raum**:
Eine Gruppe von Bauzellen, rundum von Wänden umschlossen und überdacht, die Förmlinge als Ganzes wahrnehmen und bewerten.
_Vermeiden_: Zimmer, Gebäude, Haus

**Möbel**:
Ein Bauteil, das in einem Raum steht und ihm einen Zweck gibt, etwa Bett, Ofen oder Hackklotz.
_Vermeiden_: Einrichtung, Objekt, Deko

**Werkstatt**:
Ein Raum mit passendem Möbel, in dem Förmlinge ein Material oder eine Nahrung in einem Schritt verarbeiten.
_Vermeiden_: Fabrik, Produktionsgebäude, Betrieb

**Acker**:
Ein Feld, auf dem Förmlinge gezielt eine Pflanzenart anbauen und ernten.
_Vermeiden_: Farm, Beet, Plantage

**Saatgut**:
Samen oder Ableger, die Förmlinge von wilden Pflanzen sammeln, um deren Art auf einem Acker anzubauen. Auch Erntegut, das Samen ist (Korn), taugt als Saatgut.
_Vermeiden_: Saat, Seeds, Setzling

**Bauplan**:
Ein vom Architekten gesetztes, noch nicht fertiges Bauteil, das Förmlinge mit Material errichten.
_Vermeiden_: Auftrag, Blueprint, Baustelle

### Spieler

**Ankunft**:
Der Spielbeginn: Spielfigur und eine Handvoll Förmlinge erreichen mit wenigen Stapeln Vorräten eine bereits eingependelte Welt, ohne ein Bauwerk.
_Vermeiden_: Spawn, Landung, Neustart

**Dringlichkeit**:
Die Priorität, die der Architekt einem Bauplan gibt; sie fließt in die Nutzenbewertung der Förmlinge ein, ist aber kein Befehl.
_Vermeiden_: Befehl, Auftrag, Job-Priorität

**Spielfigur**:
Der Förmling, den der Spieler selbst steuert und der frei durch die Welt läuft; er kann wie jeder Förmling sterben.
_Vermeiden_: Avatar, Held, Charakter

**Bekanntes Gebiet**:
Alle Felder, die die Spielfigur schon einmal gesehen hat; nur dort darf der Architekt Baupläne setzen, der Rest liegt im Nebel.
_Vermeiden_: Fog of War, erkundete Zone, Sichtbereich

**Architekt**:
Das Amt, das Bauvorhaben und Warenketten planen darf; zu Spielbeginn hat es die Spielfigur inne. Andere Förmlinge werden nicht kommandiert, sondern helfen freiwillig nach Nutzen und Beziehung (Spielvision, ADR 0023).
_Vermeiden_: Bürgermeister, Stadtplaner

**Abwahl**:
Das Entziehen des Architekten-Amts durch Abstimmung, sobald die Mehrheit der Förmlinge eine schlechte Beziehung zum Architekten hat; die Spielfigur lebt danach ohne Baurecht weiter oder wird vertrieben.
_Vermeiden_: Game Over, Absetzung, Rauswurf

**Herausforderer**:
Ein Förmling, der Anhänger gegen den Architekten sammelt, um selbst das Amt zu übernehmen.
_Vermeiden_: Rivale, Gegenkandidat, Rebell

### Oberfläche

**Werkzeug**:
Eine Art, mit der Maus in die Welt einzugreifen, etwa Bauen, Acker, Lager oder Boot; es ist immer genau ein Werkzeug aktiv, sonst Auswählen (ADR 0017).
_Vermeiden_: Modus, Tool, Cursor

**Werkzeugleiste**:
Die Leiste unten mit einem Knopf je Werkzeug; das aktive Werkzeug öffnet darüber seine Unterleiste (Bauteil, Material, Dringlichkeit, Pflanze).
_Vermeiden_: Toolbar, Baumenü, Hotbar

**Infofenster**:
Das Fenster rechts, das zeigt, was angeklickt ist: Förmling, Tier, Feld, Raum oder Bauplan, mit Reitern und passenden Knöpfen.
_Vermeiden_: Tooltip, Inspektor, Detailansicht

**Dorfleiste**:
Die einklappbare Leiste links mit allen Förmlingen des Heimatdorfs, dem Lagerbestand und den offenen Bauplänen.
_Vermeiden_: Bewohnerliste, Kolonistenleiste, Übersicht

**Meldung**:
Ein kurzer Hinweis auf ein wichtiges Ereignis (Geburt, Tod, Raum erkannt), der zum Ort springt; jede Meldung steht auch in der Chronik.
_Vermeiden_: Benachrichtigung, Popup, Toast, Alert

**Entwickleransicht**:
Die Einblendung auf F3 mit allen Zahlen, Seed, Bildrate und Tierkurven; Spieler sehen sonst nur Worte und Symbole.
_Vermeiden_: Debug-Menü, Cheat-Ansicht
