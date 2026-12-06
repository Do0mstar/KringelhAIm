# Feedback aus der Testsession (06.12.2026)

Adrian hat eine kurze Runde gespielt (Seed 1337, Bauen mit B, Äcker mit G, Förmlinge).
Hier steht nur das Feedback, am Code wurde noch nichts geändert.

## Bugs

- Keine echten Abstürze oder Fehler gemeldet.

## Bedienung

- **Bauen ist noch fummelig (hohe Priorität, Grundsteuerung).** Man braucht einen Cursor mit Vorschau:
  Linksklick setzt den Startpunkt, beim Ziehen sieht man live, was entsteht, beim Loslassen wird platziert.
  Das gilt für Wände und Böden und soll **eine der Grundsteuerungen des Spiels** werden (vermutlich auch für Äcker und Flächen).
- **Abbrechen** mit Esc (und einer zweiten Taste; „Return“ war gemeint, ob Enter oder Rücktaste ist noch offen).
- **FPS-Anzeige fehlt.** Gewünscht ist eine Anzeige, die sich per Taste ein- und ausschalten lässt.

## Balance

- **Der Waldkauz ist im Spiel auf 1 Tier gefallen.** Das bestätigt den offenen Punkt zu Waldkauz und Baummarder.
  Die Zuwanderung (`MigrationSystem`) hätte Adrian selbst vorgeschlagen; sie ist schon drin, reicht aber nicht.
- **Das Land wird regelmäßig überschwemmt.** Der Bauplatz und die Häuser beim Dorf stehen immer wieder unter Wasser
  (Herbst, Regen). Zu prüfen ist, ob zu viel Wasser stehen bleibt oder der Startplatz zu tief liegt.

## Wünsche

- **Gegen Hochwasser vorgehen können:** Gräben, Dämme, Gelände aufschütten. Außerdem sollen Ankunft und Startplatz
  Überschwemmungsgebiete meiden.
- **Flüsse bilden sich selbst und mäandern** über lange Zeit langsam (Erosion). Das würde zum Wasserabfluss beitragen.
- **Decken automatisch bauen:** Erkennt das Spiel einen geschlossenen Raum, entsteht die Decke von selbst und
  lässt sich danach optisch anpassen. Die Decke zeigt zugleich, dass der Raum erkannt wurde.
  Offen ist noch, ob sie Material kostet und von Förmlingen gebaut wird.
- **Durst gefällt.** Sehr durstige Förmlinge sollen notfalls aus Pfützen trinken und davon krank werden können.
  Das schafft einen Anreiz für sauberes Wasser und Brunnen.
- **Deko platzieren (später):** Linksklick wählt den Ort, Ziehen dreht die Ausrichtung mit Vorschau, Loslassen bestätigt,
  Esc bricht ab.

## Fazit

Adrian wertet den Test als erfolgreich. Die meisten Punkte gehen tief (Wasser, Räume, Krankheit) und brauchen
vor dem Bauen erst eine Entscheidung in ADR bzw. `CONTEXT.md`. Am schnellsten umsetzbar sind die FPS-Anzeige und das Bauen per Ziehen.
