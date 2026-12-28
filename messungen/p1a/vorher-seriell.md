# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 2004 Tiere am Ende, 8 Kerne, Wahrnehmung seriell

- Zeit je Tick: **1,770 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **3,0× über dem Budget**, höchstes flüssiges Tempo etwa x34

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 1,101 | 62 % |
| HydrologySystem | 0,258 | 15 % |
| TemperatureSystem | 0,100 | 6 % |
| ScentSystem | 0,076 | 4 % |
| VegetationSystem | 0,074 | 4 % |
| MoistureSystem | 0,062 | 3 % |
| ErosionSystem | 0,047 | 3 % |
| FishSystem | 0,030 | 2 % |
| WindSystem | 0,015 | 1 % |
| Statistics | 0,005 | 0 % |
| FireSystem | 0,001 | 0 % |
| WeatherSystem | 0,000 | 0 % |
| CraftSystem | 0,000 | 0 % |
| SocialSystem | 0,000 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| CampSystem | 0,000 | 0 % |
| PotterySystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
