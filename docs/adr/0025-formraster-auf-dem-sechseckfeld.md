# Formraster auf dem Sechseckfeld: 0,5-m-Würfel, an der Welt ausgerichtet

> **Abgelöst** durch [ADR 0026](0026-frei-gebautes-erkennen.md); seit 24.12.2026 nicht mehr im Spiel. Der Code liegt in
> [archiv/altes-lagerfeuer](../../archiv/altes-lagerfeuer/README.md).

Entschieden am 21.12.2026 (Vorschlag A, von Adrian freigegeben: technische Grundgrößen festlegen statt nachfragen).
Ergänzt [ADR 0023](0023-gebaeude-nach-bauregeln-aus-bloecken.md) um das Raster, in dem Formen gezogen werden.

## Entscheidung

- **Zellen sind Würfel mit 0,5 m Kante**, waagrecht wie senkrecht. Ein Feld ist 3 m breit (Feldbreite = 6 Zellen), eine
  Schicht 1 m hoch (2 Zellen). In Godot-Einheiten (1 = Feldbreite) ist eine Zelle 1/6 groß.
- **Das Raster hängt an der Mitte des Felds, auf dem gebaut wird, und ist an der Welt ausgerichtet** (Achsen wie x und
  z der Welt, nicht gedreht). Zelle (I, J) hat ihre Mitte bei ((I + ½)/6, (J + ½)/6) Feldbreiten neben der Feldmitte.
  Eine Zelle gehört zum Feld, wenn ihre Mitte im Sechseck liegt. Das sind 32 Zellen (I von −3 bis 2, J von −4 bis 3);
  sie decken etwa 8 m² der rund 7,8 m² des Felds. Größere Bauräume (mehrere Felder) nutzen das Raster ihres ersten Felds.
- **Höhe K zählt in Zellen ab der Oberfläche des Felds** (Schicht beim Anlegen des Bauraums), K = 0 liegt auf dem Boden.
- **Formen:** Quader, Zylinder (senkrechte Achse) und Kugel (Ellipsoid), jeweils in einem Kasten aus Zellen von
  I0..I1, J0..J1, K0..K1. Gespeichert wird die Form mit Kasten und Material; welche Zellen sie füllt, ergibt sich aus
  ihrer Gestalt (Zellmitte in der Form). Das **Volumen** ist das echte Volumen der Form, nicht die Zellzahl.
- **Gezogen wird der Grundriss**, die Höhe kommt aus der Werkzeugleiste. Eine neue Form setzt sich auf das, was im
  Grundriss schon steht (oberste gefüllte Zelle + 1). So überlappen Formen nie.
- **Material je Form** aus `materialien.json`: Gewicht je Zelle (Statik) und Güter je Zelle (Kosten). Dazu kommen
  Feldstein und Äste, die (noch) keine Bauteile des alten Bauens sind.
- **Einfache Statik:** Eine Form steht, wenn der Schwerpunkt aus ihr und allem, was (auch mittelbar) auf ihr liegt,
  über ihrer Auflage liegt: der konvexen Hülle der Zellflächen, mit denen sie auf dem Boden oder einer anderen Form
  aufliegt. Sonst kippt sie samt allem darauf und wird rot gezeigt. Rechnet die Simulation, Godot zeigt nur.

## Folgen

- Formen sind vorerst nur geplant (Bauraum `FormPlot` je Feld in `BuildingState`); Förmlinge bauen sie ab Schritt 3
  (Gebäudetyp Feuerstelle), dann mit Material aus der Welt.
- Ränder: Zellen am Sechseckrand ragen ein wenig über die Kante, andere fehlen. Für ein Lagerfeuer egal; bei großen
  Gebäuden über mehrere Felder ist das Raster durchgehend, nur die Zuordnung Zelle → Feld folgt dem Sechseck.
- Schräge Formen (Keil, Kegel, Halbwürfel) und Drehen kommen später.
