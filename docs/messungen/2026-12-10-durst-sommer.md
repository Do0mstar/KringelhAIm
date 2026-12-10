# Durst im ersten Sommer (Job 005)

Messtag 10.12.2026, Welt 192×128, Seeds 1–3, 2 Jahre, Zuwanderung an. Nur untersucht, nichts geändert.

```
dotnet run -c Release --project tools/Kringelheim.Runner -- wasser --jahre 2 --seeds 1-3
dotnet run -c Release --project tools/Kringelheim.Runner -- lauf --jahre 2 --seeds 1-3 --zuwanderung an --log <ordner>
```

## Wasser (`wasser`)

Trinkstelle = mehr als 0,01 Wasser auf einem Landfeld, einmal am Tag gemessen.

| Seed | Regen je Jahr | Trinkstellen Sommer / Jahr | Bachbett (Felder) |
|---|---|---|---|
| 1 | 504 mm | 5,2 % / 5,8 % | 1482 |
| 2 | 529 mm | 9,4 % / 11,3 % | 1993 |
| 3 | 655 mm | 8,8 % / 9,6 % | 1495 |

Überflutete Landfelder laut Log am 1. und 15. Sommertag in Jahr 1: Seed 1 329 → 266, Seed 2 823 → 685,
Seed 3 309 → 145. Der Sommer regnet deutlich weniger als der Frühling (Summe der Tageswerte 1,23 / 0,90 / 3,06
statt 3,92 / 3,73 / 5,11).

## Durst-Tode (Ereignis-Log)

| Seed | J1 Frühling | J1 Sommer | J1 Herbst | J1 Winter | J2 Frühling | J2 Sommer | J2 Herbst | J2 Winter |
|---|---|---|---|---|---|---|---|---|
| 1 | 236 | 1005 | 64 | 1180 | 99 | 72 | 31 | 55 |
| 2 | 129 | 834 | 306 | 655 | 37 | 65 | 48 | 35 |
| 3 | 63 | 525 | 406 | 368 | 136 | 146 | 52 | 54 |

- **Jahr 1 überwiegt stark:** 2485 / 1924 / 1362 Durst-Tode in Jahr 1 gegen 257 / 185 / 388 in Jahr 2.
- **Der Winter von Jahr 1 ist in Seed 1 und 2 genauso schlimm wie der Sommer** (1180 bzw. 655).
- **J1 Sommer nach Art:** Feldhase 531 / 454 / 303, Stockente 222 / 96 / 76, Reh 73 / 83 / 80, Wildschwein 42 / 48 / 40.
- **Letzte Handlung vor dem Tod (J1 Sommer):** `Drink` 783 / 565 / 349, `Sleep` 213 / 144 / 115, `Flee` 7 / 69 / 59.
  Rund drei Viertel der Tiere waren also auf dem Weg zum Wasser oder dabei zu trinken.
- **Verlauf im Sommer:** In Seed 1 liegt eine Spitze an Tag 4–5 (225, 151), danach fällt es auf unter 10 am Tag.
  In Seed 2 und 3 verteilen sich die Tode über die ganze Jahreszeit.

Nicht im Log: Entfernung zum nächsten Wasser, ob das Tier Wasser in Sicht hatte, Weg des Tieres. Das Feld steht nur
als Nummer da.

## Deutung

Befund: Die Trinkstellen trocknen nicht aus. Im Sommer gibt es nur etwas weniger davon als im Jahresmittel, und
überflutete Felder bleiben bis zum Ende des Sommers bestehen. Die meisten Tiere sterben mit `Drink` als letzter
Handlung, also kennen sie Wasser, erreichen es aber nicht rechtzeitig.

Vermutung: **zu weit weg, vor allem für Tiere, die beim Weltbau fern vom Wasser gesetzt wurden.** Dafür spricht,
dass die Durst-Tode im zweiten Jahr auf ein Zehntel fallen, obwohl Regen und Trinkstellen ähnlich bleiben. Wer
überlebt oder nachgeboren wird, lebt offenbar näher am Wasser. Der hohe Durst im Winter von Jahr 1 passt nicht zu
„Sommer trocknet aus“ und hat einen anderen, noch offenen Grund (siehe Nachtrag).

## Nächste Schritte (nicht umgesetzt)

1. Beim Tod durch Durst die Entfernung zum nächsten Wasser und ob es gefroren ist ins Log schreiben (`LogTopic.Tiere`).
2. Startverteilung prüfen: Anteil der Tiere, die beim Weltbau mehr als einen Tagesmarsch von einer Trinkstelle entfernt sitzen.
3. Winter in Jahr 1 getrennt untersuchen: Durst-Tode gegen Frosttage und Schneedecke legen.

## Nachtrag: Entfernung zum Wasser (Branch `job/008-durst-wasserabstand-log`)

Mit der neuen Log-Angabe „nächstes Wasser N Felder“ (1 Jahr, Seeds 1–3, gleicher Ablauf) bestätigt sich „zu weit“:

| Seed | J1 Sommer: 0–2 Felder | 3–10 | 11–20 | 21–40 | kein Wasser in 40 Feldern | Mittel (mit Wasser) |
|---|---|---|---|---|---|---|
| 1 | 2 | 50 | 163 | 337 | 453 | 24,2 |
| 2 | 30 | 87 | 151 | 396 | 170 | 22,8 |
| 3 | 11 | 62 | 134 | 177 | 141 | 20,4 |

Im Winter von Jahr 1 sterben dagegen in Seed 1 und 2 viele nah am Wasser (0–2 Felder: 157 / 214 / 8). Gefrorenes
Wasser ist es nicht, denn Trinken prüft keinen Frost. Der Grund ist offen (Flucht, Schnee, Kälte?).
