# Archiv: Altes Lagerfeuer (Formen, Bauraum, Bauregeln)

Aus dem Spiel genommen am 24.12.2026 auf Adrians Wunsch: „nicht löschen sondern archivieren oder so. vllt brauchen wir den
quellcode für was anderes“. Abgelöst durch die frei gebaute Feuerstelle ([ADR 0026](../../docs/adr/0026-frei-gebautes-erkennen.md)).
Nichts hier wird gebaut oder getestet.

Letzter Stand, in dem alles lief: Commit `7b485af` auf `main`. Ansehen: `git show 7b485af:<pfad>` oder
`git worktree add ../alt 7b485af`, dann mit `--lichtung --formen` oder `--lichtung --bauablauf=19` starten.

## Was es konnte

- Ziehen von Quader, Zylinder und Kugel im 0,5-m-Raster eines Felds, mit Vorschau, Statik und Rückgängig ([ADR 0025](../../docs/adr/0025-formraster-auf-dem-sechseckfeld.md)).
- Gebäudetypen als Daten mit Bauregeln und Regelliste ([ADR 0023](../../docs/adr/0023-gebaeude-nach-bauregeln-aus-bloecken.md)).
- Förmlinge bauen einen geplanten Bau Block für Block mit Material aus Lager und Natur.

## Dateien

Ganz herausgenommen (vollständig, Pfad im Spiel in Klammern):

| Datei | Inhalt |
|---|---|
| `sim/FormGrid.cs`, `FormBlock.cs`, `FormPlot.cs` (`Bauen/`) | Raster, Block, Bauraum mit Statik |
| `sim/FormPick.cs` (`Bauen/`) | Zielen mit der Maus durch das Raster |
| `sim/BuildingType.cs`, `gebaeudetypen.json` (`Bauen/`, `Daten/`) | Gebäudetypen und Bauregeln |
| `sim/BuildingState.Formen.cs` (`Bauen/`) | Bauräume anlegen, entfernen, fertigstellen |
| `sim/CreatureSystem.Formen.cs` (`Lebewesen/`) | Förmlinge bauen die Blöcke |
| `game/Observer.Formen.cs`, `Observer.Bauablauf.cs`, `FormView.cs` | Bedienung, Prüfablauf, Darstellung |
| `tests/FormTests.cs`, `FormPickTests.cs`, `FeuerstelleTests.cs` | Tests dazu |

Im Spiel geblieben, aber gekürzt; hier der Stand davor zum Nachschlagen: `sim/FireSystem.cs`, `sim/materialien.json`
(Gewicht und Güter je Zelle, Feldstein und Äste als Baumaterial), `game/Observer.Gebaeude.cs` (Regelliste, „Fertig planen“),
`ui/ToolState.cs`, `ui/ToolBar.cs`, `ui/ToolBar.tscn` (Unterleiste Formen), `tests/FeuerTests.cs`.
Kleinere Stellen (Arbeitswahl in `CreatureSystem.Foermlinge.cs`, Gedanken in `Thoughts.cs`, `Lichtung.PlanFireplace`)
stehen im selben Commit.

## Begriffe

**Gebäude**:
Ein vom Spieler aus Blöcken gebauter Bau, der alle Bauregeln seines Gebäudetyps erfüllt; erst dann nimmt er seine Arbeit auf ([ADR 0023](../../docs/adr/0023-gebaeude-nach-bauregeln-aus-bloecken.md)).
_Vermeiden_: Building, Fertiggebäude, Haus (für jeden Bau)

**Gebäudetyp**:
Die Vorlage für eine Art Gebäude (etwa Windschutz, Hütte, Räuchergestell) mit Bauraum, Pflichtformen, Mindest- und Höchstvolumen und Rezept; als Daten. Baubar, wenn der Förmling ihn kennt.
_Vermeiden_: Bauplan (das ist ein einzelner geplanter Block), Blueprint, Gebäudeklasse

