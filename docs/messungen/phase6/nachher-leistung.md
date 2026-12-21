# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 1995 Tiere am Ende, 16 Kerne

- Zeit je Tick: **2,508 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **4,2× über dem Budget**, höchstes flüssiges Tempo etwa x24

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 1,447 | 58 % |
| HydrologySystem | 0,483 | 19 % |
| TemperatureSystem | 0,146 | 6 % |
| VegetationSystem | 0,118 | 5 % |
| MoistureSystem | 0,089 | 4 % |
| ScentSystem | 0,085 | 3 % |
| ErosionSystem | 0,069 | 3 % |
| FishSystem | 0,048 | 2 % |
| WindSystem | 0,015 | 1 % |
| Statistics | 0,006 | 0 % |
| WeatherSystem | 0,001 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
