using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Weiche Zwangsbedingungen mit implizitem Schritt (Catto, „Soft Constraints“, GDC 2011; Schreibweise wie Box2D v3):
/// Statt einer Federkraft, die in einem Schritt über das Ziel hinausschießen kann, wird je Schritt der Stoß gelöst, der die
/// Feder mit Eigenfrequenz ω und Dämpfungsgrad ζ genau so bewegt, wie sie es stetig täte. Die wirksame Masse am Angriffspunkt
/// (Masse und Trägheit des Körpers) geht ein, daher bleibt es bei jeder Masse und jedem Hebel stabil.
/// Geschwindigkeiten werden hier selbst mitgeführt und am Ende einmal geschrieben.
/// </summary>
public partial class Observer
{
    private sealed class Soft
    {
        public readonly RigidBody3D Body;
        public readonly bool Fixed;
        public Vector3 V, W;
        public readonly float InvM;
        public readonly Basis InvI;
        public readonly Vector3 Com;

        public Soft(RigidBody3D b)
        {
            Body = b;
            Fixed = b.Freeze;
            V = b.LinearVelocity;
            W = b.AngularVelocity;
            InvM = Fixed ? 0f : 1f / b.Mass;
            InvI = Fixed ? new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero) : b.GetInverseInertiaTensor();
            // wahrer Schwerpunkt (Jolt rechnet ihn aus den Formen), nicht der Ursprung des Körpers
            var state = PhysicsServer3D.BodyGetDirectState(b.GetRid());
            Com = b.GlobalPosition + (state?.CenterOfMass ?? Vector3.Zero);
        }

        public Vector3 VelAt(Vector3 p) => V + W.Cross(p - Com);

        /// <summary>Stoß am Punkt.</summary>
        public void Push(Vector3 p, Vector3 impulse)
        {
            if (Fixed) return;
            V += impulse * InvM;
            W += InvI * (p - Com).Cross(impulse);
        }

        public void Turn(Vector3 angular) { if (!Fixed) W += InvI * angular; }

        /// <summary>Inverse wirksame Masse am Punkt: E/m − [r]× I⁻¹ [r]×.</summary>
        public Basis KAt(Vector3 p)
        {
            var r = p - Com;
            Vector3 Col(Vector3 e) => e * InvM + (InvI * r.Cross(e)).Cross(r);
            return new Basis(Col(Vector3.Right), Col(Vector3.Up), Col(Vector3.Back));
        }

        public void Write()
        {
            if (Fixed) return;
            Body.LinearVelocity = V;
            Body.AngularVelocity = W;
        }
    }

    /// <summary>Weichheit einer Feder (Eigenfrequenz ω in 1/s, Dämpfungsgrad ζ) für den Schritt h.</summary>
    private readonly record struct Softness(float MassScale, float ImpulseScale, float BiasRate)
    {
        public static Softness Of(float omega, float zeta, float h)
        {
            if (omega <= 0f) return new Softness(1f, 0f, 0f);
            float a1 = 2f * zeta + h * omega;
            float a2 = h * omega * a1;
            float a3 = 1f / (1f + a2);
            return new Softness(a2 * a3, a3, omega / a1);
        }
    }

    private static Basis Add(Basis a, Basis b) => new(a.Column0 + b.Column0, a.Column1 + b.Column1, a.Column2 + b.Column2);

    /// <summary>
    /// Punktfeder: zieht Punkt <paramref name="pa"/> von A zu <paramref name="pb"/> (an B oder fest, mit
    /// <paramref name="vTarget"/>). <paramref name="acc"/> ist der in diesem Schritt schon gegebene Stoß (aufsummiert über
    /// die Durchläufe), begrenzt auf <paramref name="maxImpulse"/>.
    /// </summary>
    private static void SolvePoint(Soft a, Soft? b, Vector3 pa, Vector3 pb, Vector3 vTarget, Softness s, ref Vector3 acc, float maxImpulse, Vector3? error = null)
    {
        var k = a.KAt(pa);
        if (b != null) k = Add(k, b.KAt(pb));
        if (Mathf.Abs(k.Determinant()) < 1e-12f) return;
        var c = error ?? pa - pb;
        var jv = a.VelAt(pa) - (b?.VelAt(pb) ?? vTarget);
        var d = -s.MassScale * (k.Inverse() * (jv + s.BiasRate * c)) - s.ImpulseScale * acc;
        var old = acc;
        acc += d;
        if (acc.Length() > maxImpulse) acc = acc.Normalized() * maxImpulse;
        d = acc - old;
        a.Push(pa, d);
        b?.Push(pb, -d);
    }

    /// <summary>
    /// Winkelfeder: <paramref name="error"/> ist die Drehung (Achse × Winkel), um die A gegenüber seiner Soll-Lage (oder
    /// gegenüber B) verdreht ist. Um <paramref name="free"/> (Einheitsvektor oder null) dreht sie nicht.
    /// </summary>
    private static void SolveAngle(Soft a, Soft? b, Vector3 error, Vector3 free, Softness s, ref Vector3 acc, float maxImpulse)
    {
        var k = b == null ? a.InvI : Add(a.InvI, b.InvI);
        if (Mathf.Abs(k.Determinant()) < 1e-18f) return;
        var jv = a.W - (b?.W ?? Vector3.Zero);
        if (free != Vector3.Zero) { jv -= free * jv.Dot(free); error -= free * error.Dot(free); }
        var d = -s.MassScale * (k.Inverse() * (jv + s.BiasRate * error)) - s.ImpulseScale * acc;
        if (free != Vector3.Zero) d -= free * d.Dot(free);
        var old = acc;
        acc += d;
        if (acc.Length() > maxImpulse) acc = acc.Normalized() * maxImpulse;
        d = acc - old;
        a.Turn(d);
        b?.Turn(-d);
    }
}
