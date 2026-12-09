# Regenmenge nach Jahressumme, Grundwasser unter jedem Feld

Wasser wird in Schichthöhen gemessen; eine Schicht ist etwa 1 m (ADR 0010), Wasserstände sind also Meter. Ein Jahr
hat nur 60 Kalendertage (15 je Jahreszeit), ein Kalendertag steht damit für das Wetter von etwa sechs echten Tagen.
Wir bemessen den Regen deshalb nach der **Jahressumme wie in echt** (Nordseeküste, rund 750 mm), nicht nach dem
Regen eines echten Tages: Sonst wäre das Jahr dreimal trockener als in echt und Pflanzen und Durst müssten neu
eingestellt werden. Es kommt nicht auf den Millimeter an, sondern darauf, dass es sich im Spiel richtig anfühlt.

## Festlegungen

- `HydrologySystem.RainDepth` = **0,05 m je Kalendertag bei vollem Regen**. Regen fällt an etwa 40 % der Tage mit
  30–100 % Stärke, ein Regentag bringt also 15–50 mm, das Jahr rund 500–650 mm Regen plus Schnee (vorher 0,2 m,
  ein Unwetter an jedem Regentag, 2000–2600 mm im Jahr).
- Der Boden hält ganz nass 0,25 m Wasser (`MoistureSystem.SoilWater`, Feuchte 0..1 ist der Anteil davon).
- Über der **Feldkapazität** (Feuchte 0,6) sickert Wasser ins **Grundwasser** (`EcologyState.Groundwater`, m):
  das Überschusswasser in etwa einem Tag, gebremst, je voller der Speicher ist. Unter einem Feld haben höchstens
  1 m Grundwasser Platz; ist er voll, staut sich das Wasser wieder an der Oberfläche.
- Der Speicher reicht nur bis auf Meereshöhe hinab: Auf Schicht 1 haben 0,5 m Platz, im Tiefland steht das
  Grundwasser also hoch. Volles Grundwasser hält den Boden von unten bis zur Feldkapazität feucht (kapillarer Aufstieg).
- Das Grundwasser fließt unterirdisch ab, 3 % je Tag, und verlässt die Welt. Ein Teich verliert so rund 2 cm je Tag
  an den Untergrund und kann einen Sommer überdauern.
- Verdunstung passend zur kleineren Regenmenge: offenes Wasser 0,02 m je Tag bei Temperatur 1 (vorher 0,04),
  Boden 10 % der Feuchte je Tag (vorher 30 %), der Wasserverbrauch der Pflanzen zählt zu 35 %
  (`MoistureSystem.PlantUse`). Mit den alten Werten vertrocknete der Bewuchs im ersten Jahr.
- Schilf braucht nicht mehr fast gesättigten Boden (Feuchte-Optimum 0,65 statt 0,9); es lebte vorher vom Dauerhochwasser.
- `EcologyState.FloodFrequency` merkt sich je Feld, an welchem Anteil der Tage es überflutet war (gleitend über etwa
  ein Jahr). Die Ankunft meidet Felder, die öfter als an 5 % der Tage unter Wasser stehen.

## Konsequenzen

- Nach Regen steht das Tiefland nicht mehr ein bis zwei Wochen unter Wasser; nass bleiben Teiche, Senken ohne
  Abfluss und die Küstenmarsch in langen Regenzeiten. Messung: `docs/messungen/2026-12-06-hochwasser.md`.
- Es gibt weniger Pfützen, an denen Tiere trinken können. Trinkstellen sind jetzt vor allem Teiche, Bäche und Quellen.
- Grundwasser tritt noch nirgends wieder aus (Quellen in Hangfüßen, nasse Senken). Das ist ein möglicher nächster
  Schritt, wenn Flüsse kommen.
