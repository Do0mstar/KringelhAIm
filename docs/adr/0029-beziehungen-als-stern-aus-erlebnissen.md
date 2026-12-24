# Beziehungen als Stern aus Erlebnissen

Entschieden am 23.12.2026 nach Adrians Beziehungsstern ([docs/beziehungsstern.md](../beziehungsstern.md)). Die Schritte
stehen in [docs/plan-beziehungen.md](../plan-beziehungen.md). Baut auf ADR 0020 und 0028 auf; umgesetzt sind bisher die
Schritte 0 bis 3, sie gelten mit Adrians Test-OK.

## Entscheidung

- **Sechs Empfindungen statt eines Werts:** Romantik, Zuneigung, Vertrauen, Verbundenheit, Fürsorge und Respekt, je 0 bis
  100 und je Richtung für sich. Groll und andere Zustände kommen mit einem Anlass dazu.
- **Nur Erlebnisse ändern sie.** Jedes hat Person, Grund, Stärke und Zeitpunkt und verblasst. Es gibt keinen Zufallswurf
  „Freundschaft +1“: Was jemand fühlt, lässt sich immer mit einem Satz begründen.
- **Nur wer es mitbekommt, erlebt es** (ADR 0020). Schlafende und Träumende verpassen, was sie nicht selbst betrifft.
- **Chemie** ist fest je Paar und verschiebt nur den Start der Zuneigung.
- **Worte und Bilder statt Zahlen:** Haltung, Blick und Bildblase zeigen es zuerst, das Infofenster nennt den Grund. Zahlen
  stehen nur in der Entwickleransicht.

## Sitzen, Blick und Traum (Schritt 1)

- **Der Sitzplatz ist eine Nummer** am Förmling (`Foermling.Seat`), die Lage rechnet `FireSeats` aus dem Feuer: sechs Plätze
  in der ersten Reihe, zehn dahinter. Für Wege und Wärme zählt weiter nur das Feld.
- **Das Blickziel steht in der Simulation** (`Foermling.Gaze`), weil es später entscheidet, wer etwas mitbekommt. Augen und
  Drehung macht die Darstellung.
- **Eigener Zufallsstrom.** Sitzen und Schauen ändern noch keine Entscheidung, bestehende Läufe bleiben bitgleich.

## Erlebnisse und Vermutungen (Schritt 2)

- **Melden und verteilen:** Wer etwas geschehen lässt, meldet einmal eine Begegnung (`SocialState.Report`). Das `SocialSystem`
  verteilt sie direkt nach den Lebewesen an alle, die sie mitbekommen.
- **Wirkung als Daten:** `erlebnisse.json` und `vorlieben.json` enthalten alle Stärken, Halbwertszeiten und Vorlieben.
- **Wiederholung zählt weniger,** solange Gleiches noch nachwirkt. Höchstens zwölf Erlebnisse je Person bleiben im Gedächtnis.
- **Vermutung ist ein eigener Stern** (`Foermling.Guesses`), gespeist nur aus Gesehenem. Ohne Anhaltspunkt ist eine
  Empfindung unbekannt, nicht null.
- **Folgen** haben die Beziehungen in Schritt 2 noch keine.

## Gespräche (Schritt 3)

- **Kein eigener Eintrag in der Nutzenbewertung:** Ein Gespräch (`Talk`) liegt über „sitzt am Feuer“ oder „zieht umher“. Not,
  Müdigkeit und Arbeit gehen dadurch von selbst vor; es endet dann ohne Folgen.
- **Beide Seiten entscheiden** nach eigenen Gefühlen und Bedürfnissen. Jedes Nein und jeder Ausgang hat im Log einen Grund.
- **Der Ausgang** folgt aus Chemie, Zuneigung und Einigkeit über das Thema, dazu etwas Zufall aus einem eigenen Strom.

## Verworfen

- **Ein Wert je Paar** (erster Entwurf, wie RimWorld): Er kann „den Bruder nicht ausstehen und ihm trotzdem helfen“ nicht
  abbilden.
- **Eigene Felder für Sitzplätze:** Ein Feld ist 3 m breit, die ganze Runde passt um ein Feuer.
