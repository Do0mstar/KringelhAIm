using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Bildprüfung des Bindens ("-- --bauphysik=binden:N"): zwei Äste eingraben, First auflegen und mit der Leertaste an beide
/// Gabeln binden, vier Äste anlehnen, oben binden und unten eingraben, 30 s stehen lassen; First gehalten verschieben;
/// Überlast; Bindung mit Rechtsklick lösen; zum Schluss ein Dreibein aus drei Ästen.
/// </summary>
public partial class Observer
{
    /// <summary>Gehaltenen Ast mit der Leertaste binden (und, wenn <paramref name="dig"/>, danach eingraben).</summary>
    private IEnumerable<double> BindHeld(Piece p, string name, bool dig, int binds = 1)
    {
        for (int t = 0; t < binds + (dig ? 2 : 0); t++)
        {
            int before = _lashings.Count;
            string preview = _spaceLabel.Visible ? _spaceLabel.Text : "-";
            PressSpace();
            yield return Gerüst.DigTime + 0.4;
            GD.Print($"MESSUNG-BAU {name} leertaste ({preview}): bindungen {before} → {_lashings.Count}, steckt {p.Stuck}{(_noteLabel.Visible ? $", hinweis „{_noteLabel.Text}“" : "")}");
            { string? why = p.Stuck ? "steckt" : DigProblem(p, out _, out _, out _, out _); GD.Print($"MESSUNG-BAU   eingraben: {why ?? "geht"}"); }
            GD.Print("MESSUNG-BAU   steckende: " + string.Join(" ", _pieces.Where(q => q.Stuck).Select(q => $"{TiltOf(q):0}°")) + " · bindungen: " + string.Join(" ", _lashings.Select(l => { var w = l.A.Body.GlobalTransform * l.La - PhysOrigin; var e = (l.B.Body.GlobalTransform * l.Lb) - (l.A.Body.GlobalTransform * l.La); return $"({w.X:0.00} {w.Y:0.00} {w.Z:0.00}) {e.Length() * 100:0}cm"; })));
            if (dig ? p.Stuck : _lashings.Count - before == 0 || t + 1 >= binds) break;
        }
    }

    /// <summary>Ast nahe der Gabel packen, Fuß bei <paramref name="foot"/> aufsetzen, oben an <paramref name="rest"/> lehnen, binden.</summary>
    private IEnumerable<double> LeanOn(Func<Vector3> rest, Vector3 side, string name, bool dig)
    {
        foreach (var d in Take("ast", 0.42f)) yield return d;
        var pole = _taken;
        _poles.Add(pole);
        var grab = pole.Body.GlobalTransform * _grabLocal;
        var tr = pole.Body.GlobalTransform;
        var e1 = tr * new Vector3(-pole.Length / 2, 0, 0);
        var e2 = tr * new Vector3(pole.Length / 2, 0, 0);
        float toBottom = Mathf.Max((grab - e1).Length(), (grab - e2).Length());
        // Fuß so weit weg, dass der Ast knapp unter der Hand am Ziel anliegt
        var r1 = rest();
        float reach = toBottom - 0.1f;
        float h = Mathf.Sqrt(Mathf.Max(0.09f, reach * reach - r1.Y * r1.Y));
        var foot = Flat(r1) + Flat(side).Normalized() * h;
        if (foot.Length() > WorkRadius - 0.2f) foot = foot.Normalized() * (WorkRadius - 0.2f); // der Fuß muss auf der Baufläche stehen
        foreach (var d in Seq(Wheel(2.6f), Move(foot, 1.6f))) yield return d;
        yield return 1.5;
        foreach (var d in Lift(_handY - (LowestY(pole) - 0.01f), 0.6f)) yield return d;
        yield return 0.6;
        var r = rest();
        var footNow = Flat(pole.Body.GlobalTransform * new Vector3((grab - e1).Length() > (grab - e2).Length() ? -pole.Length / 2 : pole.Length / 2, 0, 0) - PhysOrigin);
        var dir = (r - footNow).Normalized();
        var to = footNow + dir * (toBottom + 0.05f);
        foreach (var d in Move((foot + Flat(to)) / 2f, 1.0f)) yield return d;
        foreach (var d in Lift(to.Y + 0.1f, 0.6f)) yield return d;
        foreach (var d in Move(to with { Y = 0 }, 1.0f)) yield return d;
        foreach (var d in Lift(to.Y - 0.05f, 0.5f)) yield return d;
        yield return 1.0;
        { var tp = pole.Body.GlobalTransform; var lo = LowestY(pole); GD.Print($"MESSUNG-BAU {name} vor der leertaste: unten {lo:0.00} m, neigung {90f - TiltOf(pole):0}°, ziel ({r.X:0.00} {r.Y:0.00} {r.Z:0.00}), hand ({(_hand - PhysOrigin).X:0.00} {(_hand - PhysOrigin).Y:0.00} {(_hand - PhysOrigin).Z:0.00})"); }
        foreach (var d in BindHeld(pole, name, dig)) yield return d;
        foreach (var d in DropAndWait(pole, name)) yield return d;
        var l = LocalOf(pole);
        GD.Print("MESSUNG-BAU   danach steckende: " + string.Join(" ", _pieces.Where(q => q.Stuck).Select(q => $"{TiltOf(q):0}°")) + $", first auf {(_pieces.Count > 2 ? LocalOf(_pieces[2]).Y : 0):0.00}");
        GD.Print($"MESSUNG-BAU {name}: mitte ({l.X:0.00} {l.Y:0.00} {l.Z:0.00}), neigung {90f - TiltOf(pole):0}° gegen den boden, steckt {pole.Stuck}");
    }

