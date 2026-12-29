# Frei Gebautes: Das Spiel erkennt Plätze, die Förmlinge benutzen sie

Entschieden am 23.12.2026 nach Adrians Vorgabe („wenn man Steine in einem Kreis anlegt, dass die Förmlinge automatisch damit
Feuer machen können, wenn es Sinn macht … und dass es von dem Spiel als das erkannt wurde“; „dass wir nur noch einen
Bauen-Button haben“). Umgesetzt auf einem eigenen Branch, gültig mit Adrians Test-OK. Löst die Bauregeln aus
[ADR 0023](0023-gebaeude-nach-bauregeln-aus-bloecken.md) und das Formraster aus
[ADR 0025](0025-formraster-auf-dem-sechseckfeld.md) ab; ihr Code liegt seit 24.12.2026 in [archiv/altes-lagerfeuer](../../archiv/altes-lagerfeuer/README.md).

## Entscheidung

- **Ein Werkzeug „Bauen“ (B).** Feld wählen, mit allen Teilen frei bauen, „Fertig“. Kein vorher gewählter Gebäudetyp.
  Mehrere Plätze auf einem Feld sind erlaubt. Ein Klick mit „Bauen“ auf etwas Gebautes baut dort weiter.
- **Teile statt Raster.** Beim Bauen rechnet Godot die Physik. Bei „Fertig“ bekommt `sim/` die ruhende Endlage
  (`CraftSite` aus `CraftPart`, Meter ab der Mitte des Startfelds). Das ist eine Eingabe des Spielers wie jeder Befehl.
- **Plätze erkennt `sim/`** (`SpotFinder`), als reine Funktion der Teile, ohne Zufall, mit Tests. Großzügig: Was
  funktioniert, gilt.

  | Platz | Erkannt an | Förmlinge |
  |---|---|---|
  | Feuerstelle | mindestens 5 Steine am Boden rings um eine freie Mitte (Halbmesser 0,3 bis 1,3 m), keine Lücke über 115°, kein Laub daran | machen Feuer, wenn es kalt oder Abend ist, legen nach |
  | Bett | Laub liegt auf einer Liegefläche, so lang wie ein Förmling, im Mittel etwa 12 cm hoch | schlafen darin, erholen sich schneller |
  | Doppelbett | dasselbe, etwa 1 m breit (oder zwei Lager dicht nebeneinander) | zu zweit darin schlafen |
  | Trockengestell | Stange höchstens 20° schief, 0,4 bis 1,7 m hoch, auf zwei Stützen, darunter frei | hängen rohen Fisch auf, nach einem Tag ist er trocken |

- **Alles andere ist kein Bautyp.** Dach und Wand wirken nur über das, was sie am Platz tun: Überdachung (`Cover`) und
  Windschutz in 16 Richtungen (`Shelter`). Ein nasses oder zugiges Bett erholt schlechter, im Regen trocknet nichts.
- **Rückmeldung:** Schild und Ring am Boden, sobald alles ruht; auf der Tafel steht, was fast einer ist und was fehlt;
  Chronik, Infofenster und Gedankenblasen sagen es in der Welt.
- **Förmlinge benutzen nur, was sie gesehen haben** ([ADR 0020](0020-grundregeln-fuer-verhalten.md)): Wer vorbeikommt,
  merkt sich den Platz. Ist er weg, merkt man das erst dort.
- **Zaun und Gehege** (Adrian, 23.12.2026: „wenn man ein Zaungehege gemacht hat, dann sollen die auch Nutztiere fangen und
  da reinpacken“): Ein Zaun ist kein Bauteil, sondern alles, was 0,3 bis 0,7 m über dem Boden im Weg ist. Auf einem 10-cm-Raster
  wird gesucht, was vom Rand aus nicht erreichbar ist; Lücken bis 45 cm gelten als zu, bis 1,2 m als „fast“ mit Hinweis auf
  die Stelle. Ab 2,5 m², eine Hütte mit Dach zählt nicht. Förmlinge brauchen kein Tor, sie quetschen sich durch.
  Wer ein Gehege mit Platz kennt und ein Nutztier sieht, fängt es, führt es hinein und füllt den Trog. Der Trog steht
  vereinfacht für Wasser und Grünzeug und verbraucht keine Ware. Im Gehege entscheidet ein Tier nicht selbst.
  Liegt die Mitte eines Felds im Zaun, kommt kein Tier von außen hinein (Flieger schon). Vorerst nur Arten, die es schon gibt.
- **Benutzen macht Spaß** (Adrian, 23.12.2026: „sollen sie Spaß dran haben … dann soll sich das auch irgendwie auf die Werte
  auswirken“). Kein neuer Wert, sondern die vorhandene Freude (`Foermling.Joy`): Entdecken, Feuermachen, Fischaufhängen, ein
  gutes Bett und gutes Essen heben sie, ein nasses oder zugiges Bett senkt sie. Volle Freude heißt 50 % mehr Lust auf
  Arbeit, 25 % schnelleres Arbeiten und Sammeln, 25 % langsameres Ermüden. Wie es an einem Platz war, merkt sich jeder
  selbst (`KnownSpot.Fun`) und geht zu Gutem lieber und bis zu 4 Felder weiter.
- **Körpergröße 0,8 m** statt 1,26 m (`Foermling.BodyHeight`, eine Zahl). Die Liegefläche richtet sich danach.
- **Knete:** Unter niedrigen Stangen ducken sich Förmlinge breit, zwischen engen werden sie schmal und lang (Volumen
  bleibt) und federn zurück. Nur Darstellung; frei Gebautes versperrt keinen Weg.

## Folgen

- „Fertig“ lässt immer alles stehen, es gibt kein Verwerfen; „Alles wegräumen“ und dann „Fertig“ reißt ab.
- Die Körper bleiben eingefroren im Physikraum, damit beim Weiterbauen nichts verrutscht.
- Stöcke im Ring sind Brennholz und beim ersten Feuer verbraucht (3 Äste je Stock).
- Wind wirft Fertiges noch nicht um, Teile kosten noch nichts (`docs/offene-punkte.md`).
