# Plan Schlafplatz und Haus

Stand 22.12.2026. Adrian: „Das Lagerfeuer ist ja schon mal ein stabiler Anfang. Als nächstes sollten wir dann wirklich
uns mit der Konstruktion von einem Schlafplatz und einem Haus beschäftigen.“ Grundlage ist der
[Plan Freies Basteln](plan-freies-basteln.md): Der Schlafplatz ist vorgegeben, das Haus drumherum ist frei, und bewertet
wird nur die Wirkung. Der Versuch ist seit 23.12.2026 auf `main`. Was nicht als Adrians Vorgabe markiert ist, ist
ein Vorschlag.

## Woran man merkt, dass es gelungen ist

Du legst ein Bett aus Laub und baust etwas darüber. Nachts regnet und windet es. Dein Förmling schläft trocken, oder
er sagt „Hier zieht es“, und du siehst, wo die Lücke ist. War es zu wackelig, liegt das Dach am Morgen auf ihm.

## Maßstab

Ein Feld ist etwa 3 m breit, ein Förmling etwa 1 m groß. Bett und kleines Haus passen damit auf **ein** Feld. Innen
reichen etwa 1,3 m Höhe. Wer größer bauen will, wählt mehrere zusammenhängende Felder.

## Teile

**Baukasten** (Adrian, 23.12.2026): Links steht je Teilart ein Feld, daraus zieht man die Teile auf die Baufläche. Es sind
wenige Bauteile, die überall wieder vorkommen. Kommen durch neue Plätze neue Waren dazu, erweitert sich der Baukasten,
und größere, bessere Gebäude werden möglich. Einen Forschungsbaum gibt es dafür nicht (ADR 0023): Man hat, was man
herstellen kann. Jedes Teil hat mehrere Aufgaben:

| Teil | Maß | Am Boden | Am Bau |
|---|---|---|---|
| Stein | wie beim Lagerfeuer | Feuerkreis, flach als Unterlage | beschweren, Wand unten abdichten |
| Stock | kurz, etwa 1,2 m | Brennholz, Einfassung | Seiten, Verstrebung |
| Ast | lang, 2 bis 2,6 m, leicht krumm, mit V-Gabel und Abgängen, jeder anders | – | Pfosten, First, Sparren |
| Blätter | weiches Bündel, etwa 50 cm; steht auch für Gras, Farn, Reisig und Stroh | Bett | Dach decken, kachelt sich selbst *(geplant)* |
| Lehm mit Stroh *(geplant)* | wird aufgestrichen | glatter Boden | Lücken in Wänden schließen |

