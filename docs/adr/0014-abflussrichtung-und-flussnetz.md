# Abflussrichtung je Feld, Flussnetz aus dem Weltbau, langsame Erosion im Spiel

Wasser floss bisher nur zum Nachbarn mit tieferer Wasseroberfläche (Schicht + Wasser). Schichten sind ganze Meter
(ADR 0010, 0013), das Tiefland liegt großflächig auf derselben Schicht. Regen fällt überall gleich, also gab es dort
kein Gefälle: Das Wasser blieb stehen, bis es verdunstete oder versickerte, und die Erosion trug auf Ebenen nichts ab.
Flüsse, die sich selbst bilden, waren damit nicht möglich (Wunsch aus der Testsession, `docs/offene-punkte.md`).

## Festlegungen

- **Feinhöhe:** Jedes Feld kennt seine Lage innerhalb der Schicht im rohen Höhenverlauf (`TerrainGrid.Relief`, 0..1).
  Sie bleibt, wenn sich die Schicht ändert.
- **Abflussrichtung** (`TerrainGrid.Drainage`, `DrainageMap`): je Landfeld ein Nachbar, in den das Wasser abfließt.
  Gerechnet per Priority-Flood von den Ausgängen (Meer und Kartenrand) aus, geordnet nach Schicht und Feinhöhe.
  Wo eine Ebene keinen Abfluss hätte, wird die Feinhöhe um 3–6 mm je Feld zum Ausgang hin angehoben (+ε-Füllung),
  die Größe dieses Schritts legt ein fester Zufall aus dem Seed fest. Echte Senken (unter der Stauschicht) bleiben
  ohne Feinhöhe und füllen sich weiter zu Teichen, bis sie über ihren tiefsten Rand laufen.
  Nach jeder Geländeänderung (Erosion, Terraforming) wird die Karte beim nächsten Zugriff ganz neu gerechnet; das
  kostet wenige Millisekunden und kommt selten vor. Nur betroffene Felder neu zu rechnen lohnt sich erst, wenn
  Terraforming häufig wird.
- **Wasser** sieht die Feinhöhe als Teil der Oberfläche (Schicht + Feinhöhe + Wasser). Dadurch fließt es auch auf
  Ebenen ab. Ein Vektor je Feld wäre möglich, die Richtung ergibt sich aber schon aus den Nachbarn; eine Zahl je Feld
  passt zum bestehenden Fluss zwischen Nachbarn und bleibt bei Geländeänderungen stimmig.
- **Abfluss je Feld** (`EcologyState.Discharge`, m je Tag, gleitend über 5 Tage). Ab 0,5 m je Tag gilt ein Feld als
  **Bach**; Bäche werden auch mit dünnem Wasser gezeichnet.
- **Flussnetz aus dem Weltbau** (`RiverCarver`): Zuerst werden alle Mulden bis zu ihrem Überlauf aufgefüllt. Wo das
  Einzugsgebiet eines Felds mindestens 40 Felder umfasst, liegt ein Bachbett eine Schicht unter dem Gelände, vom
  Ursprung bis zur Mündung nie wieder ansteigend. Boden und Grundwasser im Bett sind zu Beginn satt. Die Quellen liegen
  zuerst an Ursprüngen im Hügelland und Gebirge (Höhe über 0,15).
- **Uferkante:** Im Küstentiefland kann das Bett nicht tiefer als das Land liegen (darunter ist Meer). Aus einem
  Bachfeld fließt Wasser deshalb seitlich aufs Ufer erst, wenn es 0,3 m über dem Bett steht
  (`HydrologySystem.BankHeight`); sonst bleibt es im Bach. Bei Starkregen tritt der Bach über die Ufer.
- **Teiche liegen im Bachlauf** (`HydrologySystem.DigPonds`): als kleine Seen auf ebenen Stücken des Betts, durch die
  der Bach fließt. Einzelne Mulden abseits der Bäche wirkten im Spiel wie Pfützen; sie entstehen nur noch, wenn eine
  Welt keinen passenden Bachlauf hat.
  Echte Flüsse brauchen Jahrhunderte, der Vorlauf nur zwei Jahre; deshalb schneidet der Weltbau das Netz vorab ein.
- **Grundwasser** fließt unterirdisch der Abflussrichtung nach (3 % je Tag wie bisher) statt die Welt zu verlassen.
  Ist der Speicher darunter voll, tritt der Überschuss als Oberflächenwasser aus. So führen Bäche auch zwischen
  Regentagen Wasser. Am Meer und am Kartenrand verlässt es die Welt.
- **Erosion im Spiel** rechnet mit der Feinhöhe (Schicht + Feinhöhe + bisheriger Abtrag). Abfließendes Wasser kann
  Erde tragen, je mehr Abfluss und Gefälle, desto mehr; trägt es weniger, gräbt es sich ein, trägt es mehr, lagert es
  ab (Bachmündung in Ebene oder Teich). Die Raten bleiben langsam; das Gelände wird nicht in wenigen Jahren umgepflügt.

## Konsequenzen

- Ebenen und Hänge geben ihr Wasser nach Regen ab, es sammelt sich in Bächen. Teiche und Senken bleiben nass.
- Nach starkem Regen kommt das Wasser schneller im Tiefland an, die Hochwasserspitzen dort sind höher als vorher.
  Der Fluss zwischen Nachbarn bringt es zu langsam zum Meer; schnellerer Transport in Bächen ist der nächste Schritt.
- Trinkstellen liegen jetzt vor allem an Bächen, die dauerhaft Wasser führen.
- Das Tiefland bekommt von oben mehr Grundwasser. Messung: `docs/messungen/2026-12-09-fluesse.md`.
- Offen: schnellerer Transport in Bächen, Mäander und Ufererosion (seitlicher Abtrag), breitere Flüsse bei großem Einzugsgebiet, Bachbett im
  Küstentiefland (Schicht 1 kann nicht tiefer, dort ist das Bett nur eine nasse Linie).
