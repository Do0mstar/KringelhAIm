# Plan Freies Basteln: Teile greifen, Plätze vorgeben

Stand 23.12.2026. Das Basteln ist auf `main` (PR 47). Adrian: „ein ziemlich stabiler Stand … es macht jetzt schon
Spaß.“ Gebautes wird noch nicht gespeichert, und Förmlinge benutzen es noch nicht; daran arbeitet der Thread „Gebautes
erkennen und Förmlinge nutzen lassen“. Offen ist auch noch eine ADR, die die betroffenen Teile von
[ADR 0023](adr/0023-gebaeude-nach-bauregeln-aus-bloecken.md) und [ADR 0025](adr/0025-formraster-auf-dem-sechseckfeld.md) ablöst.

## Was Adrian möchte

- Der Spieler bastelt im Lauf des Spiels frei vor sich hin. Das Spiel gibt nur grob vor, was zu basteln ist.
- Man wählt die Hexfelder aus und bewegt sich dann in den Baumodus hinein.
- Spezielle Aufbauten erfüllen spezielle Aufgaben. Der Anfang: Ein Steinkreis macht Feuer.
- Vorgegeben sind nur Plätze mit einer Aufgabe, etwa der Schlafplatz oder der Mahlstein, an dem ein Förmling arbeitet.
  Die Konstruktion drumherum, zum Beispiel eine schräge Fläche als Dach, ist frei wählbar.
- Kein zweites Raster. Teile werden mit der Maus gegriffen und bleiben mit Physik liegen oder eben nicht.
- Später ist es die Kunst, mit größeren Teilen Schwierigeres zu bauen, ohne dass es einstürzt.
- Alles muss im Spiel sinnvoll vorkommen. Handarbeit mit der Maus hat immer einen Zweck, nichts ist nur Zierde.
- Wenn etwas misslingt, dann charmant ([Spielvision](spielvision.md)).

**Stand 23.12.2026:** Feuerstelle, Bett und Trockengestell werden erkannt und benutzt, es gibt nur noch einen Knopf „Bauen“,
und die Förmlinge sind kleiner: [ADR 0026](adr/0026-frei-gebautes-erkennen.md), Branch `claude/project-thread-d4bbat`, wartet
auf Adrians Test. Offen bleiben Mahlstein, Lärm, Umwerfen durch Wind und echte Materialkosten.

Alles ab hier war der Vorschlag dazu.

## Ablauf für den Spieler

1. Ein oder mehrere zusammenhängende Hexfelder wählen. Das ist die Baufläche.
2. In den Baumodus gehen. Daneben liegen die Teile bereit, die wirklich vorhanden sind.
3. Frei bauen. Links stehen die Plätze, die der Förmling kennt, mit einer groben Beschreibung statt eines Bauplans.
4. Entsteht ein Platz, meldet das Spiel ihn: „Das ist eine Feuerstelle.“ Alles andere bleibt einfach so stehen, wie es
   gebaut wurde, und wirkt durch das, was es tut.
5. Den Baumodus verlassen. Der Bau steht so in der Welt, wie er hingelegt wurde.

## Plätze: Das gibt das Spiel vor

Ein Platz hat eine Aufgabe, und ein Förmling kann ihn benutzen. Geprüft wird nur das Nötigste, damit er funktioniert:

| Platz | Braucht | Aufgabe |
|---|---|---|
| Feuerstelle | Kreis aus Steinen, Holz darin | Feuer, Wärme, Garen |
| Schlafplatz | weiche Schicht, so lang wie ein Förmling | schlafen |
| Mahlstein | flacher Stein, der fest liegt, davor Platz zum Arbeiten | Körner mahlen |
| Trockenplatz | etwas hängt frei über dem Boden | trocknen, über Rauch auch räuchern |

