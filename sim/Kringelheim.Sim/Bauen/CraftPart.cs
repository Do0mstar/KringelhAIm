using System.Numerics;

namespace Kringelheim.Sim.Bauen;

/// <summary>Teilarten des freien Bastelns. Clay: ein Lehmklumpen; ClayLayer: eine gestrichene Lehmfläche (Wand, Boden).</summary>
public enum CraftKind { Stone, Stick, Leaves, Clay, ClayLayer }

/// <summary>Ein gerades Stück Holz: von, bis, Halbmesser (m).</summary>
public readonly record struct CraftSegment(Vector3 From, Vector3 To, float Radius);

/// <summary>
/// Ein Teil in seiner Ruhelage, wie der Spieler es hingelegt hat (ADR 0026). Maße in Metern, relativ zur Mitte des
/// Startfelds, Y = 0 ist der Boden. Steine und Blätter sind ein gedrehter Kasten bzw. ein Oval aus zwei halben Achsen und
/// halber Dicke; Stöcke und Äste bestehen aus geraden Stücken. Eine Lehmfläche ist ein gedrehter flacher Kasten um ihre
/// Zellen; <see cref="Outline"/> ist ihr Umriss (Eckpunkte in der Mittelebene, der Reihe nach).
/// </summary>
public sealed record CraftPart(int Id, CraftKind Kind, Vector3 Center, Vector3 AxisX, Vector3 AxisZ, float HalfHeight,
    IReadOnlyList<CraftSegment> Segments, bool Buried = false, IReadOnlyList<Vector3>? Outline = null)
{
    /// <summary>Lehmklumpen: ein kleiner Kasten um die Kugel.</summary>
    public static CraftPart Clay(int id, Vector3 center, float radius = 0.12f) =>
        new(id, CraftKind.Clay, center, new Vector3(radius, 0, 0), new Vector3(0, 0, radius), radius, Array.Empty<CraftSegment>());

    /// <summary>Lehmfläche: Mitte, halbe Ausdehnung entlang zweier Achsen in ihrer Ebene, halbe Dicke, Umriss.</summary>
    public static CraftPart ClayLayer(int id, Vector3 center, Vector3 axisX, Vector3 axisZ, float halfThickness, IReadOnlyList<Vector3> outline) =>
        new(id, CraftKind.ClayLayer, center, axisX, axisZ, halfThickness, Array.Empty<CraftSegment>(), false, outline);

    public static CraftPart Stone(int id, Vector3 center, float length = 0.4f, float width = 0.3f, float height = 0.18f) =>
        new(id, CraftKind.Stone, center, new Vector3(length / 2f, 0, 0), new Vector3(0, 0, width / 2f), height / 2f, Array.Empty<CraftSegment>());

    public static CraftPart Leaves(int id, Vector3 center, float yaw = 0f, float length = 0.5f, float width = 0.36f, float height = 0.08f) =>
        new(id, CraftKind.Leaves, center, new Vector3(MathF.Cos(yaw), 0, MathF.Sin(yaw)) * (length / 2f),
            new Vector3(-MathF.Sin(yaw), 0, MathF.Cos(yaw)) * (width / 2f), height / 2f, Array.Empty<CraftSegment>());

    public static CraftPart Stick(int id, Vector3 from, Vector3 to, float radius = 0.04f, bool buried = false) =>
        new(id, CraftKind.Stick, (from + to) / 2f, (to - from) / 2f, Vector3.Zero, radius, new[] { new CraftSegment(from, to, radius) }, buried);

    /// <summary>Dasselbe Teil, verschoben.</summary>
    public CraftPart Moved(Vector3 by) =>
        this with { Center = Center + by, Segments = Segments.Select(s => s with { From = s.From + by, To = s.To + by }).ToArray() };

    private Vector3 Up => Vector3.Normalize(Vector3.Cross(AxisZ, AxisX));

    /// <summary>Tiefster Punkt (m über dem Boden).</summary>
    public float Bottom => Kind == CraftKind.Stick
        ? Segments.Min(s => MathF.Min(s.From.Y, s.To.Y) - s.Radius)
        : Center.Y - Extent;

    /// <summary>Höchster Punkt (m über dem Boden).</summary>
    public float Top => Kind == CraftKind.Stick
        ? Segments.Max(s => MathF.Max(s.From.Y, s.To.Y) + s.Radius)
        : Center.Y + Extent;

    private float Extent => MathF.Abs(AxisX.Y) + MathF.Abs(AxisZ.Y) + HalfHeight * MathF.Abs(Up.Y);

    /// <summary>Abstand eines Punkts zur Oberfläche (m), innen 0.</summary>
    public float Distance(Vector3 p)
    {
        if (Kind == CraftKind.Stick)
        {
            float best = float.MaxValue;
            foreach (var s in Segments) best = MathF.Min(best, Vector3.Distance(p, Closest(s, p)) - s.Radius);
            return MathF.Max(0f, best);
        }
        var d = p - Center;
        float lx = AxisX.Length(), lz = AxisZ.Length();
        float x = Vector3.Dot(d, AxisX) / lx, z = Vector3.Dot(d, AxisZ) / lz, y = Vector3.Dot(d, Up);
        if (Kind == CraftKind.Leaves)
        {
            // Oval: ein Punkt neben dem Rand wird auf den Rand zurückgeholt
            float r = MathF.Sqrt(x * x / (lx * lx) + z * z / (lz * lz));
            float side = r <= 1f ? 0f : MathF.Sqrt(x * x + z * z) * (1f - 1f / r);
            float above = MathF.Max(0f, MathF.Abs(y) - HalfHeight);
            return MathF.Sqrt(side * side + above * above);
        }
        float ox = MathF.Max(0f, MathF.Abs(x) - lx), oy = MathF.Max(0f, MathF.Abs(y) - HalfHeight), oz = MathF.Max(0f, MathF.Abs(z) - lz);
        return MathF.Sqrt(ox * ox + oy * oy + oz * oz);
    }

    /// <summary>Höhe, in der eine Senkrechte über (x, z) auf Blätter oder Stein trifft, sonst null. Stöcke halten keinen Regen ab.</summary>
    public float? HeightAt(float x, float z)
    {
        if (Kind == CraftKind.Stick) return null;
        // Schnitt der Senkrechten mit der Mittelebene des Teils
        var n = Up;
        if (MathF.Abs(n.Y) < 0.05f) return null;
        float y = Center.Y - (n.X * (x - Center.X) + n.Z * (z - Center.Z)) / n.Y;
        var d = new Vector3(x, y, z) - Center;
        float u = Vector3.Dot(d, AxisX) / AxisX.LengthSquared(), v = Vector3.Dot(d, AxisZ) / AxisZ.LengthSquared();
        bool hit = Kind == CraftKind.Leaves ? u * u + v * v <= 1f : MathF.Abs(u) <= 1f && MathF.Abs(v) <= 1f;
        return hit ? y : null;
    }

    public static Vector3 Closest(CraftSegment s, Vector3 p)
    {
        var d = s.To - s.From;
        float len = d.LengthSquared();
        return len < 1e-8f ? s.From : s.From + d * Math.Clamp(Vector3.Dot(p - s.From, d) / len, 0f, 1f);
    }
}
