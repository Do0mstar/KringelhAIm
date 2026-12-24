using System.Numerics;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Töpfern (docs/plan-freies-basteln.md, Abschnitt Töpfern): wo Lehm im Boden ist, und die zwei Orte, die der Spieler dafür
/// bastelt. Lehmplatz: drei oder vier Stöcke stecken auf einem Lehmufer in einer Reihe am Wasser, davor liegen ein paar
/// Stöcke flach als Trittfläche. Töpfertisch: ein Lehmklumpen liegt auf irgendeiner ungefähr waagrechten Platte in
/// Arbeitshöhe, an die man herankommt. Erkannt wird, wie bei der Feuerstelle, nur die Wirkung.
/// </summary>
public sealed partial class BuildingState
{
    /// <summary>Anteil der Uferstücke mit Lehm im Boden.</summary>
    public const float ClayShare = 0.45f;
    /// <summary>So viele Felder breit sind die Uferstücke, die gemeinsam Lehm haben oder nicht.</summary>
    private const int ClayPatch = 4;

    // Lehmplatz
    public const int MinBankSticks = 3;
    /// <summary>Größter Abstand (m) zweier benachbarter Stöcke in der Reihe; so weit dürfen sie neben der Linie stehen.</summary>
    public const float BankGap = 0.8f, BankLine = 0.2f;
    /// <summary>So steil (Grad gegen die Waagrechte) steht ein Stock, der steckt.</summary>
    public const float MinBankSteep = 50f;
    /// <summary>Trittfläche: flache Stöcke so weit (m) vor der Reihe, auf der Landseite.</summary>
    public const float FootingFrom = 0.15f, FootingTo = 1.8f;
    public const int MinFooting = 2;

    // Töpfertisch
    /// <summary>Arbeitshöhe (m): Die Förmlinge sind 0,8 m groß.</summary>
    public const float MinTable = 0.25f, MaxTable = 1.0f;
    public const float MaxTableTilt = 25f;
    /// <summary>In diesem Abstand (m) vom Klumpen muss irgendwo Platz zum Stehen sein.</summary>
    public const float TableReach = 0.6f;

    private bool[]? _clay;

    /// <summary>Steigt, wenn sich ändert, wo Lehm ist.</summary>
    public int ClayVersion { get; private set; }

    /// <summary>
    /// Lehm im Boden: an manchen trockenen Uferfeldern, ganze Uferstücke zugleich. Fest nach dem Seed, ohne Zufallsfolge;
    /// beim ersten Fragen nach dem Gelände berechnet und danach gleich (der Boden ändert sich nicht mit dem Wasserstand).
    /// </summary>
    public bool IsClay(World world, int field) => field >= 0 && (_clay ??= ClayMap(world))[field];

    /// <summary>Lehm von Hand setzen oder wegnehmen (Teststände).</summary>
    public void SetClay(World world, int field, bool on)
    {
        (_clay ??= ClayMap(world))[field] = on;
        ClayVersion++;
    }

    private static bool[] ClayMap(World world)
    {
        var t = world.Terrain;
        var map = new bool[t.FieldCount];
        for (int i = 0; i < t.FieldCount; i++)
        {
            if (IsWet(world, i)) continue;
            bool shore = false;
            for (int d = 0; d < 6 && !shore; d++)
            {
                int j = t.NeighborIndices[i * 6 + d];
                shore = j >= 0 && (IsWet(world, j) || t.RiverBed[j]);
            }
            if (!shore) continue;
            ulong patch = (ulong)(i % t.Width / ClayPatch) * 73856093UL ^ (ulong)(i / t.Width / ClayPatch) * 19349663UL;
            map[i] = SimRandom.Derive(world.Seed, 0xC1A7_0000UL ^ patch).NextDouble() < ClayShare;
        }
        return map;
    }

    /// <summary>Steigung eines Stocks gegen die Waagrechte (Grad).</summary>
    private static float Steep(CraftPart p)
    {
        float len = p.AxisX.Length();
        return len < 1e-4f ? 90f : MathF.Asin(Math.Clamp(MathF.Abs(p.AxisX.Y) / len, 0f, 1f)) * 180f / MathF.PI;
    }

