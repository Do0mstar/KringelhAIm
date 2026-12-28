using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kringelheim.Sim.Bauen;

namespace Kringelheim.Game;

/// <summary>
/// Dachdecken (Plan Schlafplatz und Haus): Blätterbündel kacheln sich selbst. Keine neue Teilart und keine neue
/// Bedienung: Ein Bündel, das neben einem anderen oder an einer Dachfläche zur Ruhe kommt, wird Teil einer Fläche. Es
/// richtet sich nach ihr aus, rutscht sanft auf seinen Platz im Raster und liegt wie eine Schindel: die oberen Reihen über
/// den unteren. Eine Fläche ist ein Körper mit einem Netz und einem Kasten je Bündel; die Kästen überlappen, darum
/// bleibt sie im Regen dicht. Am Boden wird so ein Bett daraus.
/// Die Bündel bleiben dabei Teile (mit ihrer Nummer): Für die Simulation liefert die Fläche weiter einzelne Bündel mit
/// Lage, also ändert sich in sim/ nichts. Packen löst das Bündel unter der Maus wieder heraus; im Sturm reißen
/// unbeschwerte Bündel vom Rand her ab und fliegen einzeln davon.
/// </summary>
public partial class Observer
{
    private static class Dach
    {
        /// <summary>Größe eines Bündels auf der Fläche (m): entlang des Gefälles und quer dazu. Etwas größer als lose.</summary>
        public static float ShingleLength = 0.65f, ShingleWidth = 0.5f;
        /// <summary>Raster: so weit liegen die Bündel auseinander (Anteil ihrer Größe), der Rest überlappt.</summary>
        public static float StepAlong = 0.62f, StepAcross = 0.86f;
        /// <summary>Jede höhere Reihe liegt so viel (m) über der darunter.</summary>
        public static float RowLift = 0.014f;
        /// <summary>Ein loses Bündel gilt als abgelegt, wenn es so lange (s) fast still liegt.</summary>
        public static double RestTime = 0.3;
        public static float RestSpeed = 0.15f, RestSpin = 0.8f;
        /// <summary>Ein Bündel schließt an, wenn es so nah (m) an einem Nachbarn liegt (Mitte zu Mitte) …</summary>
        public static float JoinReach = 0.8f;
        /// <summary>… höchstens so weit (m) über oder unter dessen Ebene und ähnlich geneigt.</summary>
        public static float JoinPlane = 0.16f, JoinNormal = 0.75f;
        /// <summary>So lange (s) rutscht ein Bündel auf seinen Platz.</summary>
        public static double SlideTime = 0.25;
        /// <summary>Halt eines Bündels am Rand (N) gegen den Wind; Beiwert der Windlast auf ein Bündel.</summary>
        public static float HoldEdge = 18f, TearCoef = 0.5f;
        /// <summary>Höchstens ein Bündel reißt je so viele Sekunden ab.</summary>
        public static double TearEvery = 0.4;
        /// <summary>Was oben aufliegt (Stein, Querstange) und mindestens so schwer ist (kg), hält die Bündel bis so weit (m).</summary>
        public static float WeightMass = 1f, WeightReach = 0.5f;
        /// <summary>Lose Bündel werden nur alle so viele Physikschritte geprüft.</summary>
        public static int CheckEvery = 6;
    }

    /// <summary>Ein Bündel auf der Fläche: sein Teil (aus dem Versuch genommen, Körper ruht) und sein Platz im Raster.</summary>
    private sealed class Shingle
    {
        public Piece P = null!;
        public Vector2I Slot;           // x quer, y entlang des Gefälles (größer = weiter unten)
        public Transform3D Local;       // Lage des Bündels in der Fläche (mit Größe)
        public double SlideUntil;
        public float Fill = 1f;         // Dicke in Lagen (gestreutes Laub am Boden)
    }

