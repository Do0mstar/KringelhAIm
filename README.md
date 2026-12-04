# Kringelheim

PC-Spiel in Godot 4.4 (.NET/C#): emergenter Simulationskern, darüber eine 2,5D-Darstellung.
Genre und Kern-Loop sind noch offen.

![Stand](docs/stand-2026-12-04.png)

## Struktur

```
Kringelheim.sln
sim/
  Kringelheim.Sim/        Simulationskern, reines C# (net8.0), KEINE Godot-Abhängigkeit
    Core/                 World, Simulation (fester Zeitschritt), ISimSystem, SimRandom
    Welt/                 Gelände: Sechseck-Felder (HexCoord) mit Höhe in Schichten, 0 = Wasser
  Kringelheim.Sim.Tests/  xUnit-Tests (Determinismus usw.)
game/                     Godot-Projekt = Präsentation
  project.godot
  scenes/Main.tscn
  src/                    SimulationHost (Brücke), TerrainView, CameraRig, Hud
  assets/
docs/
```

## Starten

- Godot: `C:\Users\leoni\Desktop\Godot_v4.4-stable_mono_win64\Godot_v4.4-stable_mono_win64.exe`
  → Projekt `game/project.godot` importieren, F5.
- Tests: `dotnet test sim/Kringelheim.Sim.Tests`
- Bauen: `dotnet build Kringelheim.sln`

Steuerung: WASD schwenken, Mausrad zoomen, Q/E um 90° drehen, Leertaste Pause, 1/2/3 Tempo.

Siehe [docs/ARCHITEKTUR.md](docs/ARCHITEKTUR.md), das Glossar [CONTEXT.md](CONTEXT.md) und die Entscheidungen in [docs/adr/](docs/adr/).