    /// <summary>Neigung der Oberseite eines Teils (Grad); bei Stöcken die Steigung.</summary>
    private static float Tilt(CraftPart p)
    {
        if (p.Kind == CraftKind.Stick) return Steep(p);
        var up = Vector3.Cross(p.AxisZ, p.AxisX);
        float len = up.Length();
        return len < 1e-6f ? 0f : MathF.Acos(Math.Clamp(MathF.Abs(up.Y) / len, 0f, 1f)) * 180f / MathF.PI;
    }

    /// <summary>Am Platz hat sich etwas getan, das man sieht (Lehmgrube tiefer).</summary>
    internal void TouchSpot(Spot s) => s.Site.Version++;

    private static Vector2 Flat2(Vector3 v) => new(v.X, v.Z);

    /// <summary>Unteres Ende eines Stocks, von oben gesehen.</summary>
    private static Vector2 Foot(CraftPart p)
    {
        var low = p.Segments.SelectMany(s => new[] { s.From, s.To }).MinBy(v => v.Y);
        return Flat2(low);
    }

    private static void FindClayPits(World world, int origin, IReadOnlyList<CraftPart> parts, List<SpotShape> spots, List<SpotHint> hints)
    {
        var t = world.Terrain;
        var standing = parts.Where(p => p.Kind == CraftKind.Stick && (p.Buried || p.Bottom - GroundAt(world, origin, p.Center.X, p.Center.Z) < 0.03f)
            && Steep(p) >= MinBankSteep).ToList();
        if (standing.Count < 2) return;
        // Reihen: Stöcke, die höchstens BankGap auseinander stehen, hängen zusammen
        var left = standing.ToList();
        while (left.Count > 0)
        {
            var group = new List<CraftPart> { left[0] };
            left.RemoveAt(0);
            for (int i = 0; i < group.Count; i++)
                for (int k = left.Count - 1; k >= 0; k--)
                    if (Vector2.Distance(Foot(group[i]), Foot(left[k])) <= BankGap) { group.Add(left[k]); left.RemoveAt(k); }
            if (group.Count < 2) continue;

            var feet = group.Select(Foot).ToList();
            var (a, b) = (feet[0], feet[1]);
            foreach (var p in feet)
                foreach (var q in feet)
                    if (Vector2.DistanceSquared(p, q) > Vector2.DistanceSquared(a, b)) (a, b) = (p, q);
            var dir = Vector2.Normalize(b - a);
            var mid = (a + b) / 2f;
            float len = Vector2.Distance(a, b);
            var mid3 = new Vector3(mid.X, GroundAt(world, origin, mid.X, mid.Y), mid.Y);
            var fieldsUnder = feet.Select(f => FieldOf(t, origin, new Vector3(f.X, 0, f.Y))).Where(f => f >= 0).Distinct().ToList();
            bool clay = fieldsUnder.Any(f => world.Building.IsClay(world, f));
            bool line = feet.All(f => MathF.Abs(Vector2.Dot(f - mid, new Vector2(-dir.Y, dir.X))) <= BankLine);

            // die Wasserseite: das nächste nasse Nachbarfeld eines der Felder unter der Reihe
            Vector2? water = null;
            foreach (int f in fieldsUnder)
                for (int d = 0; d < 6; d++)
                {
                    int j = t.NeighborIndices[f * 6 + d];
                    if (j < 0 || !IsWet(world, j) && !t.RiverBed[j]) continue; // auch ein trockenes Bachbett: Der Bach kommt wieder
                    var at = Flat2(OffsetOf(t, origin, j));
                    if (water is not { } w || Vector2.DistanceSquared(at, mid) < Vector2.DistanceSquared(w, mid)) water = at;
                }

            if (group.Count < MinBankSticks || !line)
            {
                if (clay && water != null)
                    hints.Add(new SpotHint(SpotKind.ClayPit, mid3, !line ? "Fast ein Lehmplatz: Die Stöcke stehen nicht in einer Reihe"
                        : "Fast ein Lehmplatz: noch ein Stock in der Reihe am Ufer"));
                continue;
            }
            if (water is not { } toWater)
            {
                if (clay) hints.Add(new SpotHint(SpotKind.ClayPit, mid3, "Fast ein Lehmplatz: Die Stöcke müssen direkt am Wasser stecken"));
                continue;
            }
            if (!clay)
            {
                hints.Add(new SpotHint(SpotKind.ClayPit, mid3, "Hier ist kein Lehm im Boden: Lehm gibt es an rotbraunen Ufern"));
                continue;
            }
            var n = new Vector2(-dir.Y, dir.X);
            if (Vector2.Dot(n, toWater - mid) < 0f) n = -n;
            var land = -n;
            var footing = parts.Where(p => p.Kind == CraftKind.Stick && !group.Contains(p) && Steep(p) < 25f
                    && p.Bottom - GroundAt(world, origin, p.Center.X, p.Center.Z) < 0.25f)
                .Where(p =>
                {
                    var rel = Flat2(p.Center) - mid;
                    float side = Vector2.Dot(rel, land), along = MathF.Abs(Vector2.Dot(rel, dir));
                    return side >= FootingFrom && side <= FootingTo && along <= len / 2f + 0.5f;
                }).Select(p => p.Id).ToList();
            var c = mid + land * 0.5f;
            var center = new Vector3(c.X, GroundAt(world, origin, c.X, c.Y), c.Y);
            spots.Add(new SpotShape(SpotKind.ClayPit, center, MathF.Atan2(n.Y, n.X), len, 0f, new float[SpotFinder.Directions], null,
                group.Select(p => p.Id).Concat(footing).ToList(), footing));
            if (footing.Count < MinFooting)
                hints.Add(new SpotHint(SpotKind.ClayPit, center, "Lehmplatz ohne Trittfläche: ein paar flache Stöcke davor, sonst stecken die Förmlinge fest"));
        }
    }

