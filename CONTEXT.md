# Kringelheim

Ein PC-Spiel, in dem der Spieler als Architekt ein Dorf plant und am Leben hält, das in einem lebendigen Ökosystem steckt. Darunter läuft eine emergente Simulation, darüber liegt eine 2,5D-Optik mit Höhe in Schichten.

## Sprache

### Welt

**Welt**:
Die simulierte, begrenzte Insel mit Pflanzen, Tieren, Wetter und Jahreszeiten, in der die Dörfer liegen; jeder Spielstand erzeugt sie neu aus einem Seed.
_Vermeiden_: Map, Level, Umgebung, Karte

**Feld**:
Eine sechseckige Säule der Welt, etwa 3 m breit; jedes Feld hat eine Höhe in Schichten.
_Vermeiden_: Tile, Kachel, Zelle, Hex

**Schicht**:
Eine diskrete Höhenstufe der Welt, etwa 1 m hoch; Gelände und Bauwerke stehen immer auf einer ganzen Schicht.
_Vermeiden_: Ebene, Level, Stockwerk

**Wasserstand**:
Die Menge offenen Wassers auf einem Feld, die bergab zu tieferen Nachbarfeldern fließt.
_Vermeiden_: Wasserlevel, Pegel, Flüssigkeit

**Feuchtigkeit**:
Das im Boden eines Feldes gespeicherte Wasser, aus dem der Bewuchs lebt.
_Vermeiden_: Nässe, Bodenwasser

**Temperatur**:
Die Wärme eines Feldes, abhängig von Jahreszeit, Tageszeit, Höhe, nahen Feuern und umschließenden Räumen.
_Vermeiden_: Hitze, Klima, Kälte

**Erosion**:
Das langsame Abtragen von Erde durch fließendes Wasser, das Schichten eines Feldes verändert.
_Vermeiden_: Abtragung, Verwitterung

**Art**:
Eine Pflanzen- oder Tiersorte der Welt, vollständig durch ihre Eigenschaften beschrieben.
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
Die Zuneigung oder Abneigung zwischen zwei Förmlingen oder zwei Dörfern, aus der Freundschaft, Handel oder Raub entstehen.
_Vermeiden_: Ansehen, Reputation, Diplomatie

**Förmling**:
Ein Lebewesen, das zu einem Dorf gehört und zusätzlich bauen, Beziehungen pflegen und Ämter tragen kann; sichtbar als einfache Form (Kreis, Dreieck, Quadrat), die rein optisch ist.
_Vermeiden_: Formling, Shapie, Bewohner, Siedler, Villager, NPC

**Stapel**:
Eine Menge eines Guts (etwa Holz, Stein, Beeren), die an einem Ort in der Welt liegt und getragen werden kann.
_Vermeiden_: Ressource, Item, Inventar, Vorrat

**Lager**:
Ein Raum oder Feld, das der Architekt zum Ablegen von Stapeln bestimmt.
_Vermeiden_: Speicher, Depot, Lagerhaus

**Wunsch**:
Ein Anliegen, das ein Förmling von sich aus äußert (etwa ein größeres Haus oder ein Fest) und dessen Erfüllung seine Stimmung hebt.
_Vermeiden_: Quest, Auftrag, Ziel, Mission

**Bauteil**:
Ein einzelnes baubares Element wie Wand, Decke, Boden oder Deko (etwa eine Fackel); Bauwerke entstehen aus Bauteilen statt als fertige Gebäude.
_Vermeiden_: Gebäude, Modul, Block, Piece

**Bauraster**:
Ein feines Quadrat-Raster, auf dem Bauteile stehen; es liegt unabhängig vom Sechseck-Gelände und wird je Bauplatz frei gedreht.
_Vermeiden_: Grid, Gitter, Baugitter

**Bauzelle**:
Ein Quadrat des Baurasters, eine halbe Feldbreite (etwa 1,5 m) groß; Böden und Decken gehören zu Bauzellen.
_Vermeiden_: Kachel, Tile, Zelle, Kästchen

**Bauplatz**:
Ein rechteckiger, beliebig gedrehter Ausschnitt des Baurasters, auf dem gebaut wird; alle Felder darunter liegen auf derselben Schicht.
_Vermeiden_: Grundstück, Parzelle, Baustelle

**Einebnen**:
Das Angleichen aller Felder unter einem Bauplatz auf eine Schicht, bevor dort gebaut werden kann.
_Vermeiden_: Planieren, Glätten, Flatten

**Wand**:
Ein Bauteil, das auf der Kante zwischen zwei Bauzellen steht.
_Vermeiden_: Mauer, Block

**Geschoss**:
Eine Etage eines Bauwerks, genau zwei Schichten (etwa 2 m) hoch; die Decke eines Geschosses ist der Boden des nächsten.
_Vermeiden_: Stockwerk, Etage, Ebene

**Raum**:
Eine Gruppe von Bauzellen, rundum von Wänden umschlossen und überdacht, die Förmlinge als Ganzes wahrnehmen und bewerten.
_Vermeiden_: Zimmer, Gebäude, Haus

**Acker**:
Ein Feld, auf dem Förmlinge gezielt eine Pflanzenart anbauen und ernten.
_Vermeiden_: Farm, Beet, Plantage

**Bauplan**:
Ein vom Architekten gesetztes, noch nicht fertiges Bauteil, das Förmlinge mit Material errichten.
_Vermeiden_: Auftrag, Blueprint, Baustelle

### Spieler

**Spielfigur**:
Der Förmling, den der Spieler selbst steuert und der frei durch die Welt läuft; er kann wie jeder Förmling sterben.
_Vermeiden_: Avatar, Held, Charakter

**Architekt**:
Das Amt im Dorf, das Baupläne setzen darf; zu Spielbeginn hat es die Spielfigur inne.
_Vermeiden_: Bürgermeister, Stadtplaner

**Abwahl**:
Das Entziehen des Architekten-Amts durch Abstimmung, sobald die Mehrheit der Förmlinge eine schlechte Beziehung zum Architekten hat; die Spielfigur lebt danach ohne Baurecht weiter oder wird vertrieben.
_Vermeiden_: Game Over, Absetzung, Rauswurf

**Herausforderer**:
Ein Förmling, der Anhänger gegen den Architekten sammelt, um selbst das Amt zu übernehmen.
_Vermeiden_: Rivale, Gegenkandidat, Rebell
