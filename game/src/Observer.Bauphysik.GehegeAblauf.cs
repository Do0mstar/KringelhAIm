using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „Gehege“ ("-- --lichtung --bauphysik=gehege:N", ADR 0026): 1 Zaun mit Lücke (Hinweis), 2 geschlossen
/// und erkannt, 3 „Fertig“, 4 ein Förmling führt ein Tier, 5 das erste Tier ist drin, 6 versorgt. Am besten --uhr=7 --tempo=20.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> GehegeScript()
    {
        var w = _host.Sim.World;
        foreach (var g in w.Village.GatherGoals.ToList()) w.Village.SetGatherGoal(w, g.Good.Id, 0); // Zeit zum Fangen
        yield return 0.3;
        const int posts = 20;
        const float radius = 1.3f;
        void Post(int i)
        {
            var p = MakeStraight(1.0f + 0.12f * (i % 3), 0.035f, i);
            float a = i * Mathf.Tau / posts;
            AddFixed(p, new Transform3D(new Basis(Vector3.Up, Vector3.Left, Vector3.Back), new Vector3(Mathf.Cos(a) * radius, 0.25f + 0.06f * (i % 3), Mathf.Sin(a) * radius)), freeze: true);
        }
        for (int i = 2; i < posts; i++) Post(i);
        yield return 1.5;
        GD.Print($"MESSUNG-BAU lücke: erkannt {_spots.Count}, {string.Join(" | ", _spotHints.Select(h => $"{h.Text} bei {h.Center}"))}");
        StepDone("lücke");
        Post(0);
        Post(1);
        yield return 2.0;
        GD.Print($"MESSUNG-BAU gehege: {string.Join(" | ", _spots.Select(Plaetze.Describe))}");
        StepDone("erkannt");
        yield return 0.3;
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        StepDone("fertig");
        _rig.Position = InWorld(w, _stands[0].Site, default) + _terrain.Position;
        _cam.Size = 4f;
        var pen = w.Building.Spots.First(s => s.Kind == Sim.Bauen.SpotKind.Pen);
        var goals = new (string Name, System.Func<bool> Done)[]
        {
            ("führt ein tier", () => w.Village.Members.Any(m => m.Leading != null)),
            ("tier im gehege", () => pen.Herd.Count > 0),
            ("versorgt", () => pen.Trough > 0f),
        };
        foreach (var (name, done) in goals)
        {
            while (!done()) yield return 0.05;
            yield return 0.6;
            GD.Print($"MESSUNG-BAU {name} um {w.Calendar.TimeOfDay(w.Tick) * 24f:0.0} Uhr: {Plaetze.Describe(pen, w)} | " + string.Join(" | ", w.Village.Members.Select(m => $"{m.Name} {Thoughts.Explain(m, w)}, Freude {m.Joy:0.00}, sagt {Thoughts.Bubble(m, w)}")));
            if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
            StepDone(name);
        }
        yield return 5.0;
    }
}
