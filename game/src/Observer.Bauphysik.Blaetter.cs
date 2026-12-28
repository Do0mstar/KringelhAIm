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
        public static int LeavesMin = 28, LeavesMax = 40;
    }

    /// <summary>Farben: frisches Grün bis Herbstlaub; ein Bündel mischt einige benachbarte Töne.</summary>
    private static readonly Color[] LeafColors =
    {
        new("#5f7a35"), new("#6d8a3c"), new("#7f8f3f"), new("#9a8c3a"), new("#a8772f"), new("#8f5e2a"), new("#6b4a24"),
    };

    private static StandardMaterial3D LeafMaterial() => new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    /// <param name="mixed">Gestreut: bunt gemischt und bis über den Rand verteilt, damit Nachbarn zu einer Fläche verschwimmen.</param>
    private Piece MakeLeaves(Random rng, bool mixed = false)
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

        // Aussehen: viele einzelne Blätter, gestreut über das Oval, nach oben hin weniger und schräger
        int baseColor = mixed ? 3 : rng.Next(LeafColors.Length);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int n = rng.Next(Laub.LeavesMin, Laub.LeavesMax + 1);
        for (int k = 0; k < n; k++)
        {
            float r = Mathf.Sqrt((float)rng.NextDouble()) * (mixed ? 1.15f : 0.9f);
            float t = R(0f, Mathf.Tau);
            float y = R(-h * 0.8f, h * Mathf.Max(0.2f, 1f - r));
            var at = new Vector3(Mathf.Cos(t) * a * r, y, Mathf.Sin(t) * b * r);
            float leafL = R(0.08f, 0.14f), leafW = leafL * R(0.4f, 0.6f);
            var basis = Basis.FromEuler(new Vector3(R(-0.5f, 0.5f), R(0f, Mathf.Tau), R(-0.5f, 0.5f)));
            var c = LeafColors[Mathf.Clamp(baseColor + (mixed ? rng.Next(-3, 4) : rng.Next(-1, 2)), 0, LeafColors.Length - 1)];
            c = c.Lightened(R(-0.08f, 0.12f));
            st.SetColor(c);
            // Blatt: spitzes Oval aus 6 Dreiecken um die Mitte
            var ring = Enumerable.Range(0, 6).Select(i =>
            {
                float u = i * Mathf.Tau / 6f;
                return at + basis * new Vector3(Mathf.Cos(u) * leafL / 2f, 0.004f * Mathf.Sin(u * 2f), Mathf.Sin(u) * leafW / 2f * (1f - 0.3f * Mathf.Abs(Mathf.Cos(u))));
            }).ToArray();
            for (int i = 0; i < 6; i++)
            {
                st.AddVertex(at);
                st.AddVertex(ring[i]);
                st.AddVertex(ring[(i + 1) % 6]);
            }
        }
        // Unterseite als dunkler Fleck, damit man nicht durch das Bündel hindurchsieht
        st.SetColor(LeafColors[Mathf.Min(baseColor + 2, LeafColors.Length - 1)].Darkened(0.35f));
        for (int i = 0; i < 12; i++)
        {
            var p0 = points[2 * i] * 0.92f; var p1 = points[2 * ((i + 1) % 12)] * 0.92f;
            st.AddVertex(new Vector3(0, -h * 0.4f, 0));
            st.AddVertex(p0 with { Y = -h * 0.5f });
            st.AddVertex(p1 with { Y = -h * 0.5f });
        }
        st.GenerateNormals();
        var mesh = st.Commit();
        var mat = LeafMaterial();

        // Umriss: flaches Oval etwas größer als das Bündel
        var line = new SurfaceTool();
        line.Begin(Mesh.PrimitiveType.Triangles);
        line.AppendFrom(new CylinderMesh { TopRadius = 0.75f, BottomRadius = 1f, Height = 1f, RadialSegments = 14, Rings = 1 }, 0,
            new Transform3D(Basis.Identity.Scaled(new Vector3(a * 1.06f, thick * 1.05f, b * 1.06f)), mixed ? new Vector3(0, -thick * 0.6f, 0) : Vector3.Zero)); // gestreut: tiefer, unter dem Laub der Nachbarn

        var body = new RigidBody3D
        {
            Mass = Laub.Mass * len * wid / (Laub.Length * Laub.Width), ContinuousCd = true, ContactMonitor = true, MaxContactsReported = 4,
            CanSleep = true, LinearDamp = Laub.LinearDamp, AngularDamp = Laub.AngularDamp,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = Laub.Friction, Bounce = 0f, Rough = true },
        };
        body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = pts } });
        var p = Finish(body, mesh, mat, pts, false, line.Commit());
        p.IsLeaves = true;
        p.Length = len;          // für den Wind: Fläche aus Länge und Breite
        p.Radius = wid / 2f;
        return p;
    }
}