    /// <summary>Eine Dachfläche (oder ein Bett): x quer, y die Flächennormale, z das Gefälle hinab.</summary>
    private sealed class Thatch
    {
        public readonly List<Shingle> Shingles = new();
        public bool MeshDirty;
        public double TornAt = -1;
        public float RowLift = Dach.RowLift;                    // eben Gestreutes hat keine Schindelreihen
        public bool Strewn, Painting;                           // gestreut (Observer.Bauphysik.Streuen.cs); wird gerade gestreut
        public readonly HashSet<RigidBody3D> Pierced = new();   // ragt hindurch: stößt die Fläche nie
        public readonly HashSet<RigidBody3D> Loose = new();     // stößt sie nur nicht, solange gestreut wird
        public Shingle? Find(Vector2I slot) => Shingles.FirstOrDefault(s => s.Slot == slot);
    }

    private readonly Dictionary<Piece, double> _leafRest = new();
    private int _thatchTick;
    /// <summary>Für den Ablauf: so viele Bündel sind im Wind abgerissen.</summary>
    private int _torn;

    private static Vector2 Steps => new(Dach.ShingleWidth * Dach.StepAcross, Dach.ShingleLength * Dach.StepAlong);

    /// <summary>Je Physikschritt: lose Bündel anschließen, Netze nachziehen, im Wind abreißen.</summary>
    private void ProcessThatch()
    {
        if (_bp == null) return;
        foreach (var p in _pieces)
            if (p.Thatch is { MeshDirty: true, Painting: false } t && t.Shingles.All(s => s.SlideUntil <= Now)) RebuildThatch(p);
        TearInWind();
        if (_thatchTick++ % Dach.CheckEvery != 0) return;
        MergeRoofs();

        // lose Bündel, die abgelegt sind
        List<Piece>? resting = null;
        foreach (var p in _pieces)
        {
            if (!p.IsLeaves || p.Thatch != null || p == _held || p.Body.Freeze || _row?.Pattern.Source == p) { _leafRest.Remove(p); continue; }
            bool still = p.Body.LinearVelocity.Length() < Dach.RestSpeed && p.Body.AngularVelocity.Length() < Dach.RestSpin
                && (p.ReleasedAt < 0 || Now - p.ReleasedAt > Dach.RestTime);
            if (!still) { _leafRest.Remove(p); continue; }
            if (!_leafRest.TryGetValue(p, out var since)) { _leafRest[p] = Now; continue; }
            if (Now - since >= Dach.RestTime) (resting ??= new()).Add(p);
        }
        if (resting == null) return;
        foreach (var p in resting)
        {
            if (!_pieces.Contains(p)) continue;
            // an eine Fläche?
            var roof = _pieces.Where(r => r.Thatch != null && FitsRoof(r, p)).OrderBy(r => r.Body.GlobalPosition.DistanceTo(p.Body.GlobalPosition)).FirstOrDefault();
            if (roof != null) { AddShingle(roof, p); continue; }
            // sonst mit einem abgelegten Nachbarn eine neue Fläche
            var mate = resting.Where(o => o != p && _pieces.Contains(o) && o.Thatch == null && Mates(p, o))
                .OrderBy(o => o.Body.GlobalPosition.DistanceTo(p.Body.GlobalPosition)).FirstOrDefault();
            if (mate != null) NewThatch(p, mate);
        }
    }

    private static Vector3 UpOf(Piece p)
    {
        var n = p.Body.GlobalBasis.Y.Normalized();
        return n.Y < 0 ? -n : n;
    }

    private static bool Mates(Piece a, Piece b)
    {
        var d = b.Body.GlobalPosition - a.Body.GlobalPosition;
        var n = UpOf(a);
        return d.Length() < Dach.JoinReach && Mathf.Abs(d.Dot(n)) < Dach.JoinPlane && n.Dot(UpOf(b)) > Dach.JoinNormal;
    }

    private bool FitsRoof(Piece roof, Piece leaf)
    {
        var tf = roof.Body.GlobalTransform;
        var l = tf.AffineInverse() * leaf.Body.GlobalPosition;
        if (Mathf.Abs(l.Y) > Dach.JoinPlane || tf.Basis.Y.Normalized().Dot(UpOf(leaf)) < Dach.JoinNormal) return false;
        return roof.Thatch!.Shingles.Any(s => new Vector2(s.Local.Origin.X - l.X, s.Local.Origin.Z - l.Z).Length() < Dach.JoinReach);
    }

