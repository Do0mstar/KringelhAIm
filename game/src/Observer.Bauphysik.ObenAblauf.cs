using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Lebewesen;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „Oben“ ("-- --lichtung --bauphysik=oben:N", ADR 0027): 1 Boden auf Pfosten mit Laub, ohne Rampe
/// (Hinweis), 2 mit Rampe erkannt und übernommen, 3 ein Förmling geht hinauf, 4 er schläft oben. Am besten --uhr=20.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> ObenScript()
    {
        var w = _host.Sim.World;
        yield return 0.3;
        void Rod(Vector3 a, Vector3 b, float r)
        {
            var x = (b - a).Normalized();
            var up = Mathf.Abs(x.Y) > 0.9f ? Vector3.Right : Vector3.Up;
            var z = x.Cross(up).Normalized();
            AddFixed(MakeStraight(a.DistanceTo(b), r, _pieces.Count), new Transform3D(new Basis(x, z.Cross(x), z), (a + b) / 2f), freeze: true);
        }
        foreach (float x in new[] { 0f, 1.1f }) foreach (float z in new[] { -0.55f, 0.55f }) Rod(new(x, -0.3f, z), new(x, 0.88f, z), 0.04f);
        foreach (float x in new[] { 0f, 1.1f }) Rod(new(x, 0.92f, -0.65f), new(x, 0.92f, 0.65f), 0.04f);
        for (int i = 0; i <= 10; i++) Rod(new(-0.1f, 1f, -0.6f + 0.12f * i), new(1.25f, 1f, -0.6f + 0.12f * i), 0.04f);
        for (int i = 0; i < 18; i++) AddFixed(MakeLeaves(new System.Random(300 + i)), new Transform3D(new Basis(Vector3.Up, 0.1f * i), new Vector3(0.6f + (i / 3 % 2 - 0.5f) * 0.36f, 1.09f + 0.06f * (i / 6), (i % 3 - 1) * 0.24f)));
        yield return 2.0;
        GD.Print($"MESSUNG-BAU ohne rampe: erkannt {_spots.Count}, hinweise {string.Join(" | ", _spotHints.Select(h => h.Text))}");
        StepDone("ohne rampe");
        for (int i = -2; i <= 2; i++) Rod(new(-1.45f, 0.02f, i * 0.1f), new(-0.08f, 0.97f, i * 0.1f), 0.04f);
        yield return 2.0;
        GD.Print($"MESSUNG-BAU mit rampe: {string.Join(" | ", _spots.Select(Plaetze.Describe))}");
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        _rig.MinSize = 1.5f;
        _rig.Position = InWorld(w, _stands[0].Site, default) + _terrain.Position;
        _cam.Size = 1.8f;
        StepDone("übernommen");
        Sim.Dorf.Foermling? f;
        while ((f = w.Village.Members.FirstOrDefault(m => m.AtSpot && m.Action == ActionKind.Sleep)) == null) yield return 0.02;
        yield return 0.8;
        if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        StepDone("geht hinauf");
        yield return 2.5;
        float Up() => (GetNode<Node3D>($"../Presentation/VillagerView/{f.Name}").Position.Y - InWorld(w, _stands[0].Site, default).Y) * Meters;
        for (int i = 0; i < 200 && Up() < 0.9f; i++) yield return 0.1; // bei wenigen Bildern je Sekunde dauert es länger
        GD.Print($"MESSUNG-BAU {f.Name} {Thoughts.Explain(f, w)}, {Up():0.00} m über dem Boden");
        if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
        StepDone("schläft oben");
        yield return 5.0;
    }
}
