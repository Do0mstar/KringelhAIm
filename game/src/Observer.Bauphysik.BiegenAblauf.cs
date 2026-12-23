using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf der biegsamen Äste ("-- --bauphysik=biegen"): ein Ast an einem Ende gehalten (Biegung), eingegraben,
/// ein zweiter daran gebunden; dann 40 Äste auf der Fläche, Physikzeit je Schritt und wie viele schlafen.
/// "biegen:N:1" rechnet dieselben 40 Äste starr (zum Vergleich).
/// </summary>
public partial class Observer
{
    /// <summary>Größter Knick zwischen zwei Gliedern (Grad).</summary>
    private static float BendOf(Piece p)
    {
        if (p.Chain is not { } c) return 0f;
        float most = 0f;
        for (int k = 0; k + 1 < c.Bodies.Length; k++)
            most = Mathf.Max(most, Mathf.RadToDeg(c.Bodies[k].GlobalBasis.Orthonormalized().GetRotationQuaternion()
                .AngleTo(c.Bodies[k + 1].GlobalBasis.Orthonormalized().GetRotationQuaternion())));
        return most;
    }

    private IEnumerable<double> BiegenScript(bool rigid)
    {
        if (rigid) Biegen.Parts = 1;
        if (!rigid)
        {
            var t = MakeBranch(new System.Random(3));
            var tl = new Transform3D(Basis.Identity, new Vector3(0, 0.4f, 0));
            t.Body.Transform = tl; t.Prev = t.Curr = new Transform3D(Basis.Identity, tl.Origin + PhysOrigin);
            _bp!.AddChild(t.Body); PlaceChain(t, tl, _bp); _bpView!.AddChild(t.View); _pieces.Add(t);
            var last = t.Chain!.Bodies[^1];
            last.Transform = new Transform3D(new Basis(Vector3.Back, 0.35f), Vector3.Zero) * tl;
            for (int q = 0; q < 12; q++) { yield return 0.25; GD.Print($"MESSUNG-BIEGEN frei {q}: knick {BendOf(t):0.0}°, spalt {JointGap(t) * 1000:0} mm, aktiv {string.Join(",", BodiesOf(t).Select(x => PhysicsServer3D.BodyGetState(x.GetRid(), PhysicsServer3D.BodyState.Sleeping)))}"); }
            RemovePiece(t);
        }
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        // (1) Ast am unteren Ende fassen und waagrecht halten: biegt er sich?
        foreach (var d in Take("ast", -0.45f)) yield return d;
        var a = _taken;
        foreach (var d in Move(new Vector3(0, 0, -0.6f), 1.0f)) yield return d;
        yield return 1.5;
        GD.Print($"MESSUNG-BIEGEN gehalten: glieder {BodiesOf(a).Count()}, masse {MassOf(a):0.0} kg, knick {BendOf(a):0.0}°, stoß-spalt {JointGap(a) * 1000:0.0} mm");
        RemovePiece(a);
        yield return 0.3;
        foreach (var d in Take("ast", 0.4f)) yield return d;
        a = _taken;
        foreach (var d in Move(new Vector3(0, 0, 0), 1.2f)) yield return d;
        yield return 0.8;
        foreach (var d in Wheel(_handY - 0.7f)) yield return d;
        yield return 0.8;
        GD.Print($"MESSUNG-BIEGEN vor dem eingraben: neigung {TiltOf(a):0}°, aktion {SpaceAction(a).Action}, grund {DigProblem(a, out _, out _, out _, out _)}");
        PressSpace();
        yield return Gerüst.DigTime + 0.3;
        GD.Print($"MESSUNG-BIEGEN nach dem graben: steckt {a.Stuck} {a.Depth * 100:0} cm, neigung {TiltOf(a):0}°");
        ScriptButton(MouseButton.Left, false);
        for (int q = 0; q < 8; q++) { yield return 0.25; GD.Print($"MESSUNG-BIEGEN los {q}: knick {BendOf(a):0.0}°, schlafen {string.Join(",", BodiesOf(a).Select(x => x.Sleeping))}, w {string.Join(",", BodiesOf(a).Select(x => x.AngularVelocity.Length().ToString("0.00")))}, unten {LowestY(a):0.00}, steckt {a.Stuck}, neigung {TiltOf(a):0}°"); }
        GD.Print($"MESSUNG-BIEGEN eingegraben: steckt {a.Stuck}, knick {BendOf(a):0.0}°, spalt {JointGap(a) * 1000:0.0} mm, neigung {TiltOf(a):0}°");
        StepDone("ast gehalten und eingegraben", true);
        // (2) zweiter Ast an die Gabel gebunden
        var crotch = At(a, a.Crotch) - PhysOrigin;
        foreach (var d in Take("ast", 0f)) yield return d;
        var b = _taken;
        foreach (var d in Seq(Wheel(crotch.Y + 0.4f), Move(Flat(crotch), 1.2f))) yield return d;
        foreach (var d in Lift(crotch.Y + 0.08f, 0.8f)) yield return d;
        yield return 0.5;
        string act = SpaceAction(b).Action ?? "nichts";
        PressSpace();
        yield return Bast.WrapTime + 0.2;
        ScriptButton(MouseButton.Left, false);
        yield return 3.0;
        GD.Print($"MESSUNG-BIEGEN gebunden: aktion {act}, bindungen {_lashings.Count}, knick a {BendOf(a):0.0}°, b {BendOf(b):0.0}°, b auf {LocalOf(b).Y:0.00} m");
        StepDone("zweiter ast gebunden");
        // (3) 40 Äste: Physikzeit je Schritt, schlafen sie?
        ResetPieces();
        yield return 0.3;
        var rng = new System.Random(7);
        for (int i = 0; i < 40; i++)
        {
            var p = MakeBranch(rng);
            float ang = i * 0.61f;
            var at = new Vector3(Mathf.Cos(ang) * 0.9f * (i % 3) / 2f, 0.15f + 0.12f * (i / 6), Mathf.Sin(ang) * 0.9f * (i % 3) / 2f);
            var basis = new Basis(Vector3.Up, ang * 1.7f);
            p.Body.Transform = new Transform3D(basis, at);
            p.Prev = p.Curr = new Transform3D(basis, at + PhysOrigin);
            _bp!.AddChild(p.Body);
            PlaceChain(p, p.Body.Transform, _bp);
            _bpView!.AddChild(p.View);
            _pieces.Add(p);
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
        GD.Print($"MESSUNG-BIEGEN 40 äste {(rigid ? "starr" : $"{Biegen.Parts} glieder")}: physik mittel {sum / frames:0.00} ms, größte {most:0.00} ms, körper {_pieces.Sum(p => BodiesOf(p).Count())}");
        yield return 15.0;
        int asleep = _pieces.Count(Asleep);
        GD.Print($"MESSUNG-BIEGEN nach 20 s: schlafen {asleep}/{_pieces.Count}, noch da {_pieces.Count}, knick größter {_pieces.Max(BendOf):0.0}°, spalt größter {_pieces.Max(JointGap) * 1000:0.0} mm");
        StepDone("40 äste");
    }

    /// <summary>Größter Abstand (m) an einem Stoß: wie gut die Kette zusammenhält.</summary>
    private static float JointGap(Piece p)
    {
        if (p.Chain is not { } c) return 0f;
        float most = 0f;
        for (int k = 0; k + 1 < c.Bodies.Length; k++)
            most = Mathf.Max(most, (c.Bodies[k].GlobalTransform * c.Joint[k]).DistanceTo(c.Bodies[k + 1].GlobalTransform * c.Joint[k]));
        return most;
    }
}
