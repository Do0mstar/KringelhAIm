# Wind je Feld aus Log-Profil und Windschatten

Der Wind des Wetters (`WeatherState.WindStrength`, `WindDirection`) bleibt eine Größe für die ganze Insel. Daraus rechnet ein eigenes `WindSystem` den Wind je Feld, damit Verdunstung, Ernte, Schnee und Samenflug später vom Ort abhängen können: Lee hinter Hecken, Wäldern, Häusern und Hügeln ist ruhiger, Kuppen und offenes Wasser sind windiger.

## Einheit (Grundgröße)

- `WindStrength = 1` bedeutet **25 m/s in 10 m Höhe über offenem Gras** (Sturm). Der Wert skaliert linear: 0,2 entspricht 5 m/s.
- `EcologyState.Wind[i]` ist die Windgeschwindigkeit in **m/s in 2 m Höhe** über dem Feld. 2 m ist die Höhe von Pflanzen und Förmlingen und die Bezugshöhe der Penman-Verdunstung.

## Modell

Bewusst kein Strömungsmodell (keine Navier-Stokes, keine Wirbel, keine thermische Schichtung). Drei Faktoren, alle aus Gelände und Bewuchs:

1. **Rauigkeit (logarithmisches Windprofil):** u(z) ∝ ln(z/z₀). Über jedem Untergrund herrscht in etwa 60 m Höhe derselbe Wind, darunter bremst die Rauigkeit z₀. Faktor = [ln(2/z₀)/ln(60/z₀)] / [ln(10/0,03)/ln(60/0,03)], also bezogen auf 10 m über Gras. Ergibt etwa Wasser 0,96, Gras 0,72, Acker 0,61, Dorf 0,38. Für Bodenbewuchs gilt z₀ ≈ 0,1 × Wuchshöhe. Unter Baumkronen (höher als 2,5 m) gilt das Log-Profil nicht; dort gilt ein fester Faktor von 0,2.
2. **Windschatten:** Hinter einem Hindernis der Höhe H ist der Wind bis etwa 15 H gemindert. Umgesetzt als Schattenlinie, die vom Hindernis mit Neigung 1:15 abfällt und in Windrichtung von Feld zu Feld weitergegeben wird (ein Durchgang je Richtung). Die Minderung ist linear in der Tiefe unter der Linie relativ zu H (auf ebenem Boden 1 − x/(15 H); bei Hügeln zählt die volle Höhe über dem Lee-Boden); ihr Höchstwert ist die Dichte des Hindernisses (Gehölz bis 0,7 × Kronendeckung, Haus 0,8, Geländestufe 0,6). Hindernisse sind Geländeschichten (1 m), Gehölze (`height` in `pflanzen.json`) und Häuser (4 m).
3. **Kuppen:** Wind über Hügeln wird schneller (nach Jackson und Hunt etwa 1 + 1,5 × Δh/L). Δh ist die Höhe über dem Mittel der Umgebung im Umkreis von 4 Feldern, L ist dieser Radius in Metern. Begrenzt auf 0,7 bis 1,5.

Dazu ein Tagesgang: nachts am Boden 0,8, mittags 1,1 (tagsüber durchmischt die Sonne die Luft).

## Leistung

Die drei Faktoren hängen nur von Gelände, Bewuchs und Häusern ab. Sie werden für 12 Windrichtungen vorab gerechnet: bei geändertem Gelände oder Häusern sofort, sonst einmal am Tag. Stündlich mischt das System die zwei nächsten Richtungstabellen mit dem Wetterwind. Je Tick fällt praktisch nichts an.

## Konsequenzen

- Was Wind nutzt (Verdunstung, Ernte, Sturmschaden, Schneewehen, Samenflug, gefühlte Kälte), liest `Ecology.Wind`, nicht den globalen Wert.
- Eine Hauptwindrichtung und Luv/Lee-Regen sind noch offen; dafür muss das Wetter eine Vorzugsrichtung bekommen.

Status: angenommen (Dezember 2026).
