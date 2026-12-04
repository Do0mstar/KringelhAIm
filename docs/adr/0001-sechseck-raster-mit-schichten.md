# Gelände als Sechseck-Raster mit Höhenschichten

Die Welt besteht aus Sechseck-Feldern, jedes mit einer Höhe in ganzen Schichten. Wir haben uns damit gegen den Würfel-Voxel-Ansatz des Browser-Prototyps und gegen völlig freie Platzierung entschieden: Sechsecke wirken natürlicher und organischer als Würfel, haben sechs gleich weit entfernte Nachbarn (gut für Ausbreitung von Wasser, Pflanzen und Wegen) und bleiben trotzdem ein Raster, auf dem Terraforming und Simulation berechenbar sind.

## Konsequenzen

- Godots GridMap kennt nur Würfelzellen; Gelände-Darstellung und Nachbarschaftslogik bauen wir selbst.
- Der Prototyp lässt sich nicht 1:1 übertragen, Blockarten werden zu Feld- bzw. Schichtmaterialien.
