using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technischer Ablauf "-- --bauphysik=gabelzug:N[:aus]": zwei Gabeln eingraben, einen Querbalken 5, 10, 15 und 20 cm
/// neben den Kerben absenken und loslassen; ob er nach 10 s in beiden Gabeln liegt. Dazu Zugkraft und Flattern beim
/// Halten in den Gabeln und ein senkrecht gehaltener Ast neben einer Gabel. ":aus" schaltet den Gabelzug ab (Vergleich).
/// </summary>
public partial class Observer
{
    /// <summary>Abstand (m) der Balkenachse quer zur Achse von der Ruhelage in der Gabel.</summary>
    private static float ForkGap(Piece bar, Piece fork)
    {
        var end = EndBody(fork, 1);
        var rest = end.GlobalTransform * fork.Crotch + end.GlobalBasis.X.Normalized() * (bar.Radius * 2.2f);
        float best = float.MaxValue;
        for (int i = 0; i < bar.Segs.Count; i++)
        {
            var s = bar.Segs[i];
            if (Mathf.Abs((s.To - s.From).Normalized().X) < 0.96f) continue;
            var t = SegTf(bar, i);
            var (_, q) = ClosestOnSegments(rest, rest, t * s.From, t * s.To);
            var axis = (t.Basis * (s.To - s.From)).Normalized();
            var c = q - rest;
            c -= axis * c.Dot(axis);
            best = Mathf.Min(best, c.Length());
        }
        return best;
    }

    private IEnumerable<double> GabelzugScript(bool on, float? force)
    {
        Gabelzug.On = on;
        if (force is { } fz) Gabelzug.MaxForce = fz;
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        // zwei gleiche Gabeln fest, senkrecht, 1 m auseinander, die Gabel quer zur Verbindungslinie offen (gleich hoch,
        // damit der Aufbau nicht vom Zufall der Astlängen abhängt; Eingraben prüfen die anderen Abläufe)
        var forks = new List<Piece>();
        foreach (float x in new[] { -0.5f, 0.5f })
        {
            var f = MakeBranch(new System.Random(7));
            AddFixed(f, new Transform3D(new Basis(Vector3.Up, Vector3.Back, Vector3.Right), new Vector3(x, f.Length / 2f - 0.25f, 0)));
            forks.Add(f);
        }
        yield return 0.5;
        StepDone("gabeln stecken");
        var crotches = forks.Select(f => At(f, f.Crotch) - PhysOrigin).ToList();
        float crotch = crotches.Max(c => c.Y);
        var mid = Flat((crotches[0] + crotches[1]) / 2f);
        var line = Flat(crotches[1] - crotches[0]).Normalized();
        var side = line.Cross(Vector3.Up).Normalized();
        GD.Print($"MESSUNG-GABEL kerben auf {crotches[0].Y:0.00} und {crotches[1].Y:0.00} m");
        int inBoth = 0;
        foreach (float off in new[] { 0.05f, 0.10f, 0.15f, 0.20f })
        {
            foreach (var d in Take("ast", 0f)) yield return d;
            var bar = _taken;
            foreach (var d in Seq(Wheel(crotch + 0.5f), Move(mid + side * off, 1.5f))) yield return d;
            yield return 1.2;
            foreach (var d in AlignYaw(bar, Vector3.Right, line, $"balken {off * 100:0}")) yield return d;
            yield return 0.6;
            foreach (var d in Lift(crotch + 0.12f, 1.0f)) yield return d;
            // gehalten über/an den Gabeln: Zugkraft und Flattern (mittleres Tempo des Balkens)
            float maxPull = 0f, speed = 0f;
            int n = 0, pulls = 0;
            for (double t0 = Now; Now - t0 < 1.5; n++)
            {
                maxPull = Mathf.Max(maxPull, _forkPullLast);
                pulls = Mathf.Max(pulls, _forkPullCount);
                if (Now - t0 > 0.5) speed += BodiesOf(bar).Average(b => b.LinearVelocity.Length());
                yield return 1.0 / 60.0;
            }
            GD.Print($"MESSUNG-GABEL {(on ? "mit" : "ohne")} zug, {off * 100:0} cm daneben gehalten: abstand zu den kerben {ForkGap(bar, forks[0]) * 100:0.0}/{ForkGap(bar, forks[1]) * 100:0.0} cm, gabeln ziehen {pulls}, zug bis {maxPull:0} N (hand {Griff.MaxForce:0} N), tempo {speed / Mathf.Max(1, n - 30) * 100:0.0} cm/s");
            ScriptButton(MouseButton.Left, false);
            yield return 10.0;
            float g0 = ForkGap(bar, forks[0]), g1 = ForkGap(bar, forks[1]);
            bool both = g0 < 0.05f && g1 < 0.05f && LowestY(bar) > 0.1f;
            if (both) inBoth++;
            GD.Print($"MESSUNG-GABEL {(on ? "mit" : "ohne")} zug, {off * 100:0} cm daneben losgelassen: nach 10 s abstand {g0 * 100:0.0}/{g1 * 100:0.0} cm, in beiden {both}, unten {LowestY(bar):0.00} m, schläft {Asleep(bar)}, gabeln stecken {forks[0].Stuck} {forks[1].Stuck}");
            StepDone($"balken {off * 100:0} cm");
            yield return 0.01; // hier hält der Ablauf fürs Bild an
            RemovePiece(bar);
            yield return 1.0;
        }
        GD.Print($"MESSUNG-GABEL {(on ? "mit" : "ohne")} zug: {inBoth} von 4 in beiden gabeln");
        // senkrecht gehaltener Ast 15 cm neben einer Gabel: darf nicht abgelenkt werden
        foreach (var d in Take("ast", 0.46f)) yield return d;
        var pole = _taken;
        var beside = Flat(crotches[0]) + side * 0.15f;
        foreach (var d in Seq(Wheel(crotch + 1.3f), Move(beside, 1.5f))) yield return d;
        yield return 2.0;
        int vpulls = 0;
        for (int i = 0; i < 90; i++) { vpulls = Mathf.Max(vpulls, _forkPullCount); yield return 1.0 / 60.0; }
        GD.Print($"MESSUNG-GABEL {(on ? "mit" : "ohne")} zug, senkrechter ast neben der gabel: neigung {TiltOf(pole):0}° gegen die senkrechte, gabeln ziehen {vpulls}");
        ScriptButton(MouseButton.Left, false);
        StepDone("senkrecht");
        Gabelzug.On = true;
    }
}
