# Geruchsfeld mit Wind und Riechen

Phase 4 des Tierplans (`docs/plan-jaeger.md`). Bisher hatte jede Art eine Riechweite (`smell` in `tiere.json`, ADR 0018),
die nichts bewirkte. Jetzt trägt ein Geruchsfeld den Geruch der Tiere mit dem Wind je Feld (ADR 0011), und Tiere
riechen an ihrer Nase. Es gelten die Grundregeln für Verhalten (ADR 0020): Ein Tier reagiert nur auf das, was an seiner
Nase ankommt, seine Vermutung über die Quelle darf falsch sein, und Scheitern steht im Log.

## Feld

- **Kanäle:** einer je Tierart, dazu „Mensch“ (alle Förmlinge) und „Aas“ (Kadaver). Bei 12 Tierarten 14 Kanäle.
- **Zwei Schichten:** Luft und Duftspur am Boden, je `float` je Feld und Kanal, verschränkt gespeichert
  (`feld × Kanäle + kanal`). Auf 192 × 128 Feldern: 24 576 × 14 × 4 Byte = 1,4 MB je Schicht, mit Rechenpuffern
  zusammen etwa 5,5 MB.
- **Einheit:** 1 = was ein Tier mit Körpermasse 1 in einer Spielstunde abgibt. Als Körpermasse dient der Nährwert als
  Beute (`preyNutrition`: Feldmaus 0,3, Hase 0,6, Reh und Wolf 1); keine neue Größe in den Artdaten.

## Quellen

- **Körpergeruch:** jedes lebende Tier, Masse × 1 je Stunde, in die Luft auf seinem Feld.
- **Duftspur:** jeder Schritt legt Masse × 0,3 auf den Boden des verlassenen Felds.
- **Aas:** 3 je Stunde und Hunger-Einheit Kadaver.
- Förmlinge riechen alle gleich („Mensch“). Arten, die Förmlinge jagen (Hase, Reh, Wildschwein, Ente), riechen sie als
  Gefahr, nach derselben Regel wie bei Tieren.

## Transport (`ScentSystem`, alle 20 Ticks, knapp eine Spielstunde)

1. **Boden:** Halbwertszeit 8 Spielstunden; die Hälfte des Verlusts steigt in die Luft.
2. **Ausgleich mit den Nachbarn:** 0,4 je Stunde bei Stille, dazu 0,15 je Stunde und m/s Wind (Böen weiten die Fahne
   quer zum Wind auf etwa drei Felder). Je Durchgang gibt ein Feld höchstens 90 % ab; bei starkem Wind wird in zwei
   Durchgängen gerechnet, damit die Ausbreitung je Spielzeit nicht vom Intervall abhängt (über etwa 10 m/s bleibt die
   Fahne etwas schmaler, wie bei 10 Ticks).
3. **Wind:** Jedes Feld holt sich, was vom Luv her zu ihm treibt: rückwärts um Wind × Zeit, der Wert zwischen den drei
   nächsten Feldmitten gemischt (semi-lagrangesch; stabil, auch wenn der Wind mehrere Felder je Schritt trägt).
   Was in der Zeit abgegeben wurde, liegt danach als Strich von der Quelle ins Lee, sonst stünde die Quelle nach jedem
   Schritt leer und die Fahne zerfiele in Wölkchen.
4. **Zerfall:** Halbwertszeit 1,5 Spielstunden in der Luft. Regen wäscht aus (Halbwertszeit 0,5 h in der Luft, 2 h am
   Boden bei vollem Niederschlag).
5. **Wasser:** löscht die Duftspur am Boden (ein Bach unterbricht die Fährte). Luftgeruch zieht über Wasser weiter, wie
   in echt; der Vorschlag „Wasserfelder schlucken“ ist damit nur für den Boden umgesetzt. Der Kartenrand schluckt.

**Zeitmaß:** Echter Wind trüge Geruch in einer Spielstunde über die ganze Karte. Die Tiere gehen aber nur etwa drei
Felder je Spielstunde. Deshalb ist der Wind auf das Zeitmaß der Tiere umgerechnet: 0,06 Felder je Tick und m/s, also
bei mäßigem Wind (4 m/s am Boden) ein Feld alle vier Ticks, gut doppelt so schnell wie ein gehender Fuchs. Unter
Baumkronen (Faktor 0,2) bleibt die Fahne kurz. Eine Fahne trägt bei 4 m/s etwa 10 Felder, bei 1 m/s etwa 5.

Keine Zufallszahlen, alles je Feld unabhängig und parallel; bitgleich wiederholbar. Der Wind bleibt, wie er ist (keine
Hauptwindrichtung, offener Punkt aus ADR 0011).

## Riechen

- **Nur an der Nase:** eigenes Feld und die sechs Nachbarn. Was weiter weg liegt, wirkt erst, wenn es herantreibt.
- **Schwelle aus der Riechweite:** 0,16 × e^(−Riechweite / 2,9). Abgestimmt an einer Fahne bei 4 m/s: Riechweite 8
  (Fuchs, Marder) riecht ein mittelgroßes Tier etwa 8 Felder im Lee, Riechweite 4 (Hase) etwa 3 Felder, Riechweite 1
  (Waldkauz) praktisch nichts. Die individuelle Streuung der Sinne (±10 %) und `Practice` gelten mit.
- **Vermutete Quelle:** in Richtung des stärksten Nachbarn; ist das eigene Feld am stärksten, gegen den Wind (bei
  Windstille: hier). Entfernung aus der Stärke (schwach = weit), höchstens die Riechweite. Diese Vermutung darf falsch
  sein (Grundregel 2).
- In `Perception` stehen nur `PreyScentField`, `ThreatScentField`, `CarrionScentField` und ihre Stärken.

## Wirkung

Gleiche Regeln für Jäger und Beute, sonst verschiebt sich die Balance nur einseitig.

- **Jäger:** Sieht er keine Beute, wird die Witterung zur vermuteten Position im Kurzzeitgedächtnis (`Sighting` mit
  `Smelled`). Eine frische Sichtung geht vor. Der Jäger geht dorthin (rennt nicht), vor dem gemerkten Jagdort. Kommt
  er an und riecht nichts mehr, verliert er die Spur (Log, wie in Phase 3.1); riecht er weiter, folgt er der nächsten
  Vermutung. Log: „nimmt Witterung auf“.
- **Beute:** gerochene Gefahr wird als Stelle im Kurzzeitgedächtnis gemieden (Flucht wie vor einem eben aus dem Blick
  verlorenen Räuber, mit der Riechweite als Wahrnehmungsweite).
- **Aas:** Fleischfresser ohne Kadaver in Sicht gehen zu gerochenem Aas, mit 70 % der Lust auf gesehenes.

## Konsequenzen

- Neue Zählung `HunterTally.Scents` (neue Witterungen), im Bericht `jaeger` dazu die Suchzeit je Sichtung.
- Förmlinge riechen vorerst nicht (sie bekommen ihre Sinne nach dem Ökosystem, ADR 0018).
- Godot zeigt das Geruchsfeld zuschaltbar (siehe `docs/bildpruefung.md`).

Status: angenommen (Dezember 2026), Werte als Entwurf; abgestimmt wird in Phase 9.
