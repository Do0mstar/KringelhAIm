# Leistungsbudget

## Ziel

Tempo **x100 läuft flüssig auf der 96×96-Insel**, auch nachdem in Meilenstein 2 die Förmlinge dazukommen.

- Der Kern tickt 10-mal je Sekunde. Bei x100 sind das 1000 Ticks je Sekunde, also 1 ms je Tick.
- Davon darf die Simulation höchstens **60 % (0,6 ms je Tick)** nutzen; der Rest gehört der Darstellung.
- x10 (0,06 s Spielzeit je Bild) muss immer flüssig sein; x100 ist das Ziel für Meilenstein 2.

## Messen

```
dotnet run -c Release --project tools/Kringelheim.Runner -- leistung --tage 4
```

Optionen: `--groesse 96`, `--seed 1337`, `--tage 4`, `--tempo 100`, `--ausgabe <datei.md>`.
Gemessen wird mit den Demo-Häusern nach einem Tag Vorlauf, auf einem Kern, Zeit je System über `Simulation.EnableTimings()`.
Werte schwanken je nach Rechner; vergleichen nur auf derselben Maschine.

## Stand 05.12.2026 (Cloud-Rechner, 4 Kerne, .NET 8, Release)

| System | ms je Tick | Anteil |
|---|---|---|
| CreatureSystem | 0,666 | 38 % |
| VegetationSystem | 0,525 | 30 % |
| MoistureSystem | 0,295 | 17 % |
| HydrologySystem | 0,179 | 10 % |
| TemperatureSystem | 0,056 | 3 % |
| ErosionSystem | 0,025 | 1 % |
| übrige | < 0,01 | 0 % |
| **gesamt** | **1,75** | 2,9× über Budget, flüssig bis etwa x34 |

## Was naheliegt (noch nicht umgesetzt)

- **Bewuchs, Feuchte und Wasser seltener rechnen**: Sie ändern sich in Tagen, nicht in Ticks (500 Ticks je Tag).
  Jedes Feld nur jeden n-ten Tick bearbeiten (versetzt, mit n-facher Rate) spart dort den größten Teil.
  Das ändert die Ergebnisse leicht, darum vorher und nachher mit `lauf` vergleichen.
- **Tiere**: Wahrnehmung ist der teure Teil; sie läuft schon nur alle ~10 Ticks. Nächster Schritt wäre messen,
  welcher Teil von `CreatureSystem.Tick` (Wahrnehmung, Bewegung, Index) überwiegt.
