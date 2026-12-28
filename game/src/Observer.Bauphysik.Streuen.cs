using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Blätter streuen (Adrian, 28.12.2026: „könnte man die anders machen? das man die schüttet oder pinselt“). Ein Klick auf die
/// Kachel „Blätter“ gibt einen Pinsel, bedient wie der Lehm-Pinsel: Linke Taste halten und streichen lässt Laub rieseln.
/// Auf Stangen entsteht ein Dach, das wie Schindeln überlappt, auf dem Boden oder einer ebenen Fläche eine weiche Schicht,
/// die dicker wird, wenn man verweilt. Gestreut werden Bündel auf die Flächen aus Observer.Bauphysik.Dach.cs: ein Körper je
/// Fläche, für Simulation, Regen und Wind bleibt alles gleich.
/// Ob etwas trägt, folgt aus den Stücken der Stangen selbst: Die Mitte eines Bündels muss zwischen zwei Auflagen liegen, die
/// höchstens <see cref="Streuen.MaxGap"/> auseinander sind. Sonst fällt das Laub hindurch zu Boden.
/// </summary>
public partial class Observer
{
    private static class Streuen
    {
        /// <summary>Halbmesser (m) des Pinsels.</summary>
        public static float Brush = 0.3f;
        /// <summary>Größte Lücke (m) zwischen zwei Auflagen, die ein Bündel überdeckt.</summary>
        public static float MaxGap = 0.65f;
        /// <summary>So nah (m) am Strahl muss Holz liegen, damit der Pinsel ein Dach erkennt; so hoch (m) mindestens über dem Boden.</summary>
        public static float RoofNear = 0.35f, RoofHeight = 0.25f;
        /// <summary>Abstand (m) der Messpunkte auf den Stangen; steilere Stücke (Anteil nach oben) tragen nichts.</summary>
        public static float Sample = 0.05f, MaxSteep = 0.87f;
        /// <summary>Flacher als das (Höhe der Normalen) ist es eine ebene Fläche: keine Schindeln, dafür wird das Laub dicker.</summary>
        public static float FlatNormal = 0.985f;
        /// <summary>Verweilen: ab dieser Zeit (s) ohne Weg wächst die Schicht je <see cref="GrowEvery"/> s um eine halbe Lage bis <see cref="MaxFill"/>.</summary>
        public static double DwellTime = 0.35, GrowEvery = 0.15;
        public static float DwellMove = 0.08f, MaxFill = 3f;
        /// <summary>Aus dieser Höhe (m) rieselt es, so lange (s).</summary>
        public static float DropHeight = 0.5f;
        public static double DropTime = 0.3;
        /// <summary>Höchstens so viele Bündel insgesamt (Netz und Suche nach Betten); so viele je Bild.</summary>
        public static int MaxBundles = 160, PerFrame = 4;
        public static Color Holds = new(0.45f, 0.95f, 0.35f, 0.9f), Ground = new(0.95f, 0.8f, 0.35f, 0.85f), Falls = new(1f, 0.3f, 0.2f, 0.9f);
    }

    private enum LeafGoal { None, Roof, Ground, Falls }

    /// <summary>Wohin das Laub gerade fiele: Ebene (nur Dach) und Stelle.</summary>
    private readonly record struct LeafAim(LeafGoal Goal, Vector3 Point, Vector3 Normal);

    private sealed class LeafStroke
    {
        public readonly List<Piece> Added = new();
        public readonly List<(Piece P, float Fill)> Grown = new();
    }

    private bool _leafBrush, _strewing, _raking;
    private LeafGoal _strokeOn;                    // ein Strich bleibt auf dem Dach oder auf dem Boden, wo er begann
    private Piece? _strewRoof;                     // Fläche, auf die zuletzt gestreut wurde
    private Vector2? _strewLast;                   // letzter Bildpunkt des Strichs
    private readonly List<LeafStroke> _strokes = new();
    private MeshInstance3D? _leafMark;
    private CpuParticles3D? _leafRain;
    private double _leafTickAt, _growAt, _dwellSince, _woodAt = -1;
    private Vector3 _dwellPoint;
    private readonly List<(Vector3 Top, Vector3 Axis, Piece P)> _wood = new();
    private int _leafSeed = 5000;

    // ---------------- Pinsel ----------------

    private void ToggleLeafBrush()
    {
        bool on = !_leafBrush;
        PutBrushAway();
        _leafBrush = on;
        _woodAt = -1;
        UpdateKitHighlight();
    }

    private void PutLeafBrushAway()
    {
        if (_strewing || _raking) EndLeafStroke();
        _leafBrush = false;
        if (IsInstanceValid(_leafMark)) _leafMark!.Visible = false;
    }