**Bauregel**:
Eine Bedingung eines Gebäudetyps, die der Bau erfüllen muss: Größe in Feldern, Pflichtformen, Mindest- und Höchstvolumen, später etwa Tür oder Dach.
_Vermeiden_: Anforderung, Constraint, Check

**Bauraum**:
Der feste Kasten, in dem ein Gebäude gebaut wird: eine Grundstücksform aus ganzen Feldern plus eine Höchsthöhe.
_Vermeiden_: Baugrenze, Bounding Box, Bauplatz (das alte Bauraster)

**Grundstück**:
Die Felder unter einem Bauraum; für Wasser, Wege und Tiere gelten sie als belegt.
_Vermeiden_: Parzelle, Bauplatz, Footprint

**Block**:
Ein Bauelement aus einer Grundform (Würfel, Halbwürfel, Keil, Zylinder, Kugel, Kegel) und einem Material, im 0,5-m-Raster auf die gewünschte Größe gezogen; das Material gibt Gewicht, Festigkeit, Wärme und Kosten, und der Block kann kippen.
_Vermeiden_: Voxel, Brick, Bauteil (alt)

**Formraster**:
Das 0,5-m-Raster, in dem Blöcke gezogen werden: Würfel mit 0,5 m Kante, an der Mitte des Bauraum-Felds aufgehängt und an der Welt ausgerichtet, 32 Zellen je Feld ([ADR 0025](../../docs/adr/0025-formraster-auf-dem-sechseckfeld.md)).
_Vermeiden_: Bauraster (das alte, gedrehte Raster der Bauplätze), Voxelgitter

**Pflichtform**:
Eine Form mit Funktion, die ein Gebäudetyp verlangt, etwa Feuerstelle, Schlafplatz oder Schornstein in der Schmiede.
_Vermeiden_: Möbel (alt), Funktionsobjekt

**Deko-Block**:
Ein Block ohne Funktion, der ein Gebäude schmückt.
_Vermeiden_: Verzierung, Cosmetic

## Schalter

| Schalter | Wirkung |
|---|---|
| `--formen` | Baumodus (ADR 0025) mit einer Feuerstelle in Planung neben der Spielfigur: Steinring, Regelliste und eine laufende Vorschau (Zylinder aus Ästen als Brennholz); am besten mit `--lichtung` |
| `--bauablauf=N` | mit `--lichtung`: spielt den Bauablauf im Baumodus mit gespielten Mausereignissen bis Schritt N (1 Vorschau vor dem Klick, 2–9 Ring, 10 Brennholz, 11 auf einen Stein zielen, 12 stapeln, 13 zu hoch, 14 Klick abgelehnt, 15 Entfernen-Markierung, 16 Rechtsklick, 17 Strg+Z, 18 Rechtsklick, 19 Fertig planen) |

## Offene Punkte von damals

**M1 Schritt 2, Formen ziehen (21.12.2026, Branch `claude/m1-formen`, [ADR 0025](../../docs/adr/0025-formraster-auf-dem-sechseckfeld.md)):**
Bauräume (`FormPlot`) je Feld mit Quader, Zylinder und Kugel im 0,5-m-Raster, Statik, Werkzeug Formen (T),
Schalter `--formen`. Offen:
- Bauräume werden nicht gespeichert (wie alles, es gibt noch keinen Spielstand); Entf nimmt einen leeren Bauraum zurück.
- Ein Bauraum ist genau ein Feld; Formen über mehrere Felder und Hänge (Feld unter dem Bauraum ist schief) fehlen.
- Statik nur als Schwerpunkt über der Auflage, ohne Festigkeit des Materials: Eine lange dünne Säule hält alles,
  was mittig darauf liegt.
- ~~Das Raster liegt mit abgeschalteter Tiefenprüfung über allem~~ (erledigt im Baumodus-Umbau 22.12.2026).

