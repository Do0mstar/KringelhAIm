using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Technische Messung des Flatterns ("-- --bauphysik=flattern"): (a) ein dünner Ast 20 cm eingegraben, (b) ein zweiter Ast
/// quer darauf gelegt, (c) ein dritter ruhig in der Hand. Je Fall 3 s: mittlere und größte Restgeschwindigkeit und wie oft je
/// Sekunde die Bewegung die Richtung umkehrt (Vorzeichenwechsel), am Teil gemessen in jedem Physikschritt.
/// </summary>
public partial class Observer
{
    private sealed class Zitter
    {
        public Piece P = null!;
        public Vector3 LastV;
        public int Flips, Steps;
        public float Sum, Max;
    }

    private readonly List<Zitter> _zitter = new();
    private bool _noSleep;

    /// <summary>Jeden Physikschritt: Geschwindigkeit am Ende des Asts (dort sieht man das Flattern).</summary>
    private void MeasureZitter()
    {
        foreach (var z in _zitter)
        {
            if (!_pieces.Contains(z.P)) continue;
            // wirklich gefahrener Weg des Astendes zwischen zwei Physikschritten: das sieht man
            var tip = new Vector3(z.P.Length / 2f, 0, 0);
            var v = (z.P.Curr * tip - z.P.Prev * tip) * Engine.PhysicsTicksPerSecond;
            z.Steps++;
            z.Sum += v.Length();
            z.Max = Mathf.Max(z.Max, v.Length());
            if (v.Length() > 0.002f && z.LastV.Length() > 0.002f && v.Dot(z.LastV) < 0f) z.Flips++;
            z.LastV = v;
        }
    }

    private IEnumerable<double> Zittern(Piece p, string name, double seconds = 3.0)
    {
        foreach (var q in _pieces) q.Body.CanSleep = false;
        var z = new Zitter { P = p };
        _zitter.Add(z);
        yield return seconds;
        _zitter.Remove(z);
        float sec = z.Steps / (float)Engine.PhysicsTicksPerSecond;
        GD.Print($"MESSUNG-FLATTERN {name}: rest mittel {z.Sum / Mathf.Max(1, z.Steps) * 100:0.00} cm/s, größte {z.Max * 100:0.0} cm/s, vorzeichenwechsel {z.Flips / Mathf.Max(0.01f, sec):0.0}/s, schläft {p.Body.Sleeping}");
    }

    private IEnumerable<double> FlatterScript()
    {
        _scriptMouse = ScreenOf(Vector3.Zero);
        yield return 0.5;
        // (a) dünner Ast, 20 cm eingegraben, losgelassen
        _noSleep = true; // messen, was die Federn tun, nicht was das Einschlafen verdeckt
        Piece a = null!;
        for (int t = 0; t < 12; t++)
        {
            foreach (var d in Take("ast", 0.4f)) yield return d;
            a = _taken;
            if (a.Body.Mass < 6.2f || t == 11) break;
            RemovePiece(a);
            yield return 0.1;
        }
        foreach (var d in Move(new Vector3(0, 0, 0), 1.2f)) yield return d;
        for (int q = 0; q < 6; q++) { yield return 0.2; GD.Print($"MESSUNG-FLATTERN a hängt: neigung {TiltOf(a):0}°, w {a.Body.AngularVelocity.Length():0.00}, v {a.Body.LinearVelocity.Length():0.00}"); }
        PressSpace();
        yield return Gerüst.DigTime + 0.3;
        GD.Print($"MESSUNG-FLATTERN ast a: masse {a.Body.Mass:0.0} kg, länge {a.Length:0.00} m, steckt {a.Stuck} {a.Depth * 100:0} cm");
        ScriptButton(MouseButton.Left, false);
        yield return 0.3;
        foreach (var d in Zittern(a, "a eingegraben")) yield return d;
        GD.Print($"MESSUNG-FLATTERN a neigung {TiltOf(a):0}° nach dem loslassen");
        StepDone("a eingegraben");
        // (b) zweiter Ast quer in die Gabel gelegt
        var crotch = a.Body.GlobalTransform * a.Crotch - PhysOrigin;
        foreach (var d in Take("ast", 0f)) yield return d;
        var b = _taken;
        GD.Print($"MESSUNG-FLATTERN b genommen: neigung {90f - TiltOf(b):0}° gegen den boden, griff {_grabLocal.X:0.00}, com {b.Com.X:0.00}, körper-com {(b.Body.GlobalTransform.AffineInverse() * (b.Body.GlobalTransform * b.Body.CenterOfMass)).X:0.00} modus {b.Body.CenterOfMassMode}");
        foreach (var d in Seq(Wheel(crotch.Y + 0.4f), Move(Flat(crotch), 1.2f))) yield return d;
        yield return 1.0;
        GD.Print($"MESSUNG-FLATTERN b über a: neigung {90f - TiltOf(b):0}° gegen den boden, w {b.Body.AngularVelocity.Length():0.00}");
        foreach (var d in Lift(crotch.Y + 0.08f, 0.8f)) yield return d;
        yield return 0.5;
        GD.Print($"MESSUNG-FLATTERN b vor dem loslassen: auf {LocalOf(b).Y:0.00} m, unten {LowestY(b):0.00}, kerbe {crotch.Y:0.00}, v {b.Body.LinearVelocity.Length():0.00}, w {b.Body.AngularVelocity.Length():0.00}, a neigung {TiltOf(a):0}°");
        ScriptButton(MouseButton.Left, false);
        for (int q = 0; q < 3; q++) { yield return 0.1; GD.Print($"MESSUNG-FLATTERN b nach {q + 1}/10 s: auf {LocalOf(b).Y:0.00} m, v {b.Body.LinearVelocity.Length():0.00}, w {b.Body.AngularVelocity.Length():0.00}"); }
        _zitter.Add(new Zitter { P = a });
        foreach (var d in Zittern(b, "b auf a")) yield return d;
        var za = _zitter.Last(z => z.P == a);
        _zitter.Remove(za);
        GD.Print($"MESSUNG-FLATTERN a unter b: rest mittel {za.Sum / Mathf.Max(1, za.Steps) * 100:0.00} cm/s, größte {za.Max * 100:0.0} cm/s, vorzeichenwechsel {za.Flips / Mathf.Max(0.01f, za.Steps / (float)Engine.PhysicsTicksPerSecond):0.0}/s, b auf {LocalOf(b).Y:0.00} m");
        StepDone("b auf a");
        // (c) dritter Ast ruhig in der Hand
        foreach (var d in Take("ast", 0.3f)) yield return d;
        var c = _taken;
        foreach (var d in Seq(Wheel(1.0f), Move(new Vector3(0.8f, 0, 0.6f), 1.2f))) yield return d;
        yield return 2.0;
        foreach (var d in Zittern(c, "c in der hand")) yield return d;
        StepDone("c gehalten");
    }
}
