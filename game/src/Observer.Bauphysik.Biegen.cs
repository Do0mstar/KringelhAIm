using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Biegsame Äste (Adrian, 23.12.2026: „mach die ast ruhig biegsam das könnte lustig werden wenn es dann umkippt“): Ein Ast
/// besteht aus wenigen starren Gliedern in einer Kette. Alle Glieder haben denselben örtlichen Rahmen wie der ganze Ast (in
/// Ruhelage liegen sie deckungsgleich), so bleibt jeder Punkt des Asts ein Punkt in diesem Rahmen; nur das Glied, zu dem er
/// gehört, bestimmt seine Lage. An den Stößen halten eine harte Punktfeder und eine weiche Biegefeder (beide implizit, wie
/// Boden und Hand) die Glieder zusammen. Ruhelage ist die krumme Form, in der der Ast gewachsen ist. Die Glieder stoßen sich
/// nicht gegenseitig. Für Greifen, Eingraben, Binden und Wegnehmen bleibt der Ast ein Teil.
/// </summary>
public partial class Observer
{
    private static class Biegen
    {
        /// <summary>Glieder je Ast (1 = starr).</summary>
        public static int Parts = 3;
        /// <summary>Biegesteife an einem Stoß (N·m je rad) bei 4 cm Halbmesser; sie wächst mit r⁴. 60 war zu weich (Adrian,
        /// 23.12.2026: „die Stöcker sind zu biegsam“); 180 biegt etwa ein Drittel so weit und federt noch sichtbar.</summary>
        public static float Stiffness = 180f;
        /// <summary>Weiter (Grad) biegt sich ein Stoß nicht: der Ast knickt nicht ein.</summary>
        public static float MaxBend = 30f;
        public static float RefRadius = 0.04f;
        /// <summary>Dämpfungsgrad der Biegefeder.</summary>
        public static float Damping = 1.0f;
        /// <summary>So breit (m) geht das Netz an einem Stoß weich vom einen Glied ins andere über.</summary>
        public static float Blend = 0.12f;
    }

    /// <summary>Kette: Glieder (Index 0 ist <see cref="Piece.Body"/>, mit dem unteren Ende) und die Stöße dazwischen.</summary>
    private sealed class Chain
    {
        public RigidBody3D[] Bodies = null!;
        public int[] SegPart = null!;                 // Stück → Glied
        public Vector3[] Joint = null!;               // Stoß k zwischen Glied k und k+1 (örtlich)
        public float[] JointK = null!;                // Biegesteife je Stoß
        public Transform3D[] Prev = null!, Curr = null!;
        public Skeleton3D? Skel;
        public float Mass;
        public List<Joint3D> Pins = new();
    }

    /// <summary>Alle Körper eines Teils.</summary>
    private static IEnumerable<RigidBody3D> BodiesOf(Piece p) => p.Chain?.Bodies ?? new[] { p.Body };

    private static float MassOf(Piece p) => p.Chain?.Mass ?? p.Body.Mass;

