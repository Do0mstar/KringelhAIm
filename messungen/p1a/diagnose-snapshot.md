# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 1990 Tiere am Ende, 8 Kerne, Wahrnehmung Snapshot (parallel)

- Zeit je Tick: **1,541 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **2,6× über dem Budget**, höchstes flüssiges Tempo etwa x39

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,850 | 55 % |
| HydrologySystem | 0,272 | 18 % |
| TemperatureSystem | 0,103 | 7 % |
| VegetationSystem | 0,075 | 5 % |
| ScentSystem | 0,074 | 5 % |
| MoistureSystem | 0,062 | 4 % |
| ErosionSystem | 0,048 | 3 % |
| FishSystem | 0,035 | 2 % |
| WindSystem | 0,014 | 1 % |
| Statistics | 0,005 | 0 % |
| FireSystem | 0,001 | 0 % |
| WeatherSystem | 0,000 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| SocialSystem | 0,000 | 0 % |
| CraftSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| CampSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| PotterySystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