Jedes Teil verhält sich anders: Blätter fliegen ohne Gewicht darauf davon, Lehm hält fest und dichtet. Schilf und Reisig
bekommen kein eigenes Teil (Adrian, 23.12.2026: „sonst wird's mit den Teilen zu viel“). Später kommt vielleicht Fell dazu.
Die Funde dazu stehen in
[Steinzeit-Bauten für Kringelheim](https://claude.ai/artifact/4bgNfZQQCrBJmXJ7h2PR6H): Laub, Gras, Farn, Rinde, Lehm und
Astgabeln sind gut belegt, Schilf als Dach ist unsicher.

Ein kleines Haus soll mit etwa 25 bis 40 Teilen gelingen. Mehr wird mühsam, und genau das muss der Versuch zeigen.
Später kommt das Material aus dem Lager, im Versuch ist der Baukasten unbegrenzt.

## Wie Wände und Dach halten

1. **Eingraben.** Den Ast über den Boden halten und die Leertaste drücken, dann gräbt sich das untere Ende ein, auch mit
   der Gabel nach unten. Danach stellt das Mausrad die Tiefe nach und das Ziehen mit der Maus die Richtung. Je tiefer,
   desto fester. (Einstecken nur mit dem Mausrad war Adrian zu fummelig.)
2. **Auflegen.** Ein Ast liegt sicher in der Gabel eines anderen. Quer gehalten zieht es ihn leicht hinein.
3. **Anlehnen.** Schräge Stangen halten durch ihr Gewicht und Reibung, wenn sie unten nicht wegrutschen.
4. **Decken.** Blätter legen sich auf den Dachstangen wie Schindeln zusammen und wachsen zu einer Fläche *(geplant)*.
   Im Sturm brauchen sie etwas, das sie festhält.
5. **Beschweren.** Steine halten unten die Stangen und oben Blätter fest.
6. **Binden.** Einen Ast an einen anderen halten und die Leertaste drücken, dann hält Bast beide zusammen. Die Bindung
   gibt etwas nach und reißt bei zu viel Last. Rechtsklick löst sie.

## Was bewertet wird

| Frage | Prüfung vom Schlafplatz aus | Folge |
|---|---|---|
| Ist es trocken? | Anteil der Strahlen nach oben, die auf Dach treffen | Nässe weckt und kühlt aus |
| Zieht es? | Lücken ringsum, zur Windseite zählen sie mehr | Kälte kostet mehr Hunger, schlechter Schlaf |
| Kommt man hinein? | eine Lücke, durch die ein Förmling passt | sonst kann er dort nicht schlafen |
| Hält es dem Wind stand? | Windprobe, siehe unten | bei stärkerem Wind fällt es um |
| Ist es laut? | Quellen in der Nähe, gedämpft durch Wände | später |

Der Eingang ist die gewollte Lücke: Wer ihn vom Wind wegdreht, hat es gemütlich. Rundum dicht ist also nicht das Ziel.
Heute hat der Ort beim Schlafen noch keine Wirkung. Kälte kostet schon Hunger, daran lässt sich „zieht“ anschließen.

**Windprobe:** Ein Knopf im Baumodus lässt es kräftig pusten, stufenweise bis zum Sturm. Man sieht sofort, was wackelt.
Beim Verlassen läuft die Probe einmal unsichtbar mit, und gespeichert wird, bei welcher Windstärke der Bau fällt. Die
Simulation vergleicht später nur diesen Wert mit dem Wetter. So bleibt ein gespeicherter Lauf wiederholbar, und
fertige Häuser kosten keine Physik.

**Regenprobe:** Ebenso per Knopf. Wo Tropfen am Bett ankommen, wird es dunkel. Zugluft zeigen Striche durch die Lücken.

## Sicht und Bedienung

- Ein Dach verdeckt das Innere. Teile zwischen Kamera und Mauszeiger werden durchscheinend, sobald man innen arbeitet.
- Q und E drehen die Kamera wie bisher.
- Fällt etwas um, bleibt alles liegen und man baut weiter. „Letztes Teil zurück“ gibt es nur für das zuletzt gelegte.

## Schritte

Jeder Schritt ist ein eigener Versuch, den Adrian testet, bevor der nächste darauf aufbaut.

1. **Eingraben und auflegen:** Baukasten, Äste, Leertaste. *(fertig, 23.12.2026)* Frage: Bekommt man leicht ein stabiles
   Gerüst hin, und fällt ein schlechtes lustig um?
2. **Bett und Dach:** Blätter, Regen- und Windprobe *(fertig)*, selbst kachelndes Dach, Lehm
   für Wände, Anzeige „trocken“ und „zieht“ *(offen)*.
3. **Es wird echt:** Feuerstelle, Schlafplatz und Haus kommen mit ihrer Endlage in die Simulation, werden gespeichert und
   kosten Material. Der Förmling schläft dort, wird nass oder nicht, und Wind kann das Haus umwerfen.
4. **Andere Förmlinge:** Sie bringen Material und suchen sich trockene Schlafplätze.

## Risiken

- **Zu viele Teile.** Gegenmittel: Reihen mit einem Zug weiterziehen, Blätter wachsen zu einer Dachfläche zusammen.
- **Gestapelte Stangen zittern.** Eingesteckte und ruhende Teile werden festgehalten, bis sie jemand anstößt.
- **Verdecktes Innere.** Wird in Schritt 1 gleich mit geprüft, sonst ist Schritt 2 nicht spielbar.
