using System.Numerics;
using Kringelheim.Sim.Core;

namespace Kringelheim.Sim.Bauen;

/// <summary>
/// Angelsteg erkennen (Adrian, 23.12.2026: „so eine Art Steg- oder Anglerplattform ins Wasser bauen“): Gebautes, auf dem
/// man vom Ufer aus trocken bis über tiefes Wasser kommt. Geangelt wird an der Stelle, die am weitesten draußen liegt.
/// </summary>
public sealed partial class BuildingState
{
    /// <summary>Ab dieser Wassertiefe (m) leben Fische (ADR 0015).</summary>
    public const float FishingDepth = 0.3f;
    /// <summary>So groß (Stellen im 10-cm-Raster) muss eine Fläche über Wasser sein, damit sie als Steg gemeint ist.</summary>
    private const int MinJetty = 20;

    private static void FindJetties(World world, int origin, IReadOnlyList<int> fields, IReadOnlyList<CraftPart> parts, List<SpotShape> spots, List<SpotHint> hints)
    {
        if (!fields.Any(f => IsWet(world, f))) return;
        var map = WalkMapOf(world, origin, parts);
        bool Deep(Vector3 at) => FieldOf(world.Terrain, origin, at) is >= 0 and var f && world.Ecology.WaterDepth[f] >= FishingDepth;
        // jede vierte Bodenstelle reicht für den Abstand zum Ufer
        var shore = map.Nodes.Where(n => !n.Deck).Where((_, i) => i % 4 == 0).Select(n => n.At).ToList();
        foreach (var part in Parts(map, _ => true))
        {
            var over = part.Where(i => map.Nodes[i].Deck && Deep(map.Nodes[i].At)).ToList();
            if (over.Count < MinJetty) continue;
            if (shore.Count == 0 || part.All(i => map.Nodes[i].Deck))
            {
                var mid = over.Select(i => map.Nodes[i].At).Aggregate(Vector3.Add) / over.Count;
                hints.Add(new SpotHint(SpotKind.Jetty, mid, "Fast ein Angelsteg: Man kommt vom Ufer nicht hinauf"));
                continue;
            }
            // Randstellen links und rechts sind gleich weit draußen: die nächste an ihrer Mitte
            var far = over.Select(i => (map.Nodes[i].At, D: shore.Min(s => Vector3.DistanceSquared(s, map.Nodes[i].At)))).ToList();
            float reach = MathF.Sqrt(far.Max(p => p.D)) - 0.15f;
            var tip = far.Where(p => p.D >= reach * reach).Select(p => p.At).ToList();
            var tipMid = tip.Aggregate(Vector3.Add) / tip.Count;
            var at = tip.MinBy(p => Vector3.DistanceSquared(p, tipMid));
            // Blick in Richtung des Stegs, also von seiner Mitte zum Ende; auf einer runden Plattform weg vom Ufer
            var away = at - over.Select(i => map.Nodes[i].At).Aggregate(Vector3.Add) / over.Count;
            if (away.Length() < 0.3f) away = at - shore.MinBy(s => Vector3.DistanceSquared(s, at));
            spots.Add(new SpotShape(SpotKind.Jetty, at, MathF.Atan2(away.Z, away.X), WaterAt(world, origin, at.X, at.Z), 0f,
                new float[SpotFinder.Directions], null, Array.Empty<int>(), Array.Empty<int>()));
        }
    }

    /// <summary>Begehbares auf und neben dem Bau; unter Wasser gibt es keinen Boden zum Stehen.</summary>
    private static WalkMap WalkMapOf(World world, int origin, IReadOnlyList<CraftPart> parts) =>
        WalkFinder.Find(parts, (x, z) => FieldOf(world.Terrain, origin, new Vector3(x, 0, z)) is >= 0 and var f && !IsWet(world, f) ? GroundOf(world, origin, f) : null, 1f);
}
