# Leistung: Welt 64×64, Seed 1337, 4 Tage (2000 Ticks), 339 Tiere am Ende, 8 Kerne

- Zeit je Tick: **0,793 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **1,3× über dem Budget**, höchstes flüssiges Tempo etwa x76

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,317 | 40 % |
| HydrologySystem | 0,188 | 24 % |
| ScentSystem | 0,067 | 8 % |
| MoistureSystem | 0,058 | 7 % |
| TemperatureSystem | 0,047 | 6 % |
| VegetationSystem | 0,046 | 6 % |
| ErosionSystem | 0,031 | 4 % |
| FishSystem | 0,024 | 3 % |
| WindSystem | 0,005 | 1 % |
| Statistics | 0,004 | 1 % |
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
