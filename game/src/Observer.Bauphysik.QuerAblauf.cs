using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>Technischer Ablauf der Querverbindung ("-- --bauphysik=quer").</summary>
public partial class Observer
{
    /// <summary>Stellt einen Ast eingegraben hin, wie von Hand gesteckt (Gabel oben), <paramref name="at"/> ist das Loch (m).</summary>
    private Piece StandPost(Vector3 at, int seed, float lean = 0f, float turn = 0f)
    {
        var p = MakeBranch(new Random(seed));
        p.Kind = "ast";
        var up = new Vector3(Mathf.Sin(lean), Mathf.Cos(lean), 0).Rotated(Vector3.Up, turn);
        var z = up.Cross(Vector3.Right.Rotated(Vector3.Up, turn)).Normalized();
        var basis = new Basis(up, z.Cross(up), z).Orthonormalized();
        float ground = GroundBelow(at + PhysOrigin + Vector3.Up) is { } g ? g - PhysOrigin.Y : FloorLift;
        var hole = at with { Y = ground };
        float depth = Mathf.Min(Gerüst.DigDepth, Gerüst.MaxDepthShare * p.Length);
        AddFixed(p, new Transform3D(basis, hole - up * depth - basis * new Vector3(-p.Length / 2f, 0, 0)), freeze: false);
        p.Stuck = true;
        p.BuriedSign = -1;
        p.Axis0 = up;
        p.Hole = hole + PhysOrigin;
        p.Depth = depth;
        EndBody(p, -1).CollisionMask = PieceLayer;
        UpdateHole(p);
        return p;
    }

    /// <summary>Drei Pfosten: zwischen den ersten beiden reicht ein Stock, zum dritten nur ein Ast.</summary>
    private Piece[] StandPosts() => new[]
    {
        StandPost(new Vector3(-0.95f, 0, 0), 11, turn: Mathf.Pi / 2f), StandPost(new Vector3(-0.25f, 0, 0), 12, turn: Mathf.Pi / 2f), StandPost(new Vector3(0.95f, 0, 0), 14, turn: Mathf.Pi / 2f),
    };

    /// <summary>Führt den Zeiger in <paramref name="seconds"/> s dorthin.</summary>
    private IEnumerable<double> Glide(Vector2 to, float seconds, MouseButtonMask mask = 0)
    {
        var from = _scriptMouse ?? to;
        int n = Mathf.Max(1, (int)(seconds * 60));
        for (int i = 1; i <= n; i++) { MouseTo(from.Lerp(to, i / (float)n), mask); yield return 1.0 / 60; }
        yield return 0.15;
    }

    private IEnumerable<double> LeftClick()
    {
        MouseEvent(MouseButton.Left, true);
        yield return 0.06;
        MouseEvent(MouseButton.Left, false);
        yield return 0.06;
    }

