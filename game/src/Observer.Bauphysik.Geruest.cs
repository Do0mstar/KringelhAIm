using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Bildprüfung des Schlafplatz-Versuchs mit gespielter Maus (wie Observer.Bauphysik.Ablauf.cs):
/// - "-- --bauphysik=geruest:N": zwei Äste aus dem Baukasten mit der Leertaste eingraben (30 cm), einen Ast als First in die
///   Gabeln legen, vier Äste schräg anlehnen, 30 s stehen lassen, mit einem Stock darunter arbeiten (durchscheinend), Sicht
///   drehen, einen Ast herausziehen (Einsturz).
/// - "-- --bauphysik=wackel:N": dasselbe Gerüst mit flach eingegrabenen Ästen (10 cm), 30 s.
/// - "-- --bauphysik=schraeg:N": Ast schräg eingraben, mit der Maus ausrichten, Tiefe nachstellen, Leertaste ohne Teil.
/// </summary>
public partial class Observer
{
    private static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);

    /// <summary>Mausrad-Rasten am gehaltenen Teil (mit Alt: Höhe oder Tiefe, mit Umschalt: drehen).</summary>
    private IEnumerable<double> Notches(int n, bool up, bool shift = false, double pause = 0.2)
    {
        for (int i = 0; i < n; i++)
        {
            HandleBauPhysik(new InputEventMouseButton { ButtonIndex = up ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, ShiftPressed = shift, AltPressed = !shift, Position = _scriptMouse ?? default });
            yield return pause;
        }
    }

    /// <summary>Dreht das gehaltene Teil mit Umschalt+Rad, bis seine Achse <paramref name="local"/> waagrecht entlang <paramref name="dir"/> liegt (±180°).</summary>
    private IEnumerable<double> AlignYaw(Piece p, Vector3 local, Vector3 dir, string name)
    {
        for (int i = 0; i < 24; i++)
        {
            // erst ausdrehen lassen, dann messen: Ein Drehstoß wirkt nach
            for (int w = 0; w < 30 && Mathf.Abs(p.Body.AngularVelocity.Y) > 0.15f; w++) yield return 0.1;
            var a = Flat(p.Body.GlobalBasis * local);
            if (a.Length() < 0.1f) break;
            float err = Mathf.RadToDeg(a.SignedAngleTo(dir, Vector3.Up));
            err = Mathf.Wrap(err, -90f, 90f);
            if (Mathf.Abs(err) < 11f) { GD.Print($"MESSUNG-BAU {name} ausgerichtet nach {i} rasten (rest {err:0}°)"); yield break; }
            foreach (var d in Notches(1, err > 0, shift: true, pause: 0.3)) yield return d;
        }
        GD.Print($"MESSUNG-BAU {name} nicht ganz ausgerichtet");
    }

    private float LowestY(Piece p)
    {
        var tr = p.Body.GlobalTransform;
        return p.Points.Min(pt => (tr * pt).Y) - PhysOrigin.Y;
    }

    private static float YawOf(Piece p) { var z = Flat(p.Body.GlobalBasis.Z); return Mathf.RadToDeg(Mathf.Atan2(z.X, z.Z)); }

    private float TiltOf(Piece p)
    {
        var ax = p.Body.GlobalBasis.X.Normalized();
        return Mathf.RadToDeg(Mathf.Acos(Mathf.Abs(ax.Y)));
    }

    /// <summary>Ast nahe der Gabel aus dem Baukasten ziehen (hängt mit der Gabel nach oben), ausrichten, eingraben, Tiefe nachstellen.</summary>
    private IEnumerable<double> PlantFork(Vector3 at, float depth, int nr, bool shot)
    {
        foreach (var d in Take("ast", 0.4f)) yield return d;
        var fork = _taken;
        foreach (var d in Move(at, 1.4f)) yield return d;
        yield return 1.5;
        foreach (var d in AlignYaw(fork, Vector3.Back, Vector3.Right, $"ast {nr}")) yield return d;
        yield return 0.6;
        float yaw0 = YawOf(fork);
        GD.Print($"MESSUNG-BAU ast {nr} hängt: neigung {TiltOf(fork):0}°, unteres ende {LowestY(fork):0.00} m über dem boden");
        PressSpace();
        yield return Gerüst.DigTime + 0.4;
        GD.Print($"MESSUNG-BAU ast {nr} mit leertaste: steckt {fork.Stuck} {fork.Depth * 100:0} cm, neigung {TiltOf(fork):0}°, verdreht {Mathf.Abs(Mathf.Wrap(YawOf(fork) - yaw0, -180f, 180f)):0}°");
        if (shot) { StepDone("ast eingegraben, tiefe angezeigt"); yield return 0.01; }
        for (int i = 0; i < 10 && fork.Stuck && Mathf.Abs(fork.Depth - depth) > 0.01f; i++)
            foreach (var d in Notches(1, fork.Depth > depth, pause: 0.35)) yield return d;
        yield return 0.8;
        GD.Print($"MESSUNG-BAU ast {nr} mit dem rad nachgestellt: {fork.Depth * 100:0} cm, neigung {TiltOf(fork):0}°");
        if (nr == 1)
        {
            // steckend mit Umschalt+Rad drehen: drei Rasten hin, drei zurück
            float a0 = YawOf(fork);
            foreach (var d in Notches(3, true, shift: true, pause: 0.3)) yield return d;
            yield return 0.8;
            float a1 = YawOf(fork);
            foreach (var d in Notches(3, false, shift: true, pause: 0.3)) yield return d;
            yield return 0.8;
            GD.Print($"MESSUNG-BAU steckender ast mit umschalt+rad: 3 rasten {Mathf.Abs(Mathf.Wrap(a1 - a0, -180f, 180f)):0}°, zurück auf {Mathf.Abs(Mathf.Wrap(YawOf(fork) - a0, -180f, 180f)):0}° abweichung");
        }
        foreach (var d in DropAndWait(fork, $"ast {nr}")) yield return d;
        yield return 1.0;
        GD.Print($"MESSUNG-BAU ast {nr} gabel quer zum first: {Mathf.Wrap(Mathf.RadToDeg(Flat(fork.Body.GlobalBasis * Vector3.Back).SignedAngleTo(Vector3.Right, Vector3.Up)), -90f, 90f):0}° daneben");
        GD.Print($"MESSUNG-BAU ast {nr}: steckt {fork.Stuck} {fork.Depth * 100:0} cm, neigung {TiltOf(fork):0}° gegen die senkrechte, schläft {fork.Body.Sleeping}");
    }

    /// <summary>Lange Stange nahe einem Ende packen, über dem Fußpunkt absetzen und oben an den First lehnen.</summary>
    private IEnumerable<double> LeanPole(Piece ridge, float x, float side, int nr)
    {
        foreach (var d in Take("ast", 0.42f)) yield return d;
        var pole = _taken;
        _poles.Add(pole);
        var grab = pole.Body.GlobalTransform * _grabLocal;
        var tr = pole.Body.GlobalTransform;
        var e1 = tr * new Vector3(-pole.Length / 2, 0, 0);
        var e2 = tr * new Vector3(pole.Length / 2, 0, 0);
        float toBottom = Mathf.Max((grab - e1).Length(), (grab - e2).Length());
        var r0 = LocalOf(ridge);
        var foot = new Vector3(r0.X + x, 0, r0.Z + side * 1.3f); // der First liegt über 2 m hoch: Fuß weiter weg, flacher angelehnt
        foreach (var d in Seq(Wheel(2.6f), Move(foot, 1.6f))) yield return d;
        yield return 1.5;
        // Fuß aufsetzen (rechte Maustaste: absenken, ohne einzustecken)
        foreach (var d in Lift(_handY - (LowestY(pole) - 0.01f), 0.6f)) yield return d;
        yield return 0.6;
        var ridgePos = LocalOf(ridge);
        var rest = new Vector3(ridgePos.X + x, ridgePos.Y + ridge.Radius + pole.Radius + 0.02f, ridgePos.Z);
        var footNow = Flat(pole.Body.GlobalTransform * new Vector3((grab - e1).Length() > (grab - e2).Length() ? -pole.Length / 2 : pole.Length / 2, 0, 0) - PhysOrigin);
        var dir = (rest - footNow).Normalized();
        var to = footNow + dir * (toBottom + 0.05f);
        foreach (var d in Move((foot + Flat(to)) / 2f, 1.0f)) yield return d;
        foreach (var d in Lift(to.Y + 0.1f, 0.6f)) yield return d;
        foreach (var d in Move(to with { Y = 0 }, 1.0f)) yield return d;
        foreach (var d in Lift(to.Y - 0.05f, 0.5f)) yield return d;
        yield return 1.0;
        foreach (var d in DropAndWait(pole, $"stange {nr}")) yield return d;
        var l = LocalOf(pole);
        GD.Print($"MESSUNG-BAU stange {nr}: mitte ({l.X:0.00} {l.Y:0.00} {l.Z:0.00}), neigung {90f - TiltOf(pole):0}° gegen den boden, unten {LowestY(pole):0.00} m");
    }

    private readonly List<Piece> _poles = new();

    /// <summary>"-- --bauphysik=schraeg:N": Ast schräg eingraben, ausrichten, Tiefe nachstellen; Leertaste ohne Teil.</summary>
    private IEnumerable<double> SchraegScript()
    {
        // 1: Leertaste ohne Teil in der Hand: keine Pause
        bool paused0 = _host.Sim.Paused;
        PressSpace();
        yield return 0.3;
        GD.Print($"MESSUNG-BAU leertaste ohne teil: pause vorher {paused0}, nachher {_host.Sim.Paused}");
        // waagrecht gehalten: zu flach
        foreach (var d in Take("ast", 0f)) yield return d;
        var ast = _taken;
        foreach (var d in Seq(Move(new Vector3(0.2f, 0, 0.3f), 1.4f), Wheel(0.3f))) yield return d;
        yield return 1.0;
        PressSpace();
        yield return 0.4;
        GD.Print($"MESSUNG-BAU waagrecht und leertaste: steckt {ast.Stuck}, hinweis „{(_noteLabel.Visible ? _noteLabel.Text : "")}“, pause {_host.Sim.Paused}");
        StepDone("waagrecht: hinweis am ast");
        yield return 0.01;
        foreach (var d in DropAndWait(ast, "ast hingelegt")) yield return d;
        // 2: nahe dem unteren Ende greifen und anheben: schräg, das andere Ende am Boden
        var tr = ast.Body.GlobalTransform;
        float endX = ast.Length * 0.4f; // nahe der Gabel greifen: das untere Ende ohne Gabel liegt am Boden
        foreach (var d in Press(ast, TopOf(ast, endX))) yield return d;
        foreach (var d in Lift(0.9f, 0.8f)) yield return d;
        yield return 1.5;
        GD.Print($"MESSUNG-BAU schräg gehalten: neigung {90f - TiltOf(ast):0}° gegen den boden, unteres ende {LowestY(ast):0.00} m");
        PressSpace();
        yield return Gerüst.DigTime + 0.5;
        GD.Print($"MESSUNG-BAU schräg eingegraben: steckt {ast.Stuck} {ast.Depth * 100:0} cm, neigung {90f - TiltOf(ast):0}° gegen den boden, hinweis „{(_noteLabel.Visible ? _noteLabel.Text : "")}“");
        StepDone("schräg eingegraben");
        yield return 0.01;
        // 3: mit der Maus ausrichten: das obere Ende folgt, die Spitze bleibt im Loch
        var hole = ast.Hole - PhysOrigin;
        foreach (var target in new[] { new Vector3(0.0f, 1.6f, 0.0f), new Vector3(0.8f, 1.3f, 0.4f), new Vector3(-0.6f, 1.4f, -0.2f) })
        {
            var aim = hole + target;
            _scriptMouse = ScreenOf(aim);
            yield return 1.2;
            GD.Print($"MESSUNG-BAU ausrichten auf ({target.X:0.0} {target.Y:0.0} {target.Z:0.0}): steckt {ast.Stuck}, neigung {TiltOf(ast):0}° gegen die senkrechte, loch {(ast.Hole - PhysOrigin - hole).Length() * 100:0} cm verschoben");
        }
        StepDone("mit der maus ausgerichtet");
        yield return 0.01;
        float tiltHeld = TiltOf(ast);
        foreach (var d in DropAndWait(ast, "ausgerichtet")) yield return d;
        yield return 2.0;
        GD.Print($"MESSUNG-BAU losgelassen: neigung {TiltOf(ast):0}° (gehalten {tiltHeld:0}°), steckt {ast.Stuck}");
        // 4: wieder greifen, Tiefe nachstellen, mit dem Rad ganz heraus
        foreach (var d in Press(ast, TopOf(ast, ast.Length * 0.2f))) yield return d;
        yield return 0.5;
        GD.Print($"MESSUNG-BAU wieder gegriffen: steckt {ast.Stuck}, neigung {TiltOf(ast):0}°");
        foreach (var d in Notches(2, false, pause: 0.35)) yield return d;
        yield return 0.5;
        GD.Print($"MESSUNG-BAU zwei rasten runter: {ast.Depth * 100:0} cm");
        int ups = 0;
        for (; ups < 12 && ast.Stuck; ups++) foreach (var d in Notches(1, true, pause: 0.35)) yield return d;
        GD.Print($"MESSUNG-BAU mit dem rad heraus nach {ups} rasten: steckt {ast.Stuck}");
        foreach (var d in DropAndWait(ast, "herausgezogen")) yield return d;
        StepDone("fertig");
    }

    private IEnumerable<double> GeruestScript(bool deep)
    {
        var forks = new List<Piece>();
        _poles.Clear();
        float depth = deep ? 0.3f : 0.1f;
        _scriptMouse = ScreenOf(new Vector3(0, 0, 0));
        StepDone("baukasten");
        yield return 0.5;
        // 2–4: zwei Gabeln einstecken (bei 2: Bild mitten im Einstecken)
        foreach (var d in PlantFork(new Vector3(-0.5f, 0, 0), depth, 1, true)) yield return d;
        forks.Add(_taken);
        StepDone("gabel 1 steckt");
        foreach (var d in PlantFork(new Vector3(0.5f, 0, 0), depth, 2, false)) yield return d;
        forks.Add(_taken);
        StepDone("gabel 2 steckt");
        // 5: First mittig packen (hängt waagrecht), über die Gabeln heben, ausrichten, in die Kerben senken
        var crotches = forks.Select(f => f.Body.GlobalTransform * f.Crotch - PhysOrigin).ToList();
        float crotch = crotches.Max(c => c.Y);
        var mid = Flat((crotches[0] + crotches[1]) / 2f);
        var line = Flat(crotches[1] - crotches[0]).Normalized();
        GD.Print($"MESSUNG-BAU kerben bei ({crotches[0].X:0.00} {crotches[0].Y:0.00} {crotches[0].Z:0.00}) und ({crotches[1].X:0.00} {crotches[1].Y:0.00} {crotches[1].Z:0.00})");
        foreach (var d in Take("ast", 0f)) yield return d;
        var ridge = _taken;
        foreach (var d in Seq(Wheel(crotch + 0.45f), Move(mid, 1.5f))) yield return d;
        yield return 1.5;
        foreach (var d in AlignYaw(ridge, Vector3.Right, line, "first")) yield return d;
        yield return 0.8;
        GD.Print($"MESSUNG-BAU first über den gabeln: hand {_handY:0.00}, first {LocalOf(ridge).X:0.00} {LocalOf(ridge).Y:0.00} {LocalOf(ridge).Z:0.00}, unten {LowestY(ridge):0.00}, gabeln oben {forks.Take(2).Max(f => f.Points.Max(pt => (f.Body.GlobalTransform * pt).Y)) - PhysOrigin.Y:0.00}");
        StepDone("first über den gabeln");
        foreach (var d in Lift(crotch + 0.1f, 1.0f)) yield return d;
        yield return 1.0;
        GD.Print($"MESSUNG-BAU first gesenkt: hand {_handY:0.00}, first {LocalOf(ridge).X:0.00} {LocalOf(ridge).Y:0.00} {LocalOf(ridge).Z:0.00}, gabeln stecken {forks[0].Stuck} {forks[1].Stuck}");
        StepDone("first in die gabeln gesenkt");
        yield return 0.01;
        foreach (var d in DropAndWait(ridge, "first")) yield return d;
        yield return 1.0;
        var rl = LocalOf(ridge);
        GD.Print($"MESSUNG-BAU first: ({rl.X:0.00} {rl.Y:0.00} {rl.Z:0.00}), kerbe {crotch:0.00} m, neigung {90f - TiltOf(ridge):0}°");
        StepDone("first aufgelegt");
        var r7 = LocalOf(ridge);
        yield return 10.0;
        GD.Print($"MESSUNG-BAU first nach 10 s ohne angelehnte äste: bewegt {(LocalOf(ridge) - r7).Length() * 100:0.0} cm, auf {LocalOf(ridge).Y:0.00} m");
        // 6–9: vier Stangen anlehnen, abwechselnd von beiden Seiten
        float[] xs = { -0.45f, -0.15f, 0.15f, 0.45f };
        for (int i = 0; i < 4; i++)
        {
            foreach (var d in LeanPole(ridge, xs[i], i % 2 == 0 ? 1f : -1f, i + 1)) yield return d;
            StepDone($"stange {i + 1} angelehnt");
        }
        // 10: 30 s stehen lassen und Bewegung messen
        var poles = _poles;
        var parts = forks.Append(ridge).Concat(poles).ToList();
        var before = parts.Select(LocalOf).ToList();
        yield return 20.0;
        var mid20 = parts.Select(LocalOf).ToList();
        yield return 10.0;
        float late = parts.Select((p, i) => (LocalOf(p) - mid20[i]).Length()).Max();
        var fast = _pieces.OrderByDescending(p => p.Body.LinearVelocity.Length() + p.Body.AngularVelocity.Length() * 0.2f).Take(3);
        GD.Print($"MESSUNG-BAU eingeschlafen {_settleCount} mal, gehalten {_held != null}, still seit {(_allStillSince < 0 ? -1 : Now - _allStillSince):0.00}, zuletzt unruhig: {_restless}");
        GD.Print("MESSUNG-BAU unruhig: " + string.Join(" | ", fast.Select(p => $"{(p.IsFork ? "gabel" : p.IsStick ? $"stock {p.Length:0.0}" : "stein")} v {p.Body.LinearVelocity.Length():0.000} w {p.Body.AngularVelocity.Length():0.000} schläft {p.Body.Sleeping} steckt {p.Stuck} ort {LocalOf(p).X:0.00} {LocalOf(p).Y:0.00} {LocalOf(p).Z:0.00}")));
        foreach (var f in forks.Take(2))
        {
            var upNow = -f.BuriedSign * f.Body.GlobalBasis.X.Normalized();
            GD.Print($"MESSUNG-BAU gabel: ruhelage {Mathf.RadToDeg(Mathf.Acos(f.Axis0.Y)):0.0}° gegen die senkrechte, ist {Mathf.RadToDeg(Mathf.Acos(upNow.Y)):0.0}°, abweichung {Mathf.RadToDeg(upNow.AngleTo(f.Axis0)):0.00}°, loch {(f.Hole - (f.Body.GlobalTransform * new Vector3(f.BuriedSign * f.Length / 2, 0, 0) - f.BuriedSign * f.Body.GlobalBasis.X.Normalized() * f.Depth)).Length() * 100:0.0} cm, w {f.Body.AngularVelocity.Length():0.000}");
        }
        GD.Print($"MESSUNG-BAU gerüst in den letzten 10 s: größte bewegung {late * 100:0.00} cm (" + string.Join(" ", parts.Select((p, i) => $"{(LocalOf(p) - mid20[i]).Length() * 100:0.00}")) + ")");
        float most = parts.Select((p, i) => (LocalOf(p) - before[i]).Length()).Max();
        int asleep = parts.Count(p => p.Body.Sleeping);
        GD.Print($"MESSUNG-BAU gerüst nach 30 s: größte bewegung {most * 100:0.0} cm, gabeln stecken {forks.Take(2).Count(f => f.Stuck)}/2 (neigung {TiltOf(forks[0]):0}° und {TiltOf(forks[1]):0}°), first auf {LocalOf(ridge).Y:0.00} m, schlafend {asleep}/{parts.Count}");
        StepDone("30 s gestanden");
        if (!deep) yield break;
        // 11: mit einem kurzen Stock unter dem First arbeiten: was davor liegt, wird durchscheinend
        // durch die offene Stirnseite hinein: erst vor das Ende des Firsts, dann entlang des Firsts unter ihn
        var rc = Flat(LocalOf(ridge));
        var ra = Flat(ridge.Body.GlobalBasis.X).Normalized();
        if (ra.X > 0) ra = -ra;
        foreach (var d in Take("stock")) yield return d;
        var shortStick = _taken;
        foreach (var d in Seq(Wheel(0.55f), Move(rc + ra * 1.9f, 1.6f))) yield return d;
        yield return 0.8;
        foreach (var d in Move(rc + ra * 0.1f, 1.8f)) yield return d;
        yield return 1.2;
        GD.Print($"MESSUNG-BAU durchscheinend: {_seeThrough.Count} teile");
        StepDone("stock unter dem first, davor durchscheinend");
        foreach (var d in Seq(Move(rc + ra * 1.9f, 1.8f), Move(rc + ra * 1.9f + new Vector3(0, 0, 0.6f), 0.6f), Lift(0.25f, 0.4f))) yield return d;
        foreach (var d in DropAndWait(shortStick, "kurzer stock")) yield return d;
        // 12: Sicht mit Q drehen
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Q, PhysicalKeycode = Key.Q, Pressed = true });
        yield return 0.05;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Q, PhysicalKeycode = Key.Q, Pressed = false });
        yield return 1.5;
        GD.Print($"MESSUNG-BAU sicht: drehung {Mathf.RadToDeg(_rig.Rotation.Y):0}°");
        StepDone("sicht mit q gedreht");
        // 13–14: eine Gabel herausziehen, der Bau stürzt ein
        foreach (var d in Press(forks[0], TopOf(forks[0], -forks[0].Length * 0.1f))) yield return d;
        for (int i = 0; i < 12 && forks[0].Stuck; i++) foreach (var d in Notches(1, true, pause: 0.25)) yield return d;
        yield return 0.5;
        StepDone("gabel herausgezogen, vor dem einsturz");
        var hold = _hand - PhysOrigin;
        foreach (var d in Move(hold + new Vector3(-0.9f, 0, 0.6f), 0.6f)) yield return d;
        foreach (var d in DropAndWait(forks[0], "gabel weg")) yield return d;
        yield return 3.0;
        GD.Print($"MESSUNG-BAU nach dem einsturz: first auf {LocalOf(ridge).Y:0.00} m, stangen unten {string.Join(" ", poles.Select(p => $"{LocalOf(p).Y:0.00}"))}");
        StepDone("nach dem einsturz");
    }
}
