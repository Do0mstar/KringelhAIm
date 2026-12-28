using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Blätter streuen (Adrian, 28.12.2026: „könnte man die anders machen? das man die schüttet oder pinselt“, dann „so als würde
/// man heu oder laub ausstreuen“). Ein Klick auf die Kachel „Blätter“ gibt einen Pinsel, bedient wie der Lehm-Pinsel: Linke
/// Taste halten und streichen lässt Laub rieseln, immer gleich viel je Sekunde. Auf Stangen entsteht ein Dach, auf dem Boden
/// oder einer ebenen Fläche eine Schicht, die erst dichter und dann höher wird; was zu steil läge, rutscht zur Seite.
/// Eine gestreute Fläche ist ein Körper (<see cref="Thatch"/>) mit einem feinen Raster kleiner Haufen und ihrer Laubmenge. Beim
/// Streuen ruht die Physik der Fläche, ihre Kästen entstehen erst beim Loslassen. Die Blätter selbst sind nur Darstellung.
/// Ob etwas trägt, folgt aus den Stücken der Stangen selbst: Die Mitte eines Haufens muss zwischen zwei Auflagen liegen, die
/// höchstens <see cref="Streuen.MaxGap"/> auseinander sind. Sonst fällt das Laub hindurch zu Boden.
/// </summary>
public partial class Observer
{
    private static class Streuen
    {
        /// <summary>Halbmesser (m) des Pinsels; Raster (m) der Haufen.</summary>
        public static float Brush = 0.15f, Cell = 0.2f;
        /// <summary>So viel rieselt je Sekunde (Lagen mal m²) und so viel nimmt man weg (Lagen je Sekunde).</summary>
        public static float Rate = 0.2f, RakeRate = 6f;
        /// <summary>Höhe (m) einer Lage; Unterseite aller Haufen im Raum der Fläche.</summary>
        public static float Layer => Laub.Thickness * 0.8f;
        public static float Under => -Layer / 2f;
        /// <summary>Höchstens so viele Lagen auf ebenen Flächen und auf Schrägen; Nachbarn unterscheiden sich höchstens um <see cref="Heap"/>.</summary>
        public static float MaxFill = 2.6f, MaxRoof = 1f, Heap = 1.1f;
        /// <summary>Masse (kg) je m² und Lage.</summary>
        public static float Mass = 2.5f;
        /// <summary>So weit (m) reicht ein Armvoll, den man packt oder der Sturm abreißt.</summary>
        public static float Armful = 0.26f;
        /// <summary>Größte Lücke (m) zwischen zwei Auflagen, die ein Bündel überdeckt.</summary>
        public static float MaxGap = 0.65f;
        /// <summary>So nah (m) am Strahl muss Holz liegen, damit der Pinsel ein Dach erkennt; so hoch (m) mindestens über dem Boden.</summary>
        public static float RoofNear = 0.35f, RoofHeight = 0.25f;
        /// <summary>Abstand (m) der Messpunkte auf den Stangen; steilere Stücke (Anteil nach oben) tragen nichts.</summary>
        public static float Sample = 0.05f, MaxSteep = 0.87f;
        /// <summary>Flacher als das (Höhe der Normalen) ist es eine ebene Fläche: keine Schindeln, dafür wird das Laub dicker.</summary>
        public static float FlatNormal = 0.985f;
        /// <summary>Aus dieser Höhe (m) rieselt es, so lange (s).</summary>
        public static float DropHeight = 0.5f;
        public static double DropTime = 0.3;
        /// <summary>Höchstens so viele Haufen insgesamt; so viele Schritte je Bild.</summary>
        public static int MaxHeaps = 900, PerFrame = 12;
        public static Color Holds = new(0.45f, 0.95f, 0.35f, 0.9f), Ground = new(0.95f, 0.8f, 0.35f, 0.85f), Falls = new(1f, 0.3f, 0.2f, 0.9f);
    }

    private enum LeafGoal { None, Roof, Ground, Falls }

    /// <summary>Wohin das Laub gerade fiele: Ebene (nur Dach) und Stelle.</summary>
    private readonly record struct LeafAim(LeafGoal Goal, Vector3 Point, Vector3 Normal);

    private sealed class LeafStroke
    {
        public readonly Dictionary<Shingle, float> Was = new(); // Laubmenge vor dem Strich
    }

    private bool _leafBrush, _strewing, _raking;
    private LeafGoal _strokeOn;                    // ein Strich bleibt auf dem Dach oder auf dem Boden, wo er begann
    private Piece? _strewRoof;                     // Fläche, auf die zuletzt gestreut wurde
    private Vector2? _strewLast;                   // letzter Bildpunkt des Strichs
    private readonly List<LeafStroke> _strokes = new();
    private MeshInstance3D? _leafMark;
    private CpuParticles3D? _leafRain;
    private double _leafTickAt, _woodAt = -1;
    private readonly List<(Vector3 Top, Vector3 Axis, Piece P)> _wood = new();
    private int _leafSeed = 5000;
    private readonly Random _strewRng = new(17);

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
        "[b]Laub streuen[/b]: linke Taste halten und streichen.\nRing grün: Stangen tragen, es wird ein Dach. Gelb: Boden. Mehrmals darüber: erst dichter, dann höher. Rot: Lücke, es fällt hindurch.\n" +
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
        float pixels = 0.1f * GetViewport().GetVisibleRect().Size.Y / (_cam.Size * Meters); // 10 cm im Bild
        int steps = Mathf.Max(1, Mathf.CeilToInt(from.DistanceTo(mouse) / pixels));
        float amount = Streuen.Rate / 60f / (Streuen.Cell * Streuen.Cell) / Mathf.Min(steps, Streuen.PerFrame);
        for (int i = 1; i <= Mathf.Min(steps, Streuen.PerFrame); i++)
        {
            var at = from.Lerp(mouse, i / (float)steps);
            var a = i == steps ? aim : AimLeaves(at);
            if (_strokeOn == LeafGoal.None && a.Goal != LeafGoal.None) _strokeOn = a.Goal == LeafGoal.Ground ? LeafGoal.Ground : LeafGoal.Roof;
            Strew(a, amount);
            _strewLast = at;
        }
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
                return on.Thatch is { Strewn: true } ? new LeafAim(LeafGoal.Roof, hit.Position, b.GlobalBasis.Y.Normalized())
                    : on.IsLeaves ? default : new LeafAim(LeafGoal.Falls, hit.Position, Vector3.Up); // auf gelegte Bündel wird nicht gestreut
        }
        return floor is { } f && OnArea(f.Position - PhysOrigin) ? new LeafAim(LeafGoal.Ground, f.Position, Vector3.Up) : default;
    }

    private static bool Covered(Piece roof, Vector3 at)
    {
        var l = roof.Body.GlobalTransform.AffineInverse() * at;
        return roof.Thatch!.Find(SlotAt(l)) != null;
    }

    private static Vector2I SlotAt(Vector3 l) => new(Mathf.RoundToInt(l.X / Streuen.Cell), Mathf.RoundToInt(l.Z / Streuen.Cell));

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
            if (!Holds(SheetFrame(at, plane.Normal), Vector3.Zero)) continue;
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

    /// <summary>Rahmen einer gestreuten Fläche: y die Normale, z das Gefälle hinab (eben: zur Kamera hin).</summary>
    private Transform3D SheetFrame(Vector3 at, Vector3 n)
    {
        var down = n.Y > Streuen.FlatNormal ? Flat(_cam.GlobalBasis.Z) : Vector3.Down;
        down = (down - n * down.Dot(n)).Normalized();
        return new Transform3D(new Basis(n.Cross(down), n, down).Orthonormalized(), at);
    }

    /// <summary>
    /// Trägt das Holz einen Haufen mit der Mitte <paramref name="c"/> (im Rahmen <paramref name="tf"/>, dessen Ebene auf den Stangen
    /// liegt)? Es braucht Auflagen auf beiden Seiten mit höchstens <see cref="Streuen.MaxGap"/> dazwischen und nicht nur eine
    /// einzelne Stange, es sei denn, ein Nachbar hält es (<paramref name="neighbour"/>).
    /// </summary>
    private bool Holds(Transform3D tf, Vector3 c, bool neighbour = false)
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
            if (l.Y is < -0.12f or > 0.09f) continue;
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

    private void Strew(LeafAim aim, float amount)
    {
        if (aim.Goal == LeafGoal.None) return;
        if (_pieces.Sum(p => p.Thatch is { Strewn: true } t ? t.Shingles.Count : 0) >= Streuen.MaxHeaps)
        {
            _kitNote = "Mehr Laub geht nicht: erst etwas wegnehmen (Umschalt + Rechtsklick).";
            _kitNoteUntil = Now + 4;
            return;
        }
        if (aim.Goal != LeafGoal.Falls) StrewOnto(aim.Point, aim.Normal, aim.Goal == LeafGoal.Ground, amount);
        else if (GroundBelow(aim.Point) is { } g) StrewOnto(aim.Point with { Y = g }, Vector3.Up, true, amount); // hier trägt nichts: bis auf den Boden
    }

    /// <summary>Eine Handvoll verteilt sich unregelmäßig auf die Haufen unter dem Ring.</summary>
    private void StrewOnto(Vector3 at, Vector3 n, bool ground, float amount)
    {
        var roof = LeafSheetAt(at, n, ground);
        var tf = roof?.Body.GlobalTransform ?? SheetFrame(at + n * (0.003f - Streuen.Under), n);
        var l = tf.AffineInverse() * at;
        var center = SlotAt(l);
        Span<float> share = stackalloc float[9];
        float sum = 0f;
        for (int i = 0; i < 9; i++)
        {
            var k = center + new Vector2I(i % 3 - 1, i / 3 - 1);
            float d = new Vector2(k.X * Streuen.Cell - l.X, k.Y * Streuen.Cell - l.Z).Length();
            share[i] = Mathf.Max(0f, 1f - d / (Streuen.Brush + Streuen.Cell / 2f)) * (0.5f + (float)_strewRng.NextDouble());
            sum += share[i];
        }
        bool flat = n.Y > Streuen.FlatNormal;
        foreach (int i in new[] { 4, 1, 3, 5, 7, 0, 2, 6, 8 }) // die Mitte zuerst: an sie schließt der Rest an
            if (share[i] > 0f) Pour(ref roof, tf, center + new Vector2I(i % 3 - 1, i / 3 - 1), amount * share[i] / sum, flat, ground, 0);
    }

    /// <summary>Ein Bündel, das auf Gestreutem liegen bleibt, geht darin auf.</summary>
    private void Spread(Piece roof, Piece leaf)
    {
        if (roof.Thatch!.Painting) return;
        var at = leaf.Body.GlobalPosition;
        float amount = leaf.Body.Mass / Streuen.Mass / (Streuen.Cell * Streuen.Cell);
        RemovePiece(leaf);
        var n = roof.Body.GlobalBasis.Y.Normalized();
        _strewRoof = roof;
        for (int i = 0; i < 12; i++) StrewOnto(at + new Vector3((float)_strewRng.NextDouble() - 0.5f, 0, (float)_strewRng.NextDouble() - 0.5f) * 0.3f, n, false, amount / 12f);
        _strewRoof = null;
        foreach (var p in _pieces.Where(p => p.Thatch is { Painting: true }).ToList()) SettleSheet(p);
    }

    /// <summary>Laub auf einen Haufen. Eben: Was zu steil läge, rutscht auf den niedrigsten Nachbarn.</summary>
    private void Pour(ref Piece? roof, Transform3D tf, Vector2I slot, float amount, bool flat, bool ground, int slid)
    {
        if ((roof?.Thatch!.Find(slot) ?? NewHeap(ref roof, tf, slot, ground)) is not { } s) return;
        var t = roof!.Thatch!;
        float most = flat ? Streuen.MaxFill : Streuen.MaxRoof;
        var low = slot;
        if (flat)
        {
            float least = float.MaxValue;
            int turn = _strewRng.Next(4);
            for (int i = 0; i < 4; i++)
            {
                var k = slot + ((i + turn) % 4) switch { 0 => new Vector2I(1, 0), 1 => new Vector2I(0, 1), 2 => new Vector2I(-1, 0), _ => new Vector2I(0, -1) };
                float f = t.Find(k)?.Fill ?? 0f;
                if (f < least) (least, low) = (f, k);
            }
            most = Mathf.Min(most, least + Streuen.Heap);
        }
        float put = Mathf.Clamp(most - s.Fill, 0f, amount);
        if (put > 0f)
        {
            Paint(roof);
            if (_strewing && _strokes.Count > 0) _strokes[^1].Was.TryAdd(s, s.Fill);
            SetFill(t, s, s.Fill + put);
        }
        if (flat && amount - put > 1e-4f && slid < 6) Pour(ref roof, tf, low, amount - put, flat, ground, slid + 1);
    }

    private static void SetFill(Thatch t, Shingle s, float fill)
    {
        s.Fill = fill;
        s.Local.Origin.Y = Streuen.Under + fill * Streuen.Layer / 2f;
        t.MeshDirty = true;
    }

    /// <summary>Neuer Haufen an diesem Platz, wenn er anschließt, etwas ihn trägt und nichts im Weg liegt; sonst null.</summary>
    private Shingle? NewHeap(ref Piece? roof, Transform3D tf, Vector2I slot, bool ground)
    {
        bool next = roof != null && roof.Thatch!.Shingles.Any(s => (s.Slot - slot).LengthSquared() <= 2);
        if (roof != null && !next) return null;
        var c = new Vector3(slot.X * Streuen.Cell, 0, slot.Y * Streuen.Cell);
        var world = tf * c;
        if (ground) { if (GroundBelow(world) is not { } g || Mathf.Abs(world.Y + Streuen.Under - g) > 0.1f) return null; }
        else if (!Holds(tf.TranslatedLocal(new Vector3(0, Streuen.Under, 0)), c, next)) return null; // Ring grün: am Rand rieselt nichts daneben
        var (free, pierced) = Room(roof, tf, c);
        if (!free) return null;
        if (roof == null)
        {
            roof = MakeSheet(tf);
            roof.Thatch!.Strewn = true;
        }
        Paint(roof);
        foreach (var (b, stays) in pierced) Except(roof, b, stays);
        var heap = new Shingle { Id = ++_pieceId, Slot = slot, Local = new Transform3D(Basis.Identity, c) };
        if (_strewing && _strokes.Count > 0) _strokes[^1].Was[heap] = 0f;
        roof.Thatch!.Shingles.Add(heap);
        SetFill(roof.Thatch, heap, 0f);
        return heap;
    }

    /// <summary>Die gestreute Fläche, die hier weiterwächst, oder null.</summary>
    private Piece? LeafSheetAt(Vector3 at, Vector3 n, bool ground)
    {
        bool Fits(Piece p)
        {
            var tf = p.Body.GlobalTransform;
            if (tf.Basis.Y.Normalized().Dot(n) < 0.95f) return false;
            var l = tf.AffineInverse() * at;
            if (Mathf.Abs(l.Y) > (ground ? 0.1f : 0.2f)) return false;
            var slot = SlotAt(l);
            return p.Thatch!.Shingles.Any(s => (s.Slot - slot).LengthSquared() <= 2);
        }
        if (_strewRoof is { Thatch: not null } last && _pieces.Contains(last) && Fits(last)) return last;
        return _pieces.FirstOrDefault(p => p.Thatch is { Strewn: true } && Fits(p));
    }

    /// <summary>
    /// Ist Platz für einen Haufen? Nicht, wo ein Stein, eine aufliegende Stange oder anderes Laub liegt. Liefert dazu, wodurch
    /// es geht: Stangen darunter stören nur beim Streuen, Pfosten, die hindurchragen, für immer.
    /// </summary>
    private (bool Free, List<(RigidBody3D Body, bool Stays)> Pierced) Room(Piece? roof, Transform3D tf, Vector3 c)
    {
        var pierced = new List<(RigidBody3D, bool)>();
        using var box = new BoxShape3D { Size = new Vector3(Streuen.Cell, Streuen.Layer, Streuen.Cell) };
        var at = tf.TranslatedLocal(c);
        var inv = at.AffineInverse();
        const float reach = 0.3f; // so weit um die Mitte eines Haufens zählt, wie eine Stange liegt
        foreach (var hit in _cam.GetWorld3D().DirectSpaceState.TouchingObjects(box, at, PieceLayer, 24, exclude: roof == null ? null : new[] { roof.Body.GetRid() }))
        {
            if (hit is not RigidBody3D b || PieceOfBody(b) is not { } p) continue;
            if (p.Thatch is { } other)
            {
                var o = p.Body.GlobalTransform;
                if (other.Shingles.Any(s => (o * s.Local.Origin).DistanceTo(at.Origin) < other.Size.X * 0.7f)) return (false, pierced);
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
                        if (Mathf.Abs(q.X) > reach || Mathf.Abs(q.Z) > reach || Mathf.Abs(q.Y) > 0.3f) continue;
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

    /// <summary>Strich zu Ende: Die Flächen legen sich auf ihre Stangen und werden je ein Netz.</summary>
    private void EndLeafStroke()
    {
        _strewing = _raking = false;
        _strokeOn = LeafGoal.None;
        _strewLast = null;
        if (IsInstanceValid(_leafRain)) _leafRain!.Emitting = false;
        foreach (var p in _pieces.Where(p => p.Thatch is { Painting: true }).ToList()) SettleSheet(p);
        _strewRoof = null;
        _strokes.RemoveAll(s => s.Was.Count == 0);
        _bpShown = "";
    }

    private void SettleSheet(Piece roof)
    {
        var t = roof.Thatch!;
        t.Painting = false;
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
        // Ein paar besonders krumme dürfen durch das Laub ragen, sonst läge die ganze Fläche auf ihnen und hinge über den anderen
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

    /// <summary>Was unter den Haufen der Fläche trägt: Stelle auf der Fläche, y = wie weit das Holz über ihre Unterseite ragt.</summary>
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
                if (Mathf.Abs(d.X) <= Streuen.Cell / 2f && Mathf.Abs(d.Z) <= Streuen.Cell / 2f) most = Mathf.Max(most, l.Y - Streuen.Under);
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

    /// <summary>Körper einer gestreuten Fläche: benachbarte, ähnlich hohe Haufen einer Reihe teilen sich einen Kasten.</summary>
    private static void StrewnShapes(Piece roof)
    {
        var t = roof.Thatch!;
        float cell = Streuen.Cell;
        var pts = new List<Vector3>();
        void Box(Shingle a, int n, float fill)
        {
            float high = Mathf.Max(0.015f, fill * Streuen.Layer);
            roof.Body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(cell * n, high, cell) }, Position = new Vector3((a.Slot.X + (n - 1) / 2f) * cell, Streuen.Under + high / 2f, a.Slot.Y * cell) });
        }
        foreach (var row in t.Shingles.GroupBy(s => s.Slot.Y))
        {
            var run = new List<Shingle>();
            foreach (var s in row.OrderBy(s => s.Slot.X))
            {
                if (run.Count > 0 && (s.Slot.X != run[^1].Slot.X + 1 || Mathf.Abs(s.Fill - run[0].Fill) > 0.3f)) { Box(run[0], run.Count, run.Average(x => x.Fill)); run.Clear(); }
                run.Add(s);
                pts.Add(new Vector3((s.Slot.X - 0.5f) * cell, 0, (s.Slot.Y - 0.5f) * cell));
                pts.Add(new Vector3((s.Slot.X + 0.5f) * cell, 0, (s.Slot.Y + 0.5f) * cell));
            }
            Box(run[0], run.Count, run.Average(x => x.Fill));
        }
        roof.Body.Mass = Mathf.Max(0.2f, t.Shingles.Sum(s => s.Fill) * Streuen.Mass * cell * cell);
        roof.Points = pts.ToArray();
        roof.Length = pts.Count == 0 ? 0f : pts.Max(p => p.Length()) * 2f;
        roof.Radius = roof.Length / 2f;
    }

    /// <summary>Ein Haufen als Teil für die Simulation: ein Oval, das seine Zelle samt Ecken deckt.</summary>
    private CraftPart HeapPart(Transform3D tf, Shingle s)
    {
        float half = Streuen.Cell * 0.75f;
        return new CraftPart(s.Id, CraftKind.Leaves, N(tf * s.Local.Origin - PhysOrigin), N(tf.Basis.X.Normalized() * half), N(tf.Basis.Z.Normalized() * half), s.Fill * Streuen.Layer / 2f, Array.Empty<CraftSegment>());
    }

    /// <summary>Dünnes Laub lässt Tropfen durch, umso mehr, je weniger dort liegt (dieselbe Grenze wie in der Simulation).</summary>
    private bool SlipsThrough(RayHit drop)
    {
        if (drop.Collider is not RigidBody3D b || PieceOfBody(b) is not { Thatch: { Strewn: true } t }) return false;
        float fill = t.Find(SlotAt(b.GlobalTransform.AffineInverse() * drop.Position))?.Fill ?? 0f;
        return _rainRng.NextDouble() > fill * Streuen.Layer / SpotFinder.TightLeaves;
    }

    // ---------------- Wegnehmen ----------------

    /// <summary>Einen Armvoll aus einer gestreuten Fläche nehmen: Er wird ein loses Bündel.</summary>
    private Piece Armful(Piece roof, Vector3 l)
    {
        var t = roof.Thatch!;
        var gone = t.Shingles.Where(s => new Vector2(s.Local.Origin.X - l.X, s.Local.Origin.Z - l.Z).Length() <= Streuen.Armful).ToList();
        if (gone.Count == 0) gone.Add(t.Shingles.MinBy(s => (s.Local.Origin - l).LengthSquared())!);
        var tf = roof.Body.GlobalTransform;
        var at = new Transform3D(tf.Basis.Orthonormalized(), tf * (gone.Aggregate(Vector3.Zero, (a, s) => a + s.Local.Origin) / gone.Count));
        var speed = roof.Body.LinearVelocity;
        DropHeaps(roof, gone);
        var leaf = MakeLeaves(new Random(_leafSeed++));
        leaf.Kind = "blaetter";
        AddFixed(leaf, at with { Origin = at.Origin - PhysOrigin }, freeze: false);
        leaf.Body.LinearVelocity = speed;
        leaf.ReleasedAt = Now;
        return leaf;
    }

    private void RakeAt(Vector3 at)
    {
        foreach (var p in _pieces.Where(p => p.IsLeaves && p != _held).ToList())
        {
            if (p.Thatch is not { } t) { if (p.Body.GlobalPosition.DistanceTo(at) < Streuen.Brush) RemovePiece(p); continue; }
            var l = p.Body.GlobalTransform.AffineInverse() * at;
            if (Mathf.Abs(l.Y) > 0.3f) continue;
            if (!t.Strewn)
            {
                if (t.Shingles.Where(s => new Vector2(s.Local.Origin.X - l.X, s.Local.Origin.Z - l.Z).Length() <= Streuen.Brush * 1.5f).ToList() is { Count: > 0 } taken) DropShingles(p, taken);
                continue;
            }
            var gone = new List<Shingle>();
            foreach (var s in t.Shingles)
            {
                float d = new Vector2(s.Local.Origin.X - l.X, s.Local.Origin.Z - l.Z).Length();
                if (d > Streuen.Brush + Streuen.Cell / 2f) continue;
                Paint(p);
                SetFill(t, s, s.Fill - Streuen.RakeRate / 60f * (1.2f - d / (Streuen.Brush + Streuen.Cell / 2f)));
                if (s.Fill <= 0.05f) gone.Add(s);
            }
            if (gone.Count > 0) DropHeaps(p, gone);
        }
    }

    private void DropHeaps(Piece roof, List<Shingle> gone)
    {
        var t = roof.Thatch!;
        t.Shingles.RemoveAll(gone.Contains);
        t.MeshDirty = true;
        _allStillSince = -1;
        _bpShown = "";
        if (t.Shingles.Count == 0) { RemovePiece(roof); return; }
        if (t.Painting) return; // die Kästen folgen beim Loslassen
        RebuildThatchShapes(roof);
        roof.Body.Sleeping = false;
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
            var t = roof.Thatch!;
            var mine = t.Shingles.Where(last.Was.ContainsKey).ToList();
            if (!t.Strewn || mine.Count == 0) continue;
            foreach (var s in mine) SetFill(t, s, Mathf.Min(s.Fill, last.Was[s]));
            if (mine.Where(s => s.Fill <= 0f).ToList() is { Count: > 0 } gone) DropHeaps(roof, gone);
            else RebuildThatchShapes(roof);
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
                Mesh = new TorusMesh { InnerRadius = Streuen.Brush * 0.9f, OuterRadius = Streuen.Brush, Rings = 32, RingSegments = 4 },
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
                Emitting = false, Amount = 90, Lifetime = 0.5f, LocalCoords = false, Mesh = new PlaneMesh { Size = new Vector2(0.04f, 0.018f) },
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
