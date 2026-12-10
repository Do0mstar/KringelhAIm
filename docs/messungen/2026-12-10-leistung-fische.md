# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 2089 Tiere am Ende, 16 Kerne

- Zeit je Tick: **1,249 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **2,1× über dem Budget**, höchstes flüssiges Tempo etwa x48

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,604 | 48 % |
| HydrologySystem | 0,265 | 21 % |
| TemperatureSystem | 0,101 | 8 % |
| VegetationSystem | 0,098 | 8 % |
| MoistureSystem | 0,065 | 5 % |
| ErosionSystem | 0,060 | 5 % |
| FishSystem | 0,036 | 3 % |
| WindSystem | 0,012 | 1 % |
| Statistics | 0,006 | 0 % |
| WeatherSystem | 0,000 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |

## Rechner und Deutung

Rechner: AMD Ryzen 7 3700X, 8 Kerne / 16 Threads, Windows 11, .NET 8, Release.
Befehl: `dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4 --ausgabe docs/messungen/2026-12-10-leistung-fische.md`

`FishSystem` kostet 0,036 ms je Tick (3 %) und erklärt die längere `lauf`-Zeit nicht: Die Fische selbst sind billig.
Die Mehrzeit liegt vermutlich im `CreatureSystem` (0,604 ms, 48 %), wo Fischotter und Stockenten fischen. `leistung`
deckt aber nur 4 Tage ab (2000 Ticks, 2089 Tiere am Ende), `lauf` dagegen Jahre mit wachsenden Beständen. Die Werte vom
05.12.2026 (1,08 ms je Tick) stammen vom Cloud-Rechner mit 4 Kernen und sind nicht direkt vergleichbar.
Unabhängig davon liegt ein Tick mit 1,249 ms 2,1× über dem Budget von 0,600 ms (flüssig bis etwa x48).

Folgemessung: auf derselben Maschine `leistung` mit und ohne Fische über einen längeren Zeitraum (z. B. `--tage 120`),
damit sich trennen lässt, ob die Mehrzeit aus mehr Tieren oder aus dem Fischfang je Tier kommt.
