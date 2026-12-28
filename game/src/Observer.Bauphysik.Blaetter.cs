using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Blätter (Plan Schlafplatz und Haus, Schritt 2, erster Teil): ein weiches, flaches Bündel von etwa 50 cm, fürs Bett und
/// zum Dachdecken. Leicht, mit hohem Luftwiderstand: sinkt weich, stößt Äste kaum an und bleibt auf schrägen Stangen eher
/// hängen als zu rutschen. Nebeneinander am Boden sieht es wie ein Laubbett aus; jedes Bündel ist etwas anders.
/// </summary>
public partial class Observer
{
    private static class Laub
    {
        /// <summary>Größe des Bündels (m): Länge, Breite, Dicke, je mit etwas Streuung.</summary>
        public static float Length = 0.5f, Width = 0.36f, Thickness = 0.08f, Spread = 0.15f;
        /// <summary>Masse (kg): feuchtes Laub, ein Arm voll.</summary>
        public static float Mass = 0.45f;
        /// <summary>Luftwiderstand (je Sekunde): fällt mit höchstens etwa g/LinearDamp ≈ 2,5 m/s.</summary>
        public static float LinearDamp = 4f, AngularDamp = 5f;
        /// <summary>Haftung: hoch, damit es auf schrägen Stangen liegen bleibt; kein Abprall.</summary>
        public static float Friction = 1.6f;
        /// <summary>So viele Blätter sieht man in einem Bündel.</summary>
        public static int LeavesMin = 300, LeavesMax = 360;
    }

    /// <summary>Farben: wenig frisches Grün, viel trockenes Laub.</summary>
    private static readonly Color[] LeafColors =
    {
        new("#93a04a"), new("#b3a04c"), new("#cba75a"), new("#c08c40"), new("#ad7a3a"), new("#94693a"), new("#80592e"),
    };

    private static StandardMaterial3D LeafMaterial() => new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    private Piece MakeLeaves(Random rng)
    {
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        float len = Laub.Length * R(1f - Laub.Spread, 1f + Laub.Spread);
        float wid = Laub.Width * R(1f - Laub.Spread, 1f + Laub.Spread);
        float thick = Laub.Thickness * R(0.8f, 1.2f);
        float a = len / 2f, b = wid / 2f, h = thick / 2f;

        // Form für die Physik: flaches Oval, oben etwas schmaler (ein Haufen, kein Brett)
        var points = new List<Vector3>();
        for (int i = 0; i < 12; i++)
        {
            float ang = i * Mathf.Tau / 12f;
            float wob = R(0.9f, 1.05f);
            points.Add(new Vector3(Mathf.Cos(ang) * a * wob, -h, Mathf.Sin(ang) * b * wob));
            points.Add(new Vector3(Mathf.Cos(ang) * a * 0.7f * wob, h, Mathf.Sin(ang) * b * 0.7f * wob));
        }
        var pts = points.ToArray();

        // Aussehen wie Gestreutes (Observer.Bauphysik.Laubbild.cs): kleine Blätter und Halme lose durcheinander, in der Mitte
        // höher, am Rand ausfransend; darunter ein flacher dunkler Hügel, damit man nicht hindurchsieht. Kein Umriss.
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var dice = new Dice(rng.Next(), 0);
        int n = rng.Next(Laub.LeavesMin, Laub.LeavesMax + 1);
        for (int k = 0; k < n; k++)
        {
            float r = Mathf.Pow((float)rng.NextDouble(), 0.6f) * 1.12f, t = R(0f, Mathf.Tau);
            float top = h * (1.7f * Mathf.Sqrt(Mathf.Max(0f, 1f - r * r)) - 0.75f);
            var (basis, c) = LooseLeaf(ref dice);
            AddLeaf(st, new Transform3D(basis, new Vector3(Mathf.Cos(t) * a * r, Mathf.Max(-h * 0.85f, top - R(0f, 0.012f)), Mathf.Sin(t) * b * r)), c);
        }
        for (int i = 0; i < 12; i++)
        {
            Vector3 Edge(int j) => (points[2 * (j % 12)] * 0.86f) with { Y = -h * 0.95f };
            Vector3 Mid(int j) => (points[2 * (j % 12)] * 0.5f) with { Y = h * 0.45f };
            st.SetColor(LeafColors[rng.Next(3, LeafColors.Length)].Darkened(R(0.15f, 0.4f)));
            foreach (var (u, q, s) in new[] { (Edge(i), Edge(i + 1), Mid(i)), (Mid(i), Edge(i + 1), Mid(i + 1)), (Mid(i), Mid(i + 1), new Vector3(0, h * 0.7f, 0)) })
            {
                var nn = (q - u).Cross(s - u).Normalized();
                st.SetNormal(nn.Y < 0 ? -nn : nn);
                st.AddVertex(u); st.AddVertex(q); st.AddVertex(s);
            }
        }
        var mesh = st.Commit();

        var body = new RigidBody3D
        {
            Mass = Laub.Mass * len * wid / (Laub.Length * Laub.Width), ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4,
            CanSleep = true, LinearDamp = Laub.LinearDamp, AngularDamp = Laub.AngularDamp,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = Laub.Friction, Bounce = 0f, Rough = true },
        };
        body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = pts } });
        var p = Finish(body, mesh, LeafMaterial(), pts, false, new ArrayMesh());
        p.IsLeaves = true;
        p.Length = len;          // für den Wind: Fläche aus Länge und Breite
        p.Radius = wid / 2f;
        return p;
    }
}
