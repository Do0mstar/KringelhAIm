# Archiv der Referenzläufe

Immer derselbe Lauf, damit sich später nachvollziehen lässt, welche Änderung welche Folge hatte.

**Wann:** nach jeder größeren Änderung an der Mechanik von Tieren, Pflanzen, Wasser oder Wetter, und nach jeder Änderung
an deren Daten. Erst committen, dann laufen lassen und das Ergebnis als eigenen Commit ablegen.
**Nicht** an Werten nachstellen, weil ein Bestand einbricht: Das Archiv hält fest, was ist. Balancing kommt in Phase 9
([Plan](../../plan-jaeger.md)).

```
dotnet run -c Release --project tools/Kringelheim.Runner -- referenz
```

Ohne Optionen, Dauer etwa 10 Minuten. Enthalten: `lauf` (5 Jahre, Seeds 1–3, 192×128, ohne Zuwanderung), `teststand`
und `jaeger` (2 Jahre, Seeds 1–3). Fehlt das .NET-8-Runtime, vorher `DOTNET_ROLL_FORWARD=Major` setzen.

| Datei | Inhalt |
|---|---|
| `<Datum>-<Commit>.md` | Bericht zum Lesen |
| `…-kopf.csv` | Einstellungen, Prüfsummen der Daten und der Welt, Laufzeit |
| `…-arten.csv` | je Seed und Art: ganzer Lauf, jedes Jahr, jede Jahreszeit mit Bestand, Geburten, Toden nach Ursache |
| `…-pflanzen.csv` | je Seed, Pflanze und Jahreszeit: Bestand, Fraß, Nettozuwachs |

CSV mit Komma getrennt und Dezimalpunkt. `tage_bei_0` zählt Tage ohne ein Tier der Art.

**Lesen:**
- *Raten statt absoluter Zahlen:* Absolute Geburten und Tode hängen vom Bestand ab (mehr Tiere, mehr Tote). Ob eine
  Mechanik das Überleben verbessert, zeigen die Raten je 1.000 Tiertage (Tiertage = Summe der täglichen Bestände).
  Zwei Archive vergleichen: `… -- vergleich --vorher <…-arten.csv> --nachher <…-arten.csv>` (geht auch mit älteren
  Archiven ohne Spalte `tiertage`).
- *Aussterben:* je Art und Seed Jahr und Tag, an dem der Bestand zuerst auf 0 fiel, ab wann er bis zum Ende fehlt und
  wie oft die Art (durch Zuwanderung) wieder auftauchte; CSV `zuerst_ausgestorben_tag`, `endgueltig_ausgestorben_tag`
  (Tag seit Start), `wieder_aufgetaucht`.
- *Kontrollrechnung:* Ende − Anfang = Geburten − Tode + Zuzüge − Abgänge. Geht sie nicht auf, zuerst die Zählung
  prüfen, nicht die Mechanik.
- *Gleiche Weltprüfsumme* wie beim vorigen Eintrag: Die Änderung hat am Verlauf nichts geändert.
- *Andere Daten-Prüfsumme:* `tiere.json`, `pflanzen.json` oder `fische.json` wurden geändert.
- *Laufzeiten* nur auf demselben Rechner vergleichen; die drei Läufe rechnen gleichzeitig.
