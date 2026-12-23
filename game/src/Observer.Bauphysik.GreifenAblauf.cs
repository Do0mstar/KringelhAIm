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
    }
}
