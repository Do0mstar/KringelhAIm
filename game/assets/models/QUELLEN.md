# Modell-Quellen (Grafik-Probe CC0)

Alle Dateien stehen unter **CC0 1.0** (gemeinfrei, keine Namensnennung nötig). Wir nennen die Urheber trotzdem.
Bezogen am 11.12.2026 als einzelne GLB-Dateien über poly.pizza (dort je Modell als "Licence: CC0 1.0" ausgewiesen).
Die Original-ZIPs von kenney.nl ließen sich nicht per Skript laden; poly.pizza spiegelt dieselben Modelle der Urheber.

| Datei | Modell | Urheber / Paket | Quelle | Lizenz | Größe | Verwendet für |
|---|---|---|---|---|---|---|
| quaternius/deer.glb | Deer | Quaternius (Animated Animals) | https://poly.pizza/m/T6Cs7tmMHJ | CC0 1.0 | 259 KB* | Reh |
| quaternius/fox.glb | Fox | Quaternius (Animated Animals) | https://poly.pizza/m/Bc97C66HKi | CC0 1.0 | 165 KB* | Fuchs, Baummarder (kleiner, dunkelbraun) |
| quaternius/wolf.glb | Wolf | Quaternius (Animated Animals) | https://poly.pizza/m/P1gU3Qkr9r | CC0 1.0 | 174 KB* | Wolf |
| quaternius/pig.glb | Pig | Quaternius | https://poly.pizza/m/TNvG3QUFlp | CC0 1.0 | 70 KB* | Wildschwein (dunkel umgefärbt) |
| quaternius/rat.glb | Rat | Quaternius | https://poly.pizza/m/iltq5bVNaV | CC0 1.0 | 340 KB* | Feldmaus (klein), Fischotter (groß, dunkel) |
| quaternius/tree.glb | Tree (Laubbaum) | Quaternius | https://poly.pizza/m/8qABc2Nslz | CC0 1.0 | 75 KB | Laubbäume |
| kenney/tree_pine.glb | Tree (Nadelbaum) | Kenney (Nature Kit) | https://poly.pizza/m/QN3Ru02ayU | CC0 1.0 | 14 KB | Nadelbäume |
| kenney/paneling.glb | Paneling (Wandstück) | Kenney | https://poly.pizza/m/PcMUlGoC2C | CC0 1.0 | 7 KB | Füllung der Fachwerkwand |

\* Ohne Skelett und Animationen neu geschrieben (Godot `GLTFDocument`): Das Spiel backt die Modelle ohnehin zu
starren Meshes. Mit Animationen waren es 0,55–1 MB je Tier. Wer später Laufanimationen will, lädt das Original
von der Quelle oben neu.

Ohne passendes CC0-Modell bleiben die Grundformen: Feldhase, Eichhörnchen, Stockente, Dachs, Waldkauz.
Geprüft und verworfen: Quaternius Rabbit/Bunny, Cat, Pigeon, Chicken, Birb (Comic-Stil, passen nicht zum Reh),
Quaternius Raccoon als Dachs und Bird als Eule (Texturen, die das Backen verliert; sahen verzerrt aus),
Isa Lousberg Ducky/Bird (Comic-Küken). Die übrigen Treffer für Hase, Eichhörnchen, Ente, Eule, Dachs und Otter
auf poly.pizza stehen unter CC-BY 3.0 (meist "Poly by Google"), nicht CC0.

Die Fachwerk-Balken der Wände sind keine Modelle, sondern Quader im Spielcode (BuildingView.AddWall).

Urheber-Seiten: https://quaternius.com, https://kenney.nl
Lizenztext: https://creativecommons.org/publicdomain/zero/1.0/ (Kopie je Paket in LICENSE.txt).