    /// <summary>Das Glied, zu dem ein Punkt des Asts (örtlich) gehört.</summary>
    private static RigidBody3D BodyAt(Piece p, Vector3 local)
    {
        if (p.Chain is not { } c) return p.Body;
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < p.Segs.Count; i++)
        {
            var s = p.Segs[i];
            float d = ClosestOnSegments(local, local, s.From, s.To).Item2.DistanceTo(local) - s.R;
            if (d < bd) { bd = d; best = i; }
        }
        return c.Bodies[c.SegPart[best]];
    }

    /// <summary>Lage des Glieds, zu dem Stück <paramref name="seg"/> gehört.</summary>
    private static Transform3D SegTf(Piece p, int seg) => (p.Chain is { } c ? c.Bodies[c.SegPart[seg]] : p.Body).GlobalTransform;

    /// <summary>Das Glied, dessen Holz einem Weltpunkt am nächsten liegt.</summary>
    private static RigidBody3D BodyNear(Piece p, Vector3 world)
    {
        if (p.Chain is not { } c) return p.Body;
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < p.Segs.Count; i++)
        {
            var t = SegTf(p, i);
            var s = p.Segs[i];
            float d = ClosestOnSegments(world, world, t * s.From, t * s.To).Item2.DistanceTo(world) - s.R;
            if (d < bd) { bd = d; best = i; }
        }
        return c.Bodies[c.SegPart[best]];
    }

    /// <summary>Punkt des Asts (örtlich) in der Welt, am Glied, zu dem er gehört.</summary>
    private static Vector3 At(Piece p, Vector3 local) => BodyAt(p, local).GlobalTransform * local;

    private static bool Asleep(Piece p) => BodiesOf(p).All(b => b.Sleeping);

    private static void SetSleeping(Piece p, bool sleeping) { foreach (var b in BodiesOf(p)) b.Sleeping = sleeping; }

    /// <summary>Schnellste Geschwindigkeit (linear, Drehung) über alle Glieder.</summary>
    /// <summary>
    /// Wie schnell sich das Teil wirklich bewegt (m/s, rad/s): aus der Lage im letzten Schritt, nicht aus dem gelesenen
    /// Tempo. Das gelesene Tempo enthält bei gebundenen und steckenden Teilen den Schwerkraftanteil eines Schritts, den die
    /// Bindung gleich wieder aufhebt (bis 16 cm/s, ohne dass sich etwas rührt); damit schliefen sie nie ein.
    /// </summary>
    private static (float V, float W) Motion(Piece p)
    {
        float rate = Engine.PhysicsTicksPerSecond;
        (float V, float W) Of(Transform3D a, Transform3D b) =>
            ((b.Origin - a.Origin).Length() * rate, (a.Basis.Inverse() * b.Basis).GetRotationQuaternion().GetAngle() * rate);
        var m = Of(p.Prev, p.Curr);
        if (p.Chain is { } c)
            for (int k = 0; k < c.Bodies.Length; k++) { var mk = Of(c.Prev[k], c.Curr[k]); m = (Mathf.Max(m.V, mk.V), Mathf.Max(m.W, mk.W)); }
        return m;
    }

    /// <summary>Verteilt die Stücke eines Asts auf Glieder: neue Körper, Massen nach Volumen, Stöße auf dem Schaft.</summary>
    private void MakeChain(Piece p, RigidBody3D first, List<(Vector3 From, Vector3 To, float R)> segs, int shaftSegs, float mass)
    {
        int n = Mathf.Clamp(Biegen.Parts, 1, shaftSegs);
        if (n < 2) return;
        float len = p.Length;
        var joints = Enumerable.Range(1, n - 1).Select(k => -len / 2 + len * k / n).ToArray();
        int PartOfX(float x) => joints.Count(j => x > j);
        var segPart = segs.Select((s, i) => i < shaftSegs ? PartOfX((s.From.X + s.To.X) / 2f) : PartOfX(s.From.X)).ToArray();
        // Gabelzinken und Abgänge: dort, wo sie ansetzen
        var shapes = first.GetChildren().OfType<CollisionShape3D>().ToList();
        var bodies = new RigidBody3D[n];
        bodies[0] = first;
        var vol = new float[n];
        for (int i = 0; i < segs.Count; i++) vol[segPart[i]] += segs[i].R * segs[i].R * (segs[i].To - segs[i].From).Length();
        float total = vol.Sum();
        for (int k = 1; k < n; k++)
        {
            bodies[k] = new RigidBody3D
            {
                ContinuousCd = true, CanSleep = true, LinearDamp = first.LinearDamp, AngularDamp = first.AngularDamp,
                PhysicsMaterialOverride = first.PhysicsMaterialOverride, CollisionLayer = first.CollisionLayer, CollisionMask = first.CollisionMask,
            };
        }
        for (int k = 0; k < n; k++) bodies[k].Mass = mass * vol[k] / total;
        for (int i = 0; i < segs.Count && i < shapes.Count; i++)
        {
            if (segPart[i] == 0) continue;
            first.RemoveChild(shapes[i]);
            bodies[segPart[i]].AddChild(shapes[i]);
        }
        var jointPts = new Vector3[n - 1];
        var jointK = new float[n - 1];
        for (int k = 0; k < n - 1; k++)
        {
            // Stoß auf der Schaftlinie bei x = joints[k]
            var s = segs.Take(shaftSegs).First(s => s.To.X >= joints[k]);
            float t = Mathf.Clamp((joints[k] - s.From.X) / Mathf.Max(1e-5f, s.To.X - s.From.X), 0f, 1f);
            jointPts[k] = s.From.Lerp(s.To, t);
            jointK[k] = Biegen.Stiffness * Mathf.Pow(s.R / Biegen.RefRadius, 4f);
        }
        p.Chain = new Chain
        {
            Bodies = bodies, SegPart = segPart, Joint = jointPts, JointK = jointK, Mass = mass,
            Prev = new Transform3D[n], Curr = new Transform3D[n],
        };
        SkinChain(p, joints);
    }

    /// <summary>Netz und Umriss auf ein Skelett mit einem Knochen je Glied legen, an den Stößen weich übergehend.</summary>
    private static void SkinChain(Piece p, float[] joints)
    {
        var c = p.Chain!;
        int n = c.Bodies.Length;
        var skel = new Skeleton3D { Name = "Skelett" };
        var skin = new Skin();
        for (int k = 0; k < n; k++)
        {
            skel.AddBone($"g{k}");
            skin.AddNamedBind($"g{k}", Transform3D.Identity);
        }
        p.View.AddChild(skel);
        foreach (var mi in p.View.GetChildren().OfType<MeshInstance3D>())
        {
            var src = mi.Mesh;
            var arrays = src.SurfaceGetArrays(0);
            var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bones = new int[verts.Length * 4];
            var weights = new float[verts.Length * 4];
            for (int v = 0; v < verts.Length; v++)
            {
                float x = verts[v].X;
                int part = joints.Count(j => x > j);
                int other = part;
                float wOther = 0f;
                for (int j = 0; j < joints.Length; j++)
                {
                    float d = x - joints[j];
                    if (Mathf.Abs(d) >= Biegen.Blend) continue;
                    // über den Stoß hinweg weich: 0,5 am Stoß, 0 am Rand der Blende
                    float s = 0.5f - Mathf.Abs(d) / Biegen.Blend * 0.5f;
                    other = d > 0 ? j : j + 1;
                    wOther = s;
                }
                bones[v * 4] = part;
                weights[v * 4] = 1f - wOther;
                bones[v * 4 + 1] = other;
                weights[v * 4 + 1] = wOther;
            }
            arrays[(int)Mesh.ArrayType.Bones] = bones;
            arrays[(int)Mesh.ArrayType.Weights] = weights;
            var am = new ArrayMesh();
            am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mi.Mesh = am;
            mi.Skin = skin;
            mi.Skeleton = mi.GetPathTo(skel);
        }
        c.Skel = skel;
    }

    /// <summary>Erste Lage aller Glieder: deckungsgleich mit dem ersten.</summary>
    private static void SetJoint(Generic6DofJoint3D j, Vector3.Axis a, Generic6DofJoint3D.Param p, float v)
    {
        if (a == Vector3.Axis.X) j.SetParamX(p, v); else if (a == Vector3.Axis.Y) j.SetParamY(p, v); else j.SetParamZ(p, v);
    }

    private static void SetFlag(Generic6DofJoint3D j, Vector3.Axis a, Generic6DofJoint3D.Flag f, bool v)
    {
        if (a == Vector3.Axis.X) j.SetFlagX(f, v); else if (a == Vector3.Axis.Y) j.SetFlagY(f, v); else j.SetFlagZ(f, v);
    }

    private void PlaceChain(Piece p, Transform3D local, Node parent)
    {
        if (p.Chain is not { } c) return;
        for (int k = 1; k < c.Bodies.Length; k++)
        {
            c.Bodies[k].Transform = local;
            parent.AddChild(c.Bodies[k]);
        }
        foreach (var a in c.Bodies)
            foreach (var b in c.Bodies)
                if (a != b) a.AddCollisionExceptionWith(b);
        // Stoß: Jolt hält ihn selbst, im selben Löser wie die Berührungen (eigene Federn wurden von Berührungen und dem
        // Einschlafen überstimmt): Punkt fest, Drehung als Feder mit Dämpfung, darüber hinaus begrenzt
        for (int k = 0; k + 1 < c.Bodies.Length; k++)
        {
            var j = new Generic6DofJoint3D { Transform = new Transform3D(local.Basis, local * c.Joint[k]) };
            float kk = c.JointK[k];
            float m = Mathf.Min(c.Bodies[k].Mass, c.Bodies[k + 1].Mass);
            float half = (c.Joint.Length > 0 ? p.Length / c.Bodies.Length : 0.5f);
            float inertia = m * half * half / 3f;
            // Dämpfung aus dem Dämpfungsgrad: d = 2ζ√(k·I), I des leichteren Glieds um den Stoß
            float damp = 2f * Biegen.Damping * Mathf.Sqrt(kk * inertia);
            float lim = Mathf.DegToRad(Biegen.MaxBend);
            foreach (var axis in new[] { Vector3.Axis.X, Vector3.Axis.Y, Vector3.Axis.Z })
            {
                SetJoint(j, axis, Generic6DofJoint3D.Param.LinearLowerLimit, 0f);
                SetJoint(j, axis, Generic6DofJoint3D.Param.LinearUpperLimit, 0f);
                SetFlag(j, axis, Generic6DofJoint3D.Flag.EnableLinearLimit, true);
                SetFlag(j, axis, Generic6DofJoint3D.Flag.EnableAngularLimit, true);
                SetJoint(j, axis, Generic6DofJoint3D.Param.AngularLowerLimit, -lim);
                SetJoint(j, axis, Generic6DofJoint3D.Param.AngularUpperLimit, lim);
                SetFlag(j, axis, Generic6DofJoint3D.Flag.EnableAngularSpring, true);
                SetJoint(j, axis, Generic6DofJoint3D.Param.AngularSpringStiffness, kk);
                SetJoint(j, axis, Generic6DofJoint3D.Param.AngularSpringDamping, damp);
                SetJoint(j, axis, Generic6DofJoint3D.Param.AngularSpringEquilibriumPoint, 0f);
            }
            parent.AddChild(j);
            j.NodeA = j.GetPathTo(c.Bodies[k]);
            j.NodeB = j.GetPathTo(c.Bodies[k + 1]);
            c.Pins.Add(j);
        }
        var g = new Transform3D(local.Basis, local.Origin + PhysOrigin);
        for (int k = 0; k < c.Bodies.Length; k++) c.Prev[k] = c.Curr[k] = g;
    }

    /// <summary>Jeden Physikschritt: Stöße halten (Punkt fest, Biegung weich).</summary>
    /// <summary>Lage aller Glieder merken (für die Darstellung zwischen den Physikschritten).</summary>
    private static void CaptureChain(Piece p)
    {
        if (p.Chain is not { } c) return;
        for (int k = 0; k < c.Bodies.Length; k++) { c.Prev[k] = c.Curr[k]; c.Curr[k] = c.Bodies[k].GlobalTransform; }
    }

    /// <summary>Knochen je Bild: Lage jedes Glieds gegenüber dem ersten.</summary>
    private void PoseChain(Piece p, float f)
    {
        if (p.Chain is not { Skel: { } skel } c) return;
        var inv = c.Prev[0].InterpolateWith(c.Curr[0], f).AffineInverse();
        for (int k = 0; k < c.Bodies.Length; k++)
        {
            var rel = inv * c.Prev[k].InterpolateWith(c.Curr[k], f);
            skel.SetBonePosePosition(k, rel.Origin);
            skel.SetBonePoseRotation(k, rel.Basis.Orthonormalized().GetRotationQuaternion());
        }
    }

    /// <summary>Alle Glieder um <paramref name="step"/> verschieben und anhalten (Eingraben).</summary>
    private static void ShiftAll(Piece p, Vector3 step)
    {
        foreach (var b in BodiesOf(p))
        {
            b.GlobalPosition += step;
            b.LinearVelocity = Vector3.Zero;
            b.AngularVelocity = Vector3.Zero;
        }
    }
}
