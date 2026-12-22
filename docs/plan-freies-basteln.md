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
- Wenn etwas misslingt, dann charmant ([Spielvision](spielvision.md)).

Alles ab hier ist ein Vorschlag.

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

Vorschlag, noch nicht bestätigt: Das Spiel prüft nur, was die Konstruktion an einem Platz bewirkt.

| Wirkung am Platz | Kommt von |
|---|---|
| trocken | etwas darüber hält den Regen ab |
| windstill | etwas steht auf der Seite, von der der Wind kommt |
| warm | ein Feuer in der Nähe, wenig Wind |

Unter einer schrägen Fläche schläft man also besser, weil es dort trocken ist, und nicht, weil das Spiel sie als
Windschutz erkannt hat. Fällt sie um, wird der Schläfer nass. Der Schlafplatz bleibt ein Schlafplatz.

## Wie es in die Simulation kommt

- **Beim Basteln** rechnet Godot die Physik. Sie ist nur für die Hände des Spielers da.
- **Beim Verlassen** bekommt `sim/` die ruhende Endlage: je Teil Art, Größe, Material, Ort und Drehung. Das ist eine
  Eingabe des Spielers wie jeder andere Befehl. Dieselben Eingaben ergeben damit weiter denselben Lauf.
- **Plätze und ihre Wirkungen** prüft `sim/`, ohne Godot und mit Tests.
  Regen und Wind gibt es dort schon. Danach steht der Bau fest und kostet keine laufende Physik.
- **Ändert sich etwas**, etwa durch Wegnehmen eines Teils, wird der Bau im Baumodus wieder beweglich.
- Die vorhandene Feuerstelle (`FireSystem`, Kochen, Treffpunkt) hängt sich an den erkannten Platz statt an den `FormPlot`.

## Schritte

1. Steuerung im Bauversuch, bis Adrian sie gut findet. *(läuft)*
2. Das Lagerfeuer wird echt: Endlage in die Simulation, speichern, Teile aus dem Lager, Förmlinge nutzen das Feuer.
3. Mehrere Hexfelder wählen, freies Basteln ohne vorher gewählten Platz. Dazu der Schlafplatz und die Wirkung „trocken“,
   damit sich ein selbst gebautes Dach sofort lohnt.
4. Der Trockenplatz. Neu sind zwei Handgriffe, Einstecken in den Boden und Astgabeln als Teil.
   Damit er einen Zweck hat, muss roher Fisch verderben und getrockneter länger halten.
5. Größere und schwerere Teile, die mehrere Förmlinge gemeinsam bewegen.

Jeder Schritt bringt neue Bedienung oder neues Gameplay und braucht deshalb Adrians Test.

## Offen, von Adrian zu entscheiden

- **Was machen die anderen Förmlinge?** Vorschlag: Du bastelst selbst, sie bringen Material. Hat einer einen Bau
  gesehen, kann er ihn später nachbauen, etwas schief und auf seine Art.
- **Wie halten Stöcke zusammen?** Vorschlag: Erst einstecken und in Astgabeln legen, Binden mit Schnur kommt später.
- **Kann ein fertiger Bau später einstürzen**, etwa durch Sturm oder ein Tier? Vorschlag: Ja, aber erst nach Schritt 3.
