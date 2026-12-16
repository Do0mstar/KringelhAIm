# Grundregeln für Verhalten: nur Wahrgenommenes, fehlbare Erinnerung, nachvollziehbares Scheitern

Adrian hat am 16.12.2026 drei Grundregeln für Kringelheim festgelegt. Anlass waren Fehler aus Phase 3: Ein Jäger
"wusste", dass seine Beute außer Sicht gestorben war, und Artgenossen merkten sich einen Riss, den sie gar nicht sehen
konnten. Die Regeln wörtlich:

1. **Ein Lebewesen darf nur auf Informationen reagieren, die es tatsächlich wahrgenommen oder gelernt hat.**
2. **Erinnerungen dürfen falsch, unvollständig und veraltet sein.**
3. **Verhalten darf scheitern, solange die Ursache nachvollziehbar ist.**

## Folgen für den Code

- **Entscheiden nur aus Wahrnehmung und Gedächtnis.** `Decide` und der `UtilityEvaluator` lesen `Perception` und das
  Gedächtnis des Lebewesens (`Places`, `LastPrey`, `LastThreat`), nicht direkt `World` oder andere `Creature`. Wer etwas
  Neues braucht, ergänzt `Perceive` (oder eine Abfrage nach denselben Regeln, `CreatureSystem.Perceives`).
- **Wahrnehmen nach einer Regel.** Sichtweite nach Licht, Kegel um die Blickrichtung, Deckung dazwischen, Gehör rundum
  für Bewegtes (ADR 0018). Auch Ereignisse wie ein Riss oder eine trockene Trinkstelle gelten nur, wenn das Lebewesen sie
  nach diesen Regeln wahrnimmt, nicht schon, weil sie "in Sichtweite" liegen.
- **Erinnerungen sind Momentaufnahmen.** Ein `Sighting` hält Feld, Herkunft und Zeit fest, keinen Verweis auf das Tier.
  Was danach mit dem Tier geschieht, erfährt der Beobachter erst, wenn er es wieder wahrnimmt oder am Ort nichts findet.
  Gemerkte Orte veralten (Futter wächst nach, Jagdorte verlieren an Wert) und werden erst beim Hinsehen korrigiert.
- **Scheitern ist erlaubt und wird protokolliert.** Ein Jäger, der zur vermuteten Stelle läuft und dort nichts findet,
  verliert die Spur; das steht im Ereignis-Log (`LogTopic.Tiere`, nur hinter `Log.On`). Neue Fehlschläge mit Grund ins Log.
- **Auswertung darf alles wissen.** Messcode (`Auswertung`, `StepsToWater`, Zähler) liest den echten Weltzustand; er
  entscheidet aber nichts für ein Lebewesen.

## Beispiele aus Phase 3.1

- Kurzzeitgedächtnis: vorher `LastPrey.Who is { Alive: true }` (Tod außer Sicht bekannt), jetzt nur Feld, Richtung, Zeit;
  der Jäger geht hin und vergisst die Spur dort.
- Gefahrenorte: vorher jeder Artgenosse in Sichtweite, jetzt nur, wer den Riss sieht oder hört (`Perceives`, laut).
- Trinkstellen: vorher vergessen, sobald eine trockene in Sichtweite lag, jetzt nur, wenn sie wirklich gesehen wird.
- Rennen: nur bei einer frischen Spur, nicht zu einem gemerkten Jagdort, der zufällig auf der Vermutung liegt.

## Noch nicht nach Regel 1 (offene Punkte)

Siehe `docs/offene-punkte.md`, Abschnitt Phase 3.1: Vorrat und Gedränge ringsum ohne Sicht, Verfolgung bis zur nächsten
Entscheidung am echten Standort, innere Zustände des Partners bei der Paarung, Förmlinge.
