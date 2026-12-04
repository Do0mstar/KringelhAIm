# Kringelheim – Hinweise für Claude

- Sprache mit dem Nutzer: Deutsch. Code-Bezeichner Englisch, Kommentare Deutsch.
- `sim/` darf niemals Godot referenzieren. Zufall nur über `SimRandom`.
- Neue Regeln als `ISimSystem` mit Test in `sim/Kringelheim.Sim.Tests`.
- Prüfen: `dotnet build Kringelheim.sln` und `dotnet test sim/Kringelheim.Sim.Tests`.
- Godot 4.4 .NET: `C:\Users\leoni\Desktop\Godot_v4.4-stable_mono_win64\Godot_v4.4-stable_mono_win64_console.exe`.
  Bild prüfen: im Ordner `game/` mit `--path . --write-movie <ordner>/f.png --quit-after 20 --resolution 1280x720`.
