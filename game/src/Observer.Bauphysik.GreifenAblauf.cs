using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=greifen": ein langer Ast liegt am Boden; an jedem Glied und an der Gabel wird mit der
/// Maus geklickt. Hält die Hand danach den Ast, und am richtigen Glied?
/// </summary>
public partial class Observer
{
    private IEnumerable<double> GreifenScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        var p = MakeBranch(new System.Random(7));
        AddFixed(p, new Transform3D(new Basis(Vector3.Up, 0.4f), new Vector3(0, 0.15f, 0)), freeze: false);
        yield return 3.0;
        // je Glied ein Punkt oben auf dem Holz (Mitte eines Schaftstücks), dazu die Gabelspitze; jedes Mal neu bestimmt,
        // denn der Ast liegt nach dem Loslassen woanders
        var bodies = BodiesOf(p).ToList();
        int ok = 0, tries = bodies.Count + 1;
        for (int k = 0; k < tries; k++)
        {
            string name;
            Vector3 at;
            RigidBody3D part;
            if (k < bodies.Count)
            {
                var segs = Enumerable.Range(0, p.Segs.Count).Where(i => p.Chain == null || p.Chain.SegPart[i] == k).ToList();
                int i0 = segs.OrderBy(i => { var m = (p.Segs[i].From + p.Segs[i].To) / 2f; return Mathf.Abs(m.Y) + Mathf.Abs(m.Z) - 0.1f * p.Segs[i].From.DistanceTo(p.Segs[i].To); }).First();
                var tf = bodies[k].GlobalTransform;
                (name, at, part) = ($"glied {k + 1}", tf * ((p.Segs[i0].From + p.Segs[i0].To) / 2f) + Vector3.Up * p.Segs[i0].R * 0.8f, bodies[k]);
            }
            else
            {
                var last = bodies[^1].GlobalTransform;
                int tip = Enumerable.Range(0, p.Segs.Count).OrderByDescending(i => p.Segs[i].To.X).First();
                var w = last * p.Segs[tip].To.Lerp(p.Segs[tip].From, 0.15f);
                (name, at, part) = ("gabel", w + Vector3.Up * p.Segs[tip].R * 0.8f, BodyNear(p, w));
            }
            _scriptMouse = ScreenOf(at - PhysOrigin);
            yield return 0.2;
            var hit = PieceHit(_scriptMouse.Value);
            ScriptButton(MouseButton.Left, true);
            yield return 0.3;
            bool held = _held == p;
            bool right = held && BodyAt(p, _grabLocal) == part;
            if (held && right) ok++;
            GD.Print($"MESSUNG-GREIFEN {name}: treffer {(hit?.Piece == p ? "ast" : hit == null ? "nichts" : "anderes")}, gehalten {held}, am richtigen glied {right}");
            ScriptButton(MouseButton.Left, false);
            yield return 2.0;
        }
        GD.Print($"MESSUNG-GREIFEN ergebnis: {ok} von {tries} stellen greifbar, glieder {bodies.Count}");
        StepDone("greifen", true);

        // (2) Gabel nach unten: am Schaftende fassen, die Gabel hängt unten; senken, Leertaste gräbt die Gabel ein
        ResetPieces();
        yield return 0.3;
        foreach (var d in Take("ast", -0.42f)) yield return d;
        var a = _taken;
        foreach (var d in Move(new Vector3(0, 0, 0), 1.2f)) yield return d;
        yield return 0.8;
        foreach (var d in Wheel(_handY - 0.7f)) yield return d;
        yield return 0.8;
        var forkEnd = EndAt(a, 1); var baseEnd = EndAt(a, -1);
        GD.Print($"MESSUNG-GREIFEN gabel unten vorher: gabel {(forkEnd.Y < baseEnd.Y ? "unten" : "oben")}, aktion {SpaceAction(a).Action}, grund {DigProblem(a, out _, out _, out _, out _) ?? "keiner"}");
        PressSpace();
        yield return Gerüst.DigTime + 0.3;
        ScriptButton(MouseButton.Left, false);
        var axis0 = (EndAt(a, -1) - EndAt(a, 1)).Normalized();
        yield return 5.0;
        var axis1 = (EndAt(a, -1) - EndAt(a, 1)).Normalized();
        GD.Print($"MESSUNG-GREIFEN gabel unten eingegraben: steckt {a.Stuck}, ende {(a.BuriedSign > 0 ? "gabel" : "schaft")}, tiefe {a.Depth * 100:0} cm, neigung {Mathf.RadToDeg(Mathf.Acos(axis1.Y)):0}°, in 5 s gekippt {Mathf.RadToDeg(axis0.AngleTo(axis1)):0.0}°, schläft {Asleep(a)}");
        StepDone("gabel unten eingegraben", true);
        // zweiten Ast oben anbinden, dann die Bindung lösen; danach noch einen auflegen
        var top = EndAt(a, -1) - PhysOrigin - axis1 * 0.25f;
        foreach (var d in Take("ast", 0f)) yield return d;
        var b = _taken;
        foreach (var d in Seq(Wheel(top.Y + 0.4f), Move(Flat(top), 1.2f))) yield return d;
        foreach (var d in Lift(top.Y + 0.06f, 0.8f)) yield return d;
        yield return 0.5;
        string act = SpaceAction(b).Action ?? "nichts";
        PressSpace();
        yield return Bast.WrapTime + 0.2;
        ScriptButton(MouseButton.Left, false);
        yield return 3.0;
        int bound = _lashings.Count;
        GD.Print($"MESSUNG-GREIFEN gabel unten gebunden: aktion {act}, bindungen {bound}, a steckt {a.Stuck}, b auf {LocalOf(b).Y:0.00} m");
        foreach (var l in _lashings.ToList()) Unbind(l, false);
        yield return 3.0;
        GD.Print($"MESSUNG-GREIFEN gabel unten gelöst: bindungen {_lashings.Count}, a steckt {a.Stuck}, b auf {LocalOf(b).Y:0.00} m");
        StepDone("binden und lösen");
    }
}
