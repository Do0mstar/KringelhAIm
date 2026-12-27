using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf des Erkennens ("-- --lichtung --bauphysik=erkennen:N", ADR 0026): legt auf ein Feld Feuerstelle, Bett
/// unter einem Dach und Trockengestell, meldet, was erkannt wurde, und lässt es stehen. 1 fast (vier Steine, drei Bündel),
/// 2 alles liegt, 3 erkannt, 4 „Fertig“: steht in der Welt, 5 wieder geöffnet (nichts verrutscht), 6 wieder fertig.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> ErkennenScript(string? weiter = null)
    {
        _scriptMouse = ScreenOf(new Vector3(0, 0, 2.2f));
        yield return 0.3;
        int seed = 0;
        void Drop(Piece p, Basis b, Vector3 at) => AddFixed(p, new Transform3D(b, at), freeze: false);
        void Stone(int i)
        {
            float a = Mathf.Tau * i / 7f;
            Drop(MakeStone(new System.Random(50 + i), new Color(StoneColors[i % StoneColors.Length])), new Basis(Vector3.Up, -a + Mathf.Pi / 2f), RingAt + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.52f + Vector3.Up * 0.14f);
        }
        void Leaves(int i) => Drop(MakeLeaves(new System.Random(100 + i)), new Basis(Vector3.Up, 0.2f * i), BedAt + new Vector3((i % 3 - 1) * 0.3f, 0.12f + 0.02f * (i / 3), (i / 3 - 0.5f) * 0.26f));
        // Ast senkrecht, ein Stück im Boden, wie mit der Leertaste eingegraben
        void Post(float x, float z, float height, float lean = 0f)
        {
            var p = MakeStraight(height + 0.3f, 0.035f, seed++);
            var up = new Vector3(0, Mathf.Cos(lean), Mathf.Sin(lean));
            Drop(p, new Basis(up, Vector3.Up.Cross(Vector3.Right).Normalized().Cross(up).Normalized(), Vector3.Forward).Orthonormalized(), new Vector3(x, 0, z) + up * (height - 0.3f) / 2f);
            foreach (var b in BodiesOf(p)) b.Freeze = true;
        }
        void Bar(Vector3 a, Vector3 b)
        {
            var x = (b - a).Normalized();
            var p = MakeStraight(a.DistanceTo(b), 0.03f, seed++);
            Drop(p, new Basis(x, Vector3.Up, x.Cross(Vector3.Up)).Orthonormalized(), (a + b) / 2f);
            foreach (var body in BodiesOf(p)) body.Freeze = true;
        }

        for (int i = 0; i < 4; i++) Stone(i);
        for (int i = 0; i < 3; i++) Leaves(i);
        yield return 2.5;
        GD.Print($"MESSUNG-BAU fast: {string.Join(" | ", _spotHints.Select(h => h.Text))}; erkannt {_spots.Count}");
        StepDone("fast");
        for (int i = 4; i < 7; i++) Stone(i);
        for (int i = 3; i < 6; i++) Leaves(i);
        for (int i = 0; i < 3; i++) Drop(MakeStick(new System.Random(70 + i)), new Basis(Vector3.Up, i * 1.1f), RingAt + new Vector3(0, 0.12f + 0.1f * i, 0));
        // Trockengestell: zwei Pfosten, eine Stange darauf
        Post(RackAt.X, RackAt.Z - 0.6f, 1.0f);
        Post(RackAt.X, RackAt.Z + 0.6f, 1.0f);
        Bar(RackAt + new Vector3(0, 1.03f, -0.72f), RackAt + new Vector3(0, 1.03f, 0.72f));
        // niedriges Dach über dem Bett: vier Pfosten, zwei Stangen, Blätter obendrauf
        foreach (float x in new[] { -0.55f, 0.55f }) foreach (float z in new[] { -0.5f, 0.5f }) Post(BedAt.X + x, BedAt.Z + z, 0.75f);
        foreach (float z in new[] { -0.5f, 0f, 0.5f }) Bar(BedAt + new Vector3(-0.7f, 0.78f, z), BedAt + new Vector3(0.7f, 0.78f, z));
        for (int i = 0; i < 12; i++) Drop(MakeLeaves(new System.Random(200 + i)), new Basis(Vector3.Up, Mathf.Pi / 2f + 0.1f * i), BedAt + new Vector3((i % 4 - 1.5f) * 0.34f, 0.95f + 0.03f * (i % 2), (i / 4 - 1) * 0.36f));
        if (weiter == "groesse") foreach (float z in new[] { -0.75f, -0.3f }) Post(-0.95f, z, 1.0f); // enge Lücke
        StepDone("alles liegt");
        for (int i = 0; i < 40 && _spots.Count < 3; i++) yield return 0.25;
        yield return 1.5;
        GD.Print($"MESSUNG-BAU erkannt: {string.Join(" | ", _spots.Select(Plaetze.Describe))}; hinweise {string.Join(" | ", _spotHints.Select(h => h.Text))}");
        StepDone("erkannt");
        yield return 0.5;
        int field = _bpField;
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        Report("fertig");
        StepDone("fertig");
        if (weiter != null)
        {
            _rig.MinSize = 1.5f;
            _rig.Position = InWorld(_host.Sim.World, _stands[0].Site, default) + _terrain.Position;
            foreach (var d in weiter == "groesse" ? GroesseScript() : DorfScript()) yield return d;
            yield break;
        }
        yield return 1.0;
        StartBauPhysik(field);
        yield return 0.2;
        var before = _pieces.ToDictionary(p => p, p => p.Body.GlobalPosition);
        foreach (var p in _pieces)
        {
            var m = Motion(p);
            GD.Print($"DEBUG-ERKENNN-frueh leng {p.Length:0.0} stecken {p.Stuck} gefroren {p.Body.Freeze} schlaeft {Asleep(p)} lv {p.Body.LinearVelocity.Length() * 100:0.0} cm/s av {p.Body.AngularVelocity.Length():0.00} motion v {m.V * 100:0.0} w {m.W:0.00}");
        }
        yield return 3.0;
        foreach (var x in before.Where(x => _pieces.Contains(x.Key) && (x.Key.Body.GlobalPosition - x.Value).Length() > 0.05f))
        {
            var p = x.Key; var m = Motion(p);
            GD.Print($"DEBUG-ERKENNN bewegt {p.Kind} leng {p.Length:0.0} stecken {p.Stuck} gefroren {p.Body.Freeze} schläft {Asleep(p)} Kette {p.Chain != null} v {m.V * 100:0.0} cm/s w {m.W:0.00} von {x.Value} nach {p.Body.GlobalPosition}");
        }
        GD.Print($"DEBUG-ERKENNN schlafend {_pieces.Count(Asleep)}/{_pieces.Count}, unruhig: {_restless}");
        GD.Print($"MESSUNG-BAU wieder geöffnet: {_pieces.Count} teile, größte bewegung {before.Where(x => _pieces.Contains(x.Key)).Max(x => (x.Key.Body.GlobalPosition - x.Value).Length()) * 100:0.0} cm, erkannt {_spots.Count}");
        StepDone("wieder geöffnet");
        FinishBauPhysik();
        while (_bp != null) yield return 0.1;
        Report("wieder fertig");
        StepDone("wieder fertig");

        void Report(string when)
        {
            var w = _host.Sim.World;
            GD.Print($"MESSUNG-BAU {when}: bauten {w.Building.Crafts.Count}, plätze {string.Join(" | ", w.Building.Spots.Select(s => $"{s.Id} {Plaetze.Describe(s, w)}"))}");
        }
    }

    /// <summary>
    /// "--bauphysik=dorf:N": wie oben bis Schritt 4, dann läuft die Zeit und die Förmlinge benutzen es: Feuer brennt, Fisch
    /// hängt, jemand schläft im Bett. "=dorf:feuer", ":fisch", ":bett" oder ":schmuck" (eigenes Bett fertig geschmückt, ADR 0028) hält an, sobald das passiert; dann steht die Zeit.
    /// </summary>
    private IEnumerable<double> DorfScript()
    {
        var w = _host.Sim.World;
        int store = w.Village.StorageFields[0];
        w.Stacks.Put(store, Sim.Dorf.GoodsCatalog.Get("aeste"), 20);
        w.Stacks.Put(store, Sim.Dorf.GoodsCatalog.Get("fisch"), 12);
        _cam.Size = 3.4f;
        var done = new HashSet<string>();
        while (done.Count < (_bpScriptUntil == "schmuck" ? 4 : 3))
        {
            string? now =
                w.Building.Fires.Any(f => f.Lit) && done.Add("feuer brennt") ? "feuer brennt"
                : w.Building.Spots.Any(s => s.HangingAmount > 0) && done.Add("fisch hängt") ? "fisch hängt"
                : w.Village.Members.Any(m => m.AtSpot && m.Action == Sim.Lebewesen.ActionKind.Sleep) && done.Add("schläft im bett") ? "schläft im bett"
                : w.Building.Spots.Any(s => s.Decor.Count == 4) && done.Add("schmuck fertig") ? "schmuck fertig" : null;
            if (now != null)
            {
                yield return 1.0; // die Figuren sind angekommen
                GD.Print($"MESSUNG-BAU {now} um {w.Calendar.TimeOfDay(w.Tick) * 24f:0.0} Uhr: " + string.Join(" | ", w.Village.Members.Select(m => $"{m.Name} {Thoughts.Explain(m, w)}, Freude {m.Joy:0.00}, sagt {Thoughts.Bubble(m, w)}")));
                if (now.Contains(_bpScriptUntil)) _bpScriptStop = _bpScriptStep + 1;
                if (_bpScriptStep + 1 >= _bpScriptStop) _host.Sim.Paused = true;
                StepDone(now);
            }
            yield return 0.1;
        }
        yield return 5.0;
    }

    /// <summary>"--bauphysik=groesse:5": Größenvergleich neben der Hütte, dazu einer unterm Dach und einer in einer engen Lücke.</summary>
    private IEnumerable<double> GroesseScript()
    {
        _cam.Size = 1.9f;
        GetNode<Views.VillagerView>("../Presentation/VillagerView").SizeProbe(_stands[0].Site, new[]
        {
            (new Vector3(1.35f, 0, -0.95f), 0.8f, "jetzt 0,8 m"), (new Vector3(2.1f, 0, -1.7f), 1.26f, "vorher 1,26 m"),
            (new Vector3(0.3f, 0.12f, -0.75f), 0.8f, "duckt sich"), (new Vector3(-0.95f, 0, -0.525f), 0.8f, "glitscht durch"),
        });
        yield return 0.5;
        StepDone("größe");
        yield return 5.0;
    }

    private static readonly Vector3 RingAt = new(-0.55f, 0, 0.55f), BedAt = new(0.3f, 0, -0.75f), RackAt = new(0.95f, 0, 0.7f);

    /// <summary>Gerader Ast fester Länge (für Abläufe).</summary>
    private Piece MakeStraight(float len, float r, int seed) =>
        MakeRod(len, len * 0.8f, new List<(Vector3, Vector3, float)> { (new Vector3(-len / 2, 0, 0), new Vector3(len / 2, 0, 0), r) }, new Color(0.42f, 0.28f, 0.15f).Lightened(0.03f * (seed % 4)));
}