Womit etwa der Fisch aufgehängt wird, ist egal: Astgabeln mit Stange, ein Steinturm mit einem Ast oder etwas anderes.
Weitere Plätze, Funde und Werkzeugstufen sammelt
[Steinzeit-Bauten für Kringelheim](https://claude.ai/artifact/4bgNfZQQCrBJmXJ7h2PR6H).

## Konstruktion drumherum: Das ist frei

Windschutz, Hütte, Dach und Wand sind **keine** Bautypen. Es gibt dafür keine Regelliste und keine Meldung.

Bewertet wird nur, was die Konstruktion an einem Platz bewirkt (Adrian, 22.12.2026: „man soll genau das bewerten. Ist er
wirklich voll umschlossen oder zieht die Hütte bei Wind? Kippt es dann halt um bei zu viel Wind? Ist es laut?“).

| Frage | Woran es liegt |
|---|---|
| Ist es trocken? | etwas darüber hält den Regen ab |
| Zieht es? | wie weit der Platz umschlossen ist und ob Lücken zur Windseite zeigen |
| Hält es dem Wind stand? | Gewicht, Auflage und Angriffsfläche; bei zu viel Wind kippt es um |
| Ist es laut? | Quellen in der Nähe und wie viel die Wände davon abhalten |
| Ist es warm? *(Vorschlag)* | ein Feuer in der Nähe, wenig Zugluft |

Die Antworten sind abgestuft, nicht nur ja oder nein: Eine Hütte mit einer Lücke zieht ein bisschen. Der Förmling sagt es
in Worten, zum Beispiel „Hier zieht es“, damit man merkt, was man verbessern kann.

Unter einer schrägen Fläche schläft man also besser, weil es dort trocken ist, und nicht, weil das Spiel sie als
Windschutz erkannt hat. Fällt sie um, wird der Schläfer nass. Der Schlafplatz bleibt ein Schlafplatz.

## Wie es in die Simulation kommt

- **Beim Basteln** rechnet Godot die Physik. Sie ist nur für die Hände des Spielers da.
- **Beim Verlassen** bekommt `sim/` die ruhende Endlage: je Teil Art, Größe, Material, Ort und Drehung. Das ist eine
  Eingabe des Spielers wie jeder andere Befehl. Dieselben Eingaben ergeben damit weiter denselben Lauf.
- **Plätze und ihre Wirkungen** prüft `sim/`, ohne Godot und mit Tests.
  Regen und Wind gibt es dort schon. Danach steht der Bau fest und kostet keine laufende Physik. Bei
  welcher Windstärke er fällt, misst eine Windprobe beim Verlassen; `sim/` vergleicht den Wert nur noch mit dem Wetter.
- **Ändert sich etwas**, etwa durch Wegnehmen eines Teils, wird der Bau im Baumodus wieder beweglich.
- Die vorhandene Feuerstelle (`FireSystem`, Kochen, Treffpunkt) hängt sich an den erkannten Platz statt an den `FormPlot`.

## Schritte

1. Steuerung im Bauversuch, bis Adrian sie gut findet. *(fertig, 23.12.2026)*
2. **Schlafplatz und Haus** als Versuch *(läuft, Stand im verlinkten Plan)*, danach werden Lagerfeuer, Schlafplatz und Haus zusammen echt (Reihenfolge von
   Adrian, 22.12.2026): [Plan Schlafplatz und Haus](plan-schlafplatz-und-haus.md).
3. Mehrere Hexfelder wählen *(fertig)*, freies Basteln ohne vorher gewählten Platz: nur noch **ein** Bauen-Knopf
   *(fertig, Adrian, 23.12.2026)*. Dazu Lärm.
4. Der Trockenplatz. Damit er einen Zweck hat, muss roher Fisch verderben und getrockneter länger halten.
5. Größere und schwerere Teile, die mehrere Förmlinge gemeinsam bewegen.

Jeder Schritt bringt neue Bedienung oder neues Gameplay und braucht deshalb Adrians Test.

## Wie die übrigen Mechaniken dazu passen

Adrian, 23.12.2026: „Jetzt müssen wir gucken, was noch alles mit dazu kommt und ob die restlichen Mechaniken dazu passen.“
Alles hier ist ein Vorschlag, abgeleitet aus dem Stand auf `main`.

| Mechanik heute | Passt sie? | Vorschlag |
|---|---|---|
| Feuer, Kochen, Treffpunkt, Freude | ja | hängen künftig am erkannten Steinkreis statt am `FormPlot` |
| Regen, Wind, Kälte | ja | entscheiden, ob ein Bau trocken und windfest ist |
| Sammeln von Ästen und Feldsteinen | ja | füllt den Baukasten: Man hat nur, was gesammelt wurde. Blätter brauchen eine eigene Ware |
| Bauen mit Wänden, Türen und Böden (ADR 0010) | nein | Werkzeug ausblenden, später entfernen |
| Formen im 0,5-m-Raster (ADR 0025) | nein | ebenso, Adrian wollte kein zweites Raster |
| Lager als markiertes Feld | teils | vorerst behalten; später wirkt ein Dach darüber auf die Haltbarkeit |
| Äcker durch Ziehen | teils | vorerst behalten; später Furchen von Hand (siehe unten) |
| Boote auf Knopfdruck | teils | vorerst behalten; ein Boot könnte später selbst gebastelt werden |
| Tiere | ja | ein gebastelter Zaun hält sie, Förmlinge fangen und füttern sie (Adrian, 23.12.2026) |

## Reihenfolge ab 23.12.2026

Die Punkte 1 bis 7 hat Adrian am 23.12.2026 so vorgegeben, 8 ist ein Vorschlag. Jeder Punkt wird erst von ihm getestet.

1. Förmlinge erkennen und benutzen Feuer, Bett und Trockengestell, und es macht ihnen Freude. *(fertig)*
2. Zaun und Tiere halten. *(fertig, von Adrian am 23.12.2026 freigegeben)* Was die Tiere bringen, ist offen. Vorschlag: zuerst
   Enteneier, die später gut in Schalen passen.
3. Im flachen Wasser bauen: Steg, Anglerplattform, kleine Brücke. *(läuft)*
4. Lehm mit Stroh schließt Lücken in Wänden und macht glatte Böden.
5. Blätter kacheln sich beim Auflegen selbst zu einem Dach. Reisig und Stroh bekommen keine eigenen Teile, damit es nicht
   zu viele werden.
6. Förmlinge laufen auf Gebautem: Stege, Brücken, mehrstöckige Häuser.
7. **Töpfern als erste Warenkette**, sobald das Bauen mit Wänden und Dächern fertig ist.
8. Material wird echt: Der Baukasten zeigt, was im Lager liegt. Danach verschwinden die alten Bauwerkzeuge.

### Töpfern

Adrian, 23.12.2026: Der Spieler baut die Orte, die Förmlinge stellen die Schalen her. Noch nicht bauen, erst wenn Wände und
Dächer fertig sind.

| Schritt | Ort, den der Spieler bastelt | Was die Förmlinge dort tun |
|---|---|---|
| 1. Lehm holen | Lehmplatz am Ufer (siehe unten), ohne ihn gibt es keinen Lehm | Lehm stechen und wegtragen |
| 2. Formen | Töpfertisch: irgendein Tisch mit einem Lehmklumpen obendrauf | Schalen formen |
| 3. Brennen | die Feuerstelle aus dem Steinkreis | Schalen im Feuer brennen |

**Lehmplatz** (Adrian, 23.12.2026: „können wir für den Anfang so nehmen“): eine kleine Grube mit nassem, rotbraunem Lehm.

1. Stelle finden: An manchen Ufern schimmert der Boden rotbraun, dort gibt es Lehm.
2. Rand abstützen: Drei oder vier Stöcke stecken am Wasser in einer Reihe und halten es aus der Grube.
3. Trittfläche: Davor liegen ein paar Stöcke flach. Fehlt sie, geht es auch, aber die Förmlinge stecken ab und zu fest und
   kommen verdreckt zurück.

Das Spiel meldet „✓ Lehmplatz“, und die Grube wird mit der Zeit sichtbar tiefer. Der Angelsteg ragt ins Wasser hinaus, der
Lehmplatz liegt am Ufer.

**Töpfertisch** (Adrian, 23.12.2026): „Man baut sich irgendeine Art von Tisch, und wenn man dann oben 'nen Lehmklumpen
draufpackt, dann ist es 'n Töpfertisch.“ Ob er aus Stein oder Holz ist, entscheidet der Spieler. Erkannt wird nur die
Wirkung: eine ruhende, ungefähr waagrechte Platte in Arbeitshöhe, an die ein Förmling herankommt, und der Klumpen darauf.

Das Prinzip soll sich wiederholen: **Was auf dem Tisch liegt, bestimmt die Arbeit.** Lehm heißt Töpfern, ein Schlagstein
später Werkzeuge, ein Mahlstein Mehl.

- **Erste Waren:** Schalen und Töpfe, Amphoren noch nicht (Adrian, 23.12.2026).
- **Wozu:** Wasser lagern und Milch der Tiere auffangen (Adrian). Ein Milchtier gibt es noch nicht, Vorschlag: Ziegen im
  Gehege.
- **Ohne Aufträge** (Adrian, 23.12.2026): Die Förmlinge sorgen selbst dafür, dass ein paar Schalen und Töpfe da sind, und
  benutzen sie von sich aus. Der Spieler baut nur die Orte. Fehlt einer, zeigt ein Förmling oder sagt, woran es hakt.
- **Übung sieht man:** Die ersten Schalen sind klein, schlecht und hässlich, später werden sie „hübsch und toll und
  großartig“. Wie gut eine Schale wird, hängt am Können des Förmlings, der sie formt.
- **Erkennung:** Lehmplatz und Töpfertisch werden wie die Feuerstelle aus der Lage der Teile erkannt und zurückgemeldet.
- **Namen, die man sofort versteht.** Eine „Stampfkuhle“ gibt es deshalb nicht.

Vorschläge, noch offen:

- Weiterer Nutzen: Suppe kochen, Korn vor Nässe schützen. Bessere Gefäße fassen mehr und halten länger.
- Ob Schalen vor dem Brennen trocknen müssen und zu feucht im Feuer springen.

## Ideen für später

- **Steg oder Anglerplattform** (Adrian, 23.12.2026: „zum Fischefangen sollte man am besten so eine Art Steg- oder
  Anglerplattform ins Wasser bauen können“): Eine waagerechte Fläche über dem Wasser, vom Ufer aus zu erreichen und breit
  genug zum Stehen, wird als Angelplatz erkannt. Von dort fängt ein Förmling Fische ohne Boot, und je weiter draußen, desto mehr. Vorher zu
  klären: Bauen auf Wasserfeldern (Pfähle im Grund) und Förmlinge, die auf Gebautem über Wasser gehen.
- **Auf Gebautem laufen** (Adrian, 23.12.2026: „dass die Firmlinge auch auf den Strukturen laufen können, damit wir
  mehrstöckige Häuser zum Beispiel bauen können oder halt eben Brücken“): nach Gehege und Wasserbau der nächste Schritt.
- **Furchen ziehen wie im Zen-Garten** (Adrian, 22.12.2026): Auf dem Acker zieht der Spieler die Furchen selbst mit der
  Maus durch die Erde. Gemeint ist der echte Acker, kein Ziergarten: dieselbe Handbewegung, aber mit Nutzen. Vorschlag:
  Auch hier zählt die Wirkung. Gesät wird entlang der Furchen, Furchen quer zum Hang halten das Wasser, und schiefe
  Furchen sehen schief aus, wachsen aber trotzdem.

## Offen, von Adrian zu entscheiden

- **Was machen die anderen Förmlinge?** Vorschlag: Du bastelst selbst, sie bringen Material. Hat einer einen Bau
  gesehen, kann er ihn später nachbauen, etwas schief und auf seine Art.
- **Was macht Lärm?** Vorschlag: Tiere, Arbeit am Mahlstein, Schnarchen und starker Wind.
- **Können auch Tiere einen Bau umwerfen?** Dass Wind ihn umkippen kann, ist entschieden.
