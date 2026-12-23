using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kringelheim.Game.Views;

/// <summary>
/// Teile für den Bau-Versuch mit Physik (Lagerfeuer): unregelmäßige Low-Poly-Steine mit flacher Unterseite und Stöcke.
/// Maße in Metern; die Darstellung skaliert sie auf Feldbreiten (1 Einheit = 3 m).
/// </summary>
public static class BauTeile
{
    /// <summary>
    /// Stein als abgeschrägter Kasten: Die 8 Ecken eines Kastens (Länge l, Höhe h, Breite b) werden leicht verschoben, dann
    /// jede Ecke abgeschrägt. Ergibt die Eckpunkte (für die konvexe Kollisionsform) und ein flach schattiertes Mesh.
    /// </summary>
    public static (Vector3[] Points, ArrayMesh Mesh) Stone(float l, float h, float b, Random rng, Color color)
    {
        var half = new Vector3(l, h, b) / 2f;
        float c = Mathf.Min(h, Mathf.Min(l, b)) * 0.28f;
        // Ecke (sx, sy, sz) mit eigener Verschiebung; unten bleibt sie flach, damit der Stein gut liegt
        var corner = new Dictionary<(int, int, int), Vector3>();
        foreach (int sx in new[] { -1, 1 })
        foreach (int sy in new[] { -1, 1 })
        foreach (int sz in new[] { -1, 1 })
        {
            float j = sy > 0 ? 0.16f : 0.08f;
            var p = new Vector3(sx * half.X * (1f - j * (float)rng.NextDouble()), sy * half.Y, sz * half.Z * (1f - j * (float)rng.NextDouble()));
            if (sy > 0) p.Y *= 1f - 0.08f * (float)rng.NextDouble(); // Oberseite nur leicht schief: man soll stapeln können
            corner[(sx, sy, sz)] = p;
        }
        // abgeschrägt: je Ecke drei Punkte, jeweils um c entlang einer Achse nach innen
        Vector3 Pt((int X, int Y, int Z) s, int axis)
        {
            var p = corner[s];
            return axis switch
            {
                0 => p with { X = p.X - s.X * c },
                1 => p with { Y = p.Y - s.Y * c },
                _ => p with { Z = p.Z - s.Z * c },
            };
        }
        var faces = new List<Vector3[]>();
        var signs = corner.Keys.ToList();
        // 6 Hauptflächen (Achteck): alle Ecken mit diesem Vorzeichen, die Punkte, die nicht entlang dieser Achse wandern
        for (int a = 0; a < 3; a++)
            foreach (int s in new[] { -1, 1 })
                faces.Add(signs.Where(k => Comp(k, a) == s).SelectMany(k => Enumerable.Range(0, 3).Where(x => x != a).Select(x => Pt(k, x))).ToArray());
        // 12 Kantenflächen: zwei Ecken, die sich nur in Achse a unterscheiden; ihre Punkte entlang der beiden anderen Achsen
        for (int a = 0; a < 3; a++)
            foreach (var k in signs.Where(k => Comp(k, a) == -1))
            {
                var other = a switch { 0 => (1, k.Item2, k.Item3), 1 => (k.Item1, 1, k.Item3), _ => (k.Item1, k.Item2, 1) };
                faces.Add(Enumerable.Range(0, 3).Where(x => x != a).SelectMany(x => new[] { Pt(k, x), Pt(other, x) }).ToArray());
            }
        // 8 Eckdreiecke
        foreach (var k in signs) faces.Add(new[] { Pt(k, 0), Pt(k, 1), Pt(k, 2) });

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetColor(color);
        foreach (var f in faces) AddPolygon(st, f, Vector3.Zero);
        var mesh = st.Commit();
        var points = faces.SelectMany(f => f).Distinct().ToArray();
        return (points, mesh);
    }

    private static int Comp((int X, int Y, int Z) k, int a) => a switch { 0 => k.X, 1 => k.Y, _ => k.Z };

    /// <summary>Konvexes Vieleck nach außen gewandt einfügen (Fächer um den Mittelpunkt, flache Normale).</summary>
    private static void AddPolygon(SurfaceTool st, Vector3[] pts, Vector3 bodyCenter)
    {
        var center = pts.Aggregate(Vector3.Zero, (s, p) => s + p) / pts.Length;
        var n = (center - bodyCenter).Normalized();
        var u = (pts[0] - center).Normalized();
        var v = n.Cross(u);
        var ordered = pts.OrderBy(p => Mathf.Atan2((p - center).Dot(v), (p - center).Dot(u))).ToArray();
        for (int i = 0; i < ordered.Length; i++)
        {
            var a = ordered[i];
            var b = ordered[(i + 1) % ordered.Length];
            var normal = (b - a).Cross(center - a).Normalized();
            // nach außen: Reihenfolge so, dass die Normale vom Körper weg zeigt
            if (normal.Dot(n) > 0) (a, b) = (b, a);
            var faceN = (a - center).Cross(b - center).Normalized();
            if (faceN.Dot(n) < 0) faceN = -faceN;
            st.SetNormal(faceN);
            st.AddVertex(center);
            st.SetNormal(faceN);
            st.AddVertex(a);
            st.SetNormal(faceN);
            st.AddVertex(b);
        }
    }

    /// <summary>Stock: sechseckiges Rundholz entlang der x-Achse.</summary>
    public static Mesh Stick(float length, float radius) =>
        new CylinderMesh { TopRadius = radius * 0.85f, BottomRadius = radius, Height = length, RadialSegments = 6, Rings = 1 };
}
