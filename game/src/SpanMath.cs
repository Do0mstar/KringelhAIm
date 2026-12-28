using System;
using System.Collections.Generic;
using Godot;

namespace Kringelheim.Game;

/// <summary>
/// Rechnung hinter der Querverbindung, ohne Szene (Tests: SpanMathTests): Punkt am Holz unter dem Zeiger, waagrecht
/// einrasten, Überstand verteilen, krumme Äste so legen, dass sie beide Punkte wirklich berühren.
/// </summary>
public static class SpanMath
{
    /// <summary>Punkt der Strecke a–b, der dem Strahl am nächsten kommt: die Stelle am Holz unter dem Zeiger.</summary>
    public static Vector3 AlongWood(Vector3 origin, Vector3 dir, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float len2 = ab.LengthSquared();
        if (len2 < 1e-10f) return a;
        dir = dir.Normalized();
        // Abstand quer zum Strahl zählt, längs ist egal
        var u = ab - dir * ab.Dot(dir);
        var w = origin - a;
        w -= dir * w.Dot(dir);
        float t = u.LengthSquared() < 1e-10f ? 0f : Mathf.Clamp(w.Dot(u) / u.LengthSquared(), 0f, 1f);
        // Holz hinter der Kamera zählt nicht als „unter dem Zeiger“: der Aufrufer prüft die Tiefe
        return a + ab * t;
    }

    /// <summary>Punkt der Strecke a–b auf der Höhe <paramref name="y"/>, oder null, wenn sie nicht hinreicht.</summary>
    public static Vector3? AtHeight(Vector3 a, Vector3 b, float y)
    {
        float dy = b.Y - a.Y;
        if (Mathf.Abs(dy) < 1e-4f) return Mathf.Abs(a.Y - y) < 1e-4f ? a : null;
        float t = (y - a.Y) / dy;
        return t is < 0f or > 1f ? null : a + (b - a) * t;
    }

    /// <summary>
    /// Richtung, in der ein Balken neben dem Holz liegt: quer zu beiden. Kreuzen sich beide waagrecht, liegt er oben auf,
    /// sonst auf der Seite <paramref name="toCamera"/>.
    /// </summary>
    public static Vector3 Side(Vector3 beam, Vector3 wood, Vector3 toCamera)
    {
        var n = beam.Cross(wood);
        if (n.Length() < 0.2f) // fast gleiche Richtung: waagrecht daneben
        {
            n = beam.Cross(Vector3.Up);
            if (n.Length() < 0.2f) n = toCamera - beam * toCamera.Dot(beam);
        }
        n = n.Normalized();
        bool flip = Mathf.Abs(n.Y) > 0.6f ? n.Y < 0f : n.Dot(toCamera) < 0f;
        return flip ? -n : n;
    }

    /// <summary>Länge der Linie.</summary>
    public static float Length(IReadOnlyList<Vector3> line)
    {
        float l = 0f;
        for (int i = 1; i < line.Count; i++) l += line[i].DistanceTo(line[i - 1]);
        return l;
    }

    /// <summary>Punkt der Linie nach <paramref name="s"/> Metern vom Anfang.</summary>
    public static Vector3 At(IReadOnlyList<Vector3> line, float s)
    {
        for (int i = 1; i < line.Count; i++)
        {
            float l = line[i].DistanceTo(line[i - 1]);
            if (s <= l || i == line.Count - 1) return line[i - 1].Lerp(line[i], l < 1e-6f ? 0f : Mathf.Clamp(s / l, 0f, 1f));
            s -= l;
        }
        return line[0];
    }

    /// <summary>
    /// Erste Stelle der Linie hinter <paramref name="after"/> (m vom Anfang), die von <paramref name="from"/> genau
    /// <paramref name="dist"/> entfernt ist, oder null: So weit reicht das Holz nicht.
    /// </summary>
    public static float? Reach(IReadOnlyList<Vector3> line, Vector3 from, float after, float dist)
    {
        float s0 = 0f;
        for (int i = 1; i < line.Count; i++)
        {
            var a = line[i - 1];
            var d = line[i] - a;
            float l = d.Length();
            if (l < 1e-6f) continue;
            d /= l;
            // |a + d·t − from| = dist
            var w = a - from;
            float b = w.Dot(d), c = w.LengthSquared() - dist * dist;
            float disc = b * b - c;
            if (disc >= 0f)
            {
                float t = -b + Mathf.Sqrt(disc); // aus der Kugel hinaus
                if (t >= -1e-5f && t <= l + 1e-5f && s0 + t >= after) return s0 + Mathf.Clamp(t, 0f, l);
            }
            s0 += l;
        }
        return null;
    }

    /// <summary>
    /// Zwei Stellen des (auch krummen) Holzes, die genau <paramref name="dist"/> auseinanderliegen, mit gleich viel Überstand
    /// auf beiden Seiten. Null, wenn dabei weniger als <paramref name="overhang"/> übersteht: zu kurz.
    /// </summary>
    public static (float From, float To)? Fit(IReadOnlyList<Vector3> line, float dist, float overhang)
    {
        float total = Length(line);
        float? End(float u) => Reach(line, At(line, u), u, dist);
        if (End(overhang) is not { } v0 || v0 > total - overhang + 1e-4f) return null;
        float lo = overhang, hi = total;
        for (int i = 0; i < 24; i++)
        {
            float u = (lo + hi) / 2f;
            if (End(u) is { } v && u <= total - v) lo = u; else hi = u;
        }
        return (lo, End(lo) ?? v0);
    }

    /// <summary>
    /// Lage des Holzes, bei der seine Stellen p0 und p1 auf q0 und q1 liegen. Um die Linie dazwischen ist es so gedreht, dass
    /// der Schwerpunkt unten hängt: Dort bleibt es nach dem Setzen auch, es schwingt nichts nach.
    /// </summary>
    public static Transform3D Pose(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1, Vector3 com)
    {
        var from = Frame(p1 - p0, com - p0, Vector3.Down, Vector3.Forward);
        var to = Frame(q1 - q0, Vector3.Down, Vector3.Forward, Vector3.Right);
        var basis = (to * from.Transposed()).Orthonormalized();
        return new Transform3D(basis, q0 - basis * p0);
    }

    private static Basis Frame(Vector3 along, Vector3 side, Vector3 orElse, Vector3 last)
    {
        var x = along.Normalized();
        Vector3 y = default;
        foreach (var s in new[] { side, orElse, last })
        {
            y = s - x * s.Dot(x);
            if (y.Length() > 0.002f) break;
        }
        y = y.Normalized();
        return new Basis(x, y, x.Cross(y));
    }
}
