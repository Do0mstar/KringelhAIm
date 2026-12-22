# Plan Freies Basteln: Teile greifen, Aufbauten erkennen

Stand 22.12.2026. **Nur Planung.** Gebaut wird erst weiter, wenn Adrian die Steuerung im Bauversuch
(`claude/m1-bauen-physik`) getestet hat. Danach wird daraus eine ADR, die die betroffenen Teile von
[ADR 0023](adr/0023-gebaeude-nach-bauregeln-aus-bloecken.md) und [ADR 0025](adr/0025-formraster-auf-dem-sechseckfeld.md) ablöst.

## Was Adrian möchte

- Der Spieler bastelt im Lauf des Spiels frei vor sich hin. Das Spiel gibt nur grob vor, was zu basteln ist.
- Man wählt die Hexfelder aus und bewegt sich dann in den Baumodus hinein.
- Spezielle Aufbauten erfüllen spezielle Aufgaben. Der Anfang: Ein Steinkreis macht Feuer.
- Kein zweites Raster. Teile werden mit der Maus gegriffen und bleiben mit Physik liegen oder eben nicht.
- Später ist es die Kunst, mit größeren Teilen Schwierigeres zu bauen, ohne dass es einstürzt.
- Wenn etwas misslingt, dann charmant ([Spielvision](spielvision.md)).

Alles ab hier ist ein Vorschlag.

## Ablauf für den Spieler

1. Ein oder mehrere zusammenhängende Hexfelder wählen. Das ist die Baufläche.
2. In den Baumodus gehen. Daneben liegen die Teile bereit, die wirklich vorhanden sind.
3. Frei bauen. Links stehen die Aufbauten, die der Förmling kennt, mit einer groben Beschreibung statt eines Bauplans.
4. Passt das Gebaute zu einem Aufbau, meldet das Spiel ihn: „Das ist eine Feuerstelle.“ Passt es zu nichts, bleibt es
   als Gebasteltes stehen.
5. Den Baumodus verlassen. Der Bau steht so in der Welt, wie er hingelegt wurde.

## Wie das Spiel einen Aufbau erkennt

Geprüft werden Eigenschaften, keine festen Plätze. Wenige Bausteine reichen für viele Aufbauten:

| Baustein | Bedeutung |
|---|---|
| Kreis | Teile liegen rings um eine Mitte, ohne große Lücke |
| Füllung | Bestimmtes Material liegt innerhalb |
| Stütze | Ein Teil steht aufrecht und trägt etwas |
| Querteil | Ein Teil liegt auf zwei Stützen, mit freiem Raum darunter |
| Fläche | Eine ebene Oberseite in einer Mindesthöhe |
| Dach | Der Raum darunter ist von oben bedeckt |
| Ruhe | Alles liegt still und trägt sich selbst |

Beispiele, wie sich daraus Aufbauten ergeben:

| Aufbau | Erkannt an | Aufgabe |
|---|---|---|
| Feuerstelle | Kreis aus Steinen, Füllung aus Holz | Feuer, Wärme, Garen |
| Trockengestell | Querteil auf zwei Stützen, etwas hängt daran | trocknet, was hängt |
| Windschutz | schräges Dach, darunter Platz zum Liegen | trockener Platz |
| Räuchergestell | Trockengestell im Rauch, aber nicht in der Flamme | räuchert, was hängt |

Die ganze Liste mit Erkennungsregel, Wirkung, Feldzahl, Funden und Werkzeugstufen steht in
[Steinzeit-Bauten für Kringelheim](https://claude.ai/artifact/4bgNfZQQCrBJmXJ7h2PR6H). Auch das sind Vorschläge.

- Erfüllt ein Bau zwei Regeln, kann er beides.
- Fällt etwas um, verliert der Bau seine Aufgabe, bis er repariert ist.
- Der Faustkeil ist ein Werkzeug und kein Bau auf einem Feld. Er entsteht später an einem Werkplatz.

## Wie es in die Simulation kommt

- **Beim Basteln** rechnet Godot die Physik. Sie ist nur für die Hände des Spielers da.
- **Beim Verlassen** bekommt `sim/` die ruhende Endlage: je Teil Art, Größe, Material, Ort und Drehung. Das ist eine
  Eingabe des Spielers wie jeder andere Befehl. Dieselben Eingaben ergeben damit weiter denselben Lauf.
- **Erkannt** wird in `sim/`, ohne Godot und mit Tests. Danach steht der Bau fest und kostet keine laufende Physik.
- **Ändert sich etwas**, etwa durch Wegnehmen eines Teils, wird der Bau im Baumodus wieder beweglich.
- Die vorhandene Feuerstelle (`FireSystem`, Kochen, Treffpunkt) hängt sich an den erkannten Aufbau statt an den `FormPlot`.

## Schritte

1. Steuerung im Bauversuch, bis Adrian sie gut findet. *(läuft)*
2. Das Lagerfeuer wird echt: Endlage in die Simulation, speichern, Teile aus dem Lager, Förmlinge nutzen das Feuer.
3. Mehrere Hexfelder wählen, freies Basteln ohne vorher gewählten Aufbau, Erkennung mit den Bausteinen oben.
4. Der zweite Aufbau: das Trockengestell. Neu sind zwei Handgriffe, Einstecken in den Boden und Astgabeln als Teil.
   Damit es einen Zweck hat, muss roher Fisch verderben und getrockneter länger halten.
5. Größere und schwerere Teile, die mehrere Förmlinge gemeinsam bewegen.

Jeder Schritt bringt neue Bedienung oder neues Gameplay und braucht deshalb Adrians Test.

## Offen, von Adrian zu entscheiden

- **Was machen die anderen Förmlinge?** Vorschlag: Du bastelst selbst, sie bringen Material. Hat einer einen Aufbau
  gesehen, kann er ihn später nachbauen, etwas schief und auf seine Art.
- **Wie halten Stöcke zusammen?** Vorschlag: Erst einstecken und in Astgabeln legen, Binden mit Schnur kommt später.
- **Kann ein fertiger Bau später einstürzen**, etwa durch Sturm oder ein Tier? Vorschlag: Ja, aber erst nach Schritt 3.
