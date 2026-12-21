# Leistung: Welt 192×128, Seed 1337, 4 Tage (2000 Ticks), 1988 Tiere am Ende, 16 Kerne

- Zeit je Tick: **2,939 ms**
- Tempo x100 braucht 1000 Ticks/s. Budget bei 60 % der Bildzeit: **0,600 ms** je Tick
- Ergebnis: **4,9× über dem Budget**, höchstes flüssiges Tempo etwa x20

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 1,751 | 60 % |
| HydrologySystem | 0,538 | 18 % |
| TemperatureSystem | 0,152 | 5 % |
| VegetationSystem | 0,129 | 4 % |
| MoistureSystem | 0,103 | 4 % |
| ScentSystem | 0,103 | 3 % |
| ErosionSystem | 0,081 | 3 % |
| FishSystem | 0,054 | 2 % |
| WindSystem | 0,018 | 1 % |
| Statistics | 0,007 | 0 % |
| WeatherSystem | 0,001 | 0 % |
| MigrationSystem | 0,001 | 0 % |
| VillageSystem | 0,000 | 0 % |
| FarmSystem | 0,000 | 0 % |
| LogSystem | 0,000 | 0 % |
