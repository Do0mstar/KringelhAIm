# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 1981 Tiere am Ende, 16 Kerne

- Zeit je Tick: **2,015 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **3,4× über dem Budget**, höchstes flüssiges Tempo etwa x30

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 1,223 | 61 % |
| HydrologySystem | 0,308 | 15 % |
| TemperatureSystem | 0,106 | 5 % |
| VegetationSystem | 0,102 | 5 % |
| ScentSystem | 0,079 | 4 % |
| MoistureSystem | 0,074 | 4 % |
| ErosionSystem | 0,061 | 3 % |
| FishSystem | 0,041 | 2 % |
| WindSystem | 0,014 | 1 % |
| Statistics | 0,006 | 0 % |
| WeatherSystem | 0,000 | 0 % |
| MigrationSystem | 0,000 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
