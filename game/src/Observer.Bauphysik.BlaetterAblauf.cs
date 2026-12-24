using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf der Blätter ("-- --bauphysik=blaetter"): ein Bündel aus dem Baukasten fallen lassen (wie schnell),
/// eines auf eine schräge Stange legen (rutscht es?), ein Laubbett aus sechs Bündeln, dann 30 Bündel auf ein festes Gerüst:
/// Physikzeit je Schritt und ob alles einschläft.
/// </summary>
public partial class Observer
{
    private IEnumerable<double> BlaetterScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        // (1) aus 1,5 m fallen lassen
        foreach (var d in Take("blaetter")) yield return d;
        var l = _taken;
        foreach (var d in Seq(Wheel(1.5f), Move(new Vector3(0.6f, 0, 0.3f), 0.8f))) yield return d;
        yield return 0.8;
        float top = 0f;
        ScriptButton(MouseButton.Left, false);
        double t0 = Now;
        while (Now - t0 < 3.0)
        {
            yield return 1.0 / 60.0;
            top = Mathf.Max(top, l.Body.LinearVelocity.Length());
            if (Now - t0 > 0.3 && l.Body.LinearVelocity.Length() < 0.01f) break;
        }
        GD.Print($"MESSUNG-BLAETTER fallen: masse {l.Body.Mass:0.00} kg, größte geschwindigkeit {top:0.00} m/s, liegt auf {LocalOf(l).Y:0.00} m nach {Now - t0:0.0} s, schläft {l.Body.Sleeping}");
        StepDone("fallen gelassen");
        // (2) auf zwei schräge Stangen (wie Sparren), 30 cm auseinander, fest, 30° geneigt
        var poleTf = new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(30f)), new Vector3(-0.4f, 0.6f, -0.6f));
        AddFixed(MakeStick(new System.Random(5)), poleTf);
        AddFixed(MakeStick(new System.Random(6)), poleTf with { Origin = poleTf.Origin + new Vector3(0, 0, 0.3f) });
        poleTf = poleTf with { Origin = poleTf.Origin + new Vector3(0, 0, 0.15f) };
        var onPole = poleTf * new Vector3(0.1f, 0.12f, 0) + PhysOrigin;
        var l2 = MakeLeaves(new System.Random(11));
        AddFixed(l2, new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(30f)), onPole - PhysOrigin + Vector3.Up * 0.05f), freeze: false);
        var start = l2.Body.GlobalPosition;
        yield return 4.0;
        GD.Print($"MESSUNG-BLAETTER auf zwei schrägen stangen (30°): gerutscht {(l2.Body.GlobalPosition - start).Length() * 100:0} cm, höhe {LocalOf(l2).Y:0.00} m, schläft {l2.Body.Sleeping}");
        StepDone("auf schräger stange");
        // (3) Laubbett: sechs Bündel nebeneinander am Boden
        ResetPieces();
        yield return 0.3;
        for (int i = 0; i < 6; i++)
        {
            var b = MakeLeaves(new System.Random(100 + i));
            AddFixed(b, new Transform3D(new Basis(Vector3.Up, 0.3f * i), new Vector3(-0.4f + 0.42f * (i % 3), 0.15f, -0.2f + 0.36f * (i / 3))), freeze: false);
        }
        yield return 4.0;
        GD.Print($"MESSUNG-BLAETTER laubbett: {LeafCount()} bündel in {_pieces.Count} körpern, höchstes {(_pieces.Max(p => LocalOf(p).Y)):0.00} m, schlafen {_pieces.Count(Asleep)}");
        StepDone("laubbett", true);
        // (4) 30 Bündel auf ein festes Gerüst (zwei schräge Äste mit First)
        ResetPieces();
        yield return 0.3;
        var frame = new[]
        {
            new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(50f)), new Vector3(-0.5f, 0.75f, -0.6f)),
            new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(50f)), new Vector3(-0.5f, 0.75f, 0.6f)),
            new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(130f)), new Vector3(0.5f, 0.75f, -0.6f)),
            new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(130f)), new Vector3(0.5f, 0.75f, 0.6f)),
            new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(90f)), new Vector3(0f, 1.55f, 0f)),
        };
        for (int i = 0; i < frame.Length; i++) AddFixed(MakeBranch(new System.Random(40 + i)), frame[i]);
        var rng = new System.Random(3);
        for (int i = 0; i < 30; i++)
        {
            var b = MakeLeaves(new System.Random(200 + i));
            AddFixed(b, new Transform3D(new Basis(Vector3.Up, (float)rng.NextDouble() * 3f), new Vector3((float)rng.NextDouble() * 1.6f - 0.8f, 1.9f + 0.1f * i, (float)rng.NextDouble() * 1.4f - 0.7f)), freeze: false);
            if (i % 5 == 4) yield return 0.2;
        }
        yield return 2.0;
        double sum = 0, most = 0;
        int frames = 0;
        for (int t = 0; t < 50; t++)
        {
            yield return 0.1;
            double ms = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0;
            sum += ms; most = System.Math.Max(most, ms); frames++;
        }
        var leaves = _pieces.Where(p => p.IsLeaves).ToList();
        GD.Print($"MESSUNG-BLAETTER 30 bündel auf gerüst: physik mittel {sum / frames:0.00} ms, größte {most:0.00} ms, auf dem gerüst {leaves.Count(p => PlaceOf(p).Y > 0.3f)}, am boden {leaves.Count(p => PlaceOf(p).Y <= 0.3f)}");
        yield return 15.0;
        GD.Print($"MESSUNG-BLAETTER nach 20 s: schlafen {leaves.Count(Asleep)}/{leaves.Count}, noch da {leaves.Count(InPlay)}, flächen {_pieces.Count(p => p.Thatch != null)}");
        StepDone("30 bündel");
    }

    /// <summary>Teil direkt in den Versuch setzen (für Abläufe); <paramref name="freeze"/> macht es fest wie ein Gerüst.</summary>
    private void AddFixed(Piece p, Transform3D local, bool freeze = true)
    {
        p.Body.Transform = local;
        p.Prev = p.Curr = new Transform3D(local.Basis, local.Origin + PhysOrigin);
        _bp!.AddChild(p.Body);
        PlaceChain(p, local, _bp);
        foreach (var b in BodiesOf(p)) b.Freeze = freeze;
        _bpView!.AddChild(p.View);
        _pieces.Add(p);
    }
}
