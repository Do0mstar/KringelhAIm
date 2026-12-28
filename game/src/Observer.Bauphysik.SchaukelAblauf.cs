using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf „-- --bauphysik=schaukel“ (Adrians Video vom 28.12.2026: ein Stock im großen Gerüst pendelt endlos): baut
/// ein Gerüst mit Balken und vielen Querhölzern, stößt es an und misst, ob nach einer Weile noch etwas pendelt.
/// </summary>
public partial class Observer
{
    /// <summary>Setzt ein Holz als Querverbindung zwischen zwei Stellen, wie es der Klick tut.</summary>
    private bool SpanBetween(Piece p, Piece from, Vector3 a, Piece to, Vector3 b)
    {
        SpanJoint Joint(Piece w, Vector3 at)
        {
            int i = Enumerable.Range(0, ShaftSegs(w)).OrderBy(k => ClosestOnSegments(at, at, SegTf(w, k) * w.Segs[k].From, SegTf(w, k) * w.Segs[k].To).Item2.DistanceTo(at)).First();
            var (f, t) = (SegTf(w, i) * w.Segs[i].From, SegTf(w, i) * w.Segs[i].To);
            return new SpanJoint(w, i, ClosestOnSegments(at, at, f, t).Item2, (t - f).Normalized(), w.Segs[i].R, false);
        }
        var start = Joint(from, a + PhysOrigin);
        var plan = PlanBeam(p, start, Joint(to, b + PhysOrigin), false);
        if (plan.Why != null) { GD.Print($"MESSUNG-SCHAUKEL nicht setzbar: {plan.Why}"); return false; }
        AddFixed(p, new Transform3D(plan.Pose.Basis, plan.Pose.Origin - PhysOrigin), freeze: false);
        CheckRoom(p, plan, start);
        TieAt(p, start, plan.Q0);
        TieAt(p, plan.End!, plan.Q1);
        foreach (var o in plan.Through) LetPass(p, o);
        _spanCalmUntil = Now + Reihe.SettleTime;
        return true;
    }

    private IEnumerable<double> SchaukelScript()
    {
        int seed = int.TryParse(_bpScriptArg, out int v) ? v : 0;
        var rng = new Random(seed);
        Piece[] posts = { StandPost(new(-0.8f, 0, -0.25f), 11), StandPost(new(0.8f, 0, -0.25f), 12), StandPost(new(-0.8f, 0, 0.25f), 14), StandPost(new(0.8f, 0, 0.25f), 16) };
        yield return 0.5;
        var beams = new List<Piece>();
        for (int z = 0; z < 2; z++)
        {
            float d = z == 0 ? -0.25f : 0.25f, y = 1.2f + 0.3f * (float)rng.NextDouble();
            var b = MakeBranch(new Random(30 + z + seed));
            if (SpanBetween(b, posts[z * 2], new(-0.8f, y, d), posts[z * 2 + 1], new(0.8f, y, d))) beams.Add(b);
            yield return 0.3;
        }
        var rungs = new List<Piece>();
        for (int i = 0; i < 5; i++)
        {
            float x = -0.5f + 0.25f * i, lean = (float)rng.NextDouble() * 0.3f - 0.15f;
            var s = MakeStick(new Random(50 + i + seed * 7));
            Vector3 On(Piece b, float at) { var f = At(b, b.Segs[0].From) - PhysOrigin; var t = At(b, b.Segs[ShaftSegs(b) - 1].To) - PhysOrigin; return f.Lerp(t, (at - f.X) / (t.X - f.X)); }
            if (SpanBetween(s, beams[0], On(beams[0], x), beams[1], On(beams[1], x + lean))) rungs.Add(s);
            yield return 0.3;
        }
        yield return 2.0;
        // Belastung ein Holz nach dem anderen: anstoßen, warten, messen
        foreach (var s in rungs.Concat(beams).ToList())
        {
            foreach (var p in _pieces) SetSleeping(p, false);
            s.Body.ApplyImpulse(new Vector3(6f, 0, 3f), s.Body.GlobalBasis.X * 0.3f);
            yield return 3.0;
            var lo = _pieces.ToDictionary(p => p, p => (Min: p.Body.GlobalPosition, Max: p.Body.GlobalPosition, V: 0f));
            for (int i = 0; i < 60; i++)
            {
                yield return 0.02;
                foreach (var p in _pieces) if (lo.TryGetValue(p, out var r)) lo[p] = (r.Min.Min(p.Body.GlobalPosition), r.Max.Max(p.Body.GlobalPosition), Mathf.Max(r.V, Motion(p).V));
            }
            var worst = lo.MaxBy(x => x.Value.V);
            GD.Print($"MESSUNG-SCHAUKEL stoß auf {s.Kind} {(rungs.Contains(s) ? "quer" : "balken")}: nach 3 s größtes tempo {worst.Value.V:0.00} m/s, weg {(worst.Value.Max - worst.Value.Min).Length() * 100:0.0} cm ({(rungs.Contains(worst.Key) ? "quer" : beams.Contains(worst.Key) ? "balken" : "pfosten")}), schlafen {_pieces.Count(Asleep)}/{_pieces.Count}, fest {_lashings.Count(l => l.Firm != null)}/{_lashings.Count}, spannung {_lashings.Max(l => l.Tension.Length()) * 100:0.0} cm, last {_lashings.Max(l => l.Load.Length()):0} N");
        }
        // und noch einmal, lange nach dem letzten Stoß: endlos pendeln darf nichts
        yield return 8.0;
        float late = 0f;
        for (int i = 0; i < 60; i++) { yield return 0.02; late = Mathf.Max(late, _pieces.Where(p => !Asleep(p)).Select(p => Motion(p).V).DefaultIfEmpty(0f).Max()); }
        GD.Print($"MESSUNG-SCHAUKEL 11 s nach dem letzten stoß: größtes tempo {late:0.00} m/s, schlafen {_pieces.Count(Asleep)}/{_pieces.Count}");
        // Last in der Mitte eines Querholzes: gibt es wenig nach?
        foreach (float load in new[] { 150f, 600f })
        {
            var beam = rungs[rungs.Count / 2];
            float y = beam.Body.GlobalPosition.Y;
            SetSleeping(beam, false);
            beam.Body.ConstantForce = Vector3.Down * load;
            yield return 1.5;
            beam.Body.ConstantForce = Vector3.Zero;
            GD.Print($"MESSUNG-SCHAUKEL last {load:0} N: {(y - beam.Body.GlobalPosition.Y) * 100:0.0} cm tiefer, bindungen {_lashings.Count}");
            yield return 1.0;
        }
        StepDone("fertig");
    }
}
