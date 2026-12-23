using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf für Regen und Wind ("-- --bauphysik=wetter"): ein festes kleines Blätterdach auf zwei Stangen,
/// Regen über die Taste, dann: Ist es darunter trocken und daneben nass, was kostet der Regen, trocknet es wieder?
/// </summary>
public partial class Observer
{
    private IEnumerable<double> WetterScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        // Dach: zwei feste Stangen auf 1 m, darauf sechs feste Blätterbündel
        foreach (float z in new[] { -0.2f, 0.2f })
            AddFixed(MakeStick(new System.Random(z > 0 ? 1 : 2)), new Transform3D(Basis.Identity, new Vector3(0, 1.0f, z)));
        int n = 0;
        for (int i = -1; i <= 1; i++)
        foreach (float z in new[] { -0.16f, 0.16f })
            AddFixed(MakeLeaves(new System.Random(300 + n++)), new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2f), new Vector3(0.4f * i, 1.08f, z)));
        // dazu lose Teile am Boden: Bündel und ein Stein
        for (int i = 0; i < 3; i++) AddFixed(MakeLeaves(new System.Random(400 + i)), new Transform3D(Basis.Identity, new Vector3(-0.9f, 0.1f, -0.6f + 0.6f * i)), freeze: false);
        AddFixed(MakeStone(new System.Random(9), new Color(StoneColors[0])), new Transform3D(Basis.Identity, new Vector3(0.9f, 0.15f, 0.6f)), freeze: false);
        yield return 1.5;
        double before = 0;
        for (int k = 0; k < 20; k++) { yield return 0.1; before += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0; }
        GD.Print($"MESSUNG-WETTER ohne regen: physik mittel {before / 20:0.00} ms");
        _rainBtn.ButtonPressed = true; // wie ein Klick auf „Regenprobe“
        double sum = 0, most = 0, phys = 0;
        int frames = 0;
        double t0 = Now;
        while (Now - t0 < 5.0)
        {
            yield return 0.1;
            sum += _rainMs; most = System.Math.Max(most, _rainMs);
            phys += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0; frames++;
        }
        float under = WetShare(new Vector2(-0.12f, -0.25f), new Vector2(0.12f, 0.25f));
        float open = WetShare(new Vector2(0.4f, -1.0f), new Vector2(1.2f, -0.4f));
        GD.Print($"MESSUNG-WETTER regen 5 s: nass unter dem dach {under * 100:0} %, daneben {open * 100:0} %, zellen {_wetCells.Length}, regen mittel {sum / frames:0.00} ms, größte {most:0.00} ms, physik mittel {phys / frames:0.00} ms");
        StepDone("regen", true);
        _rainBtn.ButtonPressed = false;
        yield return Regen.DryTime + 1.0;
        GD.Print($"MESSUNG-WETTER nach dem trocknen: nass {WetShare(new Vector2(-9, -9), new Vector2(9, 9)) * 100:0} %, regen an {_raining}");
        StepDone("getrocknet");
    }
}
