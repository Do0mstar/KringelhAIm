# Plan Freies Basteln: Teile greifen, Plätze vorgeben

Stand 22.12.2026. **Nur Planung.** Gebaut wird erst weiter, wenn Adrian die Steuerung im Bauversuch
(`claude/m1-bauen-physik`) getestet hat. Danach wird daraus eine ADR, die die betroffenen Teile von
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

1. Steuerung im Bauversuch, bis Adrian sie gut findet. *(läuft)*
2. **Schlafplatz und Haus** als Versuch, danach werden Lagerfeuer, Schlafplatz und Haus zusammen echt (Reihenfolge von
   Adrian, 22.12.2026): [Plan Schlafplatz und Haus](plan-schlafplatz-und-haus.md).
3. Mehrere Hexfelder wählen, freies Basteln ohne vorher gewählten Platz. Dazu Lärm.
4. Der Trockenplatz. Damit er einen Zweck hat, muss roher Fisch verderben und getrockneter länger halten.
5. Größere und schwerere Teile, die mehrere Förmlinge gemeinsam bewegen.

Jeder Schritt bringt neue Bedienung oder neues Gameplay und braucht deshalb Adrians Test.

## Ideen für später

- **Zaun und Tiere halten** (Adrian, 23.12.2026: „Vielleicht noch eine Art Zaun und Tiere halten“): Ein geschlossener Kreis
  aus Stöcken über ein oder mehrere Felder wird als Gehege erkannt. Tiere darin können nicht heraus, brauchen Futter und
  Wasser. Vorher zu klären: Frei Gebautes müsste dafür Wege versperren, bisher geht jeder hindurch.
- **Furchen ziehen wie im Zen-Garten** (Adrian, 22.12.2026): Auf dem Acker zieht der Spieler die Furchen selbst mit der
  Maus durch die Erde. Gemeint ist der echte Acker, kein Ziergarten: dieselbe Handbewegung, aber mit Nutzen. Vorschlag:
  Auch hier zählt die Wirkung. Gesät wird entlang der Furchen, Furchen quer zum Hang halten das Wasser, und schiefe
  Furchen sehen schief aus, wachsen aber trotzdem.

## Offen, von Adrian zu entscheiden

- **Was machen die anderen Förmlinge?** Vorschlag: Du bastelst selbst, sie bringen Material. Hat einer einen Bau
  gesehen, kann er ihn später nachbauen, etwas schief und auf seine Art.
- **Wie halten Stöcke zusammen?** Vorschlag: Erst einstecken und in Astgabeln legen, Binden mit Schnur kommt später.
- **Was macht Lärm?** Vorschlag: Tiere, Arbeit am Mahlstein, Schnarchen und starker Wind.
- **Können auch Tiere einen Bau umwerfen?** Dass Wind ihn umkippen kann, ist entschieden.
