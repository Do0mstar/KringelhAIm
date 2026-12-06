# Leistungsbudget

## Ziel

Tempo **x100 läuft flüssig auf der 192×128-Welt** (bis 06.12.2026: 96×96-Insel), auch nachdem in Meilenstein 2 die Förmlinge dazukommen.

- Der Kern tickt 10-mal je Sekunde. Bei x100 sind das 1000 Ticks je Sekunde, also 1 ms je Tick.
- Davon darf die Simulation höchstens **60 % (0,6 ms je Tick)** nutzen; der Rest gehört der Darstellung.
- x10 (0,06 s Spielzeit je Bild) muss immer flüssig sein; x100 ist das Ziel für Meilenstein 2.

## Messen

```
dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4
```

Optionen: `--breite 192 --tiefe 128` (Standard) oder `--groesse 96` für quadratisch, `--seed 1337`, `--tage 4`, `--tempo 100`, `--ausgabe <datei.md>`.
Gemessen wird mit den Demo-Häusern nach einem Tag Vorlauf, auf einem Kern, Zeit je System über `Simulation.EnableTimings()`.
Werte schwanken je nach Rechner; vergleichen nur auf derselben Maschine.

## Stand 05.12.2026, nach „Tempo x100 flüssiger“ (Cloud-Rechner, 4 Kerne, .NET 8, Release)

Bodenfeuchte und Pflanzen rechnen jetzt nur jeden 5. Tick, Tiere nutzen eine Nahrungskarte je Art.
Vorher waren es 1,75 ms je Tick (Tiere 0,67, Bewuchs 0,53, Feuchte 0,30).

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,546 | 51 % |
| HydrologySystem | 0,195 | 18 % |
| VegetationSystem | 0,163 | 15 % |
| MoistureSystem | 0,084 | 8 % |
| TemperatureSystem | 0,060 | 6 % |
| ErosionSystem | 0,029 | 3 % |
| übrige | < 0,01 | 0 % |
| **gesamt** | **1,08** | 1,8× über Budget, flüssig bis etwa x56 |

`Simulation.Advance` hat zusätzlich ein Zeitbudget je Bild: Das Bild bleibt flüssig, das erreichte Tempo
liegt dann unter dem Sollwert (Anzeige in der Kopfzeile).

## Was naheliegt (noch nicht umgesetzt)

- **Tiere** sind jetzt die Hälfte. Als Nächstes messen, welcher Teil von `CreatureSystem.Tick`
  (Wahrnehmung, Bewegung, Index) überwiegt.
- **Wasser** wie Feuchte und Bewuchs gestaffelt rechnen. Das ändert die Ergebnisse leicht,
  darum vorher und nachher mit `lauf` vergleichen.
