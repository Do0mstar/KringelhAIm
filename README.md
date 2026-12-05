# Kringelheim

PC-Spiel in Godot 4.4 (.NET/C#): emergenter Simulationskern, darüber eine 2,5D-Darstellung.
Genre und Kern-Loop sind noch offen.

![Beobachter](docs/stand-beobachter.png)

## Struktur

```
Kringelheim.sln
sim/
  Kringelheim.Sim/        Simulationskern, reines C# (net8.0), KEINE Godot-Abhängigkeit
    Core/                 World, Simulation (fester Zeitschritt), ISimSystem, SimRandom
    Welt/                 Insel aus Sechseck-Feldern (HexCoord), 12 Landschichten, 0 = Meer
    Oekosystem/           Wetter, Temperatur, Wasser, Erosion, Feuchtigkeit, Bewuchs
    Lebewesen/            Lebewesen-Modell: Bedürfnisse, Wahrnehmung, Nutzen-Entscheidungen
    Daten/                Arten als JSON (pflanzen.json, tiere.json)
  Kringelheim.Sim.Tests/  xUnit-Tests (Determinismus usw.)
tools/
  Kringelheim.Runner/     Läufe ohne Bildschirm: Langzeit-Balancing und Leistungsmessung
game/                     Godot-Projekt = Präsentation
  project.godot
  scenes/Main.tscn
  src/                    SimulationHost (Brücke), CameraRig, Hud
  src/Views/              TerrainView, VegetationView, Palette, HexMetrics
  assets/
docs/
```

## Starten

- Godot: `C:\Users\leoni\Desktop\Godot_v4.4-stable_mono_win64\Godot_v4.4-stable_mono_win64.exe`
  → Projekt `game/project.godot` importieren, F5.
- Tests: `dotnet test sim/Kringelheim.Sim.Tests`
- Bauen: `dotnet build Kringelheim.sln`
- Langzeitlauf: `dotnet run -c Release --project tools/Kringelheim.Runner -- lauf --jahre 20 --seeds 1-5`
- Leistung: `dotnet run -c Release --project tools/Kringelheim.Runner -- leistung`

Steuerung: WASD schwenken, Mausrad zoomen, Q/E drehen, Linksklick Infos zu Feld oder Tier, Rechtsklick abwählen,
F Kamera folgt dem Tier, C Populationskurven (Tiere / Bewuchs / aus), Leertaste Pause, 1–4 Tempo (x1, x3, x10, x100).

Siehe [docs/ARCHITEKTUR.md](docs/ARCHITEKTUR.md), das Glossar [CONTEXT.md](CONTEXT.md) und die Entscheidungen in [docs/adr/](docs/adr/).