    /// <summary>
    /// Zwei Flächen, die aneinanderstoßen (gleiche Ebene, Bündel nah beieinander), werden eine: Die kleinere gibt ihre
    /// Bündel an die größere ab. So bleibt ein Dach ein Körper, auch wenn es an zwei Stellen angefangen wurde.
    /// </summary>
    private void MergeRoofs()
    {
        var roofs = _pieces.Where(p => p.Thatch is { Shingles.Count: > 0, Painting: false } && p != _held).ToList();
        for (int i = 0; i < roofs.Count; i++)
            for (int j = 0; j < roofs.Count; j++)
            {
                var big = roofs[i]; var small = roofs[j];
                if (big == small || !_pieces.Contains(big) || !_pieces.Contains(small)) continue;
                if (small.Thatch!.Shingles.Count > big.Thatch!.Shingles.Count) continue;
                // zwei gestreute Flächen haben verschiedene Raster: Zusammenlegen schöbe Bündel dorthin, wo nichts trägt
                if (small.Thatch.Strewn && big.Thatch.Strewn) continue;
                if (small.Body.LinearVelocity.Length() > Dach.RestSpeed || big.Body.LinearVelocity.Length() > Dach.RestSpeed) continue;
                var tfB = big.Body.GlobalTransform; var tfS = small.Body.GlobalTransform;
                if (tfB.Basis.Y.Normalized().Dot(tfS.Basis.Y.Normalized()) < Dach.JoinNormal) continue;
                bool touch = small.Thatch.Shingles.Any(s =>
                {
                    var l = tfB.AffineInverse() * (tfS * s.Local.Origin);
                    return Mathf.Abs(l.Y) < Dach.JoinPlane && big.Thatch.Shingles.Any(o => new Vector2(o.Local.Origin.X - l.X, o.Local.Origin.Z - l.Z).Length() < Dach.JoinReach);
                });
                if (!touch) continue;
                foreach (var s in small.Thatch.Shingles.OrderBy(s => (tfS * s.Local.Origin).DistanceTo(tfB.Origin)).ToList())
                {
                    var w = tfS * s.Local;
                    small.Thatch.Shingles.Remove(s);
                    s.P.Body.GlobalTransform = new Transform3D(w.Basis.Orthonormalized(), w.Origin);
                    s.P.View.Transform = new Transform3D(w.Basis, w.Origin - PhysOrigin);
                    AddShingle(big, s.P);
                    if (s.Fill != 1f) SetFill(big, big.Thatch.Shingles[^1], s.Fill);
                }
                foreach (var b in small.Thatch.Pierced) if (IsInstanceValid(b)) Except(big, b, true);
                RemovePiece(small);
            }
    }

    /// <summary>Zwei Bündel werden eine Fläche. Ebene aus beiden, das Gefälle hinab ist z.</summary>
    private void NewThatch(Piece a, Piece b)
    {
        var n = (UpOf(a) + UpOf(b)).Normalized();
        var down = Vector3.Down - n * Vector3.Down.Dot(n);
        if (down.Length() < 0.2f)
        {
            // flach (Bett): entlang des ersten Bündels
            var ax = a.Body.GlobalBasis.X - n * a.Body.GlobalBasis.X.Dot(n);
            down = ax.Length() > 1e-3f ? ax : n.Cross(Vector3.Right);
        }
        down = down.Normalized();
        var basis = new Basis(n.Cross(down).Normalized(), n, down).Orthonormalized();
        var roof = MakeSheet(new Transform3D(basis, a.Body.GlobalPosition));
        AddShingle(roof, a);
        AddShingle(roof, b);
    }

