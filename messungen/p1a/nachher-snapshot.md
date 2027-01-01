# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 1990 Tiere am Ende, 8 Kerne, Wahrnehmung Snapshot (parallel)

- Zeit je Tick: **1,514 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **2,5× über dem Budget**, höchstes flüssiges Tempo etwa x40

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,838 | 55 % |
| HydrologySystem | 0,268 | 18 % |
| TemperatureSystem | 0,102 | 7 % |
| VegetationSystem | 0,075 | 5 % |
| ScentSystem | 0,075 | 5 % |
| MoistureSystem | 0,059 | 4 % |
| ErosionSystem | 0,047 | 3 % |
| FishSystem | 0,029 | 2 % |
| WindSystem | 0,015 | 1 % |
| Statistics | 0,005 | 0 % |
| FireSystem | 0,001 | 0 % |
| WeatherSystem | 0,000 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| SocialSystem | 0,000 | 0 % |
| CraftSystem | 0,000 | 0 % |
| CampSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| PotterySystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
