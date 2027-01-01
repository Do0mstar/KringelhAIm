# Leistung: Welt 64×64, Seed 1337, 4 Tage (2000 Ticks), 339 Tiere am Ende, 4 Kerne

- Zeit je Tick: **0,817 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **1,4× über dem Budget**, höchstes flüssiges Tempo etwa x73

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,334 | 41 % |
| HydrologySystem | 0,172 | 21 % |
| VegetationSystem | 0,065 | 8 % |
| ScentSystem | 0,062 | 8 % |
| MoistureSystem | 0,060 | 7 % |
| TemperatureSystem | 0,050 | 6 % |
| ErosionSystem | 0,034 | 4 % |
| FishSystem | 0,024 | 3 % |
| WindSystem | 0,004 | 1 % |
| Statistics | 0,004 | 0 % |
| FireSystem | 0,003 | 0 % |
| WeatherSystem | 0,001 | 0 % |
| CraftSystem | 0,001 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| SocialSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| CampSystem | 0,000 | 0 % |
| PotterySystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