**M1 Schritt 3, Gebäudetyp Feuerstelle (21.12.2026, Branch `claude/m1-feuerstelle`):** `gebaeudetypen.json` mit
Bauregeln (Steinring aus mindestens 5 Feldsteinen um eine freie Mitte, Brennholz im Ring, 0,5 bis 3 m³, alles steht),
Knopf „Feuerstelle“ in der Werkzeugleiste, Regelliste mit „Fertig planen“ im Baumodus, Förmlinge bauen Block für Block
mit Material aus Lager und Natur; Schalter `--feuerstelle`, Runner `feuerstelle`. Offen:
- Die Feuerstelle tut außer brennen und wärmen noch nichts: Treffpunkt kommt mit Schritt 6.
- Drehen des Grundrisses in 60°-Schritten fehlt (bei einem Feld unnötig); das Ausgrauen rund um den Bauraum gibt es seit dem Baumodus-Umbau.
- Bauräume haben keine eigene Dringlichkeit im Spiel (immer mittel) und lassen sich nicht über das Infofenster öffnen;
  wieder öffnen geht mit dem Werkzeug Formen (T) und Klick auf den Bauraum, jede Änderung hält den Bau an.
- Der Ring wird geometrisch erkannt (Mitte frei, rund, keine Lücke über 135°); ungewöhnliche Ringe aus großen Blöcken
  gelten womöglich nicht.
- Bauräume zählen nicht als belegt: Tiere und Förmlinge laufen durch, Pflanzen wachsen darin weiter.
- Ohne Sammelziel und ohne Material in der Nähe wartet ein Block einen Tag, bevor wieder jemand sucht (wie Baupläne).

**Baumodus überarbeitet (22.12.2026, Branch `claude/m1-baumodus`, nach Adrians Test: „man sieht nicht wirklich was
man macht bevor man es macht“):** Vorschau hängt schon vor dem Klick an der Maus (Materialfarbe, echte Größe, Umriss
grün/gelb/rot, Grundfläche), Zielen per Strahl durch das Formraster (`FormPick`, der vorderste Treffer zählt, oben
drauf, an der Seite daneben), orange markierter Block für Rechtsklick, Grund am Mauszeiger, Zucken bei abgelehntem
Klick, Setz-/Entfernen-Animation, Strg+Z und Knopf Rückgängig (`FormPlot.Restore`), Umschalt+Mausrad für die Höhe,
helle Baufläche mit dunklem Raster, abgedunkelte Umgebung, Kanten an allen Blöcken (gebaut dunkel, geplant blau),
Arbeitslicht bei Nacht, Hilfe für die Feuerstelle (offene Ringzellen, freie Mitte), Bauregeln mit grünem Haken und
rotem Kreuz, erfüllte Regel blitzt auf. Schalter `--bauablauf=N` spielt den Ablauf mit gespielten Mausereignissen.
Offen:
- Adrians Test steht aus; erst danach baut weiteres auf der Bedienung auf.
- An einer Seitenfläche baut man in der Zelle daneben, die Form fällt dort aber wie bisher auf das, was darunter steht
  (sie schwebt nicht neben dem getroffenen Block); die Vorschau zeigt das ehrlich.
- Zylinder und Kugeln werden beim Zielen wie ihre Zellen behandelt (Kästchen), nicht wie ihre runde Form.
- Rückgängig eines entfernten, schon gebauten Blocks setzt ihn wieder als geplant, das zurückgegebene Material bleibt
  als Stapel liegen; Rückgängig gilt nur im offenen Bauraum und wird beim Verlassen geleert.
- Die Umgebung wird nur am Boden abgedunkelt (Ring um das Feld); Bäume und Tiere bleiben hell.
- `--bauablauf` schickt die Ereignisse direkt an das Werkzeug, nicht durch die Bedienfelder; die Knöpfe Rückgängig
  und Fertig planen sind in echt geprüft, im Ablauf über dieselben Methoden.