    private const string LeafBrushText =
        "[b]Laub streuen[/b]: linke Taste halten und streichen.\nRing grün: Stangen tragen, es wird ein Dach. Gelb: Boden, verweilen macht die Schicht dicker. Rot: Lücke, es fällt hindurch.\n" +
          "Umschalt + Rechtsklick: wegnehmen · Strg+Z: letzten Strich zurück · Rechtsklick ins Leere, Esc oder die Kachel: Pinsel weglegen";

    /// <returns>true, wenn der Pinsel das Ereignis nimmt.</returns>
    private bool HandleLeafBrush(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                if (_raking) return true;
                _strewing = true;
                _strokeOn = LeafGoal.None;
                _strewLast = null;
                _strewRoof = null;
                _dwellSince = Now;
                _strokes.Add(new LeafStroke());
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_strewing) EndLeafStroke();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true, ShiftPressed: true }:
                if (!_strewing) _raking = true;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false } when _raking:
                EndLeafStroke();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } right:
                if (_strewing) return true;
                if (PieceHit(right.Position) != null) return false;
                PutBrushAway();
                return true;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Z, CtrlPressed: true } when !_strewing && !_raking && _strokes.Count > 0:
                UndoLeafStroke();
                return true;
        }
        return false;
    }

    /// <summary>Je Physikschritt, höchstens 60-mal je Sekunde: Ring zeigen, streuen oder wegnehmen, wo der Zeiger ist.</summary>
    private void ProcessLeafBrush()
    {
        if (!_leafBrush || Now - _leafTickAt < 1.0 / 60.0) return;
        _leafTickAt = Now;
        var mouse = Pointer;
        bool overUi = _scriptMouse == null && !_strewing && !_raking && GetViewport().GuiGetHoveredControl() != null;
        var aim = overUi ? default : AimLeaves(mouse);
        ShowLeafBrush(aim);
        if (_rig.Busy) { _strewLast = null; return; } // die Sicht dreht sich: nicht streuen
        if (_raking && aim.Goal != LeafGoal.None) RakeAt(aim.Point);
        if (!_strewing) return;
        // schnelle Striche: der Weg seit dem letzten Bild in kleinen Schritten, was nicht drankommt, folgt im nächsten
        var from = _strewLast ?? mouse;
        int steps = Mathf.Max(1, Mathf.CeilToInt(from.DistanceTo(mouse) / 14f)), budget = Streuen.PerFrame;
        for (int i = 1; i <= steps && budget > 0; i++)
        {
            var at = from.Lerp(mouse, i / (float)steps);
            var a = i == steps ? aim : AimLeaves(at);
            if (_strokeOn == LeafGoal.None && a.Goal != LeafGoal.None) _strokeOn = a.Goal == LeafGoal.Ground ? LeafGoal.Ground : LeafGoal.Roof;
            Strew(a, ref budget);
            _strewLast = at;
        }
        Dwell(aim);
    }

    // ---------------- Zielen ----------------

    /// <summary>Messpunkte auf allem, was Laub tragen kann: Oberseite nicht zu steiler Stangen und liegender Lehmflächen.</summary>
    private void SampleWood()
    {
        if (_woodAt >= 0 && Now - _woodAt < 0.2) return;
        _woodAt = Now;
        _wood.Clear();
        foreach (var p in _pieces)
        {
            if (p == _held) continue;
            if (p.Clay is { } clay)
            {
                var t = p.Body.GlobalTransform;
                if (Mathf.Abs(t.Basis.Y.Normalized().Y) < 0.5f) continue;
                foreach (var k in clay.Cells.Keys) _wood.Add((t * new Vector3(k.X * Lehm.Cell, Lehm.Thick / 2f, k.Y * Lehm.Cell), Vector3.Zero, p));
                continue;
            }
            if (!p.IsStick) continue;
            for (int i = 0; i < p.Segs.Count; i++)
            {
                var t = SegTf(p, i);
                var (a, b) = (t * p.Segs[i].From, t * p.Segs[i].To);
                float len = a.DistanceTo(b);
                if (len < 1e-3f) continue;
                var axis = (b - a) / len;
                if (Mathf.Abs(axis.Y) > Streuen.MaxSteep) continue;
                var up = (Vector3.Up - axis * axis.Y).Normalized() * p.Segs[i].R;
                int n = Mathf.CeilToInt(len / Streuen.Sample);
                for (int k = 0; k <= n; k++) _wood.Add((a.Lerp(b, k / (float)n) + up, axis, p));
            }
        }
    }

    private LeafAim AimLeaves(Vector2 screen)
    {
        SampleWood();
        var (from, dir) = PhysRay(screen);
        var space = _cam.GetWorld3D().DirectSpaceState;
        var floor = space.Ray(from, from + dir * 400f, FloorLayer);
        if (_strokeOn != LeafGoal.Ground || !_strewing)
        {
            float reach = floor is { } g ? (g.Position - from).Length() : 60f;
            float minY = (floor?.Position.Y ?? PhysOrigin.Y) + Streuen.RoofHeight;
            if (RoofUnder(from, dir, reach, minY) is { } roof) return roof;
            // im Strich über ein Dach: in dessen Ebene bleiben, über einer Lücke fällt das Laub dort hinunter
            if (_strewing && _strokeOn == LeafGoal.Roof && _strewRoof is { Thatch: { } t } r && _pieces.Contains(r))
            {
                var tf = r.Body.GlobalTransform;
                var n = tf.Basis.Y.Normalized();
                float d = dir.Dot(n);
                float s = Mathf.Abs(d) > 0.1f ? (tf.Origin - from).Dot(n) / d : -1f;
                if (s > 0f && s < reach && Covered(r, from + dir * s)) return new LeafAim(LeafGoal.Roof, from + dir * s, n);
                if (s > 0f && s < reach && t.Shingles.Any(x => (tf * x.Local.Origin).DistanceTo(from + dir * s) < 1.2f))
                    return new LeafAim(LeafGoal.Falls, from + dir * s, n);
            }
            if (space.Ray(from, from + dir * 400f, FloorLayer | PieceLayer) is { Collider: RigidBody3D b } hit && hit.Position.Y > minY && PieceOfBody(b) is { } on)
                return on.Thatch != null ? new LeafAim(LeafGoal.Roof, hit.Position, b.GlobalBasis.Y.Normalized()) : new LeafAim(LeafGoal.Falls, hit.Position, Vector3.Up);
        }
        return floor is { } f && OnArea(f.Position - PhysOrigin) ? new LeafAim(LeafGoal.Ground, f.Position, Vector3.Up) : default;
    }

    private static bool Covered(Piece roof, Vector3 at)
    {
        var l = roof.Body.GlobalTransform.AffineInverse() * at;
        return roof.Thatch!.Shingles.Any(s => Mathf.Abs(s.Local.Origin.X - l.X) < Dach.ShingleWidth / 2f && Mathf.Abs(s.Local.Origin.Z - l.Z) < Dach.ShingleLength / 2f);
    }

    /// <summary>Tragende Stangen unter dem Zeiger: Ebene über ihre Oberseiten, wenn sie an der Stelle tragen; sonst null.</summary>
    private LeafAim? RoofUnder(Vector3 from, Vector3 dir, float reach, float minY)
    {
        // zwei Versuche: das Holz am nächsten am Strahl und das vorderste daneben
        (float D, Vector3 At)? near = null, front = null;
        foreach (var (top, _, _) in _wood)
        {
            if (top.Y < minY) continue;
            float s = (top - from).Dot(dir);
            if (s < 0f || s > reach + 0.2f) continue;
            float d = (from + dir * s).DistanceTo(top);
            if (d > Streuen.RoofNear) continue;
            if (near == null || d < near.Value.D) near = (d, top);
            if (front == null || s < front.Value.D) front = (s, top);
        }
        LeafAim? best = null;
        float bestS = float.MaxValue;
        foreach (var anchor in new[] { front?.At, near?.At })
        {
            if (anchor is not { } a || RoofPlane(a) is not { } plane) continue;
            float d = dir.Dot(plane.Normal);
            if (Mathf.Abs(d) < 0.05f) continue;
            float s = (plane.At - from).Dot(plane.Normal) / d;
            if (s < 0f || s > reach || s >= bestS) continue;
            var at = from + dir * s;
            if (!Holds(ShingleFrame(at, plane.Normal, 0f), Vector3.Zero, 0f)) continue;
            (best, bestS) = (new LeafAim(LeafGoal.Roof, at, plane.Normal), s);
        }
        return best;
    }

    /// <summary>Ausgleichsebene über die Oberseiten des Holzes um einen Punkt; Balken unter den oberen Stangen zählen nicht mit.</summary>
    private (Vector3 At, Vector3 Normal)? RoofPlane(Vector3 a)
    {
        var pts = new List<Vector3>();
        foreach (var (top, _, _) in _wood)
        {
            var d = top - a;
            if (Mathf.Abs(d.Y) < 0.7f && d.X * d.X + d.Z * d.Z < 0.6f * 0.6f) pts.Add(d);
        }
        if (pts.Count < 3) return null;
        float gx = 0, gz = 0, h = 0;
        float Off(Vector3 p) => p.Y - (gx * p.X + gz * p.Z + h);
        for (int pass = 0; pass < 3; pass++)
        {
            var use = pass == 0 ? pts : pts.Where(p => Off(p) > -0.02f).ToList();
            if (use.Count < 3) break;
            if (Fit(use) is not { } fit) return null;
            (gx, gz, h) = fit;
        }
        var over = pts.Select(Off).Where(o => o > 0f).Order().ToList();
        if (over.Count > 0) h += over[(int)(over.Count * 0.9f)];
        var n = new Vector3(-gx, 1f, -gz).Normalized();
        return n.Y < 0.4f ? null : (a + Vector3.Up * h, n);
    }

    /// <summary>
    /// Rahmen einer gestreuten Fläche: z das Gefälle hinab. Mit <paramref name="rowLift"/> (Schindeln) kippt er ein wenig, damit
    /// die Reihen, die übereinander liegen, trotzdem alle auf den Stangen aufliegen.
    /// </summary>
    private Transform3D ShingleFrame(Vector3 at, Vector3 n, float rowLift)
    {
        var down = Vector3.Down - n * Vector3.Down.Dot(n);
        if (n.Y > Streuen.FlatNormal) { var toCam = Flat(_cam.GlobalBasis.Z); down = toCam - n * toCam.Dot(n); }
        down = down.Normalized();
        float tilt = Mathf.Atan2(rowLift, Steps.Y);
        var (y, z) = (n * Mathf.Cos(tilt) - down * Mathf.Sin(tilt), down * Mathf.Cos(tilt) + n * Mathf.Sin(tilt));
        return new Transform3D(new Basis(y.Cross(z), y, z).Orthonormalized(), at);
    }

    /// <summary>Höhe der Unterseite einer Reihe über den Rahmen hinweg (Rahmen liegt auf den Stangen).</summary>
    private static float RowY(float z, float rowLift) => -z / Steps.Y * rowLift;

    /// <summary>
    /// Trägt das Holz ein Bündel mit der Mitte <paramref name="c"/> (im Rahmen <paramref name="tf"/>, dessen Ebene auf den Stangen
    /// liegt)? Es braucht Auflagen auf beiden Seiten mit höchstens <see cref="Streuen.MaxGap"/> dazwischen und nicht nur eine
    /// einzelne Stange, es sei denn, ein Nachbar hält es (<paramref name="neighbour"/>).
    /// </summary>
    private bool Holds(Transform3D tf, Vector3 c, float rowLift, bool neighbour = false)
    {
        var inv = tf.AffineInverse();
        var mid = tf * c;
        const int dirs = 8;
        Span<float> nearest = stackalloc float[dirs];
        nearest.Fill(float.MaxValue);
        int n = 0;
        float sx = 0, sz = 0, sxx = 0, szz = 0, sxz = 0;
        foreach (var (top, _, _) in _wood)
        {
            if (top.DistanceSquaredTo(mid) > Streuen.MaxGap * Streuen.MaxGap) continue;
            var l = inv * top;
            float off = l.Y - RowY(l.Z, rowLift);
            if (off is < -0.12f or > 0.09f) continue;
            float x = l.X - c.X, z = l.Z - c.Z;
            n++; sx += x; sz += z; sxx += x * x; szz += z * z; sxz += x * z;
            for (int k = 0; k < dirs; k++)
            {
                float a = k * Mathf.Tau / dirs;
                float along = x * Mathf.Cos(a) + z * Mathf.Sin(a), across = -x * Mathf.Sin(a) + z * Mathf.Cos(a);
                if (along > -0.04f && Mathf.Abs(across) < 0.1f) nearest[k] = Mathf.Min(nearest[k], Mathf.Max(0f, along));
            }
        }
        if (n < 2) return false;
        bool between = false;
        for (int k = 0; k < dirs / 2; k++) between |= nearest[k] + nearest[k + dirs / 2] <= Streuen.MaxGap;
        if (!between || neighbour) return between;
        // Streuung der Auflagen in ihrer schmalsten Richtung: eine einzelne Stange allein trägt nicht
        float cxx = sxx / n - sx * sx / n / n, czz = szz / n - sz * sz / n / n, cxz = sxz / n - sx * sz / n / n;
        float small = (cxx + czz) / 2f - Mathf.Sqrt((cxx - czz) * (cxx - czz) / 4f + cxz * cxz);
        return small > 0.07f * 0.07f;
    }

    // ---------------- Streuen ----------------

    private void Strew(LeafAim aim, ref int budget)
    {
        if (aim.Goal == LeafGoal.None) return;
        if (LeafCount() >= Streuen.MaxBundles)
        {
            _kitNote = $"Höchstens {Streuen.MaxBundles} Bündel Laub: erst etwas wegnehmen (Umschalt + Rechtsklick).";
            _kitNoteUntil = Now + 4;
            return;
        }
        if (aim.Goal == LeafGoal.Falls) { FallBelow(aim.Point, ref budget); return; }
        StrewOnto(aim.Point, aim.Normal, aim.Goal == LeafGoal.Ground, Streuen.DropHeight, ref budget);
    }

    /// <summary>Hier trägt nichts: Das Laub fällt bis auf den Boden darunter.</summary>
    private void FallBelow(Vector3 at, ref int budget)
    {
        if (GroundBelow(at) is { } g) StrewOnto(at with { Y = g }, Vector3.Up, true, Mathf.Max(Streuen.DropHeight, at.Y - g), ref budget);
    }

    private void StrewOnto(Vector3 at, Vector3 n, bool ground, float drop, ref int budget)
    {
        bool flat = n.Y > Streuen.FlatNormal;
        var roof = LeafSheetAt(at, n, ground);
        var tf = roof?.Body.GlobalTransform ?? ShingleFrame(at + n * (Laub.Thickness * 0.4f + 0.003f), n, flat ? 0f : Dach.RowLift);
        float lift = roof?.Thatch!.RowLift ?? (flat ? 0f : Dach.RowLift);
        var l = tf.AffineInverse() * at;
        var st = Steps;
        var center = new Vector2I(Mathf.RoundToInt(l.X / st.X), Mathf.RoundToInt(l.Z / st.Y));
        var slots = new List<(float D, Vector2I Slot)>();
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                var k = center + new Vector2I(i, j);
                float d = new Vector2(k.X * st.X - l.X, k.Y * st.Y - l.Z).Length();
                if (d <= Streuen.Brush && roof?.Thatch!.Find(k) == null) slots.Add((d, k));
            }
        foreach (var (_, slot) in slots.OrderBy(s => s.D))
        {
            if (budget <= 0) return;
            var c = new Vector3(slot.X * st.X, -slot.Y * lift, slot.Y * st.Y);
            var world = tf * c;
            bool next = roof != null && roof.Thatch!.Shingles.Any(s => (s.Slot - slot).LengthSquared() <= 2);
            if (roof != null && !next) continue; // schließt nicht an: der nächste Schritt fängt eine neue Fläche an
            if (ground)
            {
                if (GroundBelow(world) is not { } g || Mathf.Abs(world.Y - Laub.Thickness * 0.4f - g) > 0.1f) continue;
            }
            else if (!Holds(tf.TranslatedLocal(new Vector3(0, -Laub.Thickness * 0.4f, 0)), c, lift, next)) continue; // Ring grün: am Rand rieselt nichts daneben
            var (free, pierced) = Room(roof, tf, c, lift);
            if (!free) continue;
            roof ??= NewSheet(tf, lift);
            Paint(roof);
            foreach (var (b, stays) in pierced) Except(roof, b, stays);
            Sprinkle(roof, slot, drop);
            budget--;
        }
    }

    /// <summary>Die gestreute oder gelegte Fläche, die hier weiterwächst, oder null.</summary>
    private Piece? LeafSheetAt(Vector3 at, Vector3 n, bool ground)
    {
        bool Fits(Piece p)
        {
            var tf = p.Body.GlobalTransform;
            if (tf.Basis.Y.Normalized().Dot(n) < 0.95f) return false;
            var l = tf.AffineInverse() * at;
            if (Mathf.Abs(l.Y - RowY(l.Z, p.Thatch!.RowLift)) > (ground ? 0.1f : 0.16f)) return false;
            var slot = new Vector2I(Mathf.RoundToInt(l.X / Steps.X), Mathf.RoundToInt(l.Z / Steps.Y));
            return p.Thatch.Shingles.Any(s => (s.Slot - slot).LengthSquared() <= 2);
        }
        if (_strewRoof is { Thatch: not null } last && _pieces.Contains(last) && Fits(last)) return last;
        return _pieces.FirstOrDefault(p => p.Thatch != null && Fits(p));
    }

    /// <summary>
    /// Ist Platz für ein Bündel? Nicht, wo ein Stein, eine aufliegende Stange oder anderes Laub liegt. Liefert dazu, wodurch
    /// es geht: Stangen darunter stören nur beim Streuen, Pfosten, die hindurchragen, für immer.
    /// </summary>
    private (bool Free, List<(RigidBody3D Body, bool Stays)> Pierced) Room(Piece? roof, Transform3D tf, Vector3 c, float lift)
    {
        var pierced = new List<(RigidBody3D, bool)>();
        using var box = new BoxShape3D { Size = new Vector3(Dach.ShingleWidth, Laub.Thickness * 0.8f, Dach.ShingleLength) };
        var at = tf.TranslatedLocal(c);
        var inv = at.AffineInverse();
        var half = new Vector2(Dach.ShingleWidth, Dach.ShingleLength) / 2f;
        foreach (var hit in _cam.GetWorld3D().DirectSpaceState.TouchingObjects(box, at, PieceLayer, 24, exclude: roof == null ? null : new[] { roof.Body.GetRid() }))
        {
            if (hit is not RigidBody3D b || PieceOfBody(b) is not { } p) continue;
            if (p.Thatch is { } other)
            {
                var o = p.Body.GlobalTransform;
                if (other.Shingles.Any(s => (o * s.Local.Origin).DistanceTo(at.Origin) < 0.3f)) return (false, pierced);
                pierced.Add((b, true));
            }
            else if (p.IsLeaves) pierced.Add((b, true));
            else if (p.IsStick)
            {
                float lowest = float.MaxValue;
                bool steep = false;
                for (int i = 0; i < p.Segs.Count; i++)
                {
                    var t = SegTf(p, i);
                    var (a, e) = (inv * (t * p.Segs[i].From), inv * (t * p.Segs[i].To));
                    for (int k = 0; k <= 10; k++)
                    {
                        var q = a.Lerp(e, k / 10f);
                        if (Mathf.Abs(q.X) > half.X || Mathf.Abs(q.Z) > half.Y || Mathf.Abs(q.Y) > 0.3f) continue;
                        lowest = Mathf.Min(lowest, q.Y);
                        steep |= Mathf.Abs((e - a).Normalized().Y) > 0.5f;
                    }
                }
                if (!steep && lowest is > 0.05f and < 1f) return (false, pierced); // liegt obenauf (Beschwerung)
                pierced.Add((b, steep));
            }
            else if (p.Clay != null) pierced.Add((b, false));
            else return (false, pierced); // Stein oder Klumpen
        }
        return (true, pierced);
    }

    private Piece NewSheet(Transform3D tf, float lift)
    {
        var p = MakeSheet(tf);
        p.Thatch!.RowLift = lift;
        p.Thatch.Strewn = true;
        return p;
    }

    /// <summary>Solange gestreut wird, ruht die Fläche; sie bewegt nichts am Bau.</summary>
    private void Paint(Piece roof)
    {
        _strewRoof = roof;
        if (roof.Thatch!.Painting) return;
        roof.Thatch.Painting = true;
        roof.Body.Freeze = true;
    }

    private static void Except(Piece roof, RigidBody3D b, bool stays)
    {
        var t = roof.Thatch!;
        if (stays) { t.Loose.Remove(b); if (!t.Pierced.Add(b)) return; }
        else if (t.Pierced.Contains(b) || !t.Loose.Add(b)) return;
        roof.Body.AddCollisionExceptionWith(b);
        b.AddCollisionExceptionWith(roof.Body);
    }

    private void Sprinkle(Piece roof, Vector2I slot, float drop)
    {
        var t = roof.Thatch!;
        var leaf = MakeLeaves(new Random(_leafSeed++), mixed: true);
        leaf.Kind = "blaetter";
        leaf.Body.CollisionLayer = 0;
        var world = roof.Body.GlobalTransform * new Vector3(slot.X * Steps.X, -slot.Y * t.RowLift, slot.Y * Steps.Y);
        leaf.Body.Transform = new Transform3D(Basis.Identity, world - PhysOrigin);
        _bp!.AddChild(leaf.Body);
        _bpView!.AddChild(leaf.View);
        var rng = new Random(leaf.Id);
        leaf.View.Transform = new Transform3D(roof.Body.GlobalBasis * new Basis(Vector3.Up, Mathf.Pi / 2f + 0.8f * ((float)rng.NextDouble() - 0.5f)), world - PhysOrigin + Vector3.Up * drop);
        AddShingle(roof, leaf, slot, Streuen.DropTime * Math.Max(1.0, Math.Sqrt(drop / Streuen.DropHeight)));
        if (_strokes.Count > 0) _strokes[^1].Added.Add(leaf);
    }

    /// <summary>Länger auf einer Stelle: Am Boden und auf ebenen Flächen wird die Schicht dicker.</summary>
    private void Dwell(LeafAim aim)
    {
        if (aim.Goal == LeafGoal.None || aim.Point.DistanceTo(_dwellPoint) > Streuen.DwellMove) { _dwellPoint = aim.Point; _dwellSince = Now; return; }
        if (Now - _dwellSince < Streuen.DwellTime || Now - _growAt < Streuen.GrowEvery || aim.Goal == LeafGoal.Falls || aim.Normal.Y < Streuen.FlatNormal) return;
        if (LeafSheetAt(aim.Point, aim.Normal, aim.Goal == LeafGoal.Ground) is not { } roof || roof.Thatch!.RowLift > 0f) return;
        _growAt = Now;
        var l = roof.Body.GlobalTransform.AffineInverse() * aim.Point;
        var s = roof.Thatch.Shingles.Where(x => x.Fill < Streuen.MaxFill && new Vector2(x.Local.Origin.X - l.X, x.Local.Origin.Z - l.Z).Length() <= Streuen.Brush)
            .OrderBy(x => x.Fill).FirstOrDefault();
        if (s == null) return;
        Paint(roof);
        _strokes[^1].Grown.Add((s.P, s.Fill));
        SetFill(roof, s, s.Fill + 0.5f);
    }

    private void SetFill(Piece roof, Shingle s, float fill)
    {
        s.Local = Filled(s.Local, s.Fill, fill);
        s.Fill = fill;
        roof.Thatch!.MeshDirty = true;
        s.P.View.Visible = true;
        var w = roof.Body.GlobalTransform * s.Local;
        if (s.SlideUntil <= Now) s.P.View.Transform = new Transform3D(w.Basis, w.Origin - PhysOrigin);
        RebuildThatchShapes(roof);
        _allStillSince = -1;
    }

    /// <summary>Lage eines Bündels mit anderer Dicke: Die Unterseite bleibt, wo sie ist.</summary>
    private static Transform3D Filled(Transform3D local, float was, float now)
    {
        var up = local.Basis.Y / was;
        return new Transform3D(new Basis(local.Basis.X, up * now, local.Basis.Z), local.Origin + up.Normalized() * ((now - was) * Laub.Thickness * 0.4f));
    }

    /// <summary>Strich zu Ende: Die Flächen legen sich auf ihre Stangen und werden je ein Netz.</summary>
    private void EndLeafStroke()
    {
        _strewing = _raking = false;
        _strokeOn = LeafGoal.None;
        _strewLast = null;
        if (IsInstanceValid(_leafRain)) _leafRain!.Emitting = false;
        foreach (var p in _pieces.Where(p => p.Thatch is { Painting: true }).ToList()) SettleSheet(p);
        _strewRoof = null;
        _strokes.RemoveAll(s => s.Added.Count == 0 && s.Grown.Count == 0);
        _bpShown = "";
    }

    private void SettleSheet(Piece roof)
    {
        var t = roof.Thatch!;
        t.Painting = false;
        t.MeshDirty = true;
        // Gestreut wird in der Ebene, die am Anfang des Strichs passte. Krumme Stangen liegen anders: Die Fläche legt sich erst
        // an alles an, was unter ihr ist, statt weggestoßen zu werden oder aus der Luft zu fallen
        _woodAt = -1;
        SampleWood();
        var tf = roof.Body.GlobalTransform;
        var under = UnderSheet(t, tf);
        if (Fit(under.Select(u => u.Gap).ToList()) is { } fit)
        {
            var n = new Vector3(-fit.X, 1f, -fit.Z).Normalized();
            if (n.Y > 0.96f)
            {
                var turn = new Basis(new Quaternion(Vector3.Up, n));
                var mid = t.Shingles.Aggregate(Vector3.Zero, (x, s) => x + s.Local.Origin) / t.Shingles.Count;
                tf *= new Transform3D(turn, mid + Vector3.Up * (fit.X * mid.X + fit.Z * mid.Z + fit.H) - turn * mid);
                under = UnderSheet(t, tf);
            }
        }
        // ein paar besonders krumme dürfen durch das Laub ragen, sonst läge die ganze Fläche auf ihnen und hinge über den anderen
        var into = under.GroupBy(u => u.Body).ToDictionary(g => g.Key, g => g.Max(u => u.Gap.Y));
        if (into.Count > 0)
        {
            var depths = into.Values.Order().ToList();
            float raise = depths[(depths.Count - 1) * 2 / 3];
            foreach (var (b, d) in into) if (d > raise + 0.02f) Except(roof, b, true);
            tf = tf with { Origin = tf.Origin + tf.Basis.Y.Normalized() * (raise + 0.002f) };
        }
        roof.Body.GlobalTransform = tf;
        foreach (var b in t.Loose)
            if (IsInstanceValid(b)) { roof.Body.RemoveCollisionExceptionWith(b); b.RemoveCollisionExceptionWith(roof.Body); }
        t.Loose.Clear();
        RebuildThatchShapes(roof);
        roof.Body.Freeze = false;
        roof.Body.LinearVelocity = roof.Body.AngularVelocity = Vector3.Zero;
        roof.Body.Sleeping = false;
        _allStillSince = -1;
    }

    /// <summary>Was unter den Bündeln der Fläche trägt: Stelle auf der Fläche, y = wie weit das Holz über ihre Unterseite ragt.</summary>
    private List<(RigidBody3D Body, Vector3 Gap)> UnderSheet(Thatch t, Transform3D tf)
    {
        var found = new List<(RigidBody3D, Vector3)>();
        var inv = tf.AffineInverse();
        foreach (var (top, _, p) in _wood)
        {
            if (t.Loose.FirstOrDefault(b => b == p.Body || p.Chain != null && p.Chain.Bodies.Contains(b)) is not { } body) continue;
            var l = inv * top;
            float most = float.MinValue;
            foreach (var s in t.Shingles)
            {
                var d = l - s.Local.Origin;
                if (Mathf.Abs(d.X) <= Dach.ShingleWidth / 2f && Mathf.Abs(d.Z) <= Dach.ShingleLength / 2f) most = Mathf.Max(most, d.Y + Laub.Thickness * 0.4f * s.Fill);
            }
            if (most > -0.3f) found.Add((body, l with { Y = most }));
        }
        return found;
    }

    /// <summary>Ausgleichsebene y = X·x + Z·z + H über Punkte; null, wenn es zu wenige sind.</summary>
    private static (float X, float Z, float H)? Fit(IReadOnlyList<Vector3> pts)
    {
        if (pts.Count < 3) return null;
        var m = pts.Aggregate(Vector3.Zero, (a, b) => a + b) / pts.Count;
        float xx = 1e-5f * pts.Count, zz = xx, xz = 0, xy = 0, zy = 0; // kleine Vorgabe „eben“, falls alles auf einer Linie liegt
        foreach (var p in pts)
        {
            var q = p - m;
            xx += q.X * q.X; zz += q.Z * q.Z; xz += q.X * q.Z; xy += q.X * q.Y; zy += q.Z * q.Y;
        }
        float det = xx * zz - xz * xz;
        if (det < 1e-9f) return null;
        float x = (xy * zz - zy * xz) / det, z = (zy * xx - xy * xz) / det;
        return (x, z, m.Y - x * m.X - z * m.Z);
    }

    // ---------------- Wegnehmen ----------------

    private void RakeAt(Vector3 at)
    {
        foreach (var p in _pieces.Where(p => p.IsLeaves && p != _held).ToList())
        {
            if (p.Thatch is not { } t) { if (p.Body.GlobalPosition.DistanceTo(at) < Streuen.Brush) RemovePiece(p); continue; }
            var l = p.Body.GlobalTransform.AffineInverse() * at;
            if (Mathf.Abs(l.Y - RowY(l.Z, t.RowLift)) > 0.3f) continue;
            var gone = t.Shingles.Where(s => new Vector2(s.Local.Origin.X - l.X, s.Local.Origin.Z - l.Z).Length() <= Streuen.Brush).ToList();
            if (gone.Count > 0) DropShingles(p, gone);
        }
    }

    private void DropShingles(Piece roof, List<Shingle> gone)
    {
        var t = roof.Thatch!;
        foreach (var s in gone)
        {
            t.Shingles.Remove(s);
            s.P.Body.QueueFree();
            s.P.View.QueueFree();
        }
        _allStillSince = -1;
        _bpShown = "";
        if (t.Shingles.Count == 0) { RemovePiece(roof); return; }
        RebuildThatchShapes(roof);
        RebuildThatch(roof);
        roof.Body.Sleeping = false;
    }

    /// <summary>Strg+Z: den letzten Strich zurücknehmen; was davon inzwischen anderswo liegt, bleibt.</summary>
    private void UndoLeafStroke()
    {
        var last = _strokes[^1];
        _strokes.RemoveAt(_strokes.Count - 1);
        foreach (var roof in _pieces.Where(p => p.Thatch != null).ToList())
        {
            foreach (var (p, fill) in Enumerable.Reverse(last.Grown))
                if (roof.Thatch!.Shingles.FirstOrDefault(s => s.P == p) is { } s) SetFill(roof, s, fill);
            var gone = roof.Thatch!.Shingles.Where(s => last.Added.Contains(s.P)).ToList();
            if (gone.Count > 0) DropShingles(roof, gone);
        }
    }

    // ---------------- Anzeige ----------------

    private void ShowLeafBrush(LeafAim aim)
    {
        if (_bpView == null) return;
        if (!IsInstanceValid(_leafMark))
        {
            _leafMark = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = Streuen.Brush * 0.92f, OuterRadius = Streuen.Brush, Rings = 32, RingSegments = 4 },
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = true },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _bpView.AddChild(_leafMark);
        }
        if (!IsInstanceValid(_leafRain))
        {
            var ramp = new Gradient { InterpolationMode = Gradient.InterpolationModeEnum.Constant, Offsets = LeafColors.Select((_, i) => i / (float)LeafColors.Length).ToArray(), Colors = LeafColors };
            _leafRain = new CpuParticles3D
            {
                Emitting = false, Amount = 40, Lifetime = 0.5f, LocalCoords = false, Mesh = new PlaneMesh { Size = new Vector2(0.11f, 0.055f) },
                MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = Streuen.Brush * 0.8f,
                Direction = Vector3.Down, Spread = 50f, InitialVelocityMin = 0.2f, InitialVelocityMax = 0.7f, Gravity = new Vector3(0, -3f, 0),
                AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -300f, AngularVelocityMax = 300f, ColorInitialRamp = ramp,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _bpView.AddChild(_leafRain);
        }
        bool show = aim.Goal != LeafGoal.None;
        _leafMark!.Visible = show;
        _leafRain!.Emitting = show && _strewing && !_rig.Busy;
        if (!show) return;
        var n = aim.Normal;
        var x = Mathf.Abs(n.X) < 0.9f ? (Vector3.Right - n * n.X).Normalized() : Vector3.Back;
        _leafMark.Transform = new Transform3D(new Basis(x, n, x.Cross(n)), aim.Point - PhysOrigin + n * 0.05f);
        ((StandardMaterial3D)_leafMark.MaterialOverride).AlbedoColor = aim.Goal switch { LeafGoal.Roof => Streuen.Holds, LeafGoal.Ground => Streuen.Ground, _ => Streuen.Falls };
        _leafRain.Position = aim.Point - PhysOrigin + Vector3.Up * Streuen.DropHeight;
    }
}
