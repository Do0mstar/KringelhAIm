# Leistung: Welt 64×64, Seed 1337, 4 Tage (2000 Ticks), 339 Tiere am Ende, 2 Kerne

- Zeit je Tick: **0,712 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **1,2× über dem Budget**, höchstes flüssiges Tempo etwa x84

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,279 | 39 % |
| HydrologySystem | 0,144 | 20 % |
| VegetationSystem | 0,068 | 10 % |
| MoistureSystem | 0,055 | 8 % |
| ScentSystem | 0,055 | 8 % |
| TemperatureSystem | 0,044 | 6 % |
| ErosionSystem | 0,030 | 4 % |
| FishSystem | 0,023 | 3 % |
| WindSystem | 0,005 | 1 % |
| Statistics | 0,004 | 1 % |
| FireSystem | 0,003 | 0 % |
| WeatherSystem | 0,001 | 0 % |
| CraftSystem | 0,001 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| SocialSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| CampSystem | 0,000 | 0 % |
| PotterySystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