    private static void FindPotteryTables(World world, int origin, IReadOnlyList<CraftPart> parts, List<SpotShape> spots, List<SpotHint> hints)
    {
        foreach (var lump in parts.Where(p => p.Kind == CraftKind.Clay))
        {
            var at = lump.Center;
            if (WaterAt(world, origin, at.X, at.Z) > DryDepth) continue;
            float ground = GroundAt(world, origin, at.X, at.Z);
            float h = lump.Bottom - ground;
            var below = new Vector3(at.X, lump.Bottom - 0.02f, at.Z);
            var under = parts.Where(p => p != lump && p.Kind is not (CraftKind.Clay or CraftKind.Leaves) && p.Distance(below) < 0.06f).ToList();
            var hereLow = new Vector3(at.X, ground, at.Z);
            if (h < MinTable)
            {
                hints.Add(new SpotHint(SpotKind.PotteryTable, hereLow, under.Count == 0
                    ? "Ein Lehmklumpen am Boden: Auf einen Tisch gelegt, wird er zum Töpfertisch"
                    : "Fast ein Töpfertisch: Der Tisch ist zu niedrig"));
                continue;
            }
            if (h > MaxTable)
            {
                hints.Add(new SpotHint(SpotKind.PotteryTable, hereLow, "Fast ein Töpfertisch: Der Tisch ist zu hoch, da kommt keiner hinauf"));
                continue;
            }
            if (under.Count == 0) continue;
            var flat = under.Where(p => Tilt(p) <= MaxTableTilt).ToList();
            // auf Stöcken allein liegt eine Platte erst ab zweien
            if (flat.Count == 0 || flat.All(p => p.Kind == CraftKind.Stick) && flat.Count < 2)
            {
                hints.Add(new SpotHint(SpotKind.PotteryTable, hereLow, "Fast ein Töpfertisch: Die Platte ist zu schief"));
                continue;
            }
            int free = 0;
            for (int k = 0; k < 8; k++)
            {
                float ang = k * MathF.PI / 4f;
                float x = at.X + MathF.Cos(ang) * TableReach, z = at.Z + MathF.Sin(ang) * TableReach;
                float g = GroundAt(world, origin, x, z);
                if (MathF.Abs(g - ground) > 0.5f || WaterAt(world, origin, x, z) > DryDepth) continue;
                var stand = new Vector3(x, g + 0.3f, z);
                if (!parts.Any(p => p.Bottom - g < 0.5f && p.Distance(stand) < 0.12f)) free++;
            }
            if (free == 0)
            {
                hints.Add(new SpotHint(SpotKind.PotteryTable, hereLow, "Fast ein Töpfertisch: Man kommt nicht an den Tisch heran"));
                continue;
            }
            spots.Add(new SpotShape(SpotKind.PotteryTable, new Vector3(at.X, lump.Bottom, at.Z), 0f, h, 0f, new float[SpotFinder.Directions], null,
                new[] { lump.Id }.Concat(under.Select(p => p.Id)).ToList(), Array.Empty<int>()));
        }
    }
}
