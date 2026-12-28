# Leistung: Welt 64×64, Seed 1337, 4 Tage (2000 Ticks), 339 Tiere am Ende, 1 Kerne

- Zeit je Tick: **0,860 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **1,4× über dem Budget**, höchstes flüssiges Tempo etwa x70

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,353 | 41 % |
| HydrologySystem | 0,165 | 19 % |
| VegetationSystem | 0,096 | 11 % |
| ScentSystem | 0,089 | 10 % |
| MoistureSystem | 0,056 | 6 % |
| TemperatureSystem | 0,035 | 4 % |
| FishSystem | 0,027 | 3 % |
| ErosionSystem | 0,024 | 3 % |
| WindSystem | 0,006 | 1 % |
| Statistics | 0,003 | 0 % |
| FireSystem | 0,003 | 0 % |
| WeatherSystem | 0,001 | 0 % |
| CraftSystem | 0,001 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| SocialSystem | 0,000 | 0 % |
| CampSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| PotterySystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