    private float MaxMove(List<Piece> parts, List<Vector3> before) =>
        parts.Select((p, i) => _pieces.Contains(p) ? (LocalOf(p) - before[i]).Length() : 99f).Max();

    private IEnumerable<double> BindenScript()
    {
        var forks = new List<Piece>();
        _poles.Clear();
        _scriptMouse = ScreenOf(new Vector3(0, 0, 0));
        StepDone("baukasten");
        yield return 0.5;
        foreach (var d in PlantFork(new Vector3(-0.5f, 0, 0), 0.3f, 1, false)) yield return d;
        forks.Add(_taken);
        foreach (var d in PlantFork(new Vector3(0.5f, 0, 0), 0.3f, 2, false)) yield return d;
        forks.Add(_taken);
        // First in die Gabeln senken und gehalten an beide binden
        var crotches = forks.Select(f => f.Body.GlobalTransform * f.Crotch - PhysOrigin).ToList();
        float crotch = crotches.Max(c => c.Y);
        var mid = Flat((crotches[0] + crotches[1]) / 2f);
        var line = Flat(crotches[1] - crotches[0]).Normalized();
        foreach (var d in Take("ast", 0f)) yield return d;
        var ridge = _taken;
        foreach (var d in Seq(Wheel(crotch + 0.45f), Move(mid, 1.5f))) yield return d;
        yield return 1.5;
        foreach (var d in AlignYaw(ridge, Vector3.Right, line, "first")) yield return d;
        foreach (var d in Lift(crotch + 0.1f, 1.0f)) yield return d;
        yield return 1.0;
        GD.Print("MESSUNG-BAU first gesenkt, steckende: " + string.Join(" ", _pieces.Where(q => q.Stuck).Select(q => $"{TiltOf(q):0}°")));
        foreach (var d in BindHeld(ridge, "first", false, binds: 3)) yield return d;
        foreach (var d in DropAndWait(ridge, "first")) yield return d;
        yield return 1.0;
        GD.Print($"MESSUNG-BAU first gebunden: auf {LocalOf(ridge).Y:0.00} m, bindungen {_lashings.Count}");
        foreach (var f in forks) { var c = f.Body.GlobalTransform * f.Crotch - PhysOrigin; GD.Print($"MESSUNG-BAU gabel: kerbe ({c.X:0.00} {c.Y:0.00} {c.Z:0.00}), neigung {TiltOf(f):0}°, steckt {f.Stuck}"); }
        foreach (var l in _lashings) { var w = l.A.Body.GlobalTransform * l.La - PhysOrigin; GD.Print($"MESSUNG-BAU bindung bei ({w.X:0.00} {w.Y:0.00} {w.Z:0.00})"); }
        StepDone("first an beide gabeln gebunden");
        // vier Äste anlehnen, oben binden, unten eingraben
        float[] xs = { 0.2f, 0.4f, 0.6f, 0.8f }; // Anteil zwischen den Kerben
        for (int i = 0; i < 4; i++)
        {
            float x = xs[i], side = i % 2 == 0 ? 1f : -1f;
            Vector3 Rest()
            {
                // Punkt zwischen den Kerben, auf die Achse des Firsts gelegt, knapp darüber
                var c0 = forks[0].Body.GlobalTransform * forks[0].Crotch;
                var c1 = forks[1].Body.GlobalTransform * forks[1].Crotch;
                var p = c0.Lerp(c1, x);
                var tr = ridge.Body.GlobalTransform;
                var axis = ridge.Segs.Select(s => ClosestOnSegments(p, p, tr * s.From, tr * s.To).Item2).OrderBy(q => q.DistanceTo(p)).First();
                return axis - PhysOrigin + Vector3.Up * (ridge.Radius + 0.05f);
            }
            var across = Vector3.Up.Cross(Flat(forks[1].Body.GlobalPosition - forks[0].Body.GlobalPosition)).Normalized();
            foreach (var d in LeanOn(Rest, across * side, $"ast {i + 3}", true)) yield return d;
        }
        GD.Print($"MESSUNG-BAU vier äste angelehnt: bindungen {_lashings.Count}, stecken {_poles.Count(p => p.Stuck)}/4");
        StepDone("vier äste gebunden und eingegraben");
        // 30 s stehen lassen
        var parts = forks.Append(ridge).Concat(_poles).Where(_pieces.Contains).ToList();
        var before = parts.Select(LocalOf).ToList();
        yield return 30.0;
        GD.Print($"MESSUNG-BAU gerüst gebunden nach 30 s: größte bewegung {MaxMove(parts, before) * 100:0.0} cm, first auf {LocalOf(ridge).Y:0.00} m, bindungen {_lashings.Count}, schlafend {parts.Count(p => _pieces.Contains(p) && p.Body.Sleeping)}/{parts.Count}, eingeschlafen {_settleCount} mal, unruhig: {_restless}");
        StepDone("30 s gestanden");
        // gehalten verschieben: den First greifen und 20 cm an den Gabeln entlang schieben, loslassen
        {
            Vector3 LashAt(Lashing l) => (l.A.Body.GlobalTransform * l.La) - PhysOrigin;
            var ridgeLash = _lashings.Where(l => l.A == ridge || l.B == ridge).ToList();
            var at0 = ridgeLash.Select(LashAt).ToList();
            var r0 = LocalOf(ridge);
            var along = Flat(ridge.Body.GlobalBasis.X).Normalized();
            foreach (var d in Press(ridge, TopOf(ridge, 0f))) yield return d;
            var hand0 = _hand - PhysOrigin;
            foreach (var d in Move(hand0 + along * 0.2f, 1.5f)) yield return d;
            yield return 1.0;
            var held = LocalOf(ridge);
            foreach (var d in DropAndWait(ridge, "first verschoben")) yield return d;
            var dropped = LocalOf(ridge);
            yield return 5.0;
            GD.Print($"MESSUNG-BAU first gehalten verschoben: {(held - r0).Dot(along) * 100:0} cm am ast entlang, nach dem loslassen in 5 s {(LocalOf(ridge) - dropped).Length() * 100:0.0} cm, auf {LocalOf(ridge).Y:0.00} m, bindungen am first {ridgeLash.Count(_lashings.Contains)}/{ridgeLash.Count}, steckende {_pieces.Count(p => p.Stuck)}");
        }
        StepDone("gebundenen first verschoben");
        // Überlast: kräftiger Stoß gegen den First
        int n0 = _lashings.Count;
        var p0 = LocalOf(ridge);
        ridge.Body.Sleeping = false;
        ridge.Body.ApplyImpulse(new Vector3(0, 0, 25f));
        yield return 2.0;
        GD.Print($"MESSUNG-BAU stoß 25 Ns: bindungen {n0} → {_lashings.Count}, first {(LocalOf(ridge) - p0).Length() * 100:0} cm bewegt");
        if (_pieces.Contains(ridge))
        {
            ridge.Body.Sleeping = false;
            ridge.Body.ApplyImpulse(new Vector3(0, 0, 120f));
            yield return 3.0;
            if (_pieces.Contains(ridge)) GD.Print($"MESSUNG-BAU stoß 120 Ns: bindungen {_lashings.Count}, first auf {LocalOf(ridge).Y:0.00} m");
        }
        StepDone("überlast");
        // Lösen mit Rechtsklick
        if (_lashings.FirstOrDefault() is { } any)
        {
            int n1 = _lashings.Count;
            _scriptMouse = ScreenOf(any.View.Position);
            yield return 0.3;
            bool hover = _lashHover == any;
            ScriptButton(MouseButton.Right, true);
            ScriptButton(MouseButton.Right, false);
            yield return 0.3;
            GD.Print($"MESSUNG-BAU rechtsklick auf bindung: hervorgehoben {hover}, bindungen {n1} → {_lashings.Count}");
        }
        StepDone("gelöst");
        // Dreibein: ein Ast eingegraben, zwei angelehnt und oben gebunden (ihre Füße stehen nur auf)
        ResetPieces();
        _poles.Clear();
        yield return 0.5;
        GD.Print($"MESSUNG-BAU neu anfangen: teile {_pieces.Count}, bindungen {_lashings.Count}");
        foreach (var d in PlantFork(new Vector3(0f, 0, 0), 0.3f, 9, false)) yield return d;
        var mast = _taken;
        var top = mast.Body.GlobalTransform * mast.Crotch - PhysOrigin;
        for (int i = 0; i < 2; i++)
        {
            float a = Mathf.DegToRad(120f * i + 30f);
            var foot = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.2f;
            Vector3 Rest() => mast.Body.GlobalTransform * mast.Crotch - PhysOrigin + new Vector3(0, -0.15f, 0) + foot.Normalized() * 0.09f;
            foreach (var d in LeanOn(Rest, foot, $"dreibein {i + 2}", false)) yield return d;
        }
        var tri = _poles.Prepend(mast).Where(_pieces.Contains).ToList();
        var triBefore = tri.Select(LocalOf).ToList();
        yield return 20.0;
        GD.Print($"MESSUNG-BAU dreibein nach 20 s: größte bewegung {MaxMove(tri, triBefore) * 100:0.0} cm, spitze auf {(mast.Body.GlobalTransform * mast.Crotch - PhysOrigin).Y:0.00} m (vorher {top.Y:0.00}), bindungen {_lashings.Count}");
        StepDone("dreibein steht");
    }
}