    /// <summary>Leere Fläche an dieser Lage (Physikraum); Bündel kommen mit <see cref="AddShingle"/> dazu.</summary>
    private Piece MakeSheet(Transform3D tf)
    {
        var body = new RigidBody3D
        {
            Mass = 1f, CanSleep = true, ContactMonitor = true, MaxContactsReported = 8,
            LinearDamp = Laub.LinearDamp, AngularDamp = Laub.AngularDamp,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = Laub.Friction, Bounce = 0f, Rough = true },
        };
        var roof = Finish(body, new ArrayMesh(), LeafMaterial(), new[] { Vector3.Zero }, false, new ArrayMesh());
        roof.IsLeaves = true;
        roof.Kind = "blätterdach";
        roof.Thatch = new Thatch();
        body.Transform = new Transform3D(tf.Basis, tf.Origin - PhysOrigin);
        roof.Prev = roof.Curr = tf;
        _bp!.AddChild(body);
        _bpView!.AddChild(roof.View);
        _pieces.Add(roof);
        return roof;
    }

    /// <summary>Bündel auf die Fläche: nächster freier Platz neben den anderen, sanft hingleiten, dann Teil des Netzes.</summary>
    /// <remarks>Mit <paramref name="place"/> (Streuen) genau dorthin, ohne anzuschmiegen.</remarks>
    private void AddShingle(Piece roof, Piece leaf, Vector2I? place = null, double? slide = null)
    {
        var t = roof.Thatch!;
        var tf = roof.Body.GlobalTransform;
        var l = tf.AffineInverse() * leaf.Body.GlobalPosition;
        var st = Steps;
        var want = new Vector2(l.X / st.X, l.Z / st.Y);
        var slot = new Vector2I(Mathf.RoundToInt(want.X), Mathf.RoundToInt(want.Y));
        if (place is { } given) slot = given;
        else if (t.Shingles.Count > 0 && (t.Find(slot) != null || !t.Shingles.Any(s => (s.Slot - slot).LengthSquared() <= 2)))
        {
            // frei und neben einem belegten, möglichst nah an der Stelle, wo es liegt
            var free = t.Shingles.SelectMany(s => new[] { new Vector2I(1, 0), new Vector2I(-1, 0), new Vector2I(0, 1), new Vector2I(0, -1) }.Select(d => s.Slot + d))
                .Where(k => t.Find(k) == null).Distinct();
            slot = free.OrderBy(k => new Vector2(k.X - want.X, k.Y - want.Y).LengthSquared()).First();
        }
        // Lage: Länge des Bündels das Gefälle hinab, etwas Streuung, höhere Reihen obenauf
        var rng = new Random(leaf.Id * 7907);
        float R(float a) => a * (2f * (float)rng.NextDouble() - 1f);
        float len = Mathf.Max(leaf.Length, 0.1f), wid = Mathf.Max(leaf.Radius * 2f, 0.1f);
        var turn = new Basis(new Vector3(0, 0, 1), Vector3.Up, new Vector3(-1, 0, 0)) * new Basis(Vector3.Up, R(place != null ? 0.35f : 0.08f));
        var scale = Basis.FromScale(new Vector3(Dach.ShingleLength / len, 1f, Dach.ShingleWidth / wid));
        // Lage: wo man es hingelegt hat. Nur eine Lücke zum Nachbarn schließt sich (es rutscht heran), und in einer Reihe
        // liegt es auf gleicher Höhe des Gefälles wie die Nachbarn. Dichter gelegt bleibt dicht (mehr Überlappung).
        float x = l.X, z = l.Z;
        var left = t.Find(slot + new Vector2I(-1, 0)); var right = t.Find(slot + new Vector2I(1, 0));
        var above = t.Find(slot + new Vector2I(0, -1)); var below = t.Find(slot + new Vector2I(0, 1));
        if (place != null) (x, z) = (slot.X * st.X, slot.Y * st.Y);
        else if (left != null && x - left.Local.Origin.X > st.X) x = left.Local.Origin.X + st.X;
        if (place == null && right != null && right.Local.Origin.X - x > st.X) x = right.Local.Origin.X - st.X;
        if (place != null) { }
        else if (left != null || right != null) z = new[] { left, right }.Where(s => s != null).Average(s => s!.Local.Origin.Z);
        else if (above != null && z - above.Local.Origin.Z > st.Y) z = above.Local.Origin.Z + st.Y;
        else if (below != null && below.Local.Origin.Z - z > st.Y) z = below.Local.Origin.Z - st.Y;
        if (t.Shingles.Count == 0 && place == null) { x = 0f; z = 0f; }
        float jitter = place != null ? 0.03f : 0.015f;
        var at = new Vector3(x + R(jitter), -slot.Y * t.RowLift, z + R(jitter));
        var sh = new Shingle { P = leaf, Slot = slot, Local = new Transform3D(turn * scale, at), SlideUntil = Now + (slide ?? Dach.SlideTime) };
        t.Shingles.Add(sh);
        t.MeshDirty = true;
        Park(leaf);
        // gleiten: die Ansicht des Bündels wandert auf ihren Platz, danach wird sie Teil des Netzes
        var from = leaf.View.Transform;
        var to = new Transform3D((tf * sh.Local).Basis, (tf * sh.Local).Origin - PhysOrigin);
        leaf.View.Visible = true;
        var tw = leaf.View.CreateTween();
        tw.TweenMethod(Callable.From<float>(f => { if (IsInstanceValid(leaf.View)) leaf.View.Transform = from.InterpolateWith(to, f); }), 0f, 1f, slide ?? Dach.SlideTime)
            .SetTrans(Tween.TransitionType.Sine).SetEase(place != null ? Tween.EaseType.In : Tween.EaseType.Out);
        if (t.Painting) { roof.Body.AddChild(ShingleShape(sh)); ThatchBounds(roof); }
        else RebuildThatchShapes(roof);
        _bpShown = "";
    }

    /// <summary>Bündel aus dem Versuch nehmen, solange es auf einer Fläche liegt: Körper ruht ohne Kollision.</summary>
    private void Park(Piece leaf)
    {
        _pieces.Remove(leaf);
        _seeThrough.Remove(leaf);
        _leafRest.Remove(leaf);
        if (_hovered == leaf) _hovered = null;
        leaf.Body.Freeze = true;
        leaf.Body.CollisionLayer = 0;
        leaf.Body.CollisionMask = 0;
        leaf.Body.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>Bündel wieder lose, an seiner jetzigen Stelle auf der Fläche.</summary>
    private Piece Unpark(Piece roof, Shingle sh)
    {
        var t = roof.Thatch!;
        t.Shingles.Remove(sh);
        var leaf = sh.P;
        var world = roof.Body.GlobalTransform * sh.Local;
        var basis = world.Basis.Orthonormalized();
        leaf.Body.ProcessMode = ProcessModeEnum.Inherit;
        leaf.Body.Transform = new Transform3D(basis, world.Origin - PhysOrigin);
        leaf.Body.CollisionLayer = PieceLayer;
        leaf.Body.CollisionMask = FloorLayer | PieceLayer;
        leaf.Body.Freeze = false;
        leaf.Body.LinearVelocity = roof.Body.LinearVelocity;
        leaf.Prev = leaf.Curr = new Transform3D(basis, world.Origin);
        leaf.View.Visible = true;
        leaf.ReleasedAt = Now;
        _pieces.Add(leaf);
        if (t.Shingles.Count == 0)
        {
            // leer: die Fläche verschwindet. Ein letztes Bündel bleibt eine kleine Fläche (es liegt vielleicht unter einem Stein)
            if (_pieces.Contains(roof)) RemovePiece(roof);
        }
        else
        {
            t.MeshDirty = true;
            RebuildThatchShapes(roof);
            roof.Body.Sleeping = false;
        }
        _allStillSince = -1;
        _bpShown = "";
        return leaf;
    }

    /// <summary>Packen auf einer Fläche: das Bündel unter der Maus wird wieder lose (und dann gehalten). Sonst null.</summary>
    private Piece? PullShingle(Piece roof, Vector3 point)
    {
        if (roof.Thatch is not { } t || t.Shingles.Count == 0) return null;
        var l = roof.Body.GlobalTransform.AffineInverse() * point;
        var sh = t.Shingles.OrderBy(s => new Vector2(s.Local.Origin.X - l.X, s.Local.Origin.Z - l.Z).LengthSquared()).First();
        // nicht gleich wieder anschließen, solange man es hält
        return Unpark(roof, sh);
    }

    /// <summary>Ein Kasten je Bündel (überlappend: dicht), Masse aus den Bündeln, Eckpunkte für Rand und Baukasten.</summary>
    private void RebuildThatchShapes(Piece roof)
    {
        var t = roof.Thatch!;
        foreach (var old in roof.Body.GetChildren().OfType<CollisionShape3D>()) { roof.Body.RemoveChild(old); old.QueueFree(); }
        foreach (var s in t.Shingles) roof.Body.AddChild(ShingleShape(s));
        ThatchBounds(roof);
    }

    private static CollisionShape3D ShingleShape(Shingle s) => new()
    {
        Shape = new BoxShape3D { Size = new Vector3(Dach.ShingleWidth * 0.98f, Laub.Thickness * 0.8f * s.Fill, Dach.ShingleLength * 0.98f) },
        Position = s.Local.Origin,
    };

    private static void ThatchBounds(Piece roof)
    {
        var t = roof.Thatch!;
        var size = new Vector3(Dach.ShingleWidth, 0, Dach.ShingleLength) * 0.98f;
        var pts = new List<Vector3>();
        foreach (var s in t.Shingles)
        {
            var at = s.Local.Origin;
            pts.Add(at + new Vector3(-size.X, 0, -size.Z) / 2f);
            pts.Add(at + new Vector3(size.X, 0, size.Z) / 2f);
        }
        roof.Body.Mass = Mathf.Max(0.2f, t.Shingles.Sum(s => s.P.Body.Mass));
        roof.Points = pts.ToArray();
        roof.Length = t.Shingles.Count == 0 ? 0f : pts.Max(p => p.Length()) * 2f;
        roof.Radius = roof.Length / 2f;
    }

    /// <summary>Ein Netz aus allen Bündeln (je in seiner Lage), ein Umriss darum.</summary>
    private void RebuildThatch(Piece roof)
    {
        var t = roof.Thatch!;
        t.MeshDirty = false;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var line = new SurfaceTool();
        line.Begin(Mesh.PrimitiveType.Triangles);
        // von oben nach unten: die unteren Reihen zuletzt, gleich wie sie liegen
        foreach (var s in t.Shingles.OrderBy(s => s.Slot.Y))
        {
            st.AppendFrom(s.P.View.GetChild<MeshInstance3D>(0).Mesh, 0, s.Local);
            line.AppendFrom(s.P.View.GetChild<MeshInstance3D>(1).Mesh, 0, s.Local);
            s.P.View.Visible = false;
        }
        var view = roof.View;
        view.GetChild<MeshInstance3D>(0).Mesh = st.Commit();
        view.GetChild<MeshInstance3D>(1).Mesh = line.Commit();
    }

    /// <summary>Im Sturm: unbeschwerte Bündel am Rand reißen ab, das am weitesten im Wind zuerst.</summary>
    private void TearInWind()
    {
        if (!_blowing) return;
        float v = WindSpeed;
        float load = 0.5f * Wind.Air * v * v * Dach.TearCoef * Dach.ShingleLength * Dach.ShingleWidth;
        if (load < Dach.HoldEdge) return;
        foreach (var roof in _pieces.Where(p => p.Thatch != null).ToList())
        {
            var t = roof.Thatch!;
            if (t.TornAt >= 0 && Now - t.TornAt < Dach.TearEvery) continue;
            if (_shelter.TryGetValue(roof.Body, out var share) && share < 1f && load * share * share < Dach.HoldEdge) continue;
            var tf = roof.Body.GlobalTransform;
            var edge = t.Shingles.Where(s => new[] { new Vector2I(1, 0), new Vector2I(-1, 0), new Vector2I(0, 1), new Vector2I(0, -1) }.Any(d => t.Find(s.Slot + d) == null))
                .Where(s => !Weighted(roof, s))
                .OrderBy(s => (tf * s.Local.Origin).Dot(_windDir))
                .FirstOrDefault();
            if (edge == null) continue;
            t.TornAt = Now;
            _torn++;
            var leaf = Unpark(roof, edge);
            // der Wind hebt es an der Kante an
            leaf.Body.LinearVelocity += _windDir * (0.3f * v) + Vector3.Up * 1.5f;
            leaf.Body.AngularVelocity += _windDir.Cross(Vector3.Up) * 3f;
        }
    }

    /// <summary>
    /// Liegt auf dem Bündel (oder dicht daneben) etwas Schweres, ein Stein oder eine Querstange? Abfrage über der Fläche,
    /// nicht über Berührungen: Eine schlafende Fläche meldet keine.
    /// </summary>
    private bool Weighted(Piece roof, Shingle s)
    {
        var space = _cam.GetWorld3D().DirectSpaceState;
        float reach = Dach.WeightReach;
        using var box = new BoxShape3D { Size = new Vector3(reach * 2f, 0.16f, reach * 2f) };
        var at = roof.Body.GlobalTransform * new Transform3D(Basis.Identity, s.Local.Origin + Vector3.Up * (Laub.Thickness * 0.4f + 0.08f));
        foreach (var hit in space.TouchingObjects(box, at, PieceLayer, 8, exclude: new[] { roof.Body.GetRid() }))
            if (hit is RigidBody3D b && b.Mass >= Dach.WeightMass) return true;
        return false;
    }

    /// <summary>Wind auf eine Fläche: Sie hält zusammen; was der Wind schafft, reißt Bündel am Rand ab (<see cref="TearInWind"/>).</summary>
    private static (Vector3 Force, Vector3 At)? ThatchWind(Piece p, RigidBody3D b) =>
        p.Thatch != null ? (Vector3.Zero, b.GlobalPosition) : null;

    /// <summary>Für die Simulation: eine Fläche zählt als ihre einzelnen Bündel, jedes mit seiner Lage.</summary>
    private IEnumerable<CraftPart> PartsOf(Piece p)
    {
        if (p.Thatch is not { } t) { yield return ToCraftPart(p); yield break; }
        var tf = p.Body.GlobalTransform;
        foreach (var s in t.Shingles)
        {
            var w = tf * s.Local;
            s.P.Body.GlobalTransform = w; // mit Größe: das Bündel zählt so groß, wie es auf der Fläche liegt (Körper ruht, ohne Kollision)
            var part = ToCraftPart(s.P);
            yield return s.Fill == 1f ? part : part with { HalfHeight = part.HalfHeight * s.Fill };
        }
    }

    /// <summary>Die Fläche, auf der das Bündel liegt (sonst null).</summary>
    private Piece? RoofHolding(Piece leaf) => _pieces.FirstOrDefault(r => r.Thatch != null && r.Thatch.Shingles.Any(s => s.P == leaf));

    /// <summary>Noch im Versuch: lose oder auf einer Fläche (für Abläufe).</summary>
    private bool InPlay(Piece p) => _pieces.Contains(p) || RoofHolding(p) != null;

    /// <summary>Lage eines Teils (Meter, relativ zur Feldmitte), auch wenn es als Bündel auf einer Fläche liegt.</summary>
    private Vector3 PlaceOf(Piece p)
    {
        if (_pieces.Contains(p) || RoofHolding(p) is not { } r) return LocalOf(p);
        return r.Body.GlobalTransform * r.Thatch!.Shingles.First(s => s.P == p).Local.Origin - PhysOrigin;
    }

    /// <summary>Alle Bündel, auch die auf Flächen (für Ablauf und Messung).</summary>
    private int LeafCount() => _pieces.Sum(p => p.Thatch?.Shingles.Count ?? (p.IsLeaves ? 1 : 0));
}