    private IEnumerable<double> QuerScript()
    {
        _bpLiftMode.ButtonPressed = true;
        var posts = StandPosts();
        yield return 1.0;
        _scriptMouse = ScreenOf(new Vector3(0, 0, 1.3f));
        yield return 0.1;
        int view = int.TryParse(_bpScriptArg, out int v) ? v : 0;
        if (view == 1) foreach (var d in DragRight(new Vector2(-150, -40), 20)) yield return d;
        if (view == 2) foreach (var d in DragRight(new Vector2(110, 60), 20)) yield return d;
        yield return 0.3;
        string name = $"MESSUNG-QUER sicht {view}";
        GD.Print($"{name}: gedreht {_rig.Yaw:0}°, blick {Mathf.RadToDeg(Mathf.Asin(-_cam.GlobalBasis.Z.Y)):0}°");
        Vector2 On(Piece p, float up) => ScreenOf(At(p, new Vector3(-p.Length / 2f + p.Depth + up, 0, 0)) - PhysOrigin);
        Vector2 Notch(Piece p) => ScreenOf(NotchOf(p, 0.04f)!.At - PhysOrigin);
        string Off(Vector3 at) => $"{ScreenOf(at - PhysOrigin).DistanceTo(_scriptMouse ?? default):0} px";
        var set = new List<(string Name, Piece P, Transform3D Pose, Vector3 L0, Vector3 L1, Vector3 Q0, Vector3 Q1)>();
        void Keep(string what)
        {
            if (_span is not { } s || s.Plan.Why != null) { GD.Print($"{name} {what}: FEHLER, nicht setzbar ({_span?.Plan.Why ?? "keine vorschau"})"); return; }
            var inv = s.Plan.Pose.AffineInverse();
            set.Add((what, s.Piece, s.Plan.Pose, inv * s.Plan.Q0, inv * s.Plan.Q1, s.Plan.Q0, s.Plan.Q1));
        }
        void Measure(string when)
        {
            foreach (var x in set)
            {
                if (!_pieces.Contains(x.P)) { GD.Print($"{name} {x.Name} {when}: FEHLER, Teil ist weg"); continue; }
                var (e0, e1) = (At(x.P, x.L0), At(x.P, x.L1));
                float gap = _lashings.Where(l => l.A == x.P).Select(l => At(l.A, l.La).DistanceTo(At(l.B, l.Lb))).DefaultIfEmpty(-1f).Max();
                GD.Print($"{name} {x.Name} {when}: enden neben den punkten {e0.DistanceTo(x.Q0) * 100:0.0}/{e1.DistanceTo(x.Q1) * 100:0.0} cm, höhenunterschied {(e1.Y - e0.Y) * 100:0.0} cm, bindungen {_lashings.Count(l => l.A == x.P)} (luft {gap * 100:0.0} cm), steckt {x.P.Stuck}, tempo {Motion(x.P).V:0.00}");
            }
        }

        // 1. Stock waagrecht auf halber Höhe zwischen zwei Pfosten; das Ende zeigt absichtlich 6 cm zu hoch
        foreach (var d in TakeByMouse("stock", 0f)) yield return d;
        foreach (var d in Glide(On(posts[0], 0.9f), 0.8f, MouseButtonMask.Left)) yield return d;
        GD.Print($"{name} stock: anfang eingerastet {_span != null}, punkt neben dem zeiger {(_span == null ? "-" : Off(_span.Start.At))}, höhe {(_span?.Start.At.Y ?? 0) - PhysOrigin.Y:0.00} m");
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        StepDone("anfang", true);
        yield return 0.01;
        foreach (var d in Glide(On(posts[1], 0.96f), 0.5f)) yield return d;
        GD.Print($"{name} stock: ende eingerastet {_span?.EndWood == posts[1]}, waagrecht {_span?.Plan.Level}, text {_spanLabel.Text}");
        StepDone("ende", true);
        yield return 0.01;
        // Sicht drehen und zurück: die Vorschau bleibt offen
        foreach (var d in DragRight(new Vector2(40, 0), 8)) yield return d;
        foreach (var d in DragRight(new Vector2(-40, 0), 8)) yield return d;
        foreach (var d in Glide(On(posts[1], 0.96f), 0.1f)) yield return d;
        GD.Print($"{name} stock: nach dem drehen noch offen {_span is { Fixed: true }}, waagrecht {_span?.Plan.Level}");
        Keep("stock");
        foreach (var d in LeftClick()) yield return d;
        Measure("gleich");

        // 2. Ast in zwei Gabeln
        foreach (var d in TakeByMouse("ast", 0f)) yield return d;
        foreach (var d in Glide(Notch(posts[1]), 0.8f, MouseButtonMask.Left)) yield return d;
        GD.Print($"{name} ast: anfang in der kerbe {_span?.Start.Notch}, richtiges holz {_span?.Start.Wood == posts[1]}");
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        foreach (var d in Glide(Notch(posts[2]), 0.6f)) yield return d;
        GD.Print($"{name} ast: ende in der kerbe {_span?.Plan.End?.Notch}, richtiges holz {_span?.EndWood == posts[2]}, text {_spanLabel.Text}");
        StepDone("gabeln", true);
        yield return 0.01;
        Keep("ast");
        foreach (var d in LeftClick()) yield return d;
        Measure("gleich");

        // 3. Strebe vom dritten Pfosten zum Boden
        foreach (var d in TakeByMouse("ast", 0f)) yield return d;
        foreach (var d in Glide(On(posts[2], 0.8f), 0.8f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        foreach (var d in Glide(ScreenOf(new Vector3(0.75f, FloorLift, -0.75f)), 0.6f)) yield return d;
        GD.Print($"{name} strebe: anfang am holz {_span?.Start.Wood == posts[2]}, text {_spanLabel.Text}");
        StepDone("strebe", true);
        yield return 0.01;
        Keep("strebe");
        foreach (var d in LeftClick()) yield return d;
        Measure("gleich");

        // 4. zu kurzer Stock: rot, der Klick setzt nichts; Esc bricht ab
        int pieces = _pieces.Count, ties = _lashings.Count;
        foreach (var d in TakeByMouse("stock", 0f)) yield return d;
        foreach (var d in Glide(On(posts[1], 0.5f), 0.8f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        foreach (var d in Glide(On(posts[2], 0.5f), 0.6f)) yield return d;
        foreach (var d in LeftClick()) yield return d;
        GD.Print($"{name} zu kurz: rot {_span?.Plan.Bad}, text {_spanLabel.Text}, nach dem klick noch offen {_span != null}, bindungen {ties} → {_lashings.Count}");
        StepDone("zu kurz", true);
        yield return 0.01;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = false });
        yield return 0.1;
        GD.Print($"{name} esc: vorschau weg {_span == null}, teile {pieces} → {_pieces.Count}, baumodus an {_bp != null}, wird beendet {_finishAt >= 0}");

        // 5. vom Boden genommen, kurzer Rechtsklick: zurück an den alten Platz
        var loose = MakeStick(new Random(5));
        AddFixed(loose, new Transform3D(new Basis(Vector3.Up, 0.4f), new Vector3(-0.6f, 0.12f, 1.0f)), freeze: false);
        yield return 1.0;
        var was = loose.Body.GlobalTransform;
        foreach (var d in Glide(ScreenOf(LocalOf(loose)), 0.2f)) yield return d;
        MouseEvent(MouseButton.Left, true);
        yield return 0.1;
        GD.Print($"{name} vom boden: in der hand {_held == loose}");
        foreach (var d in Glide(On(posts[0], 0.5f), 0.8f, MouseButtonMask.Left)) yield return d;
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        bool open = _span is { Fixed: true };
        foreach (var d in ShortClick(new Vector2(2, 1))) yield return d;
        GD.Print($"{name} rechtsklick: war offen {open}, vorschau weg {_span == null}, {loose.Body.GlobalPosition.DistanceTo(was.Origin) * 100:0.0} cm neben dem alten platz");
        // 6. am Holz vorbei: wieder frei, Umschalt: rastet nicht ein
        foreach (var d in TakeByMouse("stock", 0f)) yield return d;
        foreach (var d in Glide(On(posts[0], 0.6f), 0.5f, MouseButtonMask.Left)) yield return d;
        bool at = _span != null;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Shift, Pressed = true });
        yield return 0.1;
        bool shift = _span == null && _held != null;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Shift, Pressed = false });
        yield return 0.1;
        bool again = _span != null;
        foreach (var d in Glide(ScreenOf(new Vector3(-0.5f, 0, 1.3f)), 0.5f, MouseButtonMask.Left)) yield return d;
        var held = _held;
        GD.Print($"{name} vorbei: eingerastet {at}, mit umschalt frei {shift}, danach wieder {again}, weg vom holz in der hand {_span == null && held != null}, hand neben dem zeiger {Off(_hand)}");
        MouseEvent(MouseButton.Left, false);
        yield return 0.1;
        if (held != null) RemovePiece(held);

        yield return 7.0;
        Measure("nach 10 s");
        GD.Print($"{name} pfosten: {string.Join(" ", posts.Select(p => $"{Mathf.RadToDeg(p.Body.GlobalBasis.X.AngleTo(Vector3.Up)):0.0}°"))}, alles steckt {posts.All(p => p.Stuck)}");
        StepDone("fertig gesetzt", true);
        yield return 0.01;
        // 7. Strg+Z: die Strebe war die letzte
        int n0 = _pieces.Count;
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Z, CtrlPressed = true, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Z, CtrlPressed = true, Pressed = false });
        yield return 0.2;
        GD.Print($"{name} strg+z: teile {n0} → {_pieces.Count}, bindungen {_lashings.Count}, strebe weg {set.Count > 2 && !_pieces.Contains(set[^1].P)}");
        // 8. Last in der Mitte des Stocks: wenig trägt er, viel reißt die Bindungen ab
        var beam = set[0].P;
        foreach (float load in new[] { 150f, 600f, 6000f })
        {
            int tied = _lashings.Count(l => l.A == beam || l.B == beam);
            var y = beam.Body.GlobalPosition.Y;
            SetSleeping(beam, false);
            beam.Body.ConstantForce = Vector3.Down * load;
            yield return 1.5;
            if (_pieces.Contains(beam)) beam.Body.ConstantForce = Vector3.Zero;
            GD.Print($"{name} last {load:0} N: bindungen {tied} → {_lashings.Count(l => l.A == beam || l.B == beam)}, stock {(y - beam.Body.GlobalPosition.Y) * 100:0.0} cm tiefer");
        }
        _scriptMouse = null;
        StepDone("fertig");
        yield return 0.5;
        FinishBauPhysik();
        yield return 0.1;
    }
}
